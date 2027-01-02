using UnityEngine.Rendering;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
namespace NurgleReserve;

// Private meshes and a single world-space batch for the original WH3 flipbooks.
// Quads only carry vapour and droplets. The projectile itself is always a 3D mesh.
internal sealed class PlagueArt:IDisposable {
    internal const int Shots=8, Bursts=10;
    const int Pool=Shots*2+Bursts, Capacity=256;
    readonly Material[] materials=new Material[3];
    readonly Texture2D[] maps=new Texture2D[3];
    readonly Mesh[] shapes=new Mesh[19];
    readonly GameObject[] objects=new GameObject[Pool+1];
    readonly MeshFilter[] filters=new MeshFilter[Pool+1];
    readonly MeshRenderer[] renderers=new MeshRenderer[Pool+1];
    readonly int[] applied=new int[Pool+1];
    readonly Il2CppStructArray<Vector3> vertices=new(Capacity*4);
    readonly Il2CppStructArray<Vector2> uv=new(Capacity*4);
    readonly Vector3[] p=new Vector3[Capacity*4];
    readonly Vector2[] t=new Vector2[Capacity*4];
    Mesh cloud;
    int warmed,written,prior;
    Vector3 right,up,forward;
    internal bool Complete {get;private set;}
    internal bool Warmed=>Complete&&warmed==objects.Length;
    internal bool Lost=>Warmed&&(maps[0]==null||maps[1]==null||maps[2]==null||materials[0]==null||materials[1]==null||materials[2]==null||shapes[0]==null||cloud==null);
    Material Surface(int slot){
        bool particles=slot==2;
        // The shipped HDRP/Unlit variant forces opaque output on this build.
        // Use an alpha-blended pass on the same world-space, depth-tested mesh.
        Shader shader=Shader.Find(particles?"UI/Default":"HDRP/Lit");
        if(particles&&(shader==null||!shader.isSupported))shader=Shader.Find("Sprites/Default");
        if(particles&&(shader==null||!shader.isSupported))shader=Shader.Find("Unlit/Transparent");
        if(shader==null||!shader.isSupported)throw new InvalidOperationException("Projectile shader");
        var m=materials[slot]=new Material(shader){name="NRV "+(slot==0?"Infested Nurgling":slot==1?"Nurgle Bile":"WH3 mist"),hideFlags=HideFlags.DontUnloadUnusedAsset};
        if(!particles){
            m.SetTexture("_BaseColorMap",maps[slot]);m.SetColor("_BaseColor",new Color(1.18f,1.21f,1.07f,1));
            m.SetFloat("_Smoothness",slot==1?.82f:.41f);
            m.SetColor("_EmissiveColor",slot==1?new Color(.086f,.225f,.008f,1):new Color(.028f,.044f,.002f,1));
            if(m.HasFloat("_EmissiveExposureWeight"))m.SetFloat("_EmissiveExposureWeight",0);
            if(!HullSurface.Seal(m))throw new InvalidOperationException("Projectile surface");
        }else{
            if(!m.HasProperty("_MainTex"))throw new InvalidOperationException("No spray texture input");
            m.SetTexture("_MainTex",maps[2]);
            if(m.HasProperty("_Color"))m.SetColor("_Color",Color.white);
            if(m.HasProperty("_UseUIAlphaClip"))m.SetFloat("_UseUIAlphaClip",0);
            m.SetOverrideTag("RenderType","Transparent");
            m.renderQueue=3001;
            if(m.renderQueue!=3001)throw new InvalidOperationException("Spray queue");
        }
        return m;
    }
    internal void Receive(object item){
        if(item is FxMap pixels){
            int id=pixels.Slot;
            var tex=maps[id]=new Texture2D(pixels.Width,pixels.Height,TextureFormat.RGBA32,false,false){
                name="NRV ordnance "+id,hideFlags=HideFlags.DontUnloadUnusedAsset,filterMode=FilterMode.Bilinear,
                wrapMode=id==2?TextureWrapMode.Clamp:TextureWrapMode.Repeat};
            Materials.UploadPixels(tex,pixels.Rgba);return;
        }
        if(item is FxShape model){
            float[] src=model.Points;int n=src.Length/8;
            var pos=new Vector3[n];var normals=new Vector3[n];var coords=new Vector2[n];
            for(int i=0;i<n;i++){
                int j=8*i;
                pos[i]=new(src[j],src[j+1],src[j+2]);normals[i]=new(src[j+3],src[j+4],src[j+5]);coords[i]=new(src[j+6],src[j+7]);
            }
            var shape=shapes[model.Slot]=new Mesh{name="NRV projectile "+model.Slot,hideFlags=HideFlags.DontUnloadUnusedAsset};
            shape.vertices=pos;shape.normals=normals;shape.uv=coords;
            shape.triangles=Array.ConvertAll(model.Faces,f=>(int)f);
            shape.RecalculateBounds();shape.UploadMeshData(true);return;
        }
        if(item is not NurgleReserve.Complete||maps.Any(x=>x==null)||shapes.Any(x=>x==null))throw new InvalidDataException("Effect package");
        Complete=true;
    }
    internal void Warm(){
        if(warmed==0)Array.Fill(applied,-1);
        for(int i=0;i<3;i++)if(materials[i]==null){Surface(i);return;}
        int at=warmed;
        var go=objects[at]=new GameObject("NRV effect "+at){hideFlags=HideFlags.HideAndDontSave};
        go.SetActive(false);
        var f=filters[at]=go.AddComponent<MeshFilter>();
        var r=renderers[at]=go.AddComponent<MeshRenderer>();
        r.receiveShadows=false;r.shadowCastingMode=ShadowCastingMode.Off;
        r.renderingLayerMask=HullSurface.VehicleLayers(r.renderingLayerMask);
        r.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
        if(at==Pool){
            cloud=new Mesh{name="NRV spray",hideFlags=HideFlags.DontUnloadUnusedAsset};
            cloud.MarkDynamic();cloud.vertices=vertices;cloud.uv=uv;
            cloud.colors32=Enumerable.Repeat(new Color32(255,255,255,255),Capacity*4).ToArray();
            int[] tri=new int[Capacity*6];
            for(int i=0;i<Capacity;i++){
                int j=i*6,v=i*4;
                tri[j]=v;tri[j+1]=v+2;tri[j+2]=v+1;tri[j+3]=v;tri[j+4]=v+3;tri[j+5]=v+2;
            }
            cloud.triangles=tri;cloud.bounds=new Bounds(Vector3.zero,Vector3.one*4096);
            f.sharedMesh=cloud;r.sharedMaterial=materials[2];
            Info("Projectile art ready, 17 Nurgling poses, 2 liquid meshes, 8 flipbooks. "+materials[2].shader.name);
        }else{
            f.sharedMesh=shapes[0];r.sharedMaterial=materials[1];
        }
        warmed++;
    }
    void Place(int i,int shape,int layer,Vector3 center,Quaternion facing,Vector3 scale){
        var go=objects[i];
        if(applied[i]!=shape){
            filters[i].sharedMesh=shapes[shape];
            int old=applied[i];
            if(old<0||(shape>=2)!=(old>=2))renderers[i].sharedMaterial=materials[shape>=2?0:1];
            applied[i]=shape;
        }
        if(!go.activeSelf){go.layer=layer;go.SetActive(true);}
        go.transform.SetPositionAndRotation(center,facing);go.transform.localScale=scale;
    }
    void Hide(int i){if(objects[i]!=null&&objects[i].activeSelf)objects[i].SetActive(false);}
    internal void Stop(int i){Hide(i);Hide(i+Shots);}
    internal void StopBurst(int i)=>Hide(i+Shots*2);
    internal void DrawMissile(int i,bool nug,int layer,Vector3 pos,Vector3 dir,float age,float frac){
        Quaternion forward=Quaternion.LookRotation(dir.sqrMagnitude>.0001f?dir.normalized:Vector3.forward,Vector3.up);
        if(nug){
            int pose=Math.Clamp((int)(16*frac+.5f),0,16);
            Place(i,2+pose,layer,pos,forward*Quaternion.Euler(0,age*142,age*55),Vector3.one*2.87f);
            Hide(i+Shots);
        }else{
            // The original "puke_projectile" is a splash mesh around a dense
            // droplet. Align both with flight, using independent roll speeds.
            // The broad end is at local -Y in nurgle_pus_mesh. Put that
            // end forward and leave the tapered end inside the trailing spray.
            var look=forward*Quaternion.Euler(-90,0,0);
            float s=.97f+.08f*Mathf.Sin(age*32);
            Place(i,0,layer,pos,look*Quaternion.Euler(0,age*228,0),new Vector3(s*2.62f,2.32f,s*2.62f));
            Place(i+Shots,1,layer,pos-dir.normalized*.09f,look*Quaternion.Euler(0,-age*282,0),new Vector3(s*1.83f,2.85f,s*1.83f));
        }
    }
    internal void Splash(int i,int layer,Vector3 pos,float w,float h,float spin){
        Place(i+Shots*2,1,layer,pos,Quaternion.Euler(0,spin,0),new(w,h,w));
    }
    internal void Begin(Camera camera,int layer){
        written=0;
        var cam=camera.transform;right=cam.right;up=cam.up;forward=cam.forward;
        if(!objects[Pool].activeSelf)objects[Pool].layer=layer;
    }
    internal void Quad(int row,Vector3 pos,float age,float width,float height,float angle=0,float tilt=0){
        if(written==Capacity||age>=1||age<0||width<.008f)return;
        int at=written++*4;
        float s=Mathf.Sin(angle),c=Mathf.Cos(angle);
        var a=(right*c+up*s)*(.5f*width);
        var b=(up*c-right*s+forward*tilt)*(.5f*height);
        p[at]=pos-a-b;p[at+1]=pos+a-b;p[at+2]=pos+a+b;p[at+3]=pos-a+b;
        int col=Mathf.Clamp((int)(age*16),0,15);
        float left=(col+.015f)/16,rt=(col+.985f)/16,top=(row+.015f)/8,bot=(row+.985f)/8;
        t[at]=new(left,bot);t[at+1]=new(rt,bot);t[at+2]=new(rt,top);t[at+3]=new(left,top);
    }
    internal void End(){
        if(written==0){Hide(Pool);return;}
        if(prior>written)Array.Clear(p,written*4,(prior-written)*4);
        p.AsSpan().CopyTo(vertices.AsSpan());t.AsSpan().CopyTo(uv.AsSpan());
        cloud.vertices=vertices;cloud.uv=uv;
        cloud.bounds=new Bounds(Vector3.zero,Vector3.one*4096);
        prior=written;
        if(!objects[Pool].activeSelf)objects[Pool].SetActive(true);
    }
    internal void Empty(){if(prior==0)return;Hide(Pool);Array.Clear(p,0,prior*4);prior=0;}
    public void Dispose(){
        foreach(var go in objects)if(go!=null){go.SetActive(false);U.Destroy(go);}
        if(cloud!=null)U.Destroy(cloud);
        foreach(var mesh in shapes)if(mesh!=null)U.Destroy(mesh);
        foreach(var mat in materials)if(mat!=null)U.Destroy(mat);
        foreach(var tex in maps)if(tex!=null)U.Destroy(tex);
    }
}
