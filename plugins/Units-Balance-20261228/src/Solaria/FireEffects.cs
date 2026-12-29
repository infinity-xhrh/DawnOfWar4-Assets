using Assets.Code.BattleUtil;
using V=Vectrics.Vector2D;
namespace Solaria;

// Sparse, purely visual tracers and burning fragments. All vertices belong to
// one dynamic mesh with no collider, no shadow casting and no gameplay tags.
sealed class FireEffects:IDisposable {
    const int Count=58;
    readonly Vector3[] vertices=new Vector3[Count*6],ground=new Vector3[48];
    readonly Mesh mesh;
    readonly Material metal;
    readonly GameObject obj;
    int n;
    V center;
    bool loaded;
    internal FireEffects(Renderer driver){
        obj=new GameObject("Ironstorm embers"){layer=driver.gameObject.layer};
        obj.SetActive(false);
        try{
            int[] triangles=new int[Count*24];
            for(int i=0;i<Count;i++)for(int j=0;j<4;j++){
                int ix=i*24+6*j,v=6*i,b=v+2+j,c=v+2+(j+1)%4;
                triangles[ix]=v;triangles[ix+1]=b;triangles[ix+2]=c;
                triangles[ix+3]=v+1;triangles[ix+4]=c;triangles[ix+5]=b;
            }
            mesh=new Mesh{name="Solaria luminous fragments"};
            mesh.MarkDynamic();mesh.vertices=vertices;mesh.triangles=triangles;
            obj.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=obj.AddComponent<MeshRenderer>();
            r.renderingLayerMask=HullSurface.VehicleLayers(driver.renderingLayerMask);
            r.receiveShadows=false;
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            metal=new Material(Shader.Find("HDRP/Lit")){name="Ironstorm tracer"};
            metal.SetColor("_BaseColor",new Color(1,.41f,.04f,1));
            metal.SetColor("_EmissiveColor",new Color(5.2f,1.17f,.065f,1));
            if(metal.HasProperty("_EmissiveExposureWeight"))metal.SetFloat("_EmissiveExposureWeight",0);
            HullSurface.Seal(metal);r.sharedMaterial=metal;
        }catch{Dispose();throw;}
    }
    void Spark(Vector3 p,Vector3 d,float radius){
        int v=n++*6;
        Vector3 a=Vector3.Cross(d,Mathf.Abs(d.y)>Mathf.Abs(d.z)?Vector3.forward:Vector3.up).normalized*radius;
        Vector3 b=Vector3.Cross(d,a).normalized*radius;
        Vector3 mid=p+d*.34f;
        vertices[v]=p;vertices[v+1]=p+d;
        vertices[v+2]=mid+a;vertices[v+3]=mid+b;vertices[v+4]=mid-a;vertices[v+5]=mid-b;
    }
    internal void Tracers(Transform muzzle,float age){
        var dir=muzzle.forward;
        var start=muzzle.TransformPoint(new Vector3(0,-.025f,2.916f));
        for(int j=0;j<4;j++){
            float distance=Mathf.Repeat(age*125+8*j,32);
            Spark(start+dir*distance,dir*(2.2f+j*.35f),.054f);
        }
        Spark(start,dir*(.85f+.27f*Mathf.Sin(age*106)),.19f);
    }
    internal void Burn(V point,float age){
        if(!loaded||point.X!=center.X||point.Y!=center.Y){
            for(int i=0;i<ground.Length;i++){
                float angle=2.4f*i,r=6.8f*Mathf.Sqrt((i+.4f)/ground.Length);
                var p=new V(point.X+Mathf.Cos(angle)*r,point.Y+Mathf.Sin(angle)*r);
                ground[i]=new Vector3(p.X,BattlefieldUtilExtension.GetFloorHeight(p)+.06f,-p.Y);
            }
            loaded=true;center=point;
        }
        float fade=Mathf.Clamp01(Math.Min(age*4,(5-age)*2));
        for(int i=0;i<ground.Length;i++){
            float t=Mathf.Repeat(age*(1.15f+.21f*(i%4))+.317f*i,1);
            float h=(1-t)*fade;
            Vector3 p=ground[i]+new Vector3(.33f*t,t*t*(1.2f+i%3),.24f*t);
            Spark(p,new Vector3(.17f,.25f+h*(.6f+.1f*(i%7)),.018f),h*.24f);
        }
    }
    internal void Draw(){
        if(n==0){Hide();return;}
        Array.Fill(vertices,vertices[0],n*6,vertices.Length-n*6);
        mesh.vertices=vertices;mesh.RecalculateNormals();mesh.RecalculateBounds();
        obj.SetActive(true);n=0;
    }
    internal void Hide(){if(obj!=null&&obj.activeSelf)obj.SetActive(false);n=0;}
    public void Dispose(){
        if(obj!=null)U.Destroy(obj);
        if(metal!=null)U.Destroy(metal);
        if(mesh!=null)U.Destroy(mesh);
    }
}
