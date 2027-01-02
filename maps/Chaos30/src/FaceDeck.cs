using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading;
using UnityEngine;
using UnityEngine.UI;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UObj=UnityEngine.Object;

namespace ChaosGuard;

// A GPU-ready, independently skinned fallback. Its timing comes from the exact
// speech samples, even if audio is disabled. Never part of battle state.
internal static class FaceDeck {
    sealed record Parcel(int Id,byte[]? Data,string? Error);
    static readonly Texture2D?[] tex=new Texture2D?[3];
    static byte[][]? movements;
    static CancellationTokenSource? cancel;
    static BlockingCollection<Parcel>? pipe;
    static int frame=-1;
    const int Width=1920,Tile=160,Cols=12;
    internal static void Open(){
        if(pipe!=null)return;
        if(!SystemInfo.SupportsTextureFormat(TextureFormat.DXT1)||SystemInfo.maxTextureSize<Width)return;
        var q=pipe=new BlockingCollection<Parcel>(1);
        var token=(cancel=new CancellationTokenSource()).Token;
        new Thread(()=>Read(q,token)){IsBackground=true,Name="C30 face atlas",Priority=System.Threading.ThreadPriority.BelowNormal}.Start();
    }
    static void Read(BlockingCollection<Parcel> q,CancellationToken stop){
        try{
            var lib=typeof(FaceDeck).Assembly;
            for(int i=-1;i<3;i++){
                string name=i<0?"index.bin":"RNK"[i]+".bc1";
                using var s=lib.GetManifestResourceStream("ChaosGuard.Standby."+name)??throw new IOException(name);
                if(i<0?s.Length>32768:s.Length!=Width*Width/2)throw new InvalidDataException("Atlas "+name);
                var data=new byte[(int)s.Length];
                int at=0;
                while(at<data.Length){
                    stop.ThrowIfCancellationRequested();
                    int read=s.Read(data,at,Math.Min(data.Length-at,262144));
                    if(read<=0)throw new EndOfStreamException();
                    at+=read;
                }
                q.Add(new Parcel(i,data,null),stop);
            }
        }catch(OperationCanceledException){}
        catch(Exception e){try{q.Add(new Parcel(-2,null,e.Message),stop);}catch(OperationCanceledException){}}
        finally{q.CompleteAdding();}
    }
    internal static void Pump(){
        if(pipe==null||frame==Time.frameCount||Time.frameCount%3!=1)return;
        frame=Time.frameCount;
        if(!pipe.TryTake(out var p))return;
        try{
            if(p.Error!=null)throw new InvalidDataException(p.Error);
            if(p.Id==-1){
                using var r=new BinaryReader(new MemoryStream(p.Data!));
                if(r.ReadInt32()!=0x45434146||r.ReadInt32()!=30||r.ReadInt32()!=37)throw new InvalidDataException("lip track");
                var tracks=new byte[37][];
                for(int i=0;i<tracks.Length;i++){
                    int n=r.ReadInt32();if(n<=0||n>512)throw new InvalidDataException("samples");
                    var a=r.ReadBytes(n);
                    if(a.Length!=n||Array.Exists(a,x=>x>5))throw new InvalidDataException("jaw");
                    tracks[i]=a;
                }
                if(r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException("end");
                movements=tracks;
            }else{
                int i=p.Id;
                var t=tex[i]=new Texture2D(Width,Width,TextureFormat.DXT1,false,false);
                t.name="C30 | porthole standby "+"RNK"[i];t.wrapMode=TextureWrapMode.Clamp;t.filterMode=FilterMode.Bilinear;
                t.LoadRawTextureData(new Il2CppStructArray<byte>(p.Data!));
                t.Apply(false,true);UObj.DontDestroyOnLoad(t);
                if(i==2)DraftPlugin.Info("C30 standby 3 x 144 facial poses ready.");
            }
        }catch(Exception e){DraftPlugin.Warn("C30 standby "+e.Message);Close();}
    }
    internal static bool Show(RawImage target,int cue,int role,int offset,float sec){
        if(movements==null||tex[role]==null)return false;
        var track=movements[cue];
        int level=track[Math.Clamp((int)Math.Round(sec*30),0,track.Length-1)];
        int n=level*24+Math.Max(0,(int)((sec-offset/24000f)*12))%24;
        if(target.texture!=tex[role])target.texture=tex[role];
        target.enabled=true;
        target.uvRect=new UnityEngine.Rect((n%Cols*Tile+1f)/Width,(n/Cols*Tile+1f)/Width,(Tile-2f)/Width,(Tile-2f)/Width);
        return true;
    }
    internal static void Close(){
        cancel?.Cancel();cancel=null;pipe=null;movements=null;
        for(int i=0;i<3;i++){if(tex[i]!=null)UObj.Destroy(tex[i]);tex[i]=null;}
    }
}
