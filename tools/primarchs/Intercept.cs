// Standalone offline author tool. All socket input is authored, not game recordings.
using System;
using System.Numerics;
using System.IO;
using PrimarchAtelier;
using V=System.Numerics.Vector3;
using Q=System.Numerics.Quaternion;
internal static class Intercept {
 static float F(BinaryReader f)=>f.ReadSingle();
 static float Ease(float a,float b,float x){float t=Math.Clamp((x-a)/(b-a),0,1);return t*t*(3f-2f*t);}
 static void Write(BinaryWriter w,Frame s){
  var p=s.P;var q=s.D;
  w.Write(p.X);w.Write(p.Y);w.Write(p.Z);w.Write(q.X);w.Write(q.Y);w.Write(q.Z);w.Write(q.W);
 }
 static void One(string path,char c){
  using var m=File.OpenRead(Path.Combine(path,"out",c+".p4m"));
  var d=new FigureData(m,c);var rig=new RigSolver(d);
  var a=rig.Pose;
  var file=Path.Combine(path,c+".pose");var old=File.ReadAllBytes(file);
  using var io=new BinaryReader(new MemoryStream(old));int count=io.ReadInt32();int N=a.Length;
  if((count!=563 && count!=636)||old.Length!=4+count*N*28)throw new Exception("size");
  using var data=new MemoryStream();using var o=new BinaryWriter(data);o.Write(636);o.Write(old,4,563*N*28);
  int L=d.Index("att_L_hand"),R=d.Index("att_R_hand"),sp=d.Index("spline03_JNT"),head=d.Index("head_JNT");
  int le=d.Index("L_elbow_JNT"),re=d.Index("R_elbow_JNT");
  int lcap=d.Index("L_shoulderpauldron_JNT"),rcap=d.Index("R_shoulderpauldron_JNT");
  int root=d.Index("root_JNT");
  var previous=new Frame[N];float low=100f,above=0f,maxAngle=0f,maxStep=0f;int nf=0;string spike="";
  // The synthetic input is a hand path, not a captured forearm. Reconstruct
  // the two arm links and transport their twists to that path before baking.
  void Join(int elbow,int wrist,int shoulder,int side){
   var upper=d.Index(side<0?"L_arm_JNT":"R_arm_JNT");
   V attach=d.Bones[upper].Bind;
   V ar=V.Lerp(a[sp].Map(d.Bones[sp].Bind,attach),a[shoulder].Map(d.Bones[shoulder].Bind,attach),.72f);
   V rest=d.Bones[wrist].Bind-d.Bones[elbow].Bind;
   float u=(d.Bones[elbow].Bind-attach).Length(),v=rest.Length();
   V line=a[wrist].P-ar;float len=Math.Clamp(line.Length(),Math.Abs(u-v)+.04f,u+v-.004f);
   line=V.Normalize(line);
   V pole=V.Transform(side<0?new V(-1,-.40f,-.84f):new V(.89f,-.92f,-.56f),a[sp].D);
   V bend=V.Normalize(pole-line*V.Dot(pole,line));
   float mid=(u*u-v*v+len*len)/(2*len);
   V p=ar+line*mid+bend*MathF.Sqrt(MathF.Max(0,u*u-mid*mid));
   V w=ar+line*len;
   V f=V.Normalize(V.Transform(rest,a[sp].D)),g=V.Normalize(w-p);
   var q=Q.Normalize(new Q(V.Cross(f,g),1+V.Dot(f,g)));
   a[elbow]=new Frame(p,Q.Normalize(q*a[sp].D));
   a[wrist]=new Frame(w,a[wrist].D);
  }
  Q Blade(float impulse){
   bool angel=c=='S'; V axis=V.Normalize(V.Transform(-V.UnitZ,d.Bones[R].Axis));
   V f=V.Normalize(angel?new V(-.68f+.18f*impulse,.79f-.326f*impulse,.286f+.514f*impulse)
                       :new V(-.977f+.41f*impulse,.48f-.472f*impulse,.39f+.437f*impulse));
   return Q.Normalize(Q.CreateFromAxisAngle(f,(angel?.22f:-.48f)+impulse*.32f)*Q.Normalize(new Q(V.Cross(axis,f),1f+V.Dot(axis,f))));
  }
  for(int i=0;i<=72;i++){
   float s=Ease(1,28,i)*(1-Ease(38,66,i)),p=Ease(20,29,i)*(1-Ease(31,44,i));
   float recoil=Ease(28,32,i)*(1-Ease(32,40,i));
   float yaw=s*.65f+.105f*p-.083f*recoil;
   Q twist=Q.CreateFromYawPitchRoll(yaw,.055f*s+.064f*p-.05f*recoil,-.035f*s);
   for(int j=0;j<N;j++){
    var v=new V(F(io),F(io),F(io));var q=new Q(F(io),F(io),F(io),F(io));
    if(d.Bones[j].Native)a[j]=new Frame(v,q);
   }
   var baseP=a[sp].P;var h=baseP+new V(-.029f*s,-.046f*s-.029f*p,.04f*s+.108f*p-.042f*recoil);
   var oldR=a[R];var oldL=a[L];
   foreach(int j in new[]{sp,head,lcap,rcap,le,re,L,R}){
    Q q=j==head?Q.Slerp(Q.Identity,twist,.24f):twist;
    a[j]=new Frame(h+V.Transform(a[j].P-baseP,twist),Q.Normalize(q*a[j].D));
   }
   a[root]=new Frame(a[root].P+new V(-.02f*s,-.038f*s-.019f*p,.043f*p),Q.Normalize(Q.CreateFromAxisAngle(V.UnitY,yaw*.30f)*a[root].D));
   V dest=h+new V(-.34f+.19f*p,.056f+.067f*p,1.009f+.188f*p-.067f*recoil);
   a[L]=new Frame(V.Lerp(oldL.P,dest,s),a[L].D);
   a[R]=new Frame(V.Lerp(oldR.P,h+new V(.947f,-.029f,-.687f),s),Q.Normalize(Q.CreateFromAxisAngle(V.UnitY,.314f*s)*oldR.D));
   if(c!='G'){
    float lead=Ease(1f,18f,i)*(1-Ease(50f,70f,i));
    // The blade is already turning toward the incoming blow before the arm leads.
    var v=V.Lerp(oldR.P,h+new V(.78f,.29f,-.19f),s);
    a[R]=new Frame(v,Q.Slerp(oldR.D,Blade(.03f),lead));
   }
   a[le]=new Frame(V.Lerp(a[le].P,h+new V(-.486f,.062f,.657f),s),a[le].D);
   a[re]=new Frame(V.Lerp(a[re].P,h+new V(.718f,.008f,c=='G'?-.462f:-.258f),s),a[re].D);
   float t=i/24f;
   Join(le,L,lcap,-1);Join(re,R,rcap,1);
   if(!rig.Unshielded(t,0,p))throw new Exception("guard");
   // Seat gauntlets in the sculpted cuffs on the in-betweens too.
   Join(le,L,lcap,-1);Join(re,R,rcap,1);
   if(!rig.Solve(t,0,p))throw new Exception("pose");
   if(rig.GuardWeight>.87f)nf++;
   if(i==31)Console.WriteLine($"{c} {i} guard {rig.GuardWeight:F2} left {a[L].P-h} right {a[R].P-h}");
   foreach(var lod in d.Levels)foreach(var v in lod.Vertices){
    float y=rig.Skin(v).Y; low=Math.Min(low,y);above=Math.Max(above,y);
   }
   for(int j=0;j<N;j++){
    if(i>0&&(j==L||j==R)){
     float angle=114.59156f*MathF.Acos(MathF.Min(1f,MathF.Abs(Q.Dot(previous[j].D,a[j].D))));
     if(angle>maxAngle){maxAngle=angle;spike=d.Bones[j].Name+" at "+i;}
     maxStep=MathF.Max(maxStep,(a[j].P-previous[j].P).Length());
    }
    previous[j]=a[j];Write(o,a[j]);
   }
  }
  Console.WriteLine($"{c} raised={nf} bounds={low:F4}..{above:F4} wrist max dq={maxAngle:F2} {spike} max dp={maxStep:F3}");
  if(nf<10||low<-.09f||maxStep>.38f||maxAngle>65f)throw new Exception("presentation");
  o.Flush();File.WriteAllBytes(file,data.ToArray());
 }
 static void Main(string[] args){foreach(var c in "GSK")One(args[^1],c);}
}