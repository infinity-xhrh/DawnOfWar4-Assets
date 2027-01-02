using Assets.Code.BattleUtil;
using V=Vectrics.Vector2D;
namespace Bloodthirster;

// DOW3 RGM markers are local to the animation joints. A single private mesh
// carries the eyes, sparks and attack trails. No lights or scene-wide changes.
sealed class Inferno:IDisposable
{
    const int Capacity=116;
    readonly Vector3[] verts=new Vector3[Capacity*6];
    readonly Transform[] bones;
    readonly Transform body;
    readonly Mesh mesh;
    readonly Material ember;
    readonly MeshRenderer renderer;
    readonly GameObject obj;
    readonly RelicMesh.Marker eyeL,eyeR,palmL,palmR,tail;
    readonly RelicMesh.Marker[] mane;
    int count,quality,shot=-1,lastClip;
    Vector3 release;
    bool launched;
    internal Inferno(Renderer driver,Transform body,Transform[] bones)
    {
        this.body=body;this.bones=bones;
        var m=Garage.Marks;
        eyeL=m["fx_eye_l"];eyeR=m["fx_eye_r"];palmL=m["fx_palm_l"];palmR=m["fx_palm_r"];tail=m["fx_tail_end"];
        mane=Enumerable.Range(1,9).Select(i=>m["fx_mane_0"+i]).ToArray();
        obj=new GameObject("Bloodthirster | fire"){layer=driver.gameObject.layer};
        obj.transform.SetParent(body,false);
        try
        {
            mesh=new Mesh{name="Bloodthirster | ember trails"};mesh.MarkDynamic();
            var indices=new int[24*Capacity];
            for(int i=0;i<Capacity;i++)for(int k=0;k<4;k++)
            {
                int ix=i*24+k*6,a=6*i,b=a+2+k,c=a+2+(k+1)%4;
                indices[ix]=a;indices[ix+1]=b;indices[ix+2]=c;
                indices[ix+3]=a+1;indices[ix+4]=c;indices[ix+5]=b;
            }
            mesh.vertices=verts;mesh.triangles=indices;
            obj.AddComponent<MeshFilter>().sharedMesh=mesh;
            renderer=obj.AddComponent<MeshRenderer>();
            renderer.renderingLayerMask=HullSurface.VehicleLayers(driver.renderingLayerMask);
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            ember=new Material(Shader.Find("HDRP/Lit")){name="Bloodthirster | molten core"};
            ember.SetColor("_BaseColor",new Color(1,.13f,.008f,1));
            ember.SetColor("_EmissiveColor",new Color(5.8f,.62f,.023f,1));
            if(ember.HasProperty("_EmissiveExposureWeight"))ember.SetFloat("_EmissiveExposureWeight",0);
            if(!HullSurface.Seal(ember))throw new InvalidOperationException("Ember material");
            renderer.sharedMaterial=ember;quality=QualitySettings.GetQualityLevel();
        }
        catch{Dispose();throw;}
    }
    Vector3 Point(RelicMesh.Marker m)
    {
        var q=m.Offset;
        return body.InverseTransformPoint(bones[m.Bone].TransformPoint(new Vector3(q.X,q.Y,q.Z)));
    }
    Vector3 Local(V p)=>body.InverseTransformPoint(new Vector3(p.X,BattlefieldUtilExtension.GetFloorHeight(p)+.25f,-p.Y));
    void Spark(Vector3 from,Vector3 d,float r)
    {
        if(r<.001f||count==Capacity)return;
        int j=6*count++;
        Vector3 axis=Math.Abs(d.y)>Math.Abs(d.z)?Vector3.forward:Vector3.up;
        Vector3 a=Vector3.Cross(d,axis).normalized*r,b=Vector3.Cross(d,a).normalized*r;
        var mid=from+.42f*d;
        verts[j]=from;verts[j+1]=from+d;verts[j+2]=mid+a;verts[j+3]=mid+b;verts[j+4]=mid-a;verts[j+5]=mid-b;
    }
    void Glow(Vector3 p,float r,float time,int steps)
    {
        Spark(p-Vector3.up*r,Vector3.up*(2.2f*r),r);
        for(int i=0;i<steps;i++)
        {
            float angle=i*2.4f+time*3,age=Mathf.Repeat(i*.317f+time*2,1);
            var side=new Vector3(Mathf.Cos(angle),.3f*Mathf.Sin(angle*2),Mathf.Sin(angle));
            Spark(p+side*(r*(.6f+age)),(Vector3.up+side*.25f)*((.4f+age)*r),r*.23f*(1-age));
        }
    }
    void Volley(Simulation.Pose p,float time)
    {
        for(int i=0;i<3;i++)
        {
            float phase=(p.T*199-Rules.ReleaseFrame(i))/13;
            if(phase< -1.55f||phase>=1)continue;
            var palm=Point(i==1?palmL:palmR);
            if(shot!=i){shot=i;launched=false;}
            if(phase<0){Glow(palm,.94f*Mathf.Clamp01(phase/1.55f+1),time,13);continue;}
            if(!launched){release=body.TransformPoint(palm);launched=true;}
            var start=body.InverseTransformPoint(release);
            var end=Local(p.Target);
            var ball=Vector3.Lerp(start,end,phase)+Vector3.up*(5*phase*(1-phase));
            Glow(ball,1.1f,time,13);
            var back=(start-end).normalized;
            for(int j=0;j<9;j++)
            {
                float a=Mathf.Repeat(j*.475f+time*3,1);
                var off=new Vector3(Mathf.Cos(j*2.4f),Mathf.Sin(j*2.4f),0)*.6f;
                Spark(ball+back*(a*3)+off,back*(1+a),.28f*(1-a));
            }
        }
    }
    internal void Frame(Simulation.Pose p,float time)
    {
        if(mesh==null||ember==null||renderer==null)return;
        int level=QualitySettings.GetQualityLevel();
        if(quality!=level||ember.renderQueue!=2225||!ember.IsKeywordEnabled("_DISABLE_DECALS"))
        {
            if(!HullSurface.Seal(ember))throw new InvalidDataException("Ember reset");
            quality=level;
        }
        count=0;
        if(lastClip!=p.Clip){shot=-1;lastClip=p.Clip;}
        float life=p.Dead?Mathf.Clamp01(1-p.T*1.8f):1;
        float eye=(.118f+.013f*Mathf.Sin(8*time))*life;
        Glow(Point(eyeL),eye,time,0);Glow(Point(eyeR),eye,time,0);
        for(int k=0;k<mane.Length;k++)
        {
            var origin=Point(mane[k]);
            for(int j=0;j<2;j++)
            {
                float t=Mathf.Repeat(time*(1.3f+.1f*(k%3))+k*.29f+j*.5f,1);
                var d=new Vector3(.33f*Mathf.Sin(5*time+k),1,-.72f);
                Spark(origin+d*(t*1.9f),d*(.17f+.26f*t),life*(1-t)*.079f);
            }
        }
        if(p.Clip==41)Volley(p,time);
        if(p.Clip is 18 or 19 or 26 or 27)
        {
            var a=p.Clip==18?palmR:p.Clip==19?palmL:tail;
            float phase=p.T*(p.Clip>=26?120:90)-Rules.HitFrame(p.Clip);
            if(phase>-18&&phase<11)Glow(Point(a),Mathf.Clamp01(Math.Min((phase+18)/12,(11-phase)/10))*.82f,time,12);
        }
        if(p.Event!=0&&p.Flash<1)
        {
            float radius=(p.Event==1?Rules.LandingRadius:p.Event==2?Rules.FireRadius:Rules.TailReach)/Motion.Scale;
            float t=p.Flash;
            var at=Local(p.Target);
            for(int i=0;i<52;i++)
            {
                float a=i*2.4f;
                var dir=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                var pos=at+dir*(radius*(1-(1-t)*(1-t))*(1-(i%7)*.048f));
                pos.y+=t*(1-t)*(i%6);
                Spark(pos,(dir*.53f+Vector3.up*(.62f+(i%7)*.33f))*(1-t),.17f*(1-t));
            }
        }
        Array.Fill(verts,Vector3.zero,count*6,verts.Length-count*6);
        mesh.vertices=verts;mesh.RecalculateBounds();mesh.RecalculateNormals();
    }
    public void Dispose()
    {
        if(obj!=null)U.Destroy(obj);
        if(ember!=null)U.Destroy(ember);
        if(mesh!=null)U.Destroy(mesh);
    }
}
