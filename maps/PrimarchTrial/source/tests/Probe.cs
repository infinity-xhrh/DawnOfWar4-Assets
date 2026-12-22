using System;
using System.Numerics;
using System.IO;
using System.Collections.Generic;
using System.Text;
using PrimarchAtelier;
using V=System.Numerics.Vector3;
using Q=System.Numerics.Quaternion;

internal static class Probe {
    static long tests;
    static void Assert(bool v,string msg){++tests;if(!v)throw new Exception(msg);}
    static void Put(BinaryWriter w,Frame p){
        w.Write(p.P.X);w.Write(p.P.Y);w.Write(p.P.Z);w.Write(p.D.X);w.Write(p.D.Y);w.Write(p.D.Z);w.Write(p.D.W);
    }
    static void NoShield(FigureData data){
        int hand=data.Index("att_L_hand"),sword=data.Index("att_R_hand");
        int left=data.Index("L_elbow_JNT"),right=data.Index("R_elbow_JNT");
        int anchor=data.Index("spline03_JNT");
        int hip=data.Index("root_JNT");
        var solver=new RigSolver(data);
        Frame before=default;
        int checks=0;
        for(int i=0;i<184;i++){
            var core=data.Bones[anchor].Bind;
            float progress=i<22?0:i<37?(i-22)/15f:i<97?1f:i<106?(106-i)/9f:0f;
            foreach(var b in data.Bones)if(b.Native)solver.Sample(data.Index(b.Name),b.Bind,b.Axis);
            var chest=Q.CreateFromAxisAngle(V.UnitY,progress*.87f);
            foreach(var j in new[]{anchor,hand,sword,left,right,data.Index("R_shoulderpauldron_JNT"),data.Index("L_shoulderpauldron_JNT")})
                solver.Pose[j]=new Frame(core+V.Transform(data.Bones[j].Bind-core,chest),chest);
            solver.Pose[hand]=new Frame(V.Lerp(data.Bones[hand].Bind,core+new V(-.12f,.16f,1.08f),progress),chest);
            solver.Pose[sword]=new Frame(V.Lerp(data.Bones[sword].Bind,core+new V(.98f,-.06f,-.78f),progress),chest);
            var main=solver.Pose[sword];var legs=solver.Pose[hip];
            float t=i/60f;
            Assert(solver.Unshielded(t,0,progress)&&solver.Solve(t,0,progress),"unarmed solver");
            Frame next=solver.Pose[sword];
            if(i>0&&data.Code!='G')Assert(MathF.Abs(Q.Dot(next.D,before.D))>.96f,"wrist snap");
            before=next;
            Assert(legs.Equals(solver.Pose[hip]),"shifted native root");
            if(data.Code=='G')Assert(main.Equals(next),"flame lost live core");
            if(i>57&&i<94){
                Assert(solver.GuardWeight>.98f,"missed sustained lead");
                V palm=solver.Pose[hand].P-core;
                if(data.Code=='G')Assert(palm.Z>1.06f&&palm.Y>-.14f,"fist missed contact");
                else {
                    Assert(palm.Z<.49f&&palm.X<-.48f,"shieldless arm still leading");
                    Assert(next.P.Z-core.Z>.51f,"blade did not cover torso");
                    var blade=V.Transform(V.Transform(-V.UnitZ,data.Bones[sword].Axis),next.D);
                    Assert(blade.Y>(data.Code=='S'?.42f:-.04f)&&blade.X<-.21f,"wrong parry direction");
                }
                int i0=data.Code=='G'?hand:sword;
                Assert(V.Distance(solver.Skin(data.Bones[i0].Parent,data.Bones[i0].Bind),solver.Pose[i0].P)<.0008f,"gap below cuff");
                checks++;
            }
        }
        Assert(checks>=35&&solver.GuardWeight<.001f,"release");
        solver.Reset();
        Assert(solver.GuardWeight==0&&solver.DriveWeight==0,"pooled state");
        Console.WriteLine($"{data.Code} shieldless retarget verified in {checks} held frames / 184 samples.");
    }

