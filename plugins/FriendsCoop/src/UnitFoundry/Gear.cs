using V=System.Numerics.Vector3;
using UnitStreaming;
namespace UnitFoundry;

// Low-poly toothed salvage ring. The renderer is allocated only for a visible,
// nearby wreck when one of the player's selected Morkanauts needs a charge.
internal sealed record Gear(Geometry Mesh)
{
    internal sealed record Paint;
    internal static Gear Make()
    {
        const int steps=48;
        var g=new Geometry(steps*16,0,"Scrap charge");
        g.Faces[0]=new int[24*steps];
        int v=0,k=0;
        void Quad(V a,V b,V c,V d)
        {
            var normal=V.Normalize(V.Cross(b-a,c-a));
            g.Vertex(v,a,normal,new(0,0));g.Vertex(v+1,b,normal,new(1,0));
            g.Vertex(v+2,c,normal,new(1,1));g.Vertex(v+3,d,normal,new(0,1));
            var f=g.Faces[0];
            f[k++]=v;f[k++]=v+1;f[k++]=v+2;f[k++]=v;f[k++]=v+2;f[k++]=v+3;v+=4;
        }
        static V Point(int step,bool outside)
        {
            float r=outside?(step%6 is 1 or 2 or 3?1.7f:1.3f):1.04f;
            float a=step*MathF.PI*2/steps;
            return r*new V(MathF.Cos(a),0,MathF.Sin(a));
        }
        var h=V.UnitY*.15f;
        for(int i=0;i<steps;i++)
        {
            var a=Point(i,true);var b=Point(i+1,true);
            var c=Point(i+1,false);var d=Point(i,false);
            Quad(d+h,c+h,b+h,a+h);Quad(a,b,c,d);
            Quad(a,a+h,b+h,b);Quad(c,c+h,d+h,d);
        }
        return new(g);
    }
}
