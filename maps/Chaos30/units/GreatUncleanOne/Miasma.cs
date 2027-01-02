using Assets.Code.BattleUtil;
using V=Vectrics.Vector2D;
namespace GreatUncleanOne;

// A short ballistic sheet of droplets and a few orbiting flies. Local rendering only.
// Geometry lives in world space so audio, physics and target selection never see it.
sealed class Miasma : IDisposable {
 readonly GameObject obj;
 readonly Mesh mesh;
 readonly Material slime;
 readonly Texture2D gradient;
 const int Max=152, Strands=5, Segments=24, Sides=7, Tails=Max*6, Tube=(Segments+1)*Sides;
 static readonly int[] jets={6,4,8,11,1};
 static readonly float[] distances={.82f,.93f,.65f,1,.86f,.71f,.99f,.8f,.92f,.68f,.95f,.79f,.89f};
 readonly Vector3[] vertices=new Vector3[Tails+Strands*Tube];
 readonly Vector3[] landings=new Vector3[13];
 int count;
 bool spitting,running;
 internal Miasma(Renderer driver){
  obj=new GameObject("Pestilent spray"){layer=driver.gameObject.layer};
  obj.SetActive(false);
  try{
   int[] faces=new int[Max*24+Strands*Segments*Sides*6];
   var uv=new Vector2[vertices.Length];
   for(int i=0;i<Max;i++){
    var tone=new Vector2(.22f+Mathf.Repeat(i*.381966f,1)*.72f,.5f);
    for(int k=0;k<6;k++)uv[i*6+k]=tone;
    for(int j=0;j<4;j++){
     int k=i*24+j*6,v=i*6,p=v+j+2,q=v+(j+1)%4+2;
     faces[k]=v;faces[k+1]=q;faces[k+2]=p;faces[k+3]=v+1;faces[k+4]=p;faces[k+5]=q;
    }
   }
   // Tube winding follows tangent x ringX = ringY. Degenerate end rings cap the stream.
   int write=Max*24;
   for(int k=0;k<Strands;k++)for(int j=0;j<=Segments;j++)for(int i=0;i<Sides;i++){
    int v=Tails+k*Tube+j*Sides+i;
    uv[v]=new Vector2(.22f+.38f*Mathf.Repeat(k*.672f+i*.433f+j*.088f,1),.5f);
    if(j==Segments)continue;
    int other=v+((i+1)%Sides)-i;
    faces[write++]=v;faces[write++]=other;faces[write++]=v+Sides;
    faces[write++]=other;faces[write++]=other+Sides;faces[write++]=v+Sides;
   }
   mesh=new Mesh{name="Pestilent drops"};
   mesh.MarkDynamic();mesh.vertices=vertices;mesh.uv=uv;mesh.triangles=faces;
   obj.AddComponent<MeshFilter>().sharedMesh=mesh;
   var r=obj.AddComponent<MeshRenderer>();
   r.renderingLayerMask=HullSurface.VehicleLayers(driver.renderingLayerMask);
   r.receiveShadows=false;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
   slime=new Material(Shader.Find("HDRP/Lit")){name="GUO Corrosive bile"};
   gradient=new Texture2D(4,1,TextureFormat.RGBA32,false,false){name="Bilious greens",wrapMode=TextureWrapMode.Clamp};
   gradient.SetPixel(0,0,new Color(.17f,.39f,.028f,1));gradient.SetPixel(1,0,new Color(.43f,.70f,.035f,1));
   gradient.SetPixel(2,0,new Color(.74f,.91f,.095f,1));gradient.SetPixel(3,0,new Color(.92f,.98f,.37f,1));
   gradient.Apply(false,true);slime.SetTexture("_BaseColorMap",gradient);
   slime.SetColor("_BaseColor",Color.white);
   slime.SetColor("_EmissiveColor",new Color(.055f,.145f,.006f,1));
   slime.SetFloat("_Smoothness",.73f);
   if(slime.HasProperty("_EmissiveExposureWeight"))slime.SetFloat("_EmissiveExposureWeight",0);
   if(!HullSurface.Seal(slime))throw new InvalidOperationException("Bile surface");
   r.sharedMaterial=slime;
  }catch{Dispose();throw;}
 }
 void Glob(Vector3 p,Vector3 axis,float size){
  if(count>=Max||size<.005f)return;
  int k=count++*6;
  var a=Vector3.Cross(axis,Mathf.Abs(axis.y)>Mathf.Abs(axis.z)?Vector3.forward:Vector3.up).normalized*size;
  var b=Vector3.Cross(axis,a).normalized*size;
  vertices[k]=p-axis;vertices[k+1]=p+axis;
  vertices[k+2]=p+a;vertices[k+3]=p+b;vertices[k+4]=p-a;vertices[k+5]=p-b;
 }
 void Spray(Vector3 mouth,Vector3 pivot,V aim,float age){
  var dir=new Vector3(aim.X,0,-aim.Y);
  var side=Vector3.Cross(Vector3.up,dir);
  if(!spitting){
   spitting=true;
   for(int i=0;i<landings.Length;i++){
    float angle=(i-6)*Mathf.PI/36;
    float distance=PlagueRules.Range*distances[i];
    var p=pivot+distance*(dir*Mathf.Cos(angle)+side*Mathf.Sin(angle));
    p.y=BattlefieldUtilExtension.GetFloorHeight(new V(p.x,-p.z))+.22f;landings[i]=p;
   }
  }
  // A contiguous turbulent core, with smaller side streams breaking into spray.
  // Only the presentation depends on the joint positions. Damage uses the simulation cone.
  running=true;
  for(int k=0;k<Strands;k++){
   float flight=.51f+.017f*k, start=.48f+.054f*k, stop=1.95f-.046f*k;
   float tail=Mathf.Clamp01((age-stop)/flight),front=Mathf.Clamp01((age-start)/flight);
   int at=Tails+k*Tube;
   if(front<=tail){Array.Fill(vertices,mouth,at,Tube);continue;}
   Vector3 diff=landings[jets[k]]-mouth;
   float fall=7.2f+1.1f*k;
   for(int j=0;j<=Segments;j++){
    float t=tail+(front-tail)*(j/(float)Segments);
    float s=age-t*flight;
    float bend=Mathf.Sin(s*17+k*2.23f)+.42f*Mathf.Sin(s*32+k*6.4f);
    var center=mouth+diff*t+Vector3.up*(fall*t*(1-t));
    center+=side*(t*bend*(k==0?1.38f:2.57f))+Vector3.up*(.47f*Mathf.Sin(28*s+k)*t*(1-t));
    var axis=diff+Vector3.up*(fall-2*fall*t);
    var rim=Vector3.Cross(axis,side).normalized;
    float width=(k==0?.53f:k<3?.315f:.195f)*(1.01f-.36f*t);
    width*=(1+.28f*Mathf.Sin(s*46+k*13)+.18f*Mathf.Sin(74*s-k*9.6f));
    width*=Mathf.Clamp01(Math.Min(j,Segments-j)*.87f)*Mathf.Clamp01((front-tail)*5);
    for(int i=0;i<Sides;i++){
     float a=i*(2*Mathf.PI/Sides)+.34f*j+.7f*k;
     vertices[at++]=center+(side*Mathf.Cos(a)+rim*Mathf.Sin(a))*width;
    }
   }
  }
  for(int j=0;j<110;j++){
   int ray=(j*7)%13;
   float flight=.4f+.29f*Mathf.Repeat(j*.41421f,1);
   float t=Mathf.Repeat(j*.381966f+age/flight,1);
   float emitted=age-t*flight;
   if(emitted<.53f||emitted>1.97f)continue;
   float extent=.68f+.35f*Mathf.Repeat(j*.73205f,1);
   Vector3 move=landings[ray]-mouth;
   move.x*=extent;move.z*=extent;
   float arc=3+12*Mathf.Repeat(j*.2718f,1);
   var offset=side*(1.7f*Mathf.Sin(j*19.7f+emitted*11))+Vector3.up*(.63f*Mathf.Cos(j*5.37f));
   var p=mouth+move*t+Vector3.up*(arc*t*(1-t))+offset*t;
   var axis=(move+Vector3.up*(arc*(1-2*t))).normalized;
   float w=(.054f+.155f*Mathf.Repeat(j*.6497f,1))*(1.18f-.28f*t);
   Glob(p,axis*w*(j%5==0?4.2f:1.6f),w);
  }
  for(int j=0;j<26;j++){
   int i=j%13;
   float t=Mathf.Repeat(age*2.8f+j*.618f,1);
   if(age<.99f||age>2.38f+t*.36f)continue;
   Glob(landings[i]+Vector3.up*(t*(1-t)*7)+side*(1.65f*Mathf.Sin(j*4.14f)*t),Vector3.up*(.14f+t*.14f),.25f*(1-t));
  }
 }
 void Burst(Vector3 pivot,float age){
  if(age>1.6f)return;
  for(int j=0;j<120;j++){
   float t=(age-.005f*(j%44))/(.7f+.11f*(j%7));
   if(t<0||t>=1)continue;
   float a=j*2.399963f;
   Vector3 d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
   var pos=pivot+d*((.4f+.08f*(j%8))*PlagueRules.Blast*t);
   pos.y+=2.6f*(1-t)+(8+j%9)*t*(1-t);
   Glob(pos,(d+Vector3.up*(.65f-1.7f*t))*(.28f+.095f*(j%4)),(.28f+.045f*(j%3))*(1-t));
  }
 }
 internal void Draw(Vector3 pivot,Vector3 mouth,float clock,Simulation.Pose pose,float death){
  count=0;
  if(death>=0)Burst(pivot,death);
  else{
   for(int i=0;i<12;i++){
    float a=i*2.4f+clock*(.68f+.11f*(i%4));
    float h=Mathf.Repeat(clock*.52f+i*.364f,1);
    Vector3 p=pivot+new Vector3(Mathf.Sin(a)*(3.73f+.45f*Mathf.Cos(a*3)),.12f+2.25f*h,Mathf.Cos(a)*3.6f);
    Glob(p,Vector3.up*(.065f+.048f*h),.078f*Mathf.Sin(h*Mathf.PI));
   }
   if(pose.Clip==15)Spray(mouth,pivot,pose.Direction,pose.Phase*PlagueRules.CastSeconds);
   else spitting=false;
  }
  if(count==0){Hide();return;}
  if(death>=0||pose.Clip!=15)running=false;
  if(!running)Array.Fill(vertices,vertices[0],Tails,Tube*Strands);
  Array.Fill(vertices,vertices[0],count*6,Tails-count*6);
  mesh.vertices=vertices;mesh.RecalculateNormals();mesh.RecalculateBounds();
  if(!obj.activeSelf)obj.SetActive(true);
 }
 internal void Hide(){if(obj!=null&&obj.activeSelf)obj.SetActive(false);spitting=false;}
 public void Dispose(){
  if(obj!=null)U.Destroy(obj);
  if(mesh!=null)U.Destroy(mesh);
  if(slime!=null)U.Destroy(slime);
  if(gradient!=null)U.Destroy(gradient);
 }
}
