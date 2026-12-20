using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UObj=UnityEngine.Object;

namespace TrinityGuard;

// One audio source. The envelope originates in the PCM used by this utterance;
// neither microphone input nor a network service is involved.
internal static class Vox {
    private sealed record Phrase(string Heading,string Body,long Offset,int Length,float Seconds);
    private static Phrase[]? lines;
    private static Stream? bank;
    private static int rate;
    private static readonly Queue<Transmission> pending=new();
    private static GameObject? root;
    private static RectTransform? panel,progress;
    private static Text? timer;
    private static bool atlas;
    private static int clockSecond=-1,picture=-1,firstPicture;
    private static Transmission current;
    private const int TilesWide=16,TilesHigh=15,Tile=256,Hz=24;
    private static Font? font,serif;
    private static Texture2D? portrait;
    private static Text? header,copy,sub;
    private static RawImage? face;
    private static CanvasGroup? canvas;
    private static readonly RectTransform?[] bars=new RectTransform?[15];
    private static readonly float[] smooth=new float[15];
    private static AudioSource? speaker;
    private static AudioClip? audio;
    private static float[]? curve;
    private static float length,elapsed,previous;
    private static int index=-1,errors,frame=-1;
    private static bool quiet,playing,late,held,wasActive;
    internal static float Gain=.65f;
    internal static bool Show=true;
    private static Color Ink(int n,float a=1)=>new(((n>>16)&255)/255f,((n>>8)&255)/255f,(n&255)/255f,a);
    private static void Read(){
        bank=typeof(Vox).Assembly.GetManifestResourceStream("TrinityGuard.Vox.bin")??throw new FileNotFoundException("voice bank");
        using var r=new BinaryReader(bank,Encoding.UTF8,true);
        if(r.ReadUInt32()!=0x31354754)throw new InvalidDataException("version");
        rate=r.ReadInt32();int count=r.ReadInt32();
        if(count!=31||rate!=24000)throw new InvalidDataException("format");
        lines=new Phrase[count];
        for(int i=0;i<count;i++){
            int a=r.ReadUInt16(),b=r.ReadUInt16(),n=r.ReadInt32(),ms=r.ReadInt32();
            if(n<0||n>rate*16||a>256||b>512||ms<200||ms>18000)throw new InvalidDataException("indices");
            string title=Encoding.UTF8.GetString(r.ReadBytes(a)),body=Encoding.UTF8.GetString(r.ReadBytes(b));
            lines[i]=new(title,body,bank.Position,n,Math.Max(ms*.001f,n/(float)rate));
            bank.Position+=n*2;
        }
        if(bank.Position!=bank.Length)throw new InvalidDataException("length");
    }
    private static RectTransform Rect(Transform host,string name,float x,float y,float w,float h){
        var go=new GameObject(name,Il2CppType.Of<RectTransform>());
        var t=go.GetComponent<RectTransform>();t.SetParent(host,false);
        t.anchorMin=t.anchorMax=t.pivot=new Vector2(0,1);
        t.anchoredPosition=new Vector2(x,-y);t.sizeDelta=new Vector2(w,h);
        return t;
    }
    private static T Part<T>(float x,float y,float w,float h,int rgb,float a=1) where T:Graphic{
        var t=Rect(panel!,"Comms",x,y,w,h);var v=t.gameObject.AddComponent<T>();
        v.raycastTarget=false;v.color=Ink(rgb,a);return v;
    }
    private static RectTransform Bar(float x,float y,float w,float h,int rgb,float a=1)
        =>Part<Image>(x,y,w,h,rgb,a).rectTransform;
    private static Text Words(float x,float y,float w,float h,int size,int tint,bool title=false){
        var v=Part<Text>(x,y,w,h,tint);
        v.font=title&&serif!=null?serif:font;v.fontSize=size;
        v.alignment=TextAnchor.MiddleLeft;v.supportRichText=false;v.lineSpacing=1.03f;
        v.horizontalOverflow=HorizontalWrapMode.Wrap;v.verticalOverflow=VerticalWrapMode.Overflow;return v;
    }
    internal static void Prime(){
        if(!Show||root!=null)return;
        try{Build();}catch{Close();throw;}
    }
    static Texture2D? Film(){
        Texture2D? t=null;atlas=false;
        try{
            using var stream=typeof(Vox).Assembly.GetManifestResourceStream("TrinityGuard.Herald.bc7")??throw new InvalidDataException("No atlas");
            const int w=Tile*TilesWide,h=Tile*TilesHigh;
            if(stream.Length!=w*h)throw new InvalidDataException("Atlas size");
            if(!SystemInfo.SupportsTextureFormat(TextureFormat.BC7)||SystemInfo.maxTextureSize<w)
                throw new NotSupportedException("BC7");
            t=new Texture2D(w,h,TextureFormat.BC7,false,false);
            var buffer=new Il2CppStructArray<byte>(w*h);
            var bytes=buffer.AsSpan();
            while(!bytes.IsEmpty){
                int n=stream.Read(bytes);
                if(n<=0)throw new EndOfStreamException();
                bytes=bytes.Slice(n);
            }
            t.LoadRawTextureData(buffer);
            t.Apply(false,true);
            t.name="Fallen | 240";t.filterMode=FilterMode.Bilinear;t.wrapMode=TextureWrapMode.Clamp;
            UObj.DontDestroyOnLoad(t);
            atlas=true;
            DraftPlugin.Info($"TG5 moving portrait {t.width}x{t.height} {t.format} at {Hz} fps");
            return t;
        }catch(Exception e){
            if(t!=null)UObj.Destroy(t);
            DraftPlugin.Warn("TG5 portrait fallback "+e.Message);
            return Art.Load("Vox");
        }
    }
    // GPU-native atlas. Only the UV rectangle changes in play. Inset one texel
    // to keep bilinear filtering within the chosen frame on fractional scales.
    private static void Pose(float time) {
        if(!atlas||face==null)return;
        int tile=(firstPicture+(int)(time*Hz))%(TilesWide*TilesHigh);
        if(tile==picture)return;
        picture=tile;
        face.uvRect=new UnityEngine.Rect(((tile%TilesWide)*Tile+1f)/(Tile*TilesWide),
            ((tile/TilesWide)*Tile+1f)/(Tile*TilesHigh),(Tile-2f)/(Tile*TilesWide),(Tile-2f)/(Tile*TilesHigh));
    }
    static void Build(){
        if(lines==null)Read();
        root=new GameObject("TG5 | 敌方传讯",Il2CppType.Of<RectTransform>(),Il2CppType.Of<Canvas>());
        UObj.DontDestroyOnLoad(root);
        var c=root.GetComponent<Canvas>();c.renderMode=RenderMode.ScreenSpaceOverlay;c.sortingOrder=81;
        font=Font.CreateDynamicFontFromOSFont("Microsoft YaHei",18);
        try{serif=Font.CreateDynamicFontFromOSFont("STZhongsong",22);}catch{serif=null;}
        if(font!=null)UObj.DontDestroyOnLoad(font);
        if(serif!=null&&serif!=font)UObj.DontDestroyOnLoad(serif);
        panel=Rect(root.transform,"Interception",0,0,548,178);
        canvas=panel.gameObject.AddComponent<CanvasGroup>();canvas.blocksRaycasts=false;canvas.interactable=false;
        Bar(0,0,548,178,0x09090B,.79f);
        Bar(3,3,542,172,0x200E13,.52f);
        Bar(175,4,369,34,0x521D1C,.66f);
        Bar(0,0,548,2,0x8D6745);Bar(0,176,548,2,0x79543C);
        Bar(0,2,2,174,0x5A3927);Bar(546,0,2,178,0x553931);
        Bar(4,4,170,170,0x1C1114);Bar(6,6,166,166,0xAD885B);
        face=Part<RawImage>(8,8,162,162,0xFFFFFF);portrait=Film();face.texture=portrait;
        for(int i=0;i<2;i++)for(int j=0;j<2;j++){
            Bar(3+i*151,3+j*169,21,3,0xDEB77C);
            Bar(3+i*169,3+j*151,3,21,0xDEB77C);
        }
        Bar(188,41,342,1,0xB78A58,.73f);Bar(188,137,342,1,0x97644B,.73f);
        var pip=Bar(190,18,7,7,0xF75A41);pip.localRotation=Quaternion.Euler(0,0,45);
        header=Words(207,5,222,32,18,0xFFDAA0,true);
        timer=Words(405,5,124,32,15,0xFFC2A8);timer.alignment=TextAnchor.MiddleRight;
        copy=Words(188,44,343,91,18,0xFFF0D8);
        copy.lineSpacing=1.12f;
        sub=Words(188,139,299,31,14,0xD6B895);
        for(int i=0;i<bars.Length;i++){
            bars[i]=Bar(470+i*4,155,2,2,0xE87556,.86f);
            bars[i]!.pivot=new Vector2(0,.5f);
        }
        progress=Bar(2,175,1,2,0xEF9F66);
        if(Gain>0)try{
            speaker=root.AddComponent<AudioSource>();speaker.playOnAwake=false;
            speaker.loop=false;speaker.spatialBlend=0;speaker.volume=Gain;speaker.priority=82;
        }catch(Exception ex){quiet=true;DraftPlugin.Warn("TG5 audio disabled "+ex.Message);}
        panel.gameObject.SetActive(false);
    }
    static void Sound(Phrase line){
        length=line.Seconds;
        if(line.Length==0){curve=Array.Empty<float>();return;}
        var bytes=new byte[line.Length*2];bank!.Position=line.Offset;
        int read=0;
        while(read<bytes.Length){
            int n=bank.Read(bytes,read,bytes.Length-read);if(n<=0)throw new EndOfStreamException();read+=n;
        }
        var pcm=new float[line.Length];
        const int span=600;
        curve=new float[(line.Length+span-1)/span];
        for(int i=0;i<line.Length;i++){
            float y=(short)(bytes[2*i]|bytes[2*i+1]<<8)/32768f;
            pcm[i]=y;curve[i/span]+=y*y;
        }
        for(int i=0;i<curve.Length;i++)curve[i]=Math.Clamp(MathF.Sqrt(curve[i]/span)*5f,0,1);
        if(quiet||speaker==null||Gain<=0)return;
        try{
            audio=AudioClip.Create("TG5 sig "+index,line.Length,1,rate,false);
            if(audio==null||!audio.SetData(new Il2CppStructArray<float>(pcm),0))throw new InvalidOperationException("clip PCM");
            speaker.clip=audio;speaker.Play();playing=true;
        }catch(Exception ex){quiet=true;DraftPlugin.Warn("TG5 subtitles only "+ex);}
    }
    private static readonly string[] Flank={"穿甲 +1   周期齐射","护甲 +1   受创举盾","近战强化   连续突进"};
    private static readonly string[] Heraldry={
        "", "三路试探", "近身突击", "交叉火力", "三门合围", "太空死灵  ·  双墓石",
        "近战冲锋", "远程狙击", "欧克蛮人  ·  快速包抄", "弹幕压制", "机械修会  ·  三台堡主骑士",
        "盾阵突击", "两翼狙击", "星际战士  ·  无畏与处决者", "密集步兵", "欧克蛮人  ·  三台格克机甲",
        "混编重甲", "高速突击", "太空死灵  ·  墓石与虚空龙", "四族重装合围", "三路指挥官  ·  10 级"
    };
    static string Brief(Transmission t)=>t.Type switch{
        0=>"棱镜信号   /   身份不明",
        2=>Flank[t.Lane],
        3=>"本路专属军令解除",
        _ when t.Cue>=27=>"敌军变阵",
        _=>Heraldry[t.Wave]+(t.Wave==20||t.Rank<1?"":(t.Wave==18?"  /  护卫 ":"   /   ")+t.Rank+" 级")
    };
    static void Clock(Transmission t){
        int remaining=t.Type==1?Math.Clamp((t.Due-Board.Now+15)/16,0,300):0;
        if(clockSecond==remaining)return;
        clockSecond=remaining;
        timer!.text=t.Type switch{
            0=>"频道侵入",
            1=>"第 "+t.Wave+" 波  ·  "+(remaining>0?remaining+" 秒":"接敌"),
            _=>new[]{"左翼","中路","右翼"}[t.Lane]+(t.Type==2?"  ·  降临":"  ·  陨落")
        };
    }
    static void Start(Transmission t){
        Stop();
        if(root==null)Build();
        index=t.Type switch {2=>21+t.Lane,3=>24+t.Lane,1 when t.Cue>0=>t.Cue,_=>t.Wave};
        current=t;clockSecond=-1;
        var line=lines![index];
        header!.text="堕落阿斯塔特";
        copy!.text=line.Body;
        sub!.text=Brief(t);
        picture=-1;
        firstPicture=t.Type==0?0:t.Type==3?135:(index%4) switch{0=>26,1=>63,2=>180,_=>8};
        Pose(0);Clock(t);
        elapsed=previous=0;late=held=false;
        panel!.gameObject.SetActive(true);
        Array.Clear(smooth,0,smooth.Length);
        Sound(line);
        for(int i=0;i<bars.Length;i++)bars[i]!.gameObject.SetActive(playing);
        DraftPlugin.Info($"TG5 vox {index} clip={playing} samples={line.Length}");
    }
    static void Stop(){
        index=-1;playing=false;held=false;
        if(panel!=null)panel.gameObject.SetActive(false);
        if(speaker!=null){speaker.Stop();speaker.clip=null;}
        if(audio!=null)UObj.Destroy(audio);
        audio=null;curve=null;
    }
    internal static void Frame(){
        if(!Show||errors>=3)return;
        if(!Projection.Active){
            if(wasActive)Close();
            return;
        }
        wasActive=true;
        try{
            if(frame==Time.frameCount)return;frame=Time.frameCount;
            while(Broadcast.Read(out var t)){
                if(t.Wave>0 && t.Type<2)pending.Clear();
                pending.Enqueue(t);
            }
            if(Board.Now<40)return;
            bool pause=Board.InMenu||Time.deltaTime<=0||!Application.isFocused;
            if(pause!=held&&index>=0){
                held=pause;
                if(speaker!=null&&playing){if(held)speaker.Pause();else speaker.UnPause();}
                if(panel!=null)panel.gameObject.SetActive(!held);
            }
            if(pause)return;
            if(index>=0&&current.Type==1&&current.Due>0&&Board.Now>current.Due+8)Stop();
            if(index<0){
                while(pending.Count>0){
                    var next=pending.Peek();
                    if(next.Type!=1||next.Due<=0||Board.Now<=next.Due)break;
                    pending.Dequeue();
                }
                if(pending.Count==0)return;
                Start(pending.Dequeue());
            }
            elapsed+=Math.Min(.16f,Time.unscaledDeltaTime);
            if(elapsed>=length+.82f){Stop();return;}
            // Animation phase follows local time. The countdown uses simulation time.
            Pose(elapsed);Clock(current);
            if(elapsed-previous<.029f&&previous!=0)return;
            previous=elapsed;
            float sec=elapsed;
            if(playing&&speaker!=null&&speaker.isPlaying){
                sec=speaker.timeSamples/(float)rate;
                if(sec>.15f&&!late){
                    late=true;
                    DraftPlugin.Info($"TG5 signal {index} playback={speaker.timeSamples} / {audio!.samples}");
                }
            }else if(playing&&!late&&elapsed>.65f){
                late=true;DraftPlugin.Warn("TG5 audio playback not reported for "+index);
            }
            float enter=Math.Clamp(elapsed*4.5f,0,1);
            float alpha=Math.Min(enter,Math.Clamp((length+.82f-elapsed)*3.2f,0,1));
            float scale=Math.Clamp(Math.Min(Screen.height/1060f,Screen.width/1770f),.65f,2.2f);
            panel!.localScale=new Vector3(scale,scale,1);
            panel.anchoredPosition=new Vector2((17-54*(1-enter)*(1-enter))*scale,-Screen.height*.402f);
            canvas!.alpha=alpha;
            progress!.sizeDelta=new Vector2(544*Math.Clamp(sec/length,0,1),2);
            if(!playing){face!.color=Color.white;return;}
            int at=(int)(sec*40f);
            float high=0;
            for(int i=0;i<bars.Length;i++){
                int sample=at-bars.Length+1+i;
                float amp=sample>=0&&sample<curve!.Length?curve[sample]:0;
                smooth[i]=Math.Max(amp,smooth[i]*.73f);
                high=Math.Max(high,smooth[i]);
                bars[i]!.sizeDelta=new Vector2(3,2+smooth[i]*15);
            }
            face!.color=new Color(.9f+high*.1f,.94f+high*.06f,.98f);
        }catch(Exception ex){
            if(++errors<=2)DraftPlugin.Warn("TG5 communications "+ex);
            try{Stop();}catch{}
        }
    }
    internal static void Close(){
        try{
            Stop();
            if(root!=null)UObj.Destroy(root);
            if(portrait!=null)UObj.Destroy(portrait);
            if(serif!=null&&serif!=font)UObj.Destroy(serif);
            if(font!=null)UObj.Destroy(font);
        }catch(Exception ex){DraftPlugin.Warn("TG5 end signal "+ex.Message);}
        bank?.Dispose();bank=null;lines=null;pending.Clear();wasActive=held=quiet=false;errors=0;
        speaker=null;root=null;panel=null;portrait=null;font=serif=null;header=copy=sub=null;
        face=null;canvas=null;timer=null;progress=null;picture=-1;atlas=false;
        Array.Clear(bars,0,bars.Length);
    }
}
