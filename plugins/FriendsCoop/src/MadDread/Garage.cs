using UnitStreaming;
namespace MadDread;

static class Garage
{
    static readonly WalkerData data=new("Dread",0x3144444D,48,35,7,241);
    internal static readonly ArtSet Art=new("MadDread",Folder,Info,s=>Msg.LogWarning(s),
        7,21,data.Decode,Install,Release,HullSurface.Seal);
    internal static void Free()=>Art.Free();
    internal static bool Pump()=>Art.Pump();
    internal static readonly string[] Names={"Hull","Left drill","Right drill","Left klaw","Right klaw","Hydraulics","Tunnel mouth"};
    internal static readonly Mesh[] Parts=new Mesh[7];
    internal static readonly Material[] Finish=new Material[7];
    internal static readonly Material[] Enraged=new Material[6];
    internal static Material Rim,Shadow;
    internal static Mesh Ring,Teeth;
 static Mesh Collar(){
  var points=new List<Vector3>();var indices=new List<int>();var uv=new List<Vector2>();
  void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d){
   int i=points.Count;
   points.AddRange(new[]{a,b,c,d});
   uv.AddRange(new[]{new Vector2(.1f,.1f),new Vector2(.3f,.1f),new Vector2(.3f,.3f),new Vector2(.1f,.3f)});
   indices.AddRange(new[]{i,i+1,i+2,i,i+2,i+3});
  }
  for(int n=0;n<24;n++){
   float step=Mathf.PI/12,start=step*n,end=start+step*(n%3==0?.7f:.94f);
   Vector3 P(float angle,float radius,float height)=>new(Mathf.Sin(angle)*radius,height,Mathf.Cos(angle)*radius);
   float h=n%3==0?.085f:.046f;
   var a=P(start,.78f,h);var b=P(start,1.02f,h);var c=P(end,1.02f,h);var d=P(end,.78f,h);
   Quad(a,b,c,d);
   Quad(b,P(start,1.06f,-.14f),P(end,1.06f,-.14f),c);
   Quad(a,d,P(end,.74f,-.11f),P(start,.74f,-.11f));
   Quad(a,P(start,.74f,-.11f),P(start,1.06f,-.14f),b);
   Quad(d,c,P(end,1.06f,-.14f),P(end,.74f,-.11f));
  }
  var mesh=Art.GPU.Keep(new Mesh{name="Welded tunnel plates",vertices=points.ToArray(),uv=uv.ToArray(),triangles=indices.ToArray()});
  mesh.RecalculateNormals();mesh.RecalculateBounds();mesh.RecalculateTangents();return mesh;
 }
    static void TunnelPart(int index){
        if(index==0){
            var v=new Vector3[49];var t=new int[48*3];
            for(int i=0;i<48;i++){
                float a=2*Mathf.PI*i/48;v[i+1]=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
                t[3*i+1]=i+1;t[3*i+2]=1+(i+1)%48;
            }
            Ring=Art.GPU.Keep(new Mesh{name="Tunnel entrance",vertices=v,triangles=t});
            Ring.RecalculateNormals();Ring.RecalculateBounds();
            Rim=Art.GPU.Keep(new Material(Art.GPU.Lit));
            Rim.SetColor("_BaseColor",new Color(.95f,.4f,.035f,1));
            Rim.SetColor("_EmissiveColor",new Color(.2f,.045f,0,1));Art.Seal(Rim,false);
        }else{
            Teeth=Collar();
            Shadow=Art.GPU.Keep(new Material(Art.GPU.Lit));
            Shadow.SetColor("_BaseColor",new Color(.042f,.025f,.013f,1));
            Shadow.SetFloat("_Smoothness",0);Art.Seal(Shadow,false);
        }
    }
    static void Release(){
        Array.Clear(Parts);Array.Clear(Finish);Motion.Clear();
        Array.Clear(Enraged);Rim=Shadow=null;Ring=Teeth=null;
    }
    static void Install(object item){
        switch(item){
            case Skeleton rig: Motion.Load(rig); break;
            case Geometry g: Parts[g.Index]=Art.GPU.Model(g,Motion.Inverse);break;
            case Raster map: Paint(map);break;
            case WalkerData.Accessory a: TunnelPart(a.Index);break;
            default: throw new InvalidDataException("Unexpected art item");
        }
    }
    static void Paint(Raster map){
        int i=map.Index;
        if(map.Layer==0)Finish[i]=Art.GPU.Keep(new Material(Art.GPU.Lit){name="Dread "+Names[i]});
        var mat=Finish[i];
        Art.Paint(mat,map,Names[i],2);
        if(map.Layer!=2)return;
        mat.SetFloat("_NormalScale",.8f);
        mat.SetFloat("_MetallicRemapMin",0);mat.SetFloat("_MetallicRemapMax",.92f);
        mat.SetFloat("_SmoothnessRemapMin",0);mat.SetFloat("_SmoothnessRemapMax",1);
        mat.SetColor("_BaseColor",i==6?new Color(.65f,.46f,.29f,1):Color.white);
        Art.Seal(mat);
        if(i>=Enraged.Length)return;
        var glow=Enraged[i]=Art.GPU.Keep(new Material(mat){name="Rampage "+Names[i]});
        glow.SetTexture("_EmissiveColorMap",glow.GetTexture("_BaseColorMap"));
        glow.SetColor("_EmissiveColor",new Color(.28f,.028f,.002f,1));
        if(glow.HasProperty("_EmissiveExposureWeight"))glow.SetFloat("_EmissiveExposureWeight",0);
        Art.Seal(glow,true,true);
    }
}
