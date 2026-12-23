using UnityEngine;

namespace UnitFoundry;
internal sealed class ShieldRim
{
    readonly MeshFilter filter;
    readonly Mesh saved;
    readonly Mesh rim;

    // A strip at the boundary of the gameplay sphere. No triangle anywhere
    // near the top or center, even when the original shader ignores its flags.
    internal static Mesh Generate(Vector3 center,Quaternion localBasis,float radius)
    {
        const int sides=144,rows=12;
        const int stride=sides+1;
        var p=new Vector3[stride*(rows+1)];
        var n=new Vector3[p.Length];
        var uv=new Vector2[p.Length];
        var colors=new Color[p.Length];
        var tri=new int[rows*sides*6];
        int t=0;
        for(int row=0;row<=rows;row++){
            float h=-.18f+.398f*row/rows;
            float r=MathF.Sqrt(1-h*h);
            for(int i=0;i<=sides;i++){
                float u=i/(float)sides;
                float angle=u*2*MathF.PI;
                var v=localBasis*new Vector3(r*MathF.Cos(angle),h,r*MathF.Sin(angle));
                int index=row*stride+i;
                p[index]=center+radius*v;
                n[index]=v;
                uv[index]=new Vector2(u,.5f+MathF.Asin(h)/MathF.PI);
                colors[index]=new Color(1,1,1,Math.Clamp((rows-row)/3f,0f,1f));
                if(i>=sides || row>=rows)continue;
                tri[t++]=index;tri[t++]=index+stride;tri[t++]=index+1;
                tri[t++]=index+1;tri[t++]=index+stride;tri[t++]=index+stride+1;
            }
        }
        var mesh=new Mesh{name="Red Mork | outer shield band"};
        mesh.vertices=p;mesh.normals=n;mesh.uv=uv;mesh.colors=colors;mesh.triangles=tri;
        mesh.RecalculateTangents();mesh.RecalculateBounds();mesh.UploadMeshData(true);
        return mesh;
    }
    internal ShieldRim(MeshFilter target)
    {
        filter=target;
        saved=target.sharedMesh;
        var bounds=saved.bounds;
        var r=Math.Max(bounds.extents.x,Math.Max(bounds.extents.z,bounds.extents.y));
        if(!(r>0))throw new InvalidOperationException("Shield shape had zero radius");
        var basis=Quaternion.Inverse(filter.transform.rotation);
        rim=Generate(bounds.center,basis,r);
        filter.sharedMesh=rim;
        Plugin.Msg.LogInfo($"Rim installed on {filter.name}: old {saved.name} {bounds}, new {rim.bounds}, scale {filter.transform.lossyScale}");
    }
    internal void Return()
    {
        if(filter!=null && filter.sharedMesh==rim)filter.sharedMesh=saved;
        if(rim!=null)UnityEngine.Object.Destroy(rim);
    }
}

