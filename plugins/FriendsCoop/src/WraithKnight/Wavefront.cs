using static System.MathF;
namespace WraithKnight;
sealed partial class Fx {
 static Texture2D motionMap;
 static Material displace;
 Batch vectors;
 void PrepareVector(){
  if(displace==null){
   displace=VectorPass(new Material(MaterialFor(Depth)){name="WK action vectors"},0,motionMap);
   displace.SetFloat("_DistortionScale",42);
  }
  vectors??=new Batch(host.transform,layer,mask,Haze,displace);
 }
 void Refraction(int i,Vector3 pos,Vector3 a,Vector3 b,float u,bool floor=false){
  if(u<0||u>=1||a.sqrMagnitude<.001f||b.sqrMagnitude<.001f)return;
  PrepareVector();
  int tile=(int)(u*23+.5f);
  if(!floor)vectors.WaveTile(pos-a-b,pos-a+b,pos+a+b,pos+a-b,tile,i);
  else{
   Grid(pos,a,b,8,.64f);
   for(int y=0;y<8;y++)for(int x=0;x<8;x++){
    int j=9*y+x;
    vectors.WaveTile(patch[j],patch[j+9],patch[j+10],patch[j+1],tile,i,x,y,8);
   }
  }

 }
}
