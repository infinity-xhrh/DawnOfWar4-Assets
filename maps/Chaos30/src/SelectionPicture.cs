using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using HarmonyLib;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.UI;
using UObj=UnityEngine.Object;
using LabelBinding=KingArt.Ui.Public.MVVM.LabelBinding;
using Panel=KingArt.UI.DataBindingItems.InGameHud.InfoCard.InfoCardViewModel;
using PortraitSlot=Assets.Code.UI.com.kingart.dow.ui.MVVM.AnimatedPortraitBinding;

namespace ChaosGuard;

// The shipped HUD can expose a CutOutImage key without creating an ImageBinding.
// Attach a passive image to this exact HUD instance. Keep all native order, rank,
// health, tooltip and input elements in the original canvas and draw order.
internal static class SelectionPicture {
    static readonly Dictionary<string,Func<string,Sprite?>> shared=new(StringComparer.Ordinal);
    static readonly Dictionary<string,Sprite> owned=new(StringComparer.Ordinal);
    static readonly string[] singles={"PlagueMarines","GreatUncleanOne","Bloodthirster"};
    static Panel? view;
    static string selected="",brief="",oldText="",drawnText="";
    static LabelBinding? description;
    static TMPro.TMP_Text? activeLabel;
    static IntPtr cardParent;
    static PortraitSlot? slot;
    static Image? picture;
    static int nextUpload,warnings,frame=-1;
    static ReadJob? job;

