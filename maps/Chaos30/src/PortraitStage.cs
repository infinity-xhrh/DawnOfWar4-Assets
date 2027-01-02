using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using Obj=UnityEngine.Object;

namespace ChaosGuard;

// All content is rendered from the local skinned leaders. One silent video is
// advancing, at most one more can prepare. Only the mono dialogue owns sound.
// Presentation may fall back to the matching atlas on any machine at any time.
internal static class PortraitStage {
    internal static bool Video=true;
    static GameObject? host;
    static readonly Slot?[] pair=new Slot?[2];
    static int next,errors,live=-1,current=-1,previous=-1,frames,standby,last,peak,visible,pauses;
    static bool disabled;
    static float nextLook;
    sealed class Slot {
        internal readonly VideoPlayer Player;
        internal readonly GameObject Root;
        internal int Cue=-1;
        internal bool Started;
        internal Slot(int id){
            Root=new GameObject("C30 | portrait "+id);
            Root.transform.SetParent(host!.transform,false);
            var p=Player=Root.AddComponent<VideoPlayer>();
            p.playOnAwake=false;p.isLooping=false;p.waitForFirstFrame=true;
            p.source=VideoSource.Url;p.renderMode=VideoRenderMode.APIOnly;
            p.audioOutputMode=VideoAudioOutputMode.None;
            p.controlledAudioTrackCount=0;
            p.timeReference=VideoTimeReference.ExternalTime;
            if(p.canSetSkipOnDrop)p.skipOnDrop=true;
        }
        internal void Prepare(int i){
            if(Cue==i)return;
            if(Cue>=0)Player.Stop();
            Cue=i;Started=false;
            string path=Path.Combine(Path.GetDirectoryName(typeof(PortraitStage).Assembly.Location)!,"Portraits","V"+i.ToString("D2",System.Globalization.CultureInfo.InvariantCulture)+".mp4");
            if(!File.Exists(path)){Cue=-2;Fail("Missing portrait "+i);return;}
            Player.url=path;
            Player.externalReferenceTime=0d;
            Player.Prepare();
        }
        internal void End(){
            if(Cue>=0)Player.Stop();
            Cue=-1;Started=false;
        }
    }
    static void Fail(string reason){
        if(errors++<3)DraftPlugin.Warn("C30 portrait "+reason+" (using pose atlas)");
        if(errors>=3)disabled=true;
    }
    internal static void Open(GameObject parent){
        host=parent;disabled=!Video;
        try{FaceDeck.Open();}catch(Exception e){DraftPlugin.Warn("C30 atlas "+e.Message);}
        Prefetch(0);
    }
    static int Find(int cue){
        for(int j=0;j<2;j++)if(pair[j]?.Cue==cue)return j;
        if(cue<0||cue>36||host==null||disabled)return -1;
        int pick=live<0?next:1-live;
        next=1-pick;
        try{
            var player=pair[pick]??=new Slot(pick);
            player.Prepare(cue);
            return player.Cue==cue?pick:-1;
        }catch(Exception e){Fail(e.Message);disabled=true;return -1;}
    }
    internal static void Prefetch(int cue){
        if(cue<0||cue>36||cue==current||cue==previous||disabled)return;
        Find(cue);
    }
    internal static void Begin(int cue){
        current=cue;frames=standby=peak=visible=pauses=0;last=-1;
        live=Find(cue);
    }
    internal static void Hold(bool pause){
        if(live<0)return;
        try{
            var slot=pair[live]!;
            if(!slot.Started)return;
            if(pause){slot.Player.Pause();pauses++;}
            else slot.Player.Play();
        }catch(Exception e){Fail(e.Message);live=-1;}
    }
    internal static void Pump(int upcoming){
        FaceDeck.Pump();
        if(host==null||disabled)return;
        if(upcoming>=0){Prefetch(upcoming);return;}
        if(current>=30&&current<33){Prefetch(current+1);return;}
        if(current>=33||previous>=30){
            // A death may come in any order. Prime the currently most vulnerable
            // leader without interrupting active dialogue or replacing it on each hit.
            if(DraftPlugin.LastClear==29&&Time.unscaledTime>=nextLook){
                nextLook=Time.unscaledTime+1.2f;
                int pick=-1;float low=2;
                for(int side=0;side<3;side++){
                    var q=ChiefVitals.Read(side);if(q==null||!q.Alive||q.Max<1)continue;
                    float ratio=q.Health/(float)q.Max;
                    if(ratio<low){low=ratio;pick=side;}
                }
                if(pick>=0)Prefetch(34+pick);
            }
            return;
        }
        int wave=DraftPlugin.LastClear+1;
        if(current<0||current==0)Prefetch(wave);
    }
    static bool Play(RawImage face,float sec,int offset,int cut){
        if(live<0)return false;
        var slot=pair[live]!;
        var p=slot.Player;
        if(p==null||slot.Cue!=current)return false;
        if(!slot.Started){
            if(!p.isPrepared)return false;
            if(p.width!=320||p.height!=320||Math.Abs(p.frameRate-30)>.03||p.audioTrackCount!=0){
                Fail("Invalid movie "+current);slot.End();live=-1;return false;
            }
            // A non-prefetched cue can be several audio frames into its line.
            // Anchor playback to zero first and seek once when the decoder allows it.
            p.externalReferenceTime=0;
            p.Play();slot.Started=true;
            if(sec>.10f&&p.canSetTime)p.time=sec;
            p.externalReferenceTime=sec;
        }else p.externalReferenceTime=sec;
        int f=(int)p.frame;
        int expected=(int)Math.Round(sec*30);
        if(f<0||p.texture==null)return false;
        int drift=Math.Abs(f-expected);
        peak=Math.Max(peak,drift);
        // A delayed decoder may never introduce the previous or following chief.
        if(drift>4||f<(int)Math.Round(offset/800.0)||f>=(int)Math.Round(cut/800.0))return false;
        if(last!=f){frames++;last=f;}
        visible++;
        if(face.texture!=p.texture)face.texture=p.texture;
        face.uvRect=new UnityEngine.Rect(0,0,1,1);face.enabled=true;
        return true;
    }
    internal static bool Display(RawImage face,int role,int offset,int cut,float sec){
        if(current<0)return false;
        try{if(Play(face,sec,offset,cut))return true;}
        catch(Exception e){Fail(e.Message);live=-1;}
        standby++;
        return FaceDeck.Show(face,current,role,offset,sec);
    }
    internal static void End(){
        if(current<0)return;
        if(live>=0)try{pair[live]?.End();}catch(Exception e){Fail(e.Message);}
        DraftPlugin.Info($"C30 portrait end cue={current} frames={frames} movie={visible} atlas={standby} peak={peak} held={pauses}");
        previous=current;live=current=-1;
    }
    internal static void Close(){
        End();
        host=null;
        for(int i=0;i<2;i++){
            var slot=pair[i];pair[i]=null;
            if(slot==null)continue;
            try{slot.End();Obj.Destroy(slot.Root);}catch{}
        }
        FaceDeck.Close();
        live=current=previous=-1;next=errors=0;nextLook=0;disabled=false;
    }
}
