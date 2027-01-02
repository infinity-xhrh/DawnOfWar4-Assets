using System;
using System.IO;
using static System.MathF;
namespace WraithKnight;

// These packets have no Unity references. Keep the source dimensions, colour
// channels and bottom-up layout used by the original sprite and atlas uploads.
internal sealed partial class WkReader {
 internal sealed record Icon(string Name,int W,int H,byte[] Rgba,bool Mips);
 UnitStreaming.CardPixels Png(string name,int size){
  var pixels=UnitStreaming.CardPixels.Read(Path.Combine(folder,name+".png"),stop.Token);
  if(pixels.Width!=size||pixels.Height!=size)throw new InvalidDataException("WK portrait size "+name);
  return pixels;
 }
 void Icons(){
  foreach(string name in new[]{"portrait","bust","q","w","e"}){
   int n=name=="portrait"?128:name=="bust"?32:84;
   var pixels=Png(name,n);
   Emit(new Icon(name,n,n,pixels.Rgba,true));
  }
  Rune(false);Rune(true);
 }
 void DecoImage(){
  var pixels=Png("deco",1024);
  byte[] data=pixels.Rgba;
  // Deco is sampled without mipmaps. Trim the reserved mip chain before upload.
  Array.Resize(ref data,1024*1024*4);
  Emit(new Image("deco",data,1024,1024));
 }
 static byte Channel(float v)=>(byte)Round(Math.Clamp(v,0f,1f)*255f);
 void Rune(bool path){
  const int n=96;
  var pixels=new byte[n*n*4];
  static float Glow(float d,float width)=>Exp(-Abs(d)/width);
  for(int j=0;j<n;j++){
   Check();
   for(int i=0;i<n;i++){
    float x=i/48f-1,y=j/48f-1;
    float u=Abs(x),v=Abs(y);
    float r=Sqrt(x*x*1.62f+y*y),a=Atan2(y,x);
    float line=path?Min(Abs(u-.5f*(1-y)),Abs(u-.25f*(1-y))):
     Min(Abs(r-.77f),Abs(r-.59f-.046f*Sin(a*4)));
    float core=Glow(line,.025f)+.36f*Glow(line,.14f);
    float rune=Glow(u*1.62f+Abs(y-.21f)-.35f,.029f)+Glow(u,.022f)*Math.Clamp(4*(.57f-v),0f,1f);
    float nebula=Glow(r-.64f,.34f)*(.38f+.16f*Cos(6*a+9*r));
    bool edge=Max(u,v)>.954f;
    int k=(j*n+i)*4;
    pixels[k]=Channel(edge?.5f:.019f+.09f*nebula+(path?.13f:.44f)*core+.95f*rune);
    pixels[k+1]=Channel(edge?.65f:.04f+.33f*nebula+(path?.84f:.32f)*core+.98f*rune);
    pixels[k+2]=Channel(edge?.7f:.12f+.51f*nebula+(path?.97f:1f)*core+rune);
    pixels[k+3]=255;
   }
  }
  Emit(new Icon(path?"guideIcon":"gateIcon",n,n,pixels,false));
 }
}