    // One bounded file in flight. No Unity calls or IL2CPP wrappers on this thread.
    sealed class ReadJob {
        readonly string path;
        internal readonly string Module;
        internal volatile bool Done,Cancelled;
        internal byte[]? Bytes;
        internal string? Error;
        internal ReadJob(string root,string module){
            Module=module;path=Path.Combine(root,module,"bust.png");
        }
        internal void Run(){
            try{
                if(Cancelled)return;
                using var stream=File.OpenRead(path);
                if(stream.Length<32||stream.Length>1048576)throw new InvalidDataException("Invalid bust size");
                var b=new byte[(int)stream.Length];
                int n=0;
                while(!Cancelled&&n<b.Length){
                    int r=stream.Read(b,n,Math.Min(b.Length-n,65536));
                    if(r==0)throw new EndOfStreamException();
                    n+=r;
                }
                if(Cancelled)return;
                int size=Module=="GreatUncleanOne"?600:640;
                if(b[0]!=137||b[1]!=80||b[2]!=78||b[3]!=71||
                   System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(b.AsSpan(16,4))!=size||
                   System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(b.AsSpan(20,4))!=size)
                    throw new InvalidDataException("Unexpected bust dimensions");
                Bytes=b;
            }catch(Exception e){Error=e.Message;}
            finally{Done=true;}
        }
    }
    static void Warn(string message){
        if(warnings++<4)DraftPlugin.Warn("C30 card: "+message);
    }
    static void Warm(){
        if(job==null){
            if(nextUpload>=singles.Length)return;
            job=new ReadJob(BepInEx.Paths.PluginPath,singles[nextUpload++]);
            new Thread(job.Run){IsBackground=true,Priority=System.Threading.ThreadPriority.BelowNormal,Name="C30 Card"}.Start();
            return;
        }
        if(!job.Done)return;
        var read=job;job=null;
        if(read.Cancelled)return;
        if(read.Bytes==null){Warn(read.Module+" "+read.Error);return;}
        var tex=new Texture2D(2,2){name="C30 "+read.Module,hideFlags=HideFlags.DontUnloadUnusedAsset};
        try{
            if(!ImageConversion.LoadImage(tex,read.Bytes,true))throw new InvalidDataException(read.Module);
            var sprite=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
            sprite.name=tex.name;sprite.hideFlags=HideFlags.DontUnloadUnusedAsset;
            owned.Add(read.Module,sprite);
        }catch{UObj.Destroy(tex);throw;}
    }
    static Sprite? Resolve(string id){
        string module=id switch{
            "unit_neutral_bloodthirster_default"=>"Bloodthirster",
            "unit_c30_greatuncleanone_default"=>"GreatUncleanOne",
            "unit_c30_plaguemarines_default"=>"PlagueMarines",
            _ when id.StartsWith("unit_skv_",StringComparison.Ordinal)=>"SkavenUnits",
            _ when id.StartsWith("unit_nrv_",StringComparison.Ordinal)=>"NurgleReserve",
            _=>"KhorneUnits"
        };
        return shared.TryGetValue(module,out var f)?f(id):owned.GetValueOrDefault(module);
    }
    static void Attach(PortraitSlot __instance){
        try{
            if(__instance.Target?.TryCast<Panel>()==null)return;
            if(slot!=null&&__instance.Pointer!=slot.Pointer)RemovePicture();
            slot=__instance;
        }catch(Exception e){Warn("attach "+e.Message);}
    }
    static void Detach(PortraitSlot __instance){
        if(slot!=null&&slot.Pointer==__instance.Pointer){RemovePicture();slot=null;}
    }
    static void RevertBrief(){
        if(activeLabel!=null&&activeLabel.text==drawnText)activeLabel.text=oldText;
        activeLabel=null;oldText=drawnText="";
    }
    static void Brief(Panel panel,RectTransform parent){
        // Only visit this HUD's own description binding. The user can
        // change subjects or languages while the same control is pooled.
        if(cardParent!=parent.Pointer){
            cardParent=parent.Pointer;description=null;
            var root=parent.parent;
            if(root!=null)foreach(var b in root.GetComponentsInChildren<LabelBinding>(true)){
                if(b==null||b.Target?.Pointer!=panel.Pointer)continue;
                if(b.PropertyName=="EntityDescription"){description=b;break;}
                if(b.PropertyName=="EntityBulletPoints")description=b;
            }
        }
        if(description==null||description.Target?.Pointer!=panel.Pointer||brief.Length==0)return;
        var label=description._label??description.Label;
        if(label==null||!label.isActiveAndEnabled)return;
        if(activeLabel!=label){RevertBrief();activeLabel=label;}
        if(label.text!=brief){
            oldText=label.text;drawnText=brief;label.text=brief;
        }
    }
    static void Hide(){
        if(activeLabel!=null)RevertBrief();
        if(picture!=null&&picture.enabled){picture.enabled=false;picture.sprite=null;}
    }
    static void RemovePicture(){
        if(picture!=null){Hide();UObj.Destroy(picture.gameObject);}
        picture=null;description=null;cardParent=IntPtr.Zero;
    }
    internal static void Notify(Panel panel,string id){
        if(view?.Pointer!=panel.Pointer||selected!=id){
            Hide();brief=SelectionArt.Brief(id);
        }
        selected=id;view=id.Length==0?null:panel;
    }
    static void Draw(){
        var panel=view;
        if(panel==null||slot==null||Board.InMenu||!panel.ShowInfoCard||!panel.ShowArt||
           panel._mainSelectionEntityId<=0||panel._entityIdentifier!=selected||
           slot.Target?.Pointer!=panel.Pointer){Hide();return;}
        var target=slot._image??slot.TargetImage;
        var sprite=Resolve(selected);
        if(target==null||sprite==null){Hide();return;}
        var src=target.rectTransform;
        var parent=src.parent?.TryCast<RectTransform>();
        if(parent==null||!parent.gameObject.activeInHierarchy){Hide();return;}
        if(picture==null||picture.rectTransform.parent.Pointer!=parent.Pointer){
            RemovePicture();
            var go=new GameObject("C30 | Unit portrait",Il2CppType.Of<RectTransform>());
            go.layer=target.gameObject.layer;
            go.transform.SetParent(parent,false);
            go.transform.SetSiblingIndex(src.GetSiblingIndex()+1);
            go.AddComponent<LayoutElement>().ignoreLayout=true;
            picture=go.AddComponent<Image>();
            picture.preserveAspect=true;picture.raycastTarget=false;
            picture.color=new Color(1,1,1,.95f);
        }
        Brief(panel,parent);
        var rt=picture.rectTransform;
        // Use the native slot's own geometry. HUD zoom, aspect ratio and
        // resolution are handled by its parent, including letterboxing.
        var box=src.rect;
        var a=parent.InverseTransformPoint(src.TransformPoint(new Vector3(box.xMin,box.yMin,0)));
        var b=parent.InverseTransformPoint(src.TransformPoint(new Vector3(box.xMax,box.yMax,0)));
        float w=Math.Abs(b.x-a.x),h=Math.Abs(b.y-a.y);
        if(w<1||h<1){Hide();return;}
        float side=Math.Min(w*.85f,h*.655f);
        rt.anchorMin=rt.anchorMax=parent.pivot;rt.pivot=new Vector2(1,.5f);
        rt.sizeDelta=new Vector2(side,side);
        rt.anchoredPosition=new Vector2(Math.Max(a.x,b.x)-w*.038f,(a.y+b.y)*.5f-h*.038f);
        if(picture.sprite!=sprite)picture.sprite=sprite;
        if(!picture.enabled)picture.enabled=true;
    }
    internal static void Frame(){
        if(!Readiness.Armed||frame==Time.frameCount)return;
        frame=Time.frameCount;
        try{
            Warm();
            if(view!=null||picture!=null)Draw();
        }catch(Exception e){Hide();Warn(e.Message);}
    }
    internal static void Clear(){
        RemovePicture();view=null;selected=brief="";slot=null;
        if(job!=null){job.Cancelled=true;job=null;}
        foreach(var item in owned.Values)if(item!=null){
            var tex=item.texture;UObj.Destroy(item);if(tex!=null)UObj.Destroy(tex);
        }
        owned.Clear();nextUpload=0;frame=-1;warnings=0;
    }
    internal static void Install(Harmony h){
        foreach(var name in new[]{"SkavenUnits","NurgleReserve","KhorneUnits"}){
            var t=Assembly.Load(name).GetType(name+".C30Visuals",true)!;
            shared[name]=t.GetMethod("Card",BindingFlags.Public|BindingFlags.Static)!.CreateDelegate<Func<string,Sprite?>>();
        }
        var attach=new HarmonyMethod(typeof(SelectionPicture),nameof(Attach));
        h.Patch(AccessTools.Method(typeof(PortraitSlot),"Initialize"),postfix:attach);
        h.Patch(AccessTools.Method(typeof(PortraitSlot),"OnPropertyChanged"),postfix:attach);
        h.Patch(AccessTools.Method(typeof(PortraitSlot),"DeInitialize"),
            prefix:new HarmonyMethod(typeof(SelectionPicture),nameof(Detach)));
    }
}
