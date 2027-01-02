using static System.MathF;
using static WraithKnight.Skills;
namespace WraithKnight;
sealed partial class Fx {
 // The source sprays are sampled in local time. Low frame rates skip drawing expired
 // particles, never spawn a second burst or stretch out the end of an effect.
 static float SampleRadius(float[] v,float u){
  float k=Sat(u)*(v.Length-1);int i=Math.Min((int)k,v.Length-2);
  return v[i]+(v[i+1]-v[i])*(k-i);
 }
 static float Rad(int id,float age){
  var q=art[id];
  if(age<0||age>=q.duration)return 0;
  float t=age/q.duration;
  return q.Value(0,t)*Sqrt(Sat(q.Value(5,t)))*Ease((1-t)*10);
 }
 readonly List<(Vector3 pos,float start,int serial)> prints=new(6);
 int printId;
 internal void Foot(Vector3 point,bool left){
  if(prints.Count>5)prints.RemoveAt(0);
  prints.Add((point,time,++printId*2+(left?0:1)));
 }
 void DrawSteps(){
  for(int n=prints.Count-1;n>=0;n--){
   var step=prints[n];float t=time-step.start;
   if(t>=2.12f){prints.RemoveAt(n);continue;}
   void Sand(int id,Drop[] ticks,int mat,float gravity,float drag,float size){
    int j=0;
    foreach(var particle in ticks){
     float age=t-particle.At;if(age<0)break;
     int h=step.serial*97+id+j++;
     float r=Rad(id,age)*particle.Scale*size;if(r<.004f)continue;
     float travel=(1-Exp(-drag*age*4))/(drag*4)*particle.Speed;
     float angle=Tau*J(h,1);
     float height=.24f+travel*(id==597?.35f:.15f)-4.905f*gravity*age*age;
     var loc=step.pos+XY(angle)*(.38f+travel*(id==2471?.36f:.76f))+up*Max(.04f,height);
     Disk(id,mat,loc,r,angle+age*(id==597?6.6f:.7f),h);
    }
   }
   Sand(597,S203,Stone,.2f,.02f,1.3f);
   Sand(1594,S1188,Stone,.3f,.8f,1.02f);
   Sand(2471,S2065,Earth,.1f,.5f,.91f);
  }
 }
 static readonly int[] riftInitial={1429,1805,2185,2561,2937,3313};
 static readonly int[] riftLoops={4383,4815,5208,5592,6016,6437,7852,8228,8659,9165};
 void Rift(Vector3 p,float t){
  if(t<0||t>=5.5f)return;
  float fadeOut=Ease((5.5f-t)*3.4f);
  float core=Rad(11045,t)*(.74f+.039f*Sin(t*7.5f));
  float theta=-t*1.55f;
  if(t<.6f){
   foreach(int id in riftInitial){
    float age=t/art[id].duration;int tile=(int)(age*art[id].m*art[id].n);
    float r=Rad(id,t)*.84f;
    if(id is 1429 or 1805 or 2185)Disk(id,id==2185?Haze:Lilac,p+up,r,t,tile);
    else Pad(id,id==3313?Haze:Lilac,p,r,theta,tile);
   }
   if(t<.4f){
    float f=SampleRadius(Warp3347,t/.4f)*Sin(t*PI/.4f);
    Refraction(2,p,XY(0)*f,XY(PI/2)*f,t/.4f,true);
   }
  }
  // Emitter 3917 produces overlapping inward travelling rings. Only the two
  // screen-refraction passes are combined, using the strongest current radius.
  float outer=0,inner=0,edge=0,ou=0,iu=0;
  for(int i=0;i<S3917.Length;i++){
   var e=S3917[i];float age=t-e.At;
   if(age<0)break;if(age>=.50f)continue;
   float u=age*2,sz=e.Scale*fadeOut,angle=theta*.67f+J(i,94)*Tau;
   foreach(int id in riftLoops){
    float rad=Rad(id,age)*sz;
    if(rad<.02f)continue;
    int style=id==9165?Umber:id==5592?Lilac:Haze;
    float rot=angle+(id==9165?4:id==8228?1:.23f)*age;
    int frame=id==5208||id==5592?(int)(J(i,id)*art[id].m*art[id].n):(int)(age/art[id].duration*art[id].m*art[id].n);
    Pad(id,style,p,rad,rot,frame);edge=Max(edge,rad);
   }
   float envelope=Sqrt(Sat(Sin(PI*u)))*sz;
   float ro=SampleRadius(Warp7013,u)*envelope;if(ro>outer){outer=ro;ou=u;}
   float ri=SampleRadius(Warp6596,u)*envelope;if(ri>inner){inner=ri;iu=u;}
  }
  float radius=Min(Radius*1.15f,outer*.79f);
  float field=Radius*.91f*Sat((t+.0625f)/4)*Ease((5.08f-t)*2.4f);
  Pad(10320,Haze,p,field,theta*.17f);
  Pad(10320,Umber,p,field*.92f,theta*.29f);
  Pad(11045,Abyss,p,core*.84f,theta*.3f);
  Whorl(0,p,core*2.88f,theta*.61f);
  Whorl(1,p,core*4.29f,theta*.79f);
  Whorl(1,p,core*2.51f,theta*1.37f+1.8f);
  Refraction(4,p,XY(theta*.32f)*radius,XY(theta*.32f+PI/2)*radius,ou,true);
  Refraction(3,p,XY(0)*inner,XY(PI/2)*inner,iu,true);
  // Detached fragments follow the outside boundary back into the dark centre.
  for(int j=0;j<17;j++){
   float f=Wave(t*(.41f+.21f*J(j,3))+J(j,5)),ang=theta*(.51f+.71f*J(j,0))+j*2.4f-f*3;
   float d=core*.7f+edge*(1-f)*(.37f+.4f*J(j,1));
   var q=p+XY(ang)*d+up*(.43f+f*f*2.7f);
   float scale=Sin(f*PI)*Ease(edge*.22f)*fadeOut;
   Disk(j%2==0?6437:8228,j%4==0?Lilac:Haze,q,(.3f+edge*.065f)*scale,ang,j);
   if(j%4==0)Disk(3593,Stone,q,.55f*scale,ang+t*4,j);
  }
 }
 readonly Vector3[,] air=new Vector3[2,123];int airSteps;
 readonly Vector3[,] skid=new Vector3[2,79];
 int steps,jumpStart=-999;
 void LeapFX(Transform[] rig,Vector3 src,Vector3 dest,State s,float t){
  if(jumpStart!=s.Start){steps=0;airSteps=0;jumpStart=s.Start;}
  var travel=World(s.Dir,0);var across=Vector3.Cross(up,travel);
  var origin=Ground.Place(World(s.Origin,src.y));
  float launch=t-.30f;
  if(launch>=0&&launch<1.43f){
   Pad(3150,Earth,origin,Rad(3150,launch)*.88f,0);
   Pad(3542,Earth,origin,Rad(3542,launch)*.98f,0);
   void Dirt(int id,Drop[] keys,float size){
    int i=0;foreach(var e in keys){
     float a=launch-e.At;if(a<0)break;
     int j=id+i++;float r=Rad(id,a)*e.Scale*size;if(r<=0)continue;
     float d=(1-Exp(-3*a))*.33f*e.Speed;
     Disk(id,Earth,origin+XY(j*2.4f)*(.57f+d)+up*(.37f+a*1.88f),r,j+a,j);
    }
   }
   Dirt(595,S205,.92f);Dirt(1444,S1054,.74f);Dirt(2293,S1903,.97f);
  }
  if(t<2.5f){
   if(t>.48f){
    // jump_fly_a starts at lift. Keep a history of actual toe positions.
    int fi=Math.Clamp((int)((t-.48f)*60),0,122);
    for(int leg=0;leg<2;leg++){
     var tip=rig[leg==0?6:11].position;
     var prev=airSteps==0?tip:air[leg,airSteps-1];
     for(int k=airSteps;k<=fi;k++)air[leg,k]=Vector3.Lerp(prev,tip,(k+1f-airSteps)/(fi+1f-airSteps));
     void FlightDust(int id,Drop[] particles,int tint,float mult){
      int i=0;foreach(var e in particles){
       float age=t-.48f-e.At;if(age<0)break;
       int key=leg*101+id+(++i);
       float r=Rad(id,age)*e.Scale*mult*Ease((2.5f-t)*4);
       if(r<.005f)continue;
       var spot=air[leg,Math.Min(fi,(int)(e.At*60))];
       var q=spot+XY(key*2.4f)*(e.Speed*age*.57f)-up*(age*(1+age*5));
       Disk(id,tint,q,r,key+age,key);
      }
     }
     FlightDust(667,S281,Earth,.57f);FlightDust(1520,S1138,Stone,1.4f);
     FlightDust(2373,S1999,Earth,.65f);FlightDust(3226,S2852,Faint,.83f);
     if(fi>=2)Band(3925,Faint,tip,air[leg,Math.Max(0,fi-8)],1.2f*Ease((2.5f-t)*4),leg);
    }
    airSteps=Math.Max(airSteps,fi+1);
   }
   float jet=t-.35f;if(t<.05f)return;
   { const int side=1;
    var mount=rig[14].TransformPoint(new Vector3(0,-.77406f,-1.67704f));
    var back=-(travel*(.52f+Sin(PI*t/2.5f))+up*(.55f+Cos(t*1.48f)*.46f)).normalized;
    float k=Ease(jet*6.66f);
    if(jet>0&&jet<1.28f){
     float f=Min(1,jet);
     var axis=back*(5.1f-1.1f*f);
     Refraction(0,mount+axis,axis,Vector3.Cross(back,eye-mount).normalized*3.65f,Wave(jet*6));
    }
    Disk(945,Cyan,mount,Rad(945,jet)*.55f*k,side*t);
    Disk(1393,Glint,mount,Rad(1393,jet)*.37f*k,-t);
    Disk(1841,Faint,mount,Rad(1841,jet)*.34f*k,-t);
    Disk(2289,Faint,mount,Rad(2289,jet)*.25f*k,t);
    void Exhaust(int id,Drop[] keys,int mat,float size){
     int j=0;foreach(var e in keys){
      float age=(id is 7054 or 7927 or 8808?t-.05f:jet)-e.At;if(age<0)break;
      int n=++j+side*131;
      float rad=Rad(id,age)*size*e.Scale;if(rad<.005f)continue;
      float d=e.Speed*age*.62f;
      var pos=mount+back*d+across*((J(n,2)-.5f)*d*.28f);
      int tile=id==2805?(int)(age*80):n;
      if(id==3758||id==2805)Band(id,mat,mount,mount+back*rad,art[id].Value(1,age/art[id].duration)*size,tile);
      else Disk(id,mat,pos,rad,n+age,tile);
     }
    }
    Exhaust(3758,S2323,Cyan,.38f);Exhaust(2805,S2323,Azure,.39f);
    Exhaust(4947,S4549,Faint,.57f);Exhaust(5992,S5586,Faint,.49f);
    Exhaust(7054,S6668,Azure,.49f);Exhaust(7927,S7549,Faint,.36f);
    Exhaust(8808,S8422,Faint,.48f);
   }
   return;
  }
  float landAge=t-2.55f;if(landAge<0)return;
  Pad(3542,Earth,dest,Rad(3542,landAge)*.89f,0);
  Pad(3150,Earth,dest,Rad(3150,landAge)*.96f,0);
  if(landAge<1.3f){
   int k=0;
   foreach(var e in S1903){
    float a=landAge-e.At;if(a<0)break;
    float r=Rad(2293,a)*.78f;
    float dist=e.Speed*(1-Exp(-3.3f*a))*.27f;
    Disk(2293,Earth,dest+XY(++k*2.4f)*dist+up*(.48f+2.4f*a),r,k+a,k);
   }
  }
  int index=Math.Clamp((int)(landAge*60),0,78);
  for(int j=0;j<2;j++){
   var toe=Ground.Place(rig[j==0?6:11].position);
   var last=steps>0?skid[j,steps-1]:toe;
   for(int i=steps;i<=index;i++)skid[j,i]=Vector3.Lerp(last,toe,(i+1f-steps)/(index+1f-steps));
   void Brake(int id,Drop[] keys,int mat,float scale,bool slide){
    int i=0;foreach(var e in keys){
     float when=e.At,a=landAge-when;
     if(a<0)break;
     int n=id+(++i)*2+j;
     float size=Rad(id,a)*scale*e.Scale*Ease((1.325f-landAge)*4.1f);
     if(size<.005f)continue;
     var mark=skid[j,Math.Min(index,(int)(when*60))];
     float distance=e.Speed*(1-Exp(-2.9f*a))*.345f;
     var v=slide?(-travel+across*((J(n,0)-.5f)*1.3f)).normalized:XY(n*2.4f);
     var loc=mark+v*distance+up*(.27f+Max(0,distance*(.18f+.54f*J(n,1))-4.9f*a*a)+a*2.17f);
     Disk(id,mat,loc,size,n+4*a,n);
     if(id==2408)EmitLight(5+j,2442,loc+up,a,.92f);
     if(id==675)Band(id,Sun,loc,loc-v*1.38f,size*1.9f,n);
     if(id==3226||id==2408)Disk(id,Azure,loc+up*.28f,size*1.35f,n,n);
    }
   }

   Brake(675,S293,Sun,1.33f,true);Brake(1540,S1146,Earth,1.13f,true);
   Brake(2408,S2011,Sun,.71f,true);Brake(3593,S3203,Stone,1.84f,true);
   Brake(4463,S4089,Earth,.9f,true);Brake(5308,S4934,Earth,.96f,true);
   float fade=Ease((1.325f-landAge)*3.21f);
   if(index>1)Band(3925,Earth,toe,skid[j,Math.Max(0,index-9)],1.62f*fade,j);
  }
  Wake(landAge,travel,across,index);
  steps=Math.Max(steps,index+1);
 }
}
