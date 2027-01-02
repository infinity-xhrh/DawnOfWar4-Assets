using HarmonyLib;
using KingArt.Ui.Public.MVVM;
using UnityEngine;
using System.Runtime.InteropServices;
using CardUpdate=KingArt.GameCore.Internal.ApplicationUpdater.ApplicationUpdateBehaviour;
namespace UnitStreaming;

// Shared by all portrait providers, including the menu-only Trazyn selector.
// Icon requests never perform IO, inflate a PNG, or wait on a worker.
[HarmonyPatch(typeof(CardUpdate),"Update")]
internal static class CardImages
{
    static readonly string module=typeof(CardImages).Assembly.GetName().Name;
    static readonly string folder=Path.GetDirectoryName(typeof(CardImages).Assembly.Location);
    static readonly string key="cards/"+module;
    static readonly string[] names=module switch {
        "Bloodthirster"=>new[]{"portrait","bust","leap","fire"},
        "GreatUncleanOne"=>new[]{"portrait","bust","bile","rot","burst"},
        _=>new[]{"portrait","bust"}
    };
    static readonly BepInEx.Logging.ManualLogSource log=BepInEx.Logging.Logger.CreateLogSource(key);
    static readonly Dictionary<string,Sprite> icons=new(StringComparer.Ordinal);
    readonly record struct Request(ImageBinding View,string Key,string Name);
    static readonly List<Request> waiting=new(16);
    static Mailbox reader;
    static bool started,done,wasActive;
    static int warnings;
    static double peak;
    internal static Sprite Get(string name)=>icons.TryGetValue(name,out var s)&&s!=null?s:null;

    static void Paint(ImageBinding view,string id,Sprite sprite)
    {
        view._value=id;view._imageDirty=false;view.AssignSprite(sprite);
    }
    // Callers already matched a custom ID. Never ask Addressables to resolve it.
    // A late or missing icon would otherwise show an error texture and start IO.
    internal static bool Bind(ImageBinding view,string id,string name)
    {
        try{
            if(view==null)return false;
            var sprite=Get(name);
            if(sprite!=null){Paint(view,id,sprite);return false;}
            if(!done && waiting.Count<64 && !waiting.Any(q=>q.View==view&&q.Key==id))
                waiting.Add(new Request(view,id,name));
            Paint(view,id,null);
        }catch(Exception e){Warn(e);}
        return false;
    }
    static void Warn(Exception e){if(++warnings<=2)log.LogWarning("Card unavailable: "+e.Message);}
    static void Upload(CardPixels map)
    {
        var tex=new Texture2D(map.Width,map.Height,TextureFormat.RGBA32,true,false,true){
            name=module+" "+map.Name,hideFlags=HideFlags.DontUnloadUnusedAsset
        };
        Sprite sprite=null;
        try{
            // The worker reserves the exact mip chain. Unity generates it from the base level.
            var pin=GCHandle.Alloc(map.Rgba,GCHandleType.Pinned);
            try{tex.LoadRawTextureData(pin.AddrOfPinnedObject(),map.Rgba.Length);}
            finally{pin.Free();}
            tex.Apply(true,true);
            sprite=Sprite.Create(tex,new Rect(0,0,map.Width,map.Height),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
            sprite.name=tex.name;sprite.hideFlags=HideFlags.DontUnloadUnusedAsset;
            icons.Add(map.Name,sprite);
        }catch{
            if(sprite!=null)UnityEngine.Object.Destroy(sprite);
            UnityEngine.Object.Destroy(tex);
            throw;
        }
        for(int i=waiting.Count-1;i>=0;i--){
            var ticket=waiting[i];
            if(ticket.Name!=map.Name)continue;
            waiting.RemoveAt(i);
            try{
                if(ticket.View!=null&&ticket.View._value==ticket.Key)Paint(ticket.View,ticket.Key,sprite);
            }catch(Exception e){Warn(e);}
        }
    }
    static void End()
    {
        done=true;waiting.Clear();FrameBudget.Forget(key);
        reader?.Stop();reader=null;
    }
    internal static void Clear()
    {
        End();
        foreach(var icon in icons.Values){
            if(icon==null)continue;
            var tex=icon.texture;
            UnityEngine.Object.Destroy(icon);
            if(tex!=null)UnityEngine.Object.Destroy(tex);
        }
        icons.Clear();started=done=wasActive=false;warnings=0;peak=0;
    }
    static void Postfix()
    {
        bool active=UnitCardOwner.Active;
        if(!active&&wasActive)Clear();
        wasActive=active;
        if(done||(!active&&module!="Trazyn"))return;
        try{
            if(!started){
                if(!FrameBudget.EnterReader())return;
                try{
                    var path=folder;var list=names;
                    reader=new Mailbox(key,(post,token)=>CardPixels.Produce(path,list,post,token));
                    started=true;
                }catch{FrameBudget.ExitReader();throw;}
                return;
            }
            if(!reader.HasData||!FrameBudget.Spend(key,Time.frameCount)||!reader.Take(out var part))return;
            if(part is Mailbox.End){
                End();
                log.LogInfo($"Cards ready {module} count={icons.Count}/{names.Length} peakMs={peak:F2} frame={Time.frameCount}");
                return;
            }
            if(part is Exception error){Warn(error);return;}
            long at=System.Diagnostics.Stopwatch.GetTimestamp();
            try{Upload((CardPixels)part);}catch(Exception ex){Warn(ex);}
            double elapsed=(System.Diagnostics.Stopwatch.GetTimestamp()-at)*1000.0/System.Diagnostics.Stopwatch.Frequency;
            peak=Math.Max(peak,elapsed);
        }catch(Exception e){End();Warn(e);}
    }
}
