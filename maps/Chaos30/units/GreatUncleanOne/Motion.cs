using System.Runtime.InteropServices;
namespace GreatUncleanOne;

static class Motion {
 internal const int Count=91, Tracks=24;
 internal static readonly int[] Parent=new int[Count];
 internal static readonly string[] Names=new string[Count];
 internal static readonly Matrix4x4[] Inverse=new Matrix4x4[Count];
 [StructLayout(LayoutKind.Sequential,Pack=4)]
 internal readonly record struct Pose(Vector3 Point,Quaternion Turn){
  internal Pose Mix(Pose b,float t)=>new(Vector3.LerpUnclamped(Point,b.Point,t),Quaternion.SlerpUnclamped(Turn,b.Turn,t));
 }
 static readonly Pose[][] clips=new Pose[Tracks][];
 internal static float Duration(int k)=>(clips[k].Length/Count-1)/20f;
 internal static void Clear(){
  Array.Clear(clips);Array.Clear(Names);Array.Clear(Parent);Array.Clear(Inverse);
 }
 internal static void Load(UnitStreaming.Skeleton rig){
  if(rig.Names.Length!=Count || rig.Clips.Length!=clips.Length ||
     System.Runtime.CompilerServices.Unsafe.SizeOf<Pose>()!=28)throw new InvalidDataException("Skeleton layout");
  rig.Names.CopyTo(Names,0);rig.Parents.CopyTo(Parent,0);
  for(int j=0;j<Count;j++){
   var m=Matrix4x4.identity;
   for(int row=0;row<3;row++)for(int col=0;col<4;col++)m[row,col]=rig.Bind[j*12+4*row+col];
   Inverse[j]=m;
  }
  for(int k=0;k<clips.Length;k++)
   clips[k]=System.Runtime.InteropServices.MemoryMarshal.Cast<byte,Pose>(rig.Clips[k].AsSpan()).ToArray();
 }
 // Sample local rotations, not model-space endpoints. The chain stays connected
 // through a slash, including the fast spinning wrist and the folding fingers.
 internal readonly struct Sample {
  readonly Pose[] clip;
  readonly int offset;
  readonly float t;
  internal Sample(int track,float phase){
   clip=clips[track];
   int n=clip.Length/Count-1;
   float at=Mathf.Clamp01(phase)*n;
   int k=Math.Min((int)at,n-1);
   offset=k*Count;t=at-k;
  }
  internal Pose Joint(int j)=>clip[offset+j].Mix(clip[offset+j+Count],t);
 }
}
