using static UnitStreaming.Source;
namespace UnitStreaming;

internal sealed record CartData(int Tier)
{
    internal sealed record Glow;
    internal void Decode(Source src)
    {
        Check(Tier is >=0 and <=2,"Mek paint quality");
        using(var paint=src.Gzip("Enamel.tex"))
        {
            Check(src.Name(paint,4)=="MKT1","Paint version");
            for(int k=0;k<2;k++)
            {
                int n=paint.ReadInt32();
                Check(n==(2048>>k),"Paint resolution");
                var bytes=src.Block(paint,4*n*n);
                for(int j=0;j<2-Tier;j++)
                {
                    int t=0;
                    for(int y=0;y<n;y+=2)
                    {
                        src.Token.ThrowIfCancellationRequested();
                        for(int x=0;x<n;x+=2)
                        {
                            int a=(y*n+x)*4,b=a+n*4;
                            for(int c=0;c<4;c++,a++,b++)bytes[t++]=(byte)((bytes[a]+bytes[a+4]+bytes[b]+bytes[b+4]+2)>>2);
                        }
                    }
                    n>>=1;
                }
                Array.Resize(ref bytes,TextureBytes(n,n,Pixels.Colour));
                src.Post(new Raster(k,0,n,n,Pixels.Colour,bytes));
            }
            End(paint);
        }
        src.Post(new Glow());
        using var r=src.Gzip("Runts.mesh");
        Check(src.Name(r,4)=="MEK3","Mek version");
        var names=new string[6];
        for(int level=0;level<3;level++)for(int i=0;i<6;i++)
        {
            string name=src.Name(r,12);
            if(level==0)names[i]=name;
            Check(names[i]==name,"Mek LOD order");
            var pivot=Point(r);
            int n=r.ReadInt32(),groups=r.ReadInt32();
            Check(n is >=3 and <=65535 && groups is >=1 and <=3,"Mek mesh bounds");
            var mesh=new Geometry(n,i,name,groups,pivot:pivot,level:level);
            mesh.ReadVertices(src,r);
            for(int j=0;j<groups;j++)
            {
                int slot=mesh.Slots[j]=r.ReadInt32();
                Check((uint)slot<3,"Mek material");
                mesh.ReadFaces(src,r,r.ReadInt32(),j,600000);
            }
            src.Post(mesh);
        }
        End(r);
    }
}
