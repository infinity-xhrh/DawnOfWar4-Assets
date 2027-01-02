using UnitStreaming;
using V=System.Numerics.Vector3;
using UV=System.Numerics.Vector2;
namespace UnitFoundry;

// Generated once on the prefetch worker. Spinner lobes and a tapered plasma core
// share one material, one mesh and one draw per flying charge.
internal sealed record Plasma(Geometry Mesh)
{
    internal sealed record Paint;
    internal static Plasma Make()
    {
        const int slices=14,sides=12,parts=4;
        var g=new Geometry((slices+1)*(sides+1)*parts,0,"Mega Blast");
        var faces=g.Faces[0]=new int[slices*sides*parts*6];
        int n=0,k=0;
        for(int part=0;part<parts;part++)for(int row=0;row<=slices;row++)
        {
            float t=row/(float)slices;
            float ring=MathF.Sin(MathF.PI*t);
            float angle=(part-1)*2*MathF.PI/3+t*5;
            float r=part==0?.46f*ring*(.42f+t):.058f*ring;
            float d=part==0?0:.56f*ring;
            float z=part==0?3.3f*t-2.4f:4*t-3.45f;
            V axis=new(MathF.Cos(angle)*d,MathF.Sin(angle)*d,z);
            for(int j=0;j<=sides;j++)
            {
                float a=2*MathF.PI*j/sides;
                var radial=new V(MathF.Cos(a),MathF.Sin(a),0);
                var normal=V.Normalize(radial+new V(0,0,(t-.5f)*.8f));
                g.Vertex(n,axis+radial*r,normal,new UV(j/(float)sides,t));
                if(row<slices&&j<sides)
                {
                    int m=n+sides+1;
                    faces[k++]=n;faces[k++]=n+1;faces[k++]=m;
                    faces[k++]=m;faces[k++]=n+1;faces[k++]=m+1;
                }
                n++;
            }
        }
        return new Plasma(g);
    }
}
