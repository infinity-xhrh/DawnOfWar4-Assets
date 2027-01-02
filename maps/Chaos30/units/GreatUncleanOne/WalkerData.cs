using System.Runtime.InteropServices;
using static UnitStreaming.Source;
namespace UnitStreaming;

// These five formats share a rig and a packed vertex layout. The art names, clip
// offsets, muzzle locations, texture order and HDRP settings stay model-specific.
internal sealed record WalkerData(string Stem,int Magic,int Joints,int Tracks,int Parts,int MaxFrames)
{
    internal sealed record Recoil(float[] Values);
    internal sealed record Accessory(int Index);

    internal void Decode(Source src)
    {
        using(var r=src.Gzip(Stem+".mesh"))
        {
            Check(r.ReadInt32()==Magic,Stem+" mesh version");
            if(Stem=="Kans")Check(r.ReadInt32()==Parts,"Kans count");
            else if(Stem=="Boy")Check(r.ReadInt32()==5916 && r.ReadInt32()==20541,"Boy count");
            else Check(r.ReadInt32()==Joints && r.ReadInt32()==Tracks && r.ReadInt32()==Parts,Stem+" dimensions");

            int stride=Stem=="Plague"?12:3;
            var bind=new float[Joints*stride];var names=new string[Joints];var parents=new int[Joints];
            for(int j=0;j<Joints;j++)
            {
                names[j]=src.Name(r,Stem=="Kans"?16:Stem=="Boy"?24:32);
                int p=parents[j]=r.ReadInt32();
                Check(p<j && p>=(j==0?-1:0),"Skeleton hierarchy");
                for(int k=0;k<stride;k++)bind[j*stride+k]=Scalar(r);
            }
            if(Stem=="Phantom")Check(names[25]=="armcannonbarrel_l" && names[48]=="armcannonbarrel_r","Phantom barrels");
            var clips=new byte[Tracks][];
            for(int k=0;k<Tracks;k++)
            {
                int frames=r.ReadInt32();
                Check(frames>=2 && frames<=MaxFrames,"Animation length");
                clips[k]=src.Block(r,frames*Joints*28);
                foreach(float v in MemoryMarshal.Cast<byte,float>(clips[k].AsSpan()))
                    Check(float.IsFinite(v),"Invalid keyframe");
            }
            src.Post(new Skeleton(names,parents,bind,clips));
            if(Stem=="Phantom")
            {
                var a=new float[46];for(int j=0;j<a.Length;j++)a[j]=Scalar(r);
                src.Post(new Recoil(a));
            }
            int vertices=0,tris=0,triples=0;
            var keys=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for(int part=0;part<Parts;part++)
            {
                string name=Stem=="Kans"?src.Name(r,12):Stem+" "+part;
                Check(keys.Add(name),"Duplicate part");
                var pivot=Stem=="Kans"?Point(r):default;
                int n=Stem=="Boy"?5916:r.ReadInt32(),m=Stem=="Boy"?20541:r.ReadInt32();
                Check(n is >=3 and <=65000,"Vertex count");
                bool rigid=Stem=="Kans" && name is "Blade" or "Salvo";
                var g=new Geometry(n,part,name,skin:!rigid,pivot:pivot);
                g.ReadVertices(src,r);g.ReadFaces(src,r,m);
                var weights=src.Block(r,n*(Stem=="Kans"?3:8));
                for(int j=0;j<n&&!rigid;j++)
                {
                    if(Stem=="Kans")
                    {
                        int a=weights[j*3],b=weights[j*3+1];
                        Check(a<Joints && b<Joints,"Kan skin");
                        float t=weights[j*3+2]/255f;
                        g.SkinValues(j,a,b,0,0,1-t,t,0,0);
                    }
                    else
                    {
                        int k=8*j;
                        g.Weight(j,Joints,weights[k],weights[k+1],weights[k+2],weights[k+3],
                                          weights[k+4],weights[k+5],weights[k+6],weights[k+7]);
                        if(weights[k+6]!=0)triples++;
                    }
                }
                vertices+=n;tris+=m/3;
                src.Post(g);
            }
            if(Stem=="Phantom")Check(vertices==14884 && tris==18518 && triples==88,"Phantom geometry");
            if(Stem=="Kans")Check(keys.SetEquals(new[]{"Hull","Left","Right","Klaw","Dakka","Rokkit","Shokk","Saw","Skorcha","Blade","Salvo"}),"Kan parts");
            End(r);
        }
        using var tex=src.Gzip(Stem=="Kans"?"steel.bin":Stem+".tex");
        if(Stem is "Kans" or "Boy")src.Texture(tex,0,0,1024,Pixels.Colour);
        else if(Stem=="Plague")
        {
            Check(tex.ReadInt32()==0x31545547,"Great Unclean One texture header");
            for(int i=0;i<Parts;i++)
            {
                int w=tex.ReadInt32(),h=tex.ReadInt32(),bc1=tex.ReadInt32(),bc3=tex.ReadInt32();
                Check(w==(i==0?2048:1024) && h==(2048>>i) &&
                      bc1==TextureBytes(w,h,Pixels.BC1) && bc3==TextureBytes(w,h,Pixels.BC3),"Plague mips");
                src.Texture(tex,i,0,w,Pixels.BC1,h);
                src.Texture(tex,i,2,w,Pixels.BC3,h);
                src.Texture(tex,i,1,w/2,Pixels.Linear,h/2);
            }
        }
        else
        {
            if(Stem=="Phantom")Check(tex.ReadInt32()==0x32585450,"Phantom texture version");
            for(int i=0;i<Parts;i++)
            {
                int size=i==0?(Stem=="Dread"?1024:2048):512;
                src.Texture(tex,i,0,size,Pixels.Colour);
                src.Texture(tex,i,1,size,Pixels.Linear);
                src.Texture(tex,i,2,size,Pixels.Linear);
                if(Stem=="Phantom")src.Texture(tex,i,3,size,Pixels.Emission);
            }
        }
        End(tex);
        if(Stem=="Dread"){src.Post(new Accessory(0));src.Post(new Accessory(1));}
    }
}
