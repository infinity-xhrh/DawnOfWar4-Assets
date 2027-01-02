// Compile the shipped pool unchanged against local, counted stand-ins.
global using System;
global using System.Collections.Generic;
global using System.IO;
global using UnityEngine;
global using U=KhorneUnits.Scene;
namespace UnityEngine {
    internal sealed class Transform {
        internal readonly IntPtr Pointer;
        internal Transform parent;
        internal bool activeInHierarchy=true;
        internal Transform gameObject=>this;
        internal Transform transform=>this;
        internal SkinnedMeshRenderer skin;
        internal Transform(int key)=>Pointer=new IntPtr(key);
        internal T GetComponent<T>()where T:class=>skin as T;
    }
    internal sealed record SkinnedMeshRenderer(Transform rootBone,Transform[] bones);
}
namespace KhorneUnits {
    static class Scene {
        internal static int issued;
        internal static bool broken;
        internal static readonly HashSet<Transform> used=new();
        internal static Transform Instantiate(Transform template) {
            if(template==null)throw new Exception("template not ready");
            var body=new Transform(++issued);
            used.Add(body);
            body.skin=new(body,new[]{new Transform(-1){parent=body},broken?null:new Transform(-2)});
            return body;
        }
        internal static void Destroy(Transform body){if(!used.Remove(body))throw new Exception("duplicate disposal");}
    }
    static class Msg {
        internal static int warnings;
        internal static void LogWarning(string message)=>warnings++;
    }
    static class Factory { internal static bool Active; }
    sealed record Kind(int Index,int Members,string Body){internal bool Giant=>Index==0;internal string Art=>Body;}
    static class Roster {
        internal static Kind[] All={new(0,1,"md_neutral_skarbrand"),new(1,5,"md_neutral_khorne_chosen"),new(2,8,"md_neutral_bloodletters")};
    }
    sealed class Garage {
        static readonly Garage[] items={new(),new(),new()};
        internal static Garage For(Kind k)=>items[k.Index];
        internal int Generation;
        internal bool Ready,Failed;
        internal Transform Prototype=new(-3);
        internal readonly Skeleton Rig=new();
        internal sealed class Skeleton { internal string[] Names={"a","b"}; }
    }
    internal static partial class Fleet {
        sealed record Ticket(int Entity,Kind Kind,Transform Root,bool Visible);
        static readonly Dictionary<IntPtr,Ticket> waiting=new();
        static bool failed;
        static void Check(bool ok){if(!ok)throw new Exception("Standby ownership regression");}
        static void Pump(int count){
            for(int i=0;i<count;i++){
                int start=Scene.issued;
                ReadyBlades.Step();
                Check(Scene.issued-start<=1&&Scene.used.Count<=13);
            }
        }
        static void Main(){
            var boss=Roster.All[0];var chosen=Roster.All[1];var blood=Roster.All[2];
            Factory.Active=true;
            ReadyBlades.Active=true;
            Pump(120);Check(Scene.issued==0);
            foreach(var k in Roster.All)Garage.For(k).Ready=true;
            ReadyBlades.Active=false;Pump(50);
            Check(Scene.issued==0);
            ReadyBlades.Active=true;Pump(55);
            Check(Scene.issued==13&&Scene.used.Count==13&&!ReadyBlades.Available(boss));
            for(int pass=0;pass<12;pass++){
                int start=Scene.issued;
                for(int i=0;i<8;i++){
                    Check(ReadyBlades.Available(blood));
                    var shell=ReadyBlades.Take(blood);
                    Check(shell.Bones[0].parent==shell.Body&&shell.Skin.rootBone==shell.Body);
                    shell.Release();
                }
                Check(Scene.issued==start&&!ReadyBlades.Available(blood)&&Scene.used.Count==5);
                Pump(15);
                Check(Scene.used.Count==13);
            }
            Garage.For(chosen).Generation++;
            Check(!ReadyBlades.Available(chosen)&&Scene.used.Count==8);
            ReadyBlades.Invalidate(blood);
            Check(Scene.used.Count==0);
            Garage.For(blood).Failed=true;
            Scene.broken=true;Pump(100);
            Check(Scene.used.Count==0&&Msg.warnings==1);
            Scene.broken=false;Garage.For(blood).Failed=false;
            ReadyBlades.Clear();ReadyBlades.Active=true;Pump(14);
            Check(Scene.used.Count==13);
            var key=new IntPtr(44);
            var root=new Transform(-995);
            bool valid()=>Fitting(key,3148,blood.Body,root.Pointer);
            Check(!valid());waiting[key]=new(3148,blood,root,true);
            Check(valid()&&!Fitting(key,3149,blood.Body,root.Pointer)&&!Fitting(key,3148,chosen.Body,root.Pointer));
            Check(!Fitting(key,3148,blood.Body,new IntPtr(-1))&&!Fitting(new IntPtr(33),3148,blood.Body,root.Pointer));
            Garage.For(blood).Ready=false;Check(!valid());Garage.For(blood).Ready=true;
            root.activeInHierarchy=false;Check(!valid());root.activeInHierarchy=true;
            waiting[key]=new(3148,blood,root,false);Check(!valid());
            waiting[key]=new(3148,blood,root,true);
            failed=true;Check(!valid());failed=false;
            Factory.Active=false;Check(!valid());Factory.Active=true;
            Check(valid());ReadyBlades.Clear();ReadyBlades.Clear();Pump(20);
            Check(Scene.used.Count==0&&!valid());
            Console.WriteLine("PASS actual ReadyBlades: 13 spares, 12 simultaneous eight-member calls, max one new skeleton per frame, failed rig, quality invalidation, cancelled ticket and restart.");
        }
    }
}
