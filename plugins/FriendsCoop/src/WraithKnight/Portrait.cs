using KingArt.Ui.Public.MVVM;
namespace WraithKnight;

[HarmonyPatch(typeof(ImageBinding),"OnPropertyChanged")]
static class Portrait {
 internal const string Card="WraithKnight_Walker_Portrait",Cutout="WraithKnight_Walker_Bust",
  SkillQ="WraithKnight_Skill_Q",SkillW="WraithKnight_Skill_W",SkillE="WraithKnight_Skill_E",Gate="WraithKnight_Gate",Guide="WraithKnight_Guide";
 static readonly Dictionary<string,Sprite> sprites=new();
 readonly record struct Waiting(ImageBinding View,string Key,string Displayed);
 static bool reported,restored;
 static readonly List<Waiting> waiting=new();
 static void Paint(ImageBinding view,string id,Sprite sprite){
  view._value=id;view._imageDirty=false;view.AssignSprite(sprite);
 }
 internal static void Commit(WkReader.Icon img){
  string key=img.Name switch{"portrait"=>Card,"bust"=>Cutout,"q"=>SkillQ,"w"=>SkillW,"e"=>SkillE,
   "gateIcon"=>Gate,"guideIcon"=>Guide,_=>throw new InvalidDataException(img.Name)};
  if(sprites.TryGetValue(key,out var old)&&old!=null)return;
  var tex=new Texture2D(img.W,img.H,TextureFormat.RGBA32,img.Mips,false,true){
   name=key,hideFlags=HideFlags.DontUnloadUnusedAsset
  };
  Sprite sprite=null;
  try{
   var pin=System.Runtime.InteropServices.GCHandle.Alloc(img.Rgba,System.Runtime.InteropServices.GCHandleType.Pinned);
   try{tex.LoadRawTextureData(pin.AddrOfPinnedObject(),img.Rgba.Length);}
   finally{pin.Free();}
   tex.Apply(img.Mips,true);
   sprite=Sprite.Create(tex,new Rect(0,0,img.W,img.H),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
   sprite.name="WraithKnight "+key;sprite.hideFlags=HideFlags.DontUnloadUnusedAsset;
   sprites[key]=sprite;
  }catch{
   if(sprite!=null)U.Destroy(sprite);
   U.Destroy(tex);throw;
  }
  for(int i=waiting.Count-1;i>=0;i--){
   var ticket=waiting[i];if(ticket.Key!=key)continue;
   waiting.RemoveAt(i);
   try{
    if(ticket.View!=null&&ticket.View._value==ticket.Displayed){
     Paint(ticket.View,key,sprite);
     if(!restored&&key==Card){restored=true;Info("WK delayed portrait ready");}
    }
   }catch(Exception e){Preload.Warning(e);}
  }
 }
 internal static void Free(){
  foreach(var sprite in sprites.Values)if(sprite!=null){
   if(sprite.texture!=null)U.Destroy(sprite.texture);
   U.Destroy(sprite);
  }
  waiting.Clear();sprites.Clear();reported=restored=false;
 }
 static bool Prefix(ImageBinding __instance,ref string __0){
  // Never send an unregistered custom key to the native addressable loader.
  // Reusing a pooled view invalidates a ticket, even if the new owner uses
  // the very same donor portrait as our temporary fallback.
  if(waiting.Count!=0&&__instance!=null){
   for(int i=waiting.Count-1;i>=0;i--){
    var view=waiting[i].View;
    if(view==null||view.Pointer==__instance.Pointer)waiting.RemoveAt(i);
   }
  }
  string id=__0;
  if(id is not (Card or Cutout or SkillQ or SkillW or SkillE or Gate or Guide))return true;
  try{
   if(sprites.TryGetValue(id,out var sprite)&&sprite!=null){
    Paint(__instance,id,sprite);return false;
   }
   string stock=id==Card||id==Cutout?Factory.DonorCard(id==Cutout):null;
   bool fallback=!string.IsNullOrWhiteSpace(stock)&&stock!=id;
   if(Factory.Active&&!Preload.Failed&&__instance!=null&&waiting.Count<64)
    waiting.Add(new Waiting(__instance,id,fallback?stock:id));
   if(fallback){
    if(!reported&&id==Card){reported=true;Info("WK native portrait until ready");}
    __0=stock;return true;
   }
   Paint(__instance,id,null);
  }catch(Exception e){Preload.Warning(e);}
  return false;
 }
}

[HarmonyPatch(typeof(KingArt.UI.DataBindingItems.InGameHud.InfoCard.InfoCardViewModel),"RefreshSelection")]
static class CardPicture {
 static void Postfix(KingArt.UI.DataBindingItems.InGameHud.InfoCard.InfoCardViewModel __instance){
  if(!Factory.Active||__instance._entityIdentifier!=UnitKey)return;
  try{
   __instance.PortraitData=null;
   __instance.ShowCutOutImage=false;
  }catch(Exception e){Msg.LogWarning(e);}
 }
}
