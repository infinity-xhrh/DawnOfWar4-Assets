// Test double of the relevant public Unity / DoW interfaces. Used only by Lifecycle.exe.
// Never included in or loaded by the plug-in. Real meshes and all production functions
// (including source selection, colour textures, transfer to skin, cleanup) remain unchanged.
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using KingArt.BattleLib.Entities;
using KingArt.BattleLib.Factions;
using N=System.Numerics.Vector3;
using Q=System.Numerics.Quaternion;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MocksList=System.Collections.Generic.List<int>;
namespace Il2CppInterop.Runtime.InteropTypes.Arrays {
    public class TestArray<T>{
        public T[] Values;
        public TestArray(int n)=>Values=new T[n];
        public TestArray(T[] data)=>Values=data;
        public int Length=>Values.Length;
        public T this[int j]{get=>Values[j];set=>Values[j]=value;}
    }
    public sealed class Il2CppStructArray<T>:TestArray<T>{
        public Il2CppStructArray(int n):base(n){}
        public Il2CppStructArray(T[] data):base(data){}
    }
    public sealed class Il2CppReferenceArray<T>:TestArray<T>{public Il2CppReferenceArray(int n):base(n){}}
}
namespace Il2CppInterop.Runtime {public static class Il2CppType{public static Type Of<T>()=>typeof(T);} }
namespace Il2CppSystem.Collections.Generic {public sealed class List<T>:System.Collections.Generic.List<T>{}}
namespace BepInEx {
    public class BepInPlugin:Attribute{public BepInPlugin(string s,string n,string v){}}
    public class BepInProcess:Attribute{public BepInProcess(string e){}}
    public static class Paths{public static string GameRootPath=>"test";}
    public class FakeLog{
        public static readonly List<string> messages=new();
        public void LogInfo(string s)=>messages.Add(s);public void LogWarning(string s)=>messages.Add("Warning "+s);
    }
    public class FakeConfig {
        public struct Value<T>{public T Value0; public Value(T v){Value0=v;} }
        public (T Value,int Unused) Bind<T>(string a,string b,T t,string d)=>(t,0);
    }
}
namespace BepInEx.Unity.IL2CPP {public abstract class BasePlugin{public FakeLog Log=new();public FakeConfig Config=new();public abstract void Load();}}
namespace HarmonyLib {
    public class Harmony{public Harmony(string s){}public void Patch(object x,HarmonyMethod? prefix=null,HarmonyMethod? postfix=null){}public void UnpatchSelf(){} }
    public class HarmonyMethod{public HarmonyMethod(Type t,string s){}}
    public static class AccessTools{public static object Method(Type t,string n,Type[]? xs=null)=>new();}
}
namespace UnityEngine {
    public class Object {
        public string name=""; public bool Dead;
        public static void Destroy(Object? o){
            if(o==null)return;o.Dead=true;
            if(o is GameObject g)foreach(var t in g.transform.Children.ToArray())Destroy(t.gameObject);
        }
    }
    public struct Vector2 {public float x,y;public Vector2(float x,float y){this.x=x;this.y=y;}}
    public struct Vector3 {
        public float x,y,z;
        public Vector3(float x,float y,float z){this.x=x;this.y=y;this.z=z;}
        public N AsN=>new N(x,y,z);
        public static Vector3 From(N p)=>new Vector3(p.X,p.Y,p.Z);
        public float magnitude=>AsN.Length();
        public static Vector3 operator+(Vector3 a,Vector3 b)=>From(a.AsN+b.AsN);
        public static Vector3 operator-(Vector3 a,Vector3 b)=>From(a.AsN-b.AsN);
        public static Vector3 operator*(Vector3 a,float s)=>From(a.AsN*s);
    }
    public struct Vector4 { public Vector4(float x,float y,float z,float w){} }
    public struct Matrix4x4 {public Vector3 T;public static Matrix4x4 Translate(Vector3 p)=>new Matrix4x4{T=p};}
    public struct Quaternion {
        public float x,y,z,w;
        public Quaternion(float x,float y,float z,float w){this.x=x;this.y=y;this.z=z;this.w=w;}
        public Q Data=>new Q(x,y,z,w);
        public static Quaternion From(Q q)=>new(q.X,q.Y,q.Z,q.W);
        public static Quaternion Inverse(Quaternion v)=>From(Q.Inverse(v.Data));
        public static Quaternion operator*(Quaternion a,Quaternion b)=>From(a.Data*b.Data);
        public static Vector3 operator*(Quaternion a,Vector3 b)=>Vector3.From(N.Transform(b.AsN,a.Data));
    }
    public struct Color {public Color(float r,float g,float b,float a=1){} public static Color white=>new(1,1,1,1);}
    public struct Color32{public byte r,g,b,a;}
    public class Component:Object {
        public GameObject gameObject=null!;public Transform transform=>gameObject.transform;
        public T GetComponent<T>()where T:Component=>gameObject.GetComponent<T>();
        public T GetComponentInChildren<T>(bool inactive)where T:Component=>gameObject.GetComponentInChildren<T>(inactive);
        public T[] GetComponentsInChildren<T>(bool inactive)where T:Component=>gameObject.GetComponentsInChildren<T>(inactive);
    }
    public class GameObject:Object {
        public static readonly List<GameObject> All=new();public bool activeSelf=true;
        public bool activeInHierarchy=>activeSelf&&!Dead&&(transform.parent==null||transform.parent.gameObject.activeInHierarchy);
        public int layer=1;public Transform transform;
        public List<Component> Parts=new();
        public GameObject(string n,params Type[] extra) {
            name=n;All.Add(this);transform=extra.Contains(typeof(RectTransform))?new RectTransform():new Transform();
            transform.name=n;transform.gameObject=this;Parts.Add(transform);
            foreach(var type in extra)if(type!=typeof(RectTransform))Add(type);
        }
        public void SetActive(bool a)=>activeSelf=a;
        private Component Add(Type type){
            var r=(Component)Activator.CreateInstance(type)!;r.name=name;r.gameObject=this;Parts.Add(r);return r;
        }
        public T AddComponent<T>()where T:Component=>(T)Add(typeof(T));
        public T GetComponent<T>()where T:Component=>Parts.OfType<T>().FirstOrDefault()!;
        public T[] GetComponentsInChildren<T>(bool x)where T:Component=>Parts.OfType<T>().Concat(transform.Children.SelectMany(t=>t.GetComponentsInChildren<T>(x))).ToArray();
        public T GetComponentInChildren<T>(bool x)where T:Component=>GetComponentsInChildren<T>(x).FirstOrDefault()!;
    }
    public class Transform:Component {
        public Transform parent=null!; // Mirrors the interop declaration. Runtime nulls are checked by the plug-in.
        public List<Transform> Children=new();
        public int childCount=>Children.Count;
        public Vector3 TransformPoint(Vector3 p)=>position+rotation*p;
        public Vector3 localPosition,localScale=new(1,1,1);
        public Quaternion localRotation=new(0,0,0,1);
        public Vector3 position=>parent==null?localPosition:parent.position+parent.rotation*localPosition;
        public Vector3 lossyScale=>localScale;
        public Quaternion rotation=>parent==null?localRotation:parent.rotation*localRotation;
        public Vector3 InverseTransformPoint(Vector3 pt)=>Quaternion.Inverse(rotation)*(pt-position);
        public void SetParent(Transform t,bool keep){parent?.Children.Remove(this);parent=t;t.Children.Add(this);}
        public void SetPositionAndRotation(Vector3 p,Quaternion q)=>SetLocalPositionAndRotation(p,q);
        public void SetLocalPositionAndRotation(Vector3 p,Quaternion q){localPosition=p;localRotation=q;}
        public Transform? Find(string key)=>Children.FirstOrDefault(t=>t.name==key);
    }
    public class RectTransform:Transform{public IntPtr Pointer=Next();private static int n;static IntPtr Next()=>new IntPtr(++n);public Rect rect=new Rect();public Vector2 anchorMin,anchorMax,pivot,anchoredPosition,sizeDelta;}
    public struct Bounds{public Vector3 center,size;public Bounds(Vector3 p,Vector3 s){center=p;size=s;}}
    public class Texture2D:Object{
        public Texture2D(int w,int h,TextureFormat f,bool m,bool l){}
        public FilterMode filterMode;public TextureWrapMode wrapMode;
        public Il2CppStructArray<Color32> Pixels=null!;
        public void SetPixels32(Il2CppStructArray<Color32> p)=>Pixels=p;
        public void Apply(bool a,bool b){}
    }
    public class Shader:Object {
        public bool isSupported=true;public static bool Missing;
        public static Shader Find(string n)=>Missing?null!:new Shader{name=n};
    }
    public class Material:Object{
        public readonly Dictionary<string,Texture2D> Tex=new();public Shader shader;
        public static bool Unsupported;
        public Material(Shader s)=>shader=s;public Material(Material m)=>shader=m.shader;
        public bool HasProperty(string p)=>!Unsupported;
        public void SetTexture(string p,Texture2D t)=>Tex[p]=t;
        public void EnableKeyword(string k){}public void DisableKeyword(string k){}
        public void SetFloat(string k,float v){}public void SetColor(string k,Color c){}
        public void SetTextureScale(string k,Vector2 a){}public void SetTextureOffset(string k,Vector2 a){}
        public int renderQueue;
    }
    public enum FilterMode{Point,Bilinear}public enum TextureWrapMode{Clamp}public enum TextureFormat{RGBA32}
    public enum SkinQuality{Bone2}public enum RenderMode{ScreenSpaceOverlay}
    public enum HorizontalWrapMode{Overflow}public enum VerticalWrapMode{Overflow}public enum TextAnchor{MiddleCenter}
    public struct BoneWeight{public int m_BoneIndex0,m_BoneIndex1;public float m_Weight0,m_Weight1;}
    public class Mesh:Object {
        public Il2CppStructArray<Vector3> vertices=null!,normals=null!;
        public Il2CppStructArray<Vector4> tangents=null!;
        public Il2CppStructArray<Vector2> uv=null!;
        public Il2CppStructArray<Matrix4x4> bindposes=null!;
        public Il2CppStructArray<int> triangles=null!;
        public Il2CppStructArray<BoneWeight> boneWeights=null!;
        public int vertexCount=>vertices.Length;public bool HasBoneWeights()=>boneWeights?.Length==vertexCount;
        public Bounds bounds;
        public void UploadMeshData(bool discard){}
    }
    public class Renderer:Component{
        public int renderingLayerMask,lightProbeUsage,shadowCastingMode;
        public bool receiveShadows,enabled=true,forceRenderingOff;
        public bool isVisible=>enabled&&gameObject.activeInHierarchy&&!forceRenderingOff;
        public Material sharedMaterial=null!;
    }
    public class MeshRenderer:Renderer{}
    public class MeshFilter:Component{public Mesh sharedMesh=null!;}
    public class SkinnedMeshRenderer:Renderer{
        public Mesh sharedMesh=null!;
        public Bounds localBounds;
        public Transform rootBone=null!;
        public Il2CppReferenceArray<Transform> bones=null!;
        public bool updateWhenOffscreen;public SkinQuality quality;
    }
    public class Camera{
        public bool isActiveAndEnabled=true;
        public float YScale=.01f;
        public Vector3 WorldToViewportPoint(Vector3 v)=>new Vector3(.5f+v.x*.025f,.51f+v.y*YScale,30f);
    }
    public class Canvas:Component{public RenderMode renderMode;public int sortingOrder;}
    public class Font:Object{public static Font CreateDynamicFontFromOSFont(string name,int size)=>new Font();}
    public static class Time{public static int frameCount;public static float unscaledTime;public static float deltaTime=.0333f;}
    public static class Screen{public static int width=1920,height=1080;}
}
namespace UnityEngine.UI{
    public class RawImage:Graphic{public Texture2D texture=null!;public RectTransform rectTransform=>(RectTransform)transform;}
    public class Graphic:Component{public bool raycastTarget;public Color color;}
    public class Image:Graphic{}
    public class Text:Graphic{public string text="";public int fontSize;public TextAnchor alignment;public Font? font;
        public bool supportRichText;public HorizontalWrapMode horizontalOverflow;public VerticalWrapMode verticalOverflow;}
}
namespace KingArt.BattleLib.Factions{public enum BattleSlotId:int{PlayerOne=1,PlayerTwo=2}}
namespace KingArt.BattleLib.Entities{public enum EntityType{Unit,Model,Vehicle=4}}
namespace KingArt.BattleLib.Combat{
    public enum UnitAttachmentTargeting{MainOnly}
    public class Unit { public Vector2D Position=new(); public int Member=-1; public int MemberCount=>Member>0?1:0;public int GetMemberEntityId(int i)=>i==0?Member:-1; }
    public class Vector2D{public float X,Y;}
    public class Units {
        public Dictionary<int,Unit> Rows=new();public Dictionary<int,int> Models=new();
        public List<int> ActorIds=new();
        public bool TryGetUnitsForBattleSlot(BattleSlotId slot,out List<int> ids){ids=ActorIds;return (int)slot==1;}
        public int GetUnitEntityId(int uid)=>uid;public string GetUnitIdentifier(int uid)=>Rows.ContainsKey(uid)?"unit_spm_primarch_lion":"unit_ork_boy";
        public Unit GetUnit(int uid)=>Rows[uid];
        public void GetModelEntityIds(int id,MocksList fill,UnitAttachmentTargeting kind){if(Models.TryGetValue(id,out int m))fill.Add(m);}
    }
}
namespace KingArt.BattleLib {
    public class SceneConfig{public string Identifier="";}
    public class Group{ public List<int> Ids=new(); public bool HasMember(int id)=>Ids.Contains(id); }
    public class Plans{
        public Dictionary<int,Group> Groups=new();
        public bool GetScriptGroupBySUID(int id,out Group g)=>Groups.TryGetValue(id,out g!);
    }
    public static class Battle{
        public static SceneConfig ScenarioConfig=new();public static Plans BattlePlanSystem=new();public static Combat.Units UnitSystem=new();
    }
}
namespace KingArt.Dow.Pool {
    public class ModelInstance{
        public IntPtr Pointer;public Transform transform=null!;public int LODLevel=3;
    }
    public class ModelFactory{public Dictionary<int,ModelInstance> EntityIdToModelInstance=new();}
}
namespace Assets.Code.Entities {
    public class EntityService{
        public Dictionary<int,int> Slot=new();public HashSet<int> Obscured=new();
        public Dictionary<int,List<int>> Subs=new();public bool TryGetSubEntities(int id,out List<int> children)=>Subs.TryGetValue(id,out children!);
        public bool TryGetEntityInfo(int k,out EntityType type,out BattleSlotId slot,out string name){name="vehicle_spm_primarch_lion";type=EntityType.Model;slot=(BattleSlotId)Slot.GetValueOrDefault(k,-1);return Slot.ContainsKey(k);}
        public bool IsVisibleInFogOfWar(int k,out bool fog){fog=Obscured.Contains(k);return !fog;}
    }
}
namespace KingArt.Entities{public class PuppetFactory{
    public static PuppetFactory Instance=new();public Assets.Code.Entities.EntityService EntityService=new();public Dow.Pool.ModelFactory _modelFactory=new();
}}
namespace KingArt.Cameras.RTS{public class RTSCamera {public Camera MainCamera=new();}}

