namespace MadDread;

static class Motion {
 internal const int Count=48;
 internal static readonly int[] Parent=new int[Count];
 internal static readonly string[] Names=new string[Count];
 internal static readonly Vector3[] Bind=new Vector3[Count];
 internal static readonly Matrix4x4[] Inverse=new Matrix4x4[Count];
 [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential,Pack=4)]
 internal readonly record struct Pose(Vector3 Point,Quaternion Turn){
  internal Pose Mix(Pose b,float t)=>new(Vector3.LerpUnclamped(Point,b.Point,t),Quaternion.SlerpUnclamped(Turn,b.Turn,t));
 }
 static readonly Pose[][] clips=new Pose[35][];
 internal static float Duration(int k)=>(clips[k].Length/Count-1)/30f;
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
