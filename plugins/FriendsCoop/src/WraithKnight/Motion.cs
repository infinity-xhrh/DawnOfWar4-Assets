using static WraithKnight.WkReader;
namespace WraithKnight;

static class Motion {
 internal const int Count=67;
 internal static readonly int[] Parent=new int[Count];
 internal static readonly string[] Names=new string[Count];
 internal static readonly Vector3[] Bind=new Vector3[Count];
 internal static readonly Matrix4x4[] Inverse=new Matrix4x4[Count];
 internal readonly record struct Pose(Vector3 Point,Quaternion Turn){
  internal Pose Mix(Pose b,float t)=>new(Vector3.LerpUnclamped(Point,b.Point,t),Quaternion.SlerpUnclamped(Turn,b.Turn,t));
 }
 static readonly Pose[][] clips=new Pose[46][];
 internal static bool Loaded;
 internal static void CommitRaw(RawClips raw){
  if(Loaded)return;
  for(int j=0;j<Count;j++){
   Names[j]=raw.names[j];Parent[j]=raw.parent[j];
   Bind[j]=new(raw.bind[j*3],raw.bind[j*3+1],raw.bind[j*3+2]);
   Inverse[j]=Matrix4x4.Translate(-Bind[j]);
  }
  Array.Clear(clips,0,6);
  for(int k=6;k<46;k++){
   if(System.Runtime.InteropServices.Marshal.SizeOf<Pose>()!=28)throw new InvalidDataException("Unexpected pose layout");
   clips[k]=System.Runtime.InteropServices.MemoryMarshal.Cast<float,Pose>(raw.data[k].AsSpan()).ToArray();
  }
  Loaded=true;
 }
 internal static void Free(){Array.Clear(clips);Loaded=false;}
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