    static void CheckAsset(string path,char code){
        string name=Path.Combine(path,"out",code+".p4m");
        using var input=File.OpenRead(name);
        var data=new FigureData(input,code);var rig=new RigSolver(data);
        NoShield(data);
        foreach(var level in data.Levels){
            // At the actual game's attachment rest pose, skinning must be the identity.
            rig.Reset();
            for(int j=0;j<data.Bones.Length;j++)if(data.Bones[j].Native)rig.Sample(j,data.Bones[j].Bind,data.Bones[j].Axis);
            Assert(rig.Solve(0,0,0,false),"solver");
            float max=0f;int dual=0,forward=0,back=0;
            int[] hits=new int[data.Bones.Length];
            foreach(var p in level.Vertices) {
                float e=V.Distance(rig.Skin(p),p.Pos);max=Math.Max(max,e);
                Assert(e<.0002f,"bind error "+e);
                hits[p.First]++;if(p.Mix>0){dual++;hits[p.Second]++;}
            }
            foreach(int mentions in hits)Assert(mentions>1,"unused bone");
            foreach (var pt in level.Vertices)Assert(pt.Normal.LengthSquared()>.98f,"normal");
            for(int j=0;j<level.Indices.Length;j+=3){
                var a=level.Vertices[level.Indices[j]];var b=level.Vertices[level.Indices[j+1]];var c=level.Vertices[level.Indices[j+2]];
                var n=V.Cross(b.Pos-a.Pos,c.Pos-a.Pos);var v=a.Normal+b.Normal+c.Normal;
                if(V.Dot(n,v)>0)forward++;else back++;
                Assert(a.Paint==b.Paint&&b.Paint==c.Paint,"unintended texture bleed");
            }
            Assert(forward>back*6,"winding "+forward+" / "+back);
            Console.WriteLine($"{code} {level.Vertices.Length}v {level.Indices.Length/3}t, two weights {dual}, max bind error {max:G3}, facing check {forward*100f/(forward+back):F2}%");
        }
        var wrong=File.ReadAllBytes(name);
        foreach(int j in new[]{0,4,5,7}){
            var save=wrong[j];wrong[j]=0;bool rejected=false;
            try{new FigureData(new MemoryStream(wrong),code);}catch(InvalidDataException){rejected=true;}
            Assert(rejected,"bad header escaped");wrong[j]=save;
        }
        for(int n=0;n<wrong.Length;n+=239251){
            bool rejected=false;
            try{new FigureData(new MemoryStream(wrong,0,n),code);}catch(EndOfStreamException){rejected=true;}catch(InvalidDataException){rejected=true;}
            Assert(rejected,"truncated file escaped");
        }
        string anim=Path.Combine(path,code+".test");if(!File.Exists(anim))return;
        using var file=File.OpenRead(anim);using var f=new BinaryReader(file);
        int count=f.ReadInt32();
        Assert(count>=24&&count<4000,"frame count");
        string verified=Path.Combine(path,code+".pose");
        using var w=new BinaryWriter(new FileStream(verified+".new",FileMode.Create));
        w.Write(count);
        float worst=0f,range=0f;
        int h=data.Index("att_R_hand"),lh=data.Index("att_L_hand");
        float minY=999,maxY=-999;
        for(int k=0;k<count;k++){
            float t=f.ReadSingle(),pace=f.ReadSingle(),hit=f.ReadSingle();
            for(int i=0;i<data.Bones.Length;i++)if(data.Bones[i].Native)rig.Sample(i,FigureData.ReadVector(f),FigureData.ReadRotation(f));
            Frame hand=rig.Pose[h],other=rig.Pose[lh];
            Assert(rig.Solve(t,pace,hit),"solve frame "+k);
            Assert(hand.Equals(rig.Pose[h])&&other.Equals(rig.Pose[lh]),"wrist drift");
            for(int i=0;i<data.Bones.Length;i++){
                var b=data.Bones[i];
                if(b.Name.EndsWith("_elbow_JNT")||b.Name.EndsWith("_knee_JNT")||b.Name.StartsWith("att_")){
                    V image=rig.Skin(b.Parent,b.Bind);float error=V.Distance(image,rig.Pose[i].P);
                    worst=Math.Max(error,worst);Assert(error<.004f,b.Name+" separated "+error+" at "+k);
                }
                Put(w,rig.Pose[i]);
            }
            foreach(var vert in data.Levels[0].Vertices){
                V v=rig.Skin(vert);
                Assert(float.IsFinite(v.X+v.Y+v.Z)&&v.LengthSquared()<106f,"non-finite vertices");
                minY=Math.Min(minY,v.Y);maxY=Math.Max(maxY,v.Y);range=Math.Max(range,V.Distance(vert.Pos,v));
            }
        }
        Assert(f.BaseStream.Position==f.BaseStream.Length,"test length");
        w.Dispose();File.Move(verified+".new",verified,true);
        Console.WriteLine($"{code} frames={count} hinge drift {worst:G3}, Y [{minY:F4}, {maxY:F4}], total excursion={range:F3}");
    }
    static void Main(string[] args) {
        foreach(char c in args.Length==2?args[1]:"GSK")CheckAsset(args[0],c);
        Console.WriteLine("PASS "+tests+" checks");
    }
}