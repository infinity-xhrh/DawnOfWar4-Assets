// Standalone integration tests. Mocked: the entity registry, Unity, BepInEx and Harmony.
// Executed unchanged: the production source, file stream, real artist meshes, motion solver,
// call order and renderer ownership. No game executable or active process is involved.
using System;
using System.Numerics;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using PrimarchAtelier;
using UnityEngine;
using KingArt.Dow.Pool;
using KingArt.Entities;
using KingArt.BattleLib;
using KingArt.BattleLib.Combat;
using KingArt.Cameras.RTS;
using V=System.Numerics.Vector3;
using Q=System.Numerics.Quaternion;
using U3=UnityEngine.Vector3;
using UQ=UnityEngine.Quaternion;
using UI=UnityEngine.UI;
internal static class Lifecycle {
    const string Guarded="Highlands_PrismSite_Custom_Defense4P20W";
    const BindingFlags Private=BindingFlags.Static|BindingFlags.NonPublic;
    static readonly RTSCamera camera=new();
    static readonly Dictionary<int,ModelInstance> models=PuppetFactory.Instance._modelFactory.EntityIdToModelInstance;
    static readonly Assets.Code.Entities.EntityService entities=PuppetFactory.Instance.EntityService;
    static int checks;static long key=500;
    static FigureData[] all=null!;
    static MethodInfo tick=typeof(Atelier).GetMethod("Tick",Private)!;
    static MethodInfo dispose=typeof(Atelier).GetMethod("DisposeBattle",Private)!;
    static MethodInfo leaving=typeof(Atelier).GetMethod("BeforeLeave",Private)!;
    static void Assert(bool yes,string message){
        ++checks;if(!yes)throw new Exception(message+"\n"+string.Join("\n",FakeLog.messages.TakeLast(12)));
    }
    static GameObject Child(Transform t,string name) {
        var o=new GameObject(name);
        o.transform.SetParent(t,false);return o;
    }
    static ModelInstance Donor(int model, int seat=1, string omit=""){
        entities.Slot[model]=seat;
        var o=new GameObject("spm_primarch_lion");
        o.transform.localPosition=new U3(model%13,0,model%11);
        var surface=Child(o.transform,"main").AddComponent<SkinnedMeshRenderer>();
        var stock=new Material(new Shader{name="Test stock"});surface.sharedMaterial=stock;
        surface.sharedMesh=new Mesh{name="actor main"};
        foreach(var b in all[0].Bones){
            if(!b.Native||b.Name==omit)continue;
            var tr=Child(o.transform,b.Name).transform;
            tr.localPosition=Coords.Unity(b.Bind);tr.localRotation=Coords.Unity(b.Axis);
            if(b.Name.StartsWith("att_")){
                var p=Child(tr,b.Name=="att_R_hand"?"sword":"shield");
                p.AddComponent<MeshRenderer>().sharedMaterial=stock;
                p.AddComponent<MeshFilter>().sharedMesh=new Mesh{name=p.name,bounds=new Bounds(default,new U3(1.76f,1.31f,.51f))};
            }
        }
        return models[model]=new ModelInstance{Pointer=(IntPtr)(key++),transform=o.transform};
    }
    static void SetMap(string map,bool groups=true) {
        Battle.ScenarioConfig.Identifier=map;
        Battle.UnitSystem=new();Battle.BattlePlanSystem=new();models.Clear();entities.Slot.Clear();entities.Obscured.Clear();entities.Subs.Clear();
        for(int i=0;i<3;i++){
            int unit=390-i*125;
            Battle.UnitSystem.ActorIds.Add(unit);
            Battle.UnitSystem.Rows[unit]=new Unit{Position=new Vector2D{X=new[]{182.5f,197.74f,214.5f}[i],Y=new[]{200.4f,190.7f,201.5f}[i]}};
            Battle.UnitSystem.Models[unit]=i+42;Battle.UnitSystem.Rows[unit].Member=i+42;entities.Subs[unit]=new(){i+42};
            if(groups)Battle.BattlePlanSystem.Groups[120101+i]=new Group{Ids=new(){i==1?i+42:unit}};
            Donor(i+42);
        }
        Battle.UnitSystem.ActorIds.Reverse();
        Battle.UnitSystem.ActorIds.Insert(0,9982);
        Donor(311,2);
        Donor(317,1);
    }
    static void Late() {
        Time.frameCount++;Time.unscaledTime+=Time.deltaTime;
        Theatre.Late(camera);
        Theatre.Late(camera); // multiple camera passes must not duplicate actors
    }
    static void Play(int n) {
        tick.Invoke(null,new object[]{n});Atelier.Content?.Wait();Late();
    }
    static int Shown()=>GameObject.All.Count(o=>o.name.StartsWith("PT1 | ")&&o.name.EndsWith(" | skin")&&o.activeInHierarchy);
    static GameObject Host(char c)=>GameObject.All.Single(o=>o.name=="PT1 | "+c+" | skin"&&o.activeInHierarchy);
    static Renderer Part(int id,string name)=>models[id].transform.GetComponentsInChildren<Renderer>(true).Single(x=>x.name==name);
    static bool Normal(int id)=>models[id].transform.GetComponentsInChildren<Renderer>(true).All(a=>a.enabled&&!a.forceRenderingOff);
    static void End() {
        dispose.Invoke(null,null);Late();Theatre.Close();
        Assert(Shown()==0,"orphan visual");
        foreach(int id in models.Keys)Assert(Normal(id),"pooled native not restored "+id);
        Assert(!GameObject.All.Any(o=>o.name.StartsWith("PT1")&&!o.Dead),"cleanup incomplete");
    }
    static void Visual(int role,int quality) {
        int id=42+role;var data=all[role];var geo=Host(data.Code).GetComponent<SkinnedMeshRenderer>();
        Assert(Part(id,"main").forceRenderingOff&&Part(id,"shield").forceRenderingOff,"missing mount");
        Assert(Part(id,"sword").forceRenderingOff==(role==2),"sword visibility");
        var filter=Host(data.Code).GetComponentInChildren<MeshFilter>(true);
        Assert(filter.sharedMesh==Part(id,"shield").GetComponent<MeshFilter>().sharedMesh,"broken shield link");
        var mesh=geo.sharedMesh;
        Assert(mesh.vertexCount==data.Levels[quality].Vertices.Length,"LOD");
        Assert(geo.bones.Length==mesh.bindposes.Length&&geo.bones.Length==data.Bones.Length,"skin bone count");
        Assert(geo.sharedMaterial!=Part(id,"main").sharedMaterial&&Part(id,"main").sharedMaterial.Tex.Count==0,"original material changed");
        Assert(geo.sharedMaterial.Tex.ContainsKey("_BaseColorMap"),"missing albedo");
        for(int j=0;j<mesh.vertexCount;j++) {
            BoneWeight w=mesh.boneWeights[j];
            Assert(w.m_Weight0>=w.m_Weight1&&Math.Abs(w.m_Weight0+w.m_Weight1-1)<.0001f,"weight drift");
            var uv=mesh.uv[j];Assert(uv.x>0&&uv.x<1&&uv.y>0&&uv.y<1,"vertex UV");
            var t=geo.sharedMaterial.Tex["_BaseColorMap"];
            var pixel=t.Pixels[(int)(uv.x*128)+128*(int)(uv.y*64)];
            Assert(pixel.a==255,"colour outside palette");
        }
    }
    static void ExternalAssets(string pc){
        // Verify the shipped DLL's embedded streams against the mesh pack in the authoring workspace.
        var real=Assembly.LoadFrom(Path.Combine(pc,"out","PrimarchAtelier.dll"));
        Assert(real.GetManifestResourceNames().Length==3,"unexpected embedded content");
        all=new FigureData[3];
        for(int i=0;i<3;i++){
            char c=Atelier.Roles[i];
            using var stream=real.GetManifestResourceStream("Atelier."+c+".p4m")!;
            using var mem=new MemoryStream();stream.CopyTo(mem);mem.Position=0;
            Assert(mem.ToArray().SequenceEqual(File.ReadAllBytes(Path.Combine(pc,"out",c+".p4m"))),"payload mismatch");
            all[i]=new FigureData(mem,c);
        }
    }
    static void Animation(string pc){
        for(int role=0;role<3;role++){
            var data=all[role];char c=data.Code;
            using var a=new BinaryReader(File.OpenRead(Path.Combine(pc,c+".test")));
            using var b=new BinaryReader(File.OpenRead(Path.Combine(pc,c+".pose")));
            Assert(a.ReadInt32()==b.ReadInt32(),"frame count");
            var obj=models[42+role].transform;var geo=Host(c).GetComponent<SkinnedMeshRenderer>();
            for(int t=0;t<89;t++){
                a.ReadSingle();a.ReadSingle();a.ReadSingle();
                var anchors=new V[data.Bones.Length];
                for(int i=0;i<data.Bones.Length;i++){
                    var bone=data.Bones[i];
                    if(bone.Native){
                        var tr=obj.Find(bone.Name)!;
                        tr.localPosition=Coords.Unity(FigureData.ReadVector(a));tr.localRotation=Coords.Unity(FigureData.ReadRotation(a));
                    }
                    anchors[i]=FigureData.ReadVector(b);FigureData.ReadRotation(b);
                }
                obj.localPosition=new U3(t*.021f,0,1);
                obj.localRotation=UQ.From(Q.CreateFromAxisAngle(V.UnitY,t*.022f));
                Late();
                for(int i=0;i<data.Bones.Length;i++)if(data.Bones[i].Native||data.Bones[i].Name.EndsWith("_JNT")){
                    Assert(V.Distance(geo.bones[i].localPosition.AsN,anchors[i])<.002f,"pose mapping");
                }
                Assert(Shown()==3,"lost actor on move");
            }
        }
    }
    static void Main(string[] args){
        ExternalAssets(args[0]);
        typeof(Atelier).GetField("self",Private)!.SetValue(null,new Atelier());
        foreach(string n in new[]{Guarded,Guarded+"_Dev","Highlands_PrismSite_WaveDefense_01",Atelier.Trial+"_Other"}){
            SetMap(n);Play(1);Play(12);Assert(Shown()==0&&Atelier.Published==null&&Atelier.Content==null,"wrong map");End();
        }
        SetMap(Atelier.Trial);Play(1);Play(4);
        Assert(Shown()==3&&Normal(311)&&Normal(317),"target selection");
        Assert(GameObject.All.Count(o=>!o.Dead&&o.GetComponent<UI.Text>()!=null)==6,"name labels");
        Assert(GameObject.All.Where(o=>!o.Dead).SelectMany(o=>o.Parts.OfType<UI.Graphic>()).All(g=>!g.raycastTarget),"HUD intercept");
        Animation(args[0]);
        foreach(int lod in new[]{3,2,1,4}){
            foreach(var m in models.Values)m.LODLevel=lod;
            Late();for(int i=0;i<3;i++)Visual(i,lod>=3?0:lod==1?2:1);
        }
        foreach(var m in models.Values)m.LODLevel=1;
        camera.MainCamera.YScale=.045f;Late();Visual(1,0);
        camera.MainCamera.YScale=.035f;Late();Visual(1,0);
        camera.MainCamera.YScale=.030f;Late();Visual(1,2);
        camera.MainCamera.YScale=.01f;
        var signs=GameObject.All.Single(o=>!o.Dead&&o.name=="PT1 | Nameplates");
        Assert(signs.activeSelf,"nameplates hidden in battle");
        Time.deltaTime=0;Late();Assert(!signs.activeSelf,"paused overlay");
        Time.deltaTime=.0333f;Late();Assert(signs.activeSelf,"resume overlay");
        Names.Results();Late();Assert(!signs.activeSelf&&Shown()==3,"result overlay");
        entities.Obscured.Add(43);Late();Assert(Shown()==2&&Normal(43),"fog handling");entities.Obscured.Clear();Late();
        var recycled=models[42];models.Remove(42);Late();
        Assert(Shown()==2&&recycled.transform.GetComponentsInChildren<Renderer>(true).All(x=>!x.forceRenderingOff),"pool restore");Donor(42);Time.unscaledTime+=.25f;Late();Assert(Shown()==3,"pool replacement");
        Battle.UnitSystem.ActorIds.Remove(265);Play(8);
        Assert(Shown()==2&&Normal(43)&&Host('G')!=null&&Host('K')!=null,"role reassignment at death");
        entities.Slot[44]=2;Late();Assert(Shown()==1&&Normal(44),"changed allegiance");
        Assert(Normal(311)&&Normal(317),"untargeted actors");End();
        SetMap(Atelier.Trial);
        foreach(var unit in Battle.UnitSystem.Rows.Values)unit.Member=-1;
        Play(4);Assert(Shown()==3,"render child resolution without simulation model list");
        Assert(GameObject.All.Single(o=>!o.Dead&&o.name=="PT1 | Nameplates").activeSelf,"UI reset");
        End();
        SetMap(Atelier.Trial,false);Play(4);Assert(Shown()==3,"fallback spawn pads");End();
        SetMap(Atelier.Trial);Donor(42,1,"head_JNT");Play(4);
        Assert(Shown()==2&&Normal(42),"broken rig hides original");
        Donor(42);Time.unscaledTime+=2;Late();Assert(Shown()==3,"delayed load recovery");End();
        SetMap(Atelier.Trial);Shader.Missing=true;Material.Unsupported=true;Play(4);
        Assert(Shown()==0&&Normal(42)&&Normal(43)&&Normal(44),"missing shader");Shader.Missing=false;Material.Unsupported=false;End();
        SetMap(Atelier.Trial);Play(4);Assert(Shown()==3,"reentry");leaving.Invoke(null,null);Play(8);Late();
        Assert(Shown()==0&&Atelier.Published==null&&Normal(42),"late camera after leave");dispose.Invoke(null,null);Late();
        SetMap(Guarded);Play(1);Assert(Shown()==0&&Normal(42),"formal map after trial");End();
        Console.WriteLine($"PASS {checks} assertions / {FakeLog.messages.Count} events. Adapters only. No live game process controlled.");
    }
}