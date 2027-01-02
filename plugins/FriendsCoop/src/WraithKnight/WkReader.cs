using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Runtime.InteropServices;

namespace WraithKnight;

// Pure CLR. The main thread gives one reader two absolute paths, never a plugin,
// battle object or Unity handle. One private slot, even when a match is cancelled.
internal sealed partial class WkReader {
 readonly string folder,phantom;
 readonly BlockingCollection<object> inbox=new(1);
 readonly CancellationTokenSource stop=new();
 internal sealed record Image(string Name,byte[] Pixels,int W=0,int H=0,int Index=0,int Kind=0);
 internal sealed record Cue(string Name,float[] Samples,bool Stereo);
 internal sealed record Completed;
 internal sealed record Core;
 internal sealed record Face(byte Blend,byte Billboard,System.Numerics.Vector3[] V,System.Numerics.Vector2[] UV);
 internal sealed record Portal(Face[][] Faces);
 internal sealed record Meta(string Name,byte[] Bytes,int Index=0);
 internal sealed record SoundError(string Message);
 internal volatile bool Finished;
 internal WkReader(string folder,string phantom){
  this.folder=folder;this.phantom=phantom;
  var thread=new Thread(Work){Name="WK art",IsBackground=true,Priority=System.Threading.ThreadPriority.BelowNormal};
  thread.Start();
 }
 internal bool Take(out object item){
  item=null;
  return !stop.IsCancellationRequested&&inbox.TryTake(out item);
 }
 internal void Cancel(){
  stop.Cancel();
  while(inbox.TryTake(out _)){}
 }
 void Check()=>stop.Token.ThrowIfCancellationRequested();
 void Emit(object part){Check();inbox.Add(part,stop.Token);}
 void Work(){
  try{
   Icons();
   Model();
   Cannon();
   Spells();
   DecoImage();
   Gate();
   Emit(new Core());
   Flow();
   Pulse();
   try{Audio();}catch(Exception ex)when(ex is not OperationCanceledException){Emit(new SoundError(ex.Message));}
   Emit(new Completed());
  }catch(OperationCanceledException)when(stop.IsCancellationRequested){}
   catch(Exception ex){try{Emit(ex);}catch(OperationCanceledException){}}
  finally{inbox.CompleteAdding();Finished=true;}
 }
 byte[] FileBytes(string name,int max){
  Check();
  using var file=File.OpenRead(Path.Combine(folder,name));
  if(file.Length<1||file.Length>max)throw new InvalidDataException(name);
  using var b=new BinaryReader(file);
  return Bytes(b,(int)file.Length);
 }
 BinaryReader Open(string name,int size,bool dependency=false){
  Check();
  var file=File.OpenRead(Path.Combine(dependency?phantom:folder,name));
  try{
   if(file.Length<18||file.Length>size+65536)throw new InvalidDataException(name+" length");
   file.Seek(-4,SeekOrigin.End);
   using(var tail=new BinaryReader(file,System.Text.Encoding.UTF8,true))
    if(tail.ReadInt32()!=size)throw new InvalidDataException(name+" decoded size");
   file.Position=0;
   return new BinaryReader(new GZipStream(file,CompressionMode.Decompress));
  }catch{file.Dispose();throw;}
 }
 static void Header(BinaryReader b,params int[] values){
  foreach(var expected in values)if(b.ReadInt32()!=expected)throw new InvalidDataException("Unexpected WK header");
 }
 static void End(BinaryReader b){if(b.BaseStream.ReadByte()!=-1)throw new InvalidDataException("Unexpected WK trailing data");}
 void Fill(BinaryReader b,Span<byte> dest){
  while(!dest.IsEmpty){
   Check();
   int got=b.BaseStream.Read(dest[..Math.Min(dest.Length,131072)]);
   if(got==0)throw new EndOfStreamException();
   dest=dest[got..];
  }
 }
 byte[] Bytes(BinaryReader b,int length){
  var data=new byte[length];Fill(b,data);return data;
 }
 void Pixels(BinaryReader b,string name,int w,int h,int index=0,int kind=0)
  =>Emit(new Image(name,Bytes(b,checked(w*h*4)),w,h,index,kind));
 void Cannon(){
  using var b=Open("WK.cannon",68083828);
  Header(b,0x32544341,24,80,53,92);
  Emit(new Meta("curves",Bytes(b,53*288+6*1568)));
  Pixels(b,"cannon",1920,92*80);
  Pixels(b,"pigment",256,256);
  Pixels(b,"normal",256,256);
  Pixels(b,"vent",3072,896);
  End(b);
 }
 void Spells(){
  using var b=Open("WK.skill",25250512);
  Header(b,0x34534B57,4096,3,117);
  Emit(new Image("sheet",Bytes(b,4096*4096+2048*2048+1024*1024),4096,4096));
  Emit(new Meta("layers",Bytes(b,117*(4+28+33*6*4))));
  for(int i=0;i<7;i++){
   int w=b.ReadInt32(),h=b.ReadInt32();
   if(w<16||h<16||w>1024||h>1024)throw new InvalidDataException("Warp dimensions");
   Pixels(b,"warp",w,h,i);
   if(i<3)continue;
   int n=b.ReadInt32(),m=b.ReadInt32();float life=b.ReadSingle();
   if(n<1||m<1||n>8||m>8||!(life>0&&life<=5))throw new InvalidDataException("Emitter");
   var points=new float[n*m*2];Fill(b,MemoryMarshal.AsBytes(points.AsSpan()));
   Emit(new Optics(i,n,m,life,points));
  }
  for(int i=0;i<2;i++)Pixels(b,"rift",256,256,i);
  End(b);
 }
 internal sealed record Optics(int Index,int N,int M,float Life,float[] Points);
 void Gate(){
  using var b=Open("WK.gate",59449816);
  Header(b,4096,3592,256);
  Pixels(b,"portal",4096,3592);
  var result=new Face[256][];
  for(int i=0;i<result.Length;i++){
   Check();
   int count=b.ReadInt32();
   if(count<0||count>120)throw new InvalidDataException("Malformed portal");
   var frame=result[i]=new Face[count];
   for(int k=0;k<count;k++){
    var face=frame[k]=new Face(b.ReadByte(),b.ReadByte(),new System.Numerics.Vector3[4],new System.Numerics.Vector2[4]);
    for(int j=0;j<4;j++){
     float x=b.ReadSingle(),y=b.ReadSingle(),z=b.ReadSingle();
     face.V[j]=new(x,z,-y);face.UV[j]=new(b.ReadSingle(),b.ReadSingle());
    }
   }
  }
  End(b);
  Emit(new Portal(result));
 }
 void Pulse(){
  using var b=Open("WK.pulse",40160148);
  Header(b,0x31504b57,96,32,33,19,678,3);
  Pixels(b,"pulse",3072,3168);
  Pixels(b,"noise",3072,96);
  Emit(new Meta("particles",Bytes(b,40160148-28-3072*(3168+96)*4)));
  End(b);
 }
 void Audio(){
  using var b=Open("WK.bank",8532738);
  Header(b,0x31414b57,31);
  var keys=new HashSet<string>(StringComparer.Ordinal);
  int count=0,budget=8532738;
  for(int i=0;i<31;i++){
   int len=b.Read7BitEncodedInt();
   if(len<1||len>128)throw new InvalidDataException("Sound key");
   var key=System.Text.Encoding.UTF8.GetString(Bytes(b,len));
   int variants=b.ReadByte();
   if(!keys.Add(key)||variants==0||count+variants>92)throw new InvalidDataException("Sound variants");
   count+=variants;
   for(int j=0;j<variants;j++){
    int n=b.ReadInt32();
    if(n<=0||n>budget/2)throw new InvalidDataException("Sound length");
    budget-=n*2;
    Emit(new Cue(key,Samples(Bytes(b,n*2)),false));
   }
  }
  if(count!=92)throw new InvalidDataException("Sound count");
  End(b);
  var cue=FileBytes("WK_Entry.bank",963328);
  if(cue.Length!=963328)throw new InvalidDataException("Entry cue length");
  Emit(new Cue("WKDoW3_EntranceMusicV5",Samples(cue),true));
 }
 static float[] Samples(byte[] bytes){
  var input=MemoryMarshal.Cast<byte,short>(bytes.AsSpan());
  var result=new float[input.Length];
  for(int i=0;i<input.Length;i++)result[i]=input[i]/32768f;
  return result;
 }
}
