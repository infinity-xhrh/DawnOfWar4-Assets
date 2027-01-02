using System;
using System.IO;
using System.Runtime.InteropServices;

namespace WraithKnight;

internal sealed partial class WkReader {
 internal const int Count=67;
 internal static readonly string[] Names={"Alaitoc Standard","Wraithcannon L","Wraithcannon R"};
 internal sealed record Finish(int Index);
 internal sealed record RawPart(int Index,float[] Pos,float[] Norm,float[] UV,int[] Indices,byte[] Skin);
 internal sealed class RawClips {
  internal readonly string[] names=new string[Count];
  internal readonly int[] parent=new int[Count];
  internal readonly float[] bind=new float[Count*3];
  internal readonly int[] frames=new int[46];
  internal readonly float[][] data=new float[46][];
 }
 RawClips ReadRaw(BinaryReader r){
  var raw=new RawClips();
  for(int j=0;j<Count;j++){
   raw.names[j]=System.Text.Encoding.ASCII.GetString(r.ReadBytes(32)).TrimEnd('\0');
   raw.parent[j]=r.ReadInt32();
   if(raw.parent[j]>=j||raw.parent[j]<(j==0?-1:0))throw new InvalidDataException(raw.names[j]);
   raw.bind[j*3]=r.ReadSingle();raw.bind[j*3+1]=r.ReadSingle();raw.bind[j*3+2]=r.ReadSingle();
  }
  ReadRawClips(r,raw,0,6);
  using var bank=Open("WK.anim",6031512);
  if(new string(bank.ReadChars(4))!="WK03"||bank.ReadInt32()!=Count||bank.ReadInt32()!=40)throw new InvalidDataException("WK03");
  ReadRawClips(bank,raw,6,46);
  End(bank);
  return raw;
 }
 void ReadRawClips(BinaryReader r,RawClips raw,int start,int end){
  for(int k=start;k<end;k++){
   int frames=r.ReadInt32();
   if(frames<2||frames>241)throw new InvalidDataException("Titan frames");
   raw.frames[k]=frames;
   int len=frames*Count*7;
   var arr=raw.data[k]=new float[len];
   Fill(r,MemoryMarshal.AsBytes(arr.AsSpan()));
   foreach(float value in arr)if(!float.IsFinite(value))throw new InvalidDataException("Motion values");
  }
 }
 internal sealed class RawTex {
  internal int part,slot,size;
  internal bool linear;
  internal string name;
  internal byte[] mips;
 }
 internal sealed class RawGarage {
  internal RawClips motion;
  internal readonly float[] tips=new float[6],axes=new float[6];
  internal readonly float[,] recoil=new float[2,17];
 }
 byte[] BuildMips(byte[] level0,int size,bool isNormal){
  int total=0;for(int n=size;n>0;n>>=1)total+=n*n*4;
  byte[] outBuf=new byte[total];
  Buffer.BlockCopy(level0,0,outBuf,0,level0.Length);
  int srcOff=0,dstOff=level0.Length,cur=size;
  while(cur>1){
   Check();
   int next=cur>>1,srcStride=cur*4,dstStride=next*4;
   for(int y=0;y<next;y++){
    int sy=y*2*srcStride+srcOff,dy=y*dstStride+dstOff;
    for(int x=0;x<next;x++){
     int p00=sy+x*8,p10=p00+4,p01=p00+srcStride,p11=p01+4,d=dy+x*4;
     byte rv=(byte)((outBuf[p00]+outBuf[p10]+outBuf[p01]+outBuf[p11]+2)>>2);
     byte gv=(byte)((outBuf[p00+1]+outBuf[p10+1]+outBuf[p01+1]+outBuf[p11+1]+2)>>2);
     byte bv=(byte)((outBuf[p00+2]+outBuf[p10+2]+outBuf[p01+2]+outBuf[p11+2]+2)>>2);
     byte av=isNormal?rv:(byte)((outBuf[p00+3]+outBuf[p10+3]+outBuf[p01+3]+outBuf[p11+3]+2)>>2);
     outBuf[d]=rv;outBuf[d+1]=gv;outBuf[d+2]=bv;outBuf[d+3]=av;
    }
   }
   srcOff=dstOff;dstOff+=next*next*4;cur=next;
  }
  return outBuf;
 }
 // Runs purely on a background thread (no Unity API calls).
 void Model(){
  var g=new RawGarage();
  using var r=Open("Phantom.mesh",2168008,true);
  if(r.ReadInt32()!=0x31544850||r.ReadInt32()!=Count||r.ReadInt32()!=6||r.ReadInt32()!=Names.Length)
   throw new InvalidDataException("Phantom mesh header");
  g.motion=ReadRaw(r);
  if(g.motion.names[25]!="armcannonbarrel_l"||g.motion.names[48]!="armcannonbarrel_r")throw new InvalidDataException("Barrel joints");
  for(int j=0;j<2;j++){
   for(int c=0;c<3;c++)g.tips[j*3+c]=r.ReadSingle();
   for(int c=0;c<3;c++)g.axes[j*3+c]=r.ReadSingle();
   for(int i=0;i<17;i++)g.recoil[j,i]=r.ReadSingle();
  }
  Emit(g);
  int vertices=0,tris=0,triples=0;
  for(int piece=0;piece<Names.Length;piece++){
   int n=r.ReadInt32(),m=r.ReadInt32();
   if(n<3||n>65000||m<3||m>250000||m%3!=0)throw new InvalidDataException("Counts");
   tris+=m/3;vertices+=n;
   var verts=new float[n*8];Fill(r,MemoryMarshal.AsBytes(verts.AsSpan()));
   var indices=new int[m];Fill(r,MemoryMarshal.AsBytes(indices.AsSpan()));
   var pos=new float[n*3];var norm=new float[n*3];var uv=new float[n*2];var skin=new byte[n*32];
   for(int k=0;k<m;k++)if(indices[k]<0||indices[k]>=n)throw new InvalidDataException("Indices");
   var ids=r.ReadBytes(n*8);if(ids.Length!=n*8)throw new EndOfStreamException("Skin");
   for(int k=0;k<n;k++){
    int x=k*8;
    if(ids[x]>=Count||ids[x+1]>=Count||ids[x+2]>=Count||ids[x+3]>=Count||
     ids[x+4]+ids[x+5]+ids[x+6]+ids[x+7]!=255)throw new InvalidDataException("Skin");
    if(ids[x+6]!=0)triples++;
    for(int z=0;z<8;z++)if(!float.IsFinite(verts[x+z]))throw new InvalidDataException("Vertex");
    Array.Copy(verts,x,pos,k*3,3);Array.Copy(verts,x+3,norm,k*3,3);Array.Copy(verts,x+6,uv,k*2,2);
    var weights=MemoryMarshal.Cast<byte,float>(skin.AsSpan(k*32,16));
    var bones=MemoryMarshal.Cast<byte,int>(skin.AsSpan(k*32+16,16));
    for(int j=0;j<4;j++){weights[j]=ids[x+4+j]/255f;bones[j]=ids[x+j];}
   }
   Emit(new RawPart(piece,pos,norm,uv,indices,skin));
  }
  if(vertices!=14884||tris!=18518||triples!=88)throw new InvalidDataException("Expected the complete Standard model and paired Wraithcannons");
  if(r.BaseStream.ReadByte()!=-1)throw new InvalidDataException("Trailing mesh data");
  using var textures=Open("Phantom.tex",75497476,true);
  if(textures.ReadInt32()!=0x32585450)throw new InvalidDataException("Alaitoc texture header");
  for(int i=0;i<Names.Length;i++){
   int sz=i==0?2048:512;
   var paint=Bytes(textures,sz*sz*4);if(paint.Length!=sz*sz*4)throw new EndOfStreamException(Names[i]+" paint");
   var basePixels=(byte[])paint.Clone();
   for(int k=0;k<paint.Length;k+=4){
    if((k&0x3ffff)==0)Check();
    int rv=paint[k],gv=paint[k+1],bv=paint[k+2];
    if(bv>rv+4&&bv>14){
     float blueDom=Math.Clamp((bv-rv)/18f,0f,1f);
     float plate=Math.Clamp((bv-12f)/36f,0f,1f);
     float w=blueDom*plate;
     paint[k]=(byte)Math.Clamp((int)(rv*(1f+0.43f*w)),0,255);
     paint[k+1]=(byte)Math.Clamp((int)(gv*(1f+1.34f*w)),0,255);
     paint[k+2]=(byte)Math.Clamp((int)(bv*(1f+1.98f*w)),0,255);
    }else if(rv>110&&gv>66&&bv*2<gv){
     paint[k+1]=(byte)Math.Min(255,gv+(rv-gv)*.43f);
    }
   }
   Emit(new RawTex{part=i,slot=0,size=sz,linear=false,name=Names[i]+" paint",mips=BuildMips(paint,sz,false)});
   var mask=Bytes(textures,sz*sz*4);if(mask.Length!=sz*sz*4)throw new EndOfStreamException(Names[i]+" mask");
   int stride=sz*4;
   int Light(int k)=>basePixels[k]+2*basePixels[k+1]+basePixels[k+2];
   for(int y=3;y<sz-3;y++)for(int x=3;x<sz-3;x++){
    if(x==3&&(y&31)==0)Check();
    int k=(y*sz+x)*4;
    int center=Light(k);
    int sum=Light(k-12)+Light(k+12)+Light(k-3*stride)+Light(k+3*stride);
    int cavity=Math.Clamp((sum-4*center)*72/(56+sum/4),0,155);
    mask[k+1]=(byte)(255-cavity);
    mask[k+3]=(byte)Math.Clamp((int)mask[k+3]-cavity/2,0,255);
   }
   Emit(new RawTex{part=i,slot=1,size=sz,linear=true,name=Names[i]+" mask",mips=BuildMips(mask,sz,false)});
   var details=Bytes(textures,sz*sz*4);if(details.Length!=sz*sz*4)throw new EndOfStreamException(Names[i]+" details");
   for(int k=0;k<details.Length;k+=4)details[k+3]=details[k];
   Emit(new RawTex{part=i,slot=2,size=sz,linear=true,name=Names[i]+" details",mips=BuildMips(details,sz,true)});
   // Skip hull emissive map (rendered by Deco.cs with DoW3 .rgt FX textures).
   var skip=Bytes(textures,sz*sz*4);if(skip.Length!=sz*sz*4)throw new EndOfStreamException(Names[i]+" light");
  }
  if(textures.BaseStream.ReadByte()!=-1)throw new InvalidDataException("Trailing texture data");
  for(int i=0;i<Names.Length;i++)Emit(new Finish(i));
 }
 // A track is one emitted particle, including all of its skinned vertices.
 // The UV rectangle is stepped. Interpolating it would sweep across unrelated tiles.
 internal sealed class StreamTrack{
  internal int slot,side,first,end,offset,n;
  internal (float x,float y)[] uv;
  internal int[] ix;
  internal float[] keys;
  internal StreamTrack(BinaryReader f,WkReader loader){
   slot=f.ReadInt32();side=f.ReadInt32();first=f.ReadInt32();end=f.ReadInt32();
   n=f.ReadInt32();int triangles=f.ReadInt32();
   if((uint)slot>=16||(uint)side>1||first<0||end>165||end<=first||n<4||n>180||triangles<6||triangles>522||triangles%3!=0)throw new InvalidDataException("W track bounds");
   uv=new (float,float)[n];ix=new int[triangles];keys=new float[(end-first)*(8+n*3)];
   for(int i=0;i<n;i++)uv[i]=(f.ReadSingle(),f.ReadSingle());
   for(int i=0;i<ix.Length;i++){ix[i]=f.ReadUInt16();if(ix[i]>=n)throw new InvalidDataException("W topology");}
   loader.Fill(f,MemoryMarshal.AsBytes(keys.AsSpan()));
  }
 }

 void Flow(){
  using var r=Open("WK.flow",92838560);
  Header(r,0x31464b57,60,16,112);
  var kinds=new int[16];
  for(int i=0;i<16;i++){
   int kind=kinds[i]=r.ReadInt32(),w=r.ReadInt32(),h=r.ReadInt32();
   if((uint)kind>3||w<1||h<1||w>1536||h>1536)throw new InvalidDataException("W atlas bounds");
   Pixels(r,"flow",w,h,i,kind);
  }
  var tracks=new StreamTrack[112];var count=new int[4];int[] offsets=new int[16];
  for(int i=0;i<tracks.Length;i++){
   var tr=tracks[i]=new StreamTrack(r,this);int kind=kinds[tr.slot];count[kind]++;
   tr.offset=offsets[tr.slot];offsets[tr.slot]+=tr.n;
  }
  if(r.BaseStream.ReadByte()!=-1||count[0]!=48||count[1]!=22||count[2]!=22||count[3]!=20)throw new InvalidDataException("W stream layout");
  Emit(tracks);
 }
}
