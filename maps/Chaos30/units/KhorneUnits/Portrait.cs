using KingArt.Ui.Public.MVVM;
namespace KhorneUnits;

[HarmonyPatch(typeof(ImageBinding),"OnPropertyChanged")]
static class Portrait
{
    internal static readonly Sprite[] faces=new Sprite[3];
    internal static void Upload(Kind kind,byte[] bytes)
    {
        if(faces[kind.Index]!=null)return;
        Texture2D texture=null;
        try
        {
            texture=new Texture2D(2,2){name=kind.Portrait,hideFlags=HideFlags.DontUnloadUnusedAsset};
            if(!ImageConversion.LoadImage(texture,bytes,true))throw new InvalidDataException(kind.Art);
            float edge=Math.Min(texture.width,texture.height);
            var face=Sprite.Create(texture,new Rect((texture.width-edge)*.5f,0,edge,edge),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
            face.name=kind.Portrait;face.hideFlags=HideFlags.DontUnloadUnusedAsset;
            faces[kind.Index]=face;
        }
        catch(Exception ex){if(texture!=null)U.Destroy(texture);Msg.LogWarning(ex);}
    }
    internal static void Clear()
    {
        foreach(var face in faces)if(face!=null)
        {
            var texture=face.texture;U.Destroy(face);if(texture!=null)U.Destroy(texture);
        }
        Array.Clear(faces);
    }
    static bool Prefix(ImageBinding __instance,string __0)
    {
        if(!Factory.Active||__0==null||!__0.StartsWith("KU_",StringComparison.Ordinal))return true;
        foreach(var k in Roster.All)if(__0==k.Portrait && faces[k.Index]!=null)
        {
            __instance._value=__0;__instance._imageDirty=false;
            __instance.AssignSprite(faces[k.Index]);return false;
        }
        return true;
    }
}
[HarmonyPatch(typeof(KingArt.UI.DataBindingItems.InGameHud.InfoCard.InfoCardViewModel),"RefreshSelection")]
static class CardPicture
{
    static void Postfix(KingArt.UI.DataBindingItems.InGameHud.InfoCard.InfoCardViewModel __instance)
    {
        if(!Factory.Active||Roster.ByKey(__instance._entityIdentifier)==null)return;
        __instance.PortraitData=null;__instance.ShowCutOutImage=false;
    }
}
[HarmonyPatch(typeof(KingArt.Localization.Internal.Text.LocalizationTextManager),"LocalizeString")]
static class UnitText
{
    static readonly Dictionary<string,string> keys=Init();
    static Dictionary<string,string> Init()
    {
        // Exact identifiers only. Another project's neutral unit can contain
        // the same body name as a prefix without inheriting our localization.
        var result=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var k in Roster.All){
            foreach(var id in new[]{k.Key,k.Body,k.Weapon}){
                bool weapon=id==k.Weapon;
                result[id]=result[id+"_name"]=result[id+"_title"]=weapon?k.WeaponName:k.Name;
                result[id+"_role"]=k.Role;
                foreach(string suffix in new[]{"_desc","_description","_shortdesc","_text","_profile","_tooltip"})
                    result[id+suffix]=weapon?k.WeaponName:k.Text;
            }
        }
        return result;
    }
    static bool Prefix(string __0,ref string __result)
    {
        if(__0==null||!keys.TryGetValue(__0,out var value))return true;
        __result=value;return false;
    }
}
