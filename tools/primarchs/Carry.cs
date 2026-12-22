// Conform the Khan's seven authored takes to the runtime left-arm envelope.
// The offline eighth take is already conformed by Intercept.cs.
using System;
using System.Numerics;
using System.IO;
using PrimarchAtelier;
using V=System.Numerics.Vector3;
using Q=System.Numerics.Quaternion;
internal static class Carry {
 static float F(BinaryReader f)=>f.ReadSingle();
 static void Write(BinaryWriter w,Frame s){
  var p=s.P;var q=s.D;
  w.Write(p.X);w.Write(p.Y);w.Write(p.Z);w.Write(q.X);w.Write(q.Y);w.Write(q.Z);w.Write(q.W);
 }
 static void Main(string[] args){
  string path=args[^1];
  using var m=File.OpenRead(Path.Combine(path,"out","K.p4m"));
  var d=new FigureData(m,'K');
  var file=Path.Combine(path,"K.pose");
  var original=Path.Combine(path,"K.before-carry");
  if(!File.Exists(original))File.Copy(file,original);
  using var io=new BinaryReader(File.OpenRead(original));
  int count=io.ReadInt32();int n=d.Bones.Length;
  if(count!=636)throw new Exception("unexpected take count");
  using var data=new MemoryStream();using var o=new BinaryWriter(data);o.Write(count);
  int L=d.Index("att_L_hand"),R=d.Index("att_R_hand"),sp=d.Index("spline03_JNT");
  int le=d.Index("L_elbow_JNT"),la=d.Index("L_arm_JNT");
  var frames=new Frame[n];var group=new[]{0,73,106,163,308,393,478,563,636};
  for(int j=0;j<group.Length-1;j++){
   var rig=new RigSolver(d);
   for(int i=group[j];i<group[j+1];i++){
    for(int z=0;z<n;z++){
     var v=new V(F(io),F(io),F(io));var q=new Q(F(io),F(io),F(io),F(io));
     rig.Pose[z]=frames[z]=new Frame(v,q);
    }
    if(j!=7){
     float t=(i-group[j])/24f,speed=j==1?1f:j==3?Math.Clamp(Math.Min((t-.51f)/.73f,(3.88f-t)/.65f),0f,1f):0f;
     // These attacks drive the right wrist independently. Feed a neutral
     // offhand signal so the held sheath settles at the left hip.
     rig.Pose[L]=new Frame(frames[sp].P+new V(-.85f,-.47f,.238f),frames[L].D);
     if(!rig.Unshielded(t,speed,0)||!rig.Solve(t,speed,0))throw new Exception("pose");
     foreach(int k in new[]{L,le,la})frames[k]=rig.Pose[k];
    }
    foreach(var z in frames)Write(o,z);
   }
  }
  o.Flush();File.WriteAllBytes(file,data.ToArray());
  Console.WriteLine("Adjusted three Khan joints only across 563 source keys.");
 }
}