using static UnitStreaming.Source;
namespace UnitStreaming;

internal static class VaultData
{
    internal static void Decode(Source src)
    {
        using var r=src.Gzip("Solemnace.mesh");
        Check(src.Name(r,4)=="SOL4" && r.ReadInt32()==18 && r.ReadInt32()==3,"Solemnace header");
        var paint=new byte[256*256*4];var mask=new byte[paint.Length];
        var rng=new System.Random(124); // Original wear pattern, visual only.
        for(int i=0;i<15;i++)
        {
            var rgb=new[]{Scalar(r),Scalar(r),Scalar(r)};
            float m=Scalar(r),rough=Scalar(r);
            for(int j=0;j<4096;j++)
            {
                int offset=(64*(i%4)+j%64+256*(64*(i/4)+j/64))*4;
                float wear=(float)rng.NextDouble()-.5f;
                float cavity=.36f+.64f*(j/64)/63f;
                for(int c=0;c<3;c++)paint[offset+c]=(byte)Math.Clamp(255*MathF.Pow(rgb[c],1f/2.2f)*cavity*(1+.158f*wear),0,255);
                paint[offset+3]=255;mask[offset]=(byte)(m*210);mask[offset+1]=(byte)(255*cavity);
                mask[offset+3]=(byte)((.89f-rough+wear*.12f)*255);
            }
        }
        src.Post(new Raster(0,0,256,256,Pixels.Colour,paint,false));
        src.Post(new Raster(0,1,256,256,Pixels.Linear,mask,false));
        var names=new string[18];var pivots=new System.Numerics.Vector3[18];
        for(int i=0;i<18;i++){names[i]=src.Name(r,16);pivots[i]=Point(r);}
        Check(names.Distinct().Count()==18,"Duplicate Solemnace part");
        for(int level=0;level<3;level++)for(int i=0;i<18;i++)
        {
            int n=r.ReadInt32(),count=r.ReadInt32();
            var part=new Geometry(n,i,names[i],2,pivot:pivots[i],level:level);
            part.ReadVertices(src,r);part.ReadFaces(src,r,count,max:600000);
            part.SplitLight(11,12);
            src.Post(part);
        }
        End(r);
    }
}