namespace UnityEngine {
    public class Rect{public float width=81,height=145;}
    public static class ImageConversion{
        public static bool LoadImage(Texture2D t,Il2CppStructArray<byte> bytes)=>bytes.Length>20&&bytes[0]==137&&bytes[1]==80;
    }
}
namespace KingArt.UI.DataBindingItems.InGameHud.InfoCard {
    public class InfoCardViewModel{
        public int _battleSlotId=1,_mainSelectionEntityId=0;
        public EntityType _entityType=EntityType.Unit; public bool ShowInfoCard=true;
        public string EntityName="",EntityRole="",EntityDescription="";
    }
}
namespace Assets.Code.UI.com.kingart.dow.ui.MVVM {
    public class ContextMenuAnimatedPortraitBinding {public UnityEngine.UI.RawImage TargetImage=null!;}
}
namespace KingArt.UI.DataBindingItems.InGameHud {
    public class SelectedEntityContextMenuViewModel{public InfoCard.InfoCardViewModel InfoCardModule=new();}
    public class UnitCardModuleViewModel{
        public int _owningBattleSlot=1;
        public UnitCardQuickSelectionViewModel UnitUnGroups=new();
        public List<UnitCardQuickSelectionViewModel> UnitGroups=new();
    }
    public class UnitCardQuickSelectionViewModel {public List<UnitCardViewModel> Units=new();}
    public class UnitCardViewModel{
        public int EntityId=0,BattleSlotId=1;
        public RectTransform RectTransform=null!;
        public T? TryCast<T>()where T:class=>this as T;
    }
}
