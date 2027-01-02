namespace PlagueMarines;

// Cosmetic only. Each locally visible death produces one short burst. It never
// polls the combat state, creates a collider or leaves a decal in the world.
sealed class Spores:IDisposable
{
    const int Count=93;
    readonly GameObject display;
    readonly Mesh mesh;
    readonly Material resin;
    readonly Texture2D tones;
    readonly Vector3[] points=new Vector3[Count*6];
    readonly Vector3[] drift=new Vector3[Count];
    readonly Vector3 source;
    internal readonly int Owner;
    float age;
    internal Spores(int layer,uint mask,int entity,int owner,Vector3 origin)
    {
        Owner=owner;
        display=new GameObject("Buboes | transient spores"){layer=layer};
        display.SetActive(false);source=origin;
        display.transform.position=source;
        try{
            var indices=new int[Count*24];
            var uv=new Vector2[points.Length];
            for(int i=0;i<Count;i++){
                float angle=i*2.3999632f+(entity%43)*.14612f;
                drift[i]=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                int v=i*6;
                float tone=.09f+.82f*Mathf.Repeat(i*.734215f,1);
                for(int j=0;j<6;j++)uv[v+j]=new Vector2(tone,.5f);
                for(int j=0;j<4;j++){
                    int k=i*24+j*6,a=v+j+2,b=v+(j+1)%4+2;
                    indices[k]=v;indices[k+1]=b;indices[k+2]=a;
                    indices[k+3]=v+1;indices[k+4]=a;indices[k+5]=b;
                }
            }
            mesh=new Mesh{name="Plague Marine | ichor"};
            mesh.MarkDynamic();mesh.vertices=points;mesh.uv=uv;mesh.triangles=indices;
            display.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=display.AddComponent<MeshRenderer>();
            r.renderingLayerMask=HullSurface.VehicleLayers(mask);
            r.receiveShadows=false;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            tones=new Texture2D(4,1,TextureFormat.RGBA32,false,false){wrapMode=TextureWrapMode.Clamp,name="Spore colours"};
            tones.SetPixel(0,0,new Color(.12f,.28f,.01f,1));
            tones.SetPixel(1,0,new Color(.39f,.61f,.04f,1));
            tones.SetPixel(2,0,new Color(.68f,.86f,.045f,1));
            tones.SetPixel(3,0,new Color(.91f,.99f,.34f,1));
            tones.Apply(false,true);
            resin=new Material(Shader.Find("HDRP/Lit")){name="Plague Marine | spores"};
            resin.SetTexture("_BaseColorMap",tones);
            resin.SetColor("_BaseColor",Color.white);
            resin.SetColor("_EmissiveColor",new Color(.08f,.21f,.01f,1));
            resin.SetFloat("_Smoothness",.65f);
            if(!HullSurface.Seal(resin))throw new InvalidDataException("Spore material");
            r.sharedMaterial=resin;
        }catch{Dispose();throw;}
    }
    internal bool Update()
    {
        age+=Math.Clamp(Time.deltaTime,0,.075f);
        if(display==null||mesh==null||age>1.32f)return false;
        for(int i=0;i<Count;i++){
            float life=.57f+.084f*(i%8);
            float t=(age-.009f*(i%15))/life;
            int j=i*6;
            if(t<0||t>=1){Array.Fill(points,Vector3.zero,j,6);continue;}
            float r=PlagueRules.CloudRadius*(.25f+.72f*Mathf.Repeat(i*.288675f,1));
            float h=1.84f+.07f*(i%6),g=4.905f*life*life;
            var dir=drift[i];
            var p=dir*(r*t)+Vector3.up*((1-t)*(h+g*t)+.09f);
            var tangent=(dir*r+Vector3.up*(g*(1-2*t)-h)).normalized;
            float radius=(.052f+.018f*(i%6))*(1-t*t);
            var a=Vector3.Cross(dir,Vector3.up)*radius;
            var b=Vector3.Cross(tangent,a);
            var axis=tangent*(radius*(i%4==0?2.55f:1.33f));
            points[j]=p-axis;points[j+1]=p+axis;
            points[j+2]=p+a;points[j+3]=p+b;points[j+4]=p-a;points[j+5]=p-b;
        }
        mesh.vertices=points;mesh.RecalculateBounds();mesh.RecalculateNormals();
        if(!display.activeSelf)display.SetActive(true);
        return true;
    }
    public void Dispose(){
        if(display!=null){display.SetActive(false);U.Destroy(display);}
        if(mesh!=null)U.Destroy(mesh);
        if(resin!=null)U.Destroy(resin);
        if(tones!=null)U.Destroy(tones);
    }
}
