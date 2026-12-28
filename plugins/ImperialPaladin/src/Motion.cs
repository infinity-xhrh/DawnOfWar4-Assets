namespace ImperialPaladin;

static class Motion {
 internal const int Count=55;
 internal static readonly int[] Parent=new int[Count];
 internal static readonly string[] Names=new string[Count];
 internal static readonly Vector3[] Bind=new Vector3[Count];
 internal static readonly Matrix4x4[] Inverse=new Matrix4x4[Count];
 internal readonly record struct Pose(Vector3 Point,Quaternion Turn){
  internal Pose Mix(Pose b,float t)=>new(Vector3.LerpUnclamped(Point,b.Point,t),Quaternion.SlerpUnclamped(Turn,b.Turn,t));
 }
 static readonly Pose[][] clips=new Pose[33][];
 internal static void Clear()=>Array.Clear(clips);
 internal static float Duration(int k)=>(clips[k-3].Length/Count-1)/30f;
 internal static void Load(BinaryReader r){
  for(int j=0;j<Count;j++){
   Names[j]=System.Text.Encoding.ASCII.GetString(r.ReadBytes(32)).TrimEnd('\0');
   Parent[j]=r.ReadInt32();
   if(Parent[j]>=j||Parent[j]<(j==0?-1:0))throw new InvalidDataException(Names[j]);
   Bind[j]=new(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
   Inverse[j]=Matrix4x4.Translate(-Bind[j]);
  }
  for(int k=0;k<clips.Length;k++){
   int frames=r.ReadInt32();
   if(frames<2||frames>300)throw new InvalidDataException("Paladin frames");
   var clip=clips[k]=new Pose[frames*Count];
   for(int i=0;i<clip.Length;i++)clip[i]=new(new(r.ReadSingle(),r.ReadSingle(),r.ReadSingle()),
     new(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle()));
  }
 }
 // Original animation indices 0..2 are additive. Complete tracks start at 3.
 // Interpolate in parent space so both weapon mounts stay on the wrists.
 internal readonly struct Sample {
  readonly Pose[] clip;
  readonly int offset;
  readonly float t;
  internal Sample(int track,float phase){
   clip=clips[track-3];
   int n=clip.Length/Count-1;
   float at=Mathf.Clamp01(phase)*n;
   int k=Math.Min((int)at,n-1);
   offset=k*Count;t=at-k;
  }
  internal Pose Joint(int j)=>clip[offset+j].Mix(clip[offset+j+Count],t);
 }
}
