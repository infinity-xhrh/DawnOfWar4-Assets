using UnityEngine;
using Pose=UnitFoundry.LocalPose;
namespace UnitFoundry;

static class Motion {
 internal const int Count=MorkData.Bones;
 internal static readonly int[] Parent=new int[Count];
 internal static readonly string[] Names=new string[Count];
 internal static readonly Vector3[] Bind=new Vector3[Count];
 internal static readonly Matrix4x4[] Inverse=new Matrix4x4[Count];
 const int Stride=28;
 static readonly byte[][] clips=new byte[MorkData.Tracks][];
 internal static float Duration(int k)=>(clips[k].Length/(Count*Stride)-1)/30f;
 internal static void Clear(){
  Array.Clear(clips);Array.Clear(Names);Array.Clear(Parent);Array.Clear(Inverse);Array.Clear(Bind);
 }
 internal static void Load(UnitStreaming.Skeleton rig){
  if(rig.Names.Length!=Count || rig.Clips.Length!=clips.Length ||
     System.Runtime.CompilerServices.Unsafe.SizeOf<Pose>()!=28)throw new InvalidDataException("Skeleton layout");
  rig.Names.CopyTo(Names,0);rig.Parents.CopyTo(Parent,0);
  for(int j=0;j<Count;j++){
   Bind[j]=new Vector3(rig.Bind[3*j],rig.Bind[3*j+1],rig.Bind[3*j+2]);
   Inverse[j]=Matrix4x4.Translate(-Bind[j]);
  }
  // Keep the worker's immutable data. Casting a span at sampling time avoids
  // copying all clips on the first render frame.
  rig.Clips.CopyTo(clips,0);
 }
 // Sample local rotations, not model-space endpoints. The chain stays connected
 // through a slash, including the fast spinning wrist and the folding fingers.
 internal readonly ref struct Sample {
  readonly ReadOnlySpan<Pose> clip;
  readonly int offset;
  readonly float t;
  internal Sample(int track,float phase){
   clip=System.Runtime.InteropServices.MemoryMarshal.Cast<byte,Pose>(clips[track].AsSpan());
   int n=clip.Length/Count-1;
   float at=Mathf.Clamp01(phase)*n;
   int k=Math.Min((int)at,n-1);
   offset=k*Count;t=at-k;
  }
  internal Pose Joint(int j)=>clip[offset+j].Mix(clip[offset+j+Count],t);
 }
}
