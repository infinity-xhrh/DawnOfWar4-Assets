// Minimal deterministic test doubles for the particular interop calls used by
// the mod. Not built or shipped with the game plugin. No real process access.
#nullable disable
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using KingArt.BattleLib;
using KingArt.BattleLib.BattlePlan;
using KingArt.BattleLib.Factions;
using KingArt.BattleLib.Entities;
using KingArt.BattleLib.Messages.Public;
using KingArt.Dow.Pool;
namespace Il2CppInterop.Runtime {
 public static class Il2CppType { public static Type Of<T>()=>typeof(T); }
}
namespace Il2CppInterop.Runtime.InteropTypes.Arrays {
 public sealed class Il2CppStructArray<T> {
    public T[] Items;public Il2CppStructArray(int n){Items=new T[n];}
    public Il2CppStructArray(T[] bytes){Items=bytes;}
    public int Length=>Items.Length;public T this[int i]{get=>Items[i];set=>Items[i]=value;}
    public static implicit operator T[](Il2CppStructArray<T> value)=>value.Items;
 }
}
namespace HarmonyLib {
 public class HarmonyMethod {public HarmonyMethod(Type type,string method){}}
 public class Harmony{
   public Harmony(string id){}public void UnpatchSelf(){} public void Patch(object method,HarmonyMethod prefix=null,HarmonyMethod postfix=null){}
 }
 public static class AccessTools {public static object Method(Type type,string method,params Type[] args)=>1;}
}
namespace BepInEx {
 public class BepInPlugin:Attribute {public BepInPlugin(params string[] args){}}
 public class BepInProcess:Attribute {public BepInProcess(string name){}}
 public static class Paths {public static string GameRootPath=>"";}
 public class Logger {public void LogInfo(string s){} public void LogWarning(string s){} public void LogError(string s){throw new Exception(s);}}
 public class FakeConfig{public class Entry{public int Value=2;}public Entry Bind(string a,string b,int c,string d)=>new();}
}
namespace BepInEx.Unity.IL2CPP {public abstract class BasePlugin{public Logger Log=new();public FakeConfig Config=new();public abstract void Load();}}
namespace UnityEngine {
 public class Object {
    public bool destroyed;
    public static void DontDestroyOnLoad(Object obj){}
    public static void Destroy(Object obj){obj.destroyed=true;}
    static int id;public IntPtr Pointer=(IntPtr)(++id);
    public T TryCast<T>() where T:class=>this as T;
 }
 public static class Application{public static bool isFocused=true;}
 public static class Time{public static int frameCount;public static float unscaledTime;}
 public static class Screen{public static int width=1520,height=860;}
 public static class Mathf{
   public static float Sin(float v)=>MathF.Sin(v);
   public static float Round(float v)=>MathF.Round(v);
   public static float Clamp(float v,float a,float b)=>Math.Clamp(v,a,b);
   public static float Clamp01(float v)=>Clamp(v,0,1);
   public static int RoundToInt(float v)=>(int)MathF.Round(v);
   public static float Min(float a,float b)=>MathF.Min(a,b);
   public static float Max(float a,float b)=>MathF.Max(a,b);
   public static float Abs(float v)=>MathF.Abs(v);
 }
 public enum RenderMode{ScreenSpaceOverlay}
 public enum TextAnchor{MiddleCenter,MiddleLeft}
 public enum FontStyle{Bold,Normal}
 public enum VerticalWrapMode{Overflow}
 public enum HorizontalWrapMode{Overflow}
 public enum TextureFormat{RGBA32}
 public enum TextureWrapMode{Clamp}
 public enum FilterMode{Bilinear}
 public struct Rect{
    public float x,y,width,height;
    public Rect(float l,float t,float w,float h){x=l;y=t;width=w;height=h;}
    public bool Contains(Vector2 p)=>p.x>=x&&p.x<x+width&&p.y>=y&&p.y<y+height;
 }
 public struct Color{
    public float r,g,b,a;
    public Color(float rr,float gg,float bb,float aa=1f){r=rr;g=gg;b=bb;a=aa;}
 }
 public struct Vector2{
    public float x,y; public Vector2(float a,float b){x=a;y=b;}
 }
 public struct Vector3{
    public float x,y,z;public Vector3(float a,float b,float c){x=a;y=b;z=c;}
    public float sqrMagnitude=>x*x+y*y+z*z;
    public static Vector3 operator*(Vector3 u,float s)=>new(u.x*s,u.y*s,u.z*s);
    public static Vector3 operator+(Vector3 u,Vector3 v)=>new(u.x+v.x,u.y+v.y,u.z+v.z);
 }
 public struct Quaternion{public static Quaternion Euler(float a,float b,float c)=>new();}
 public class Transform:Object{
    public Vector3 up=new(0,1,0);
    public GameObject owner;
    public Transform parent;public List<Transform> children=new();public List<Renderer> renderers=new();
    public void SetParent(Transform p,bool keep){parent=p;p.children.Add(this);}
    public void SetSiblingIndex(int i){parent.children.Remove(this);parent.children.Insert(i,this);}
    public T[] GetComponentsInChildren<T>(bool inactive)=>renderers.OfType<T>().ToArray();
 }
 public class RectTransform:Transform{public Vector2 pivot,anchorMin,anchorMax,anchoredPosition,sizeDelta;public Quaternion localRotation;}
 public class GameObject:Object{
    public string name;public bool activeInHierarchy=true;public RectTransform transform=new();public Graphic graphic;
    public GameObject(string label,params Type[] fields){name=label;transform.owner=this;}
    public void SetActive(bool a){activeInHierarchy=a;}
    public T GetComponent<T>(){if(typeof(T)==typeof(RectTransform))return (T)(object)transform;return Activator.CreateInstance<T>();}
    public T AddComponent<T>() where T:Graphic{
       T g=Activator.CreateInstance<T>();g.gameObject=this;graphic=g;return g;
    }
 }
 public struct Color32{public byte r,g,b,a;}
 public class Mesh:Object{
    public Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector3> vertices;
    public Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector2> uv;
    public Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Color32> colors32;
    public Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<int> triangles;
    public bool dynamic;public void MarkDynamic()=>dynamic=true;public void RecalculateBounds(){}
 }
 public class CanvasRenderer:Object{
    public static CanvasRenderer Last;public static bool Fail;
    public int calls;public Mesh mesh;public CanvasRenderer(){Last=this;}
    public void SetMesh(Mesh m){if(Fail)throw new NotSupportedException();mesh=m;calls++;}
    public void SetMaterial(Material mat,Texture2D texture){if(mat==null||texture==null)throw new Exception("texture");}
    public void SetColor(Color c){}
 }
 public class Canvas:Object{public static Material GetDefaultCanvasMaterial()=>new Material();public RenderMode renderMode;public int sortingOrder;}
 public class Font:Object{
    public bool HasCharacter(char c)=>true;
    public string name;
    public static Font CreateDynamicFontFromOSFont(string name,int size)=>new(){name=name};
 }
 public class Texture2D:Object{
    public string name;public Texture2D(int w,int h,TextureFormat kind,bool mip,bool linear){}
    public FilterMode filterMode;public TextureWrapMode wrapMode;
 }
 public static class ImageConversion{public static bool LoadImage(Texture2D t,byte[] bytes)=>bytes.Length>4&&bytes[0]==137&&bytes[1]==80&&bytes[2]==78&&bytes[3]==71;}
 public class Camera:Object{
    public Transform transform=new();public bool isActiveAndEnabled=true;
    public Vector3 WorldToViewportPoint(Vector3 p)=>new(.5f+p.x/80,.5f+p.y/50,p.z);
 }
 public class Shader{public static int PropertyToID(string s)=>StringComparer.Ordinal.GetHashCode(s);}
 public class Material:Object{
    public Dictionary<int,Color> colors=new();
    public bool HasProperty(int key)=>colors.ContainsKey(key);
    public bool HasColor(int key)=>colors.ContainsKey(key);
    public Color GetColor(int key)=>colors.GetValueOrDefault(key);
 }
 public class MaterialPropertyBlock {
    public Dictionary<int,Color> colors=new();public bool isEmpty=>colors.Count==0;
    public void SetColor(int id,Color c){colors[id]=c;}
    public Color GetColor(int id)=>colors.GetValueOrDefault(id);
 }
 public struct Bounds{public Vector3 center,extents;}
 public class Renderer:Object {
    public GameObject gameObject=new("mesh");public bool enabled=true,isVisible=true;
    public Material sharedMaterial=new();
    public Bounds bounds=new(){center=new(1,2,3),extents=new(1,1,1)};
    public MaterialPropertyBlock block=new();
    public void GetPropertyBlock(MaterialPropertyBlock dest){dest.colors=new(block.colors);}
    public void SetPropertyBlock(MaterialPropertyBlock src){block.colors=src==null?new():new(src.colors);}
 }
 public class SkinnedMeshRenderer:Renderer{}
 public class MeshRenderer:Renderer{}
}
namespace UnityEngine.InputSystem{
 public class Mouse{
   public static Mouse current=new();
   public class Position {public Vector2 pt;public Vector2 ReadValue()=>pt;}
   public class Key{public bool wasPressedThisFrame,wasReleasedThisFrame;}
   public Position position=new();public Key leftButton=new();
 }
}
namespace UnityEngine.UI {
 public class Graphic:UnityEngine.Object{public GameObject gameObject;public RectTransform rectTransform=>gameObject.transform;public bool raycastTarget;public Color color;}
 public class Text:Graphic{
    public Font font;public int fontSize;public string text;public FontStyle fontStyle;public TextAnchor alignment;
    public bool supportRichText;public HorizontalWrapMode horizontalOverflow;public VerticalWrapMode verticalOverflow;
 }
 public class RawImage:Graphic{public Rect uvRect;public Texture2D texture;}
 public class Image:Graphic{}
}
namespace KingArt.Cameras.RTS{public class RTSCamera{public Camera MainCamera=new();}}
namespace KingArt.BattleLib.Entities{public enum EntityType{Model,Vehicle,Unit,Projectile,Structure,Ghost}}
namespace KingArt.BattleLib.Factions{public enum BattleSlotId{None,A,B,C,D,E}}
namespace Assets.Code.Entities {
 public class EntityService{
    public Dictionary<int,(EntityType type,BattleSlotId slot)> records=new();
    public List<int> GetEntitiesOfType(EntityType kind)=>records.Where(k=>k.Value.type==kind).Select(k=>k.Key).ToList();
    public HashSet<int> fog=new(),invisible=new();
    public bool IsVisibleInFogOfWar(int id,out bool inFog){inFog=fog.Contains(id);return !invisible.Contains(id);}
    public bool TryGetEntityInfo(int id,out EntityType kind,out BattleSlotId slot,out string code){
       (kind,slot)=records.GetValueOrDefault(id);code="";return records.ContainsKey(id);
    }
 }
}
namespace KingArt.Dow.Pool{
 public class ModelFactory:UnityEngine.Object{
    public Dictionary<int,ModelInstance> _entityIdToModelInstance=new();
    public IReadOnlyDictionary<int,ModelInstance> EntityIdToModelInstance=>_entityIdToModelInstance;
 }
 public class ModelInstance:UnityEngine.Object{public Transform transform=new();public int LODLevel;}
}
namespace KingArt.Entities {
 public class PuppetFactory {
    public static PuppetFactory Instance=new();
    public ModelFactory _modelFactory=new();public Assets.Code.Entities.EntityService EntityService=new();
 }
}
namespace Vectrics{public struct Vector2D{}}
namespace KingArt.BattleLib.Control{public interface IPlaceholder{}}
namespace KingArt.BattleLib.Control.Executors{public class TriggerNotificationReceivedCommandExecutor{}}
namespace KingArt.BattleLib.Control.Commands{
 public class TriggerNotificationReceivedCommand{
    public IngameNotificationType Type;public int OperatorId;public string Identifier;
 }
}
namespace KingArt.BattleLib.Messages.Public{public enum IngameNotificationType{ContentReveal,Other}}
namespace KingArt.BattleLib.BattlePlan{
 public enum ScriptingVariableAdjustmentType{Set}
 public class IntScriptingVariableValue {
    public int Value;public IntScriptingVariableValue(int v){Value=v;}public T Cast<T>()=>(T)(object)this;
 }
 public class CallNamedTriggerAction{
   readonly int id;public CallNamedTriggerAction(int n){id=n;}
   public void Execute(){Battle.BattlePlanSystem.actions.Add(Battle.BattlePlanSystem.labels[id]);}
 }
 public class Row{public string Identifier;public int SUID;public IntScriptingVariableValue Value=new(0);}
 public class Wave{public int SpawnDelay;}
 public class Seq{public List<Wave> Waves=new();}
 public class Data{
    public List<Seq> WaveSequences=new(){new Seq()};
    public List<Row> GlobalVariables=new(), Triggers=new();
 }
 public class Config{public Data Data=new();}
 public class Plan{
    public Dictionary<int,Row> vars=new();
    public Dictionary<int,string> labels=new();public List<string> actions=new();
    public Config BattlePlanConfig=new();
    public bool TryGetGlobalVariable(int id,out Row row)=>vars.TryGetValue(id,out row);
    public void AdjustGlobalVariable(int id,ScriptingVariableAdjustmentType type,IntScriptingVariableValue v)=>vars[id].Value=v;
    public Plan(){
       var d=BattlePlanConfig.Data;
       for(int i=0;i<20;i++)d.WaveSequences[0].Waves.Add(new(){SpawnDelay=i==19?75:30});
       void V(string label,int n){var row=new Row{Identifier=label,SUID=n};vars[n]=row;d.GlobalVariables.Add(row);}
       V("OG4_Deck_BMFDTG",1);V("Cleared",48966);
       for(int w=1;w<=19;w++)for(int i=0;i<=4;i++)V($"OG4_{w}_{i}",100*w+i);
       int next=10000;
       void A(string name){labels[next]=name;d.Triggers.Add(new Row{Identifier=name,SUID=next++});}
       for(int i=1;i<=4;i++)foreach(var card in Oathguard.Library.All){
           if(card.Mode=="U"&&!"BMFDTG".Contains(card.Key[1]))continue;
           A($"OG4_{i}_{card.Key}");
           if(card.Mode=="W")A($"OG4_{i}_End{card.Key}");
       }
    }
 }
}
namespace KingArt.BattleLib{
 public class Participant{public int Id;public bool IsOperatedByHuman()=>Id!=4;}
 public class Operator{public Participant AssignedSlot;}
 public class Seats{
    public int LocalBattleSlotId=1;
    public Operator GetOperator(int i)=>i>0&&i<=4?new Operator{AssignedSlot=new Participant{Id=i}}:null;
 }
 public class Outcome{public bool GameIsEnding;}
 public class Sim{
    public int RandomSeed=101;public string pending;
    public void RequestTriggerNotificationReceived(IngameNotificationType type,int n,Vectrics.Vector2D v,string id){pending=id;}
 }
 public class Battle {
    public static Plan BattlePlanSystem=new();public static Sim Instance=new();
    public static Seats BattleParticipantSystem=new();
    public static Outcome OutcomeSystem=new();public static Row ScenarioConfig=new(){Identifier="Highlands_PrismSite_Custom_Oath20"};
 }
}

namespace OathActors{
 public static class Atelier {public static void Reset(){} public static void Begin(){} public static void Expect(int i,int j){} public static void Tick(int t){} public static void BeforeLeave(){} }
 public static class Names{public static void Results(){}}
 public static class Theatre {public static void Late(object o){}}
}