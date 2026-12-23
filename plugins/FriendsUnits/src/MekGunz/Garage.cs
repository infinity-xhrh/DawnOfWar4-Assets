using UnityEngine;
using U=UnityEngine.Object;
using System.IO.Compression;
using System.Text;
using System.Runtime.InteropServices;
namespace MekGunz;

internal static class Garage
{
    internal record Part(string Name,Vector3 Pivot,Mesh Mesh,Material[] Paint);
    static readonly Part[][] levels=new Part[3][];
    static readonly Material[] finish=new Material[3];
    static BinaryReader Read(string path,string signature){
        using var file=File.OpenRead(Path.Combine(Plugin.Folder,path));
        using var gzip=new GZipStream(file,CompressionMode.Decompress);
        var ms=new MemoryStream();gzip.CopyTo(ms);ms.Position=0;
        var r=new BinaryReader(ms);
        if(Encoding.ASCII.GetString(r.ReadBytes(4))!=signature)throw new InvalidDataException(path);
        return r;
    }
    static Texture2D Map(BinaryReader r,int size,int skip)
    {
        int n=r.ReadInt32();
        if(n!=size)throw new InvalidDataException("Atlas resolution");
        var raw=r.ReadBytes(4*n*n);
        if(raw.Length!=4*n*n)throw new EndOfStreamException();
        for(int j=0;j<skip;j++){
            int t=0;
            for(int y=0;y<n;y+=2)for(int x=0;x<n;x+=2){
                int i=(y*n+x)*4,k=i+n*4;
                for(int c=0;c<4;c++,i++,k++)raw[t++]=(byte)((raw[i]+raw[i+4]+raw[k]+raw[k+4]+2)>>2);
            }
            n>>=1;
        }
        int bytes=0;
        for(int m=n;m>0;m>>=1)bytes+=4*m*m;
        Array.Resize(ref raw,bytes);
        var tex=new Texture2D(n,n,TextureFormat.RGBA32,true,false){name="Mek Gunz | paint",ignoreMipmapLimit=true,filterMode=FilterMode.Trilinear,anisoLevel=2};
        tex.LoadRawTextureData(raw);tex.Apply(true,true);return tex;
    }
    internal static Part[] Level(int level)=>levels[level];
    internal static void Load()
    {
        if(levels[2]!=null && levels[2][0].Mesh!=null && finish[0]!=null)return;
        var profile=GraphicsProfile.Read();
        var shader=Shader.Find("HDRP/Lit");
        if(shader==null||!shader.isSupported)throw new InvalidOperationException("Missing HDRP/Lit");
        using var paint=Read("Enamel.tex","MKT1");
        for(int i=0;i<3;i++){
            var m=finish[i]=new Material(shader){name="Mek Gunz | "+i};
            if(i!=2)m.SetTexture("_BaseColorMap",Map(paint,2048>>i,2-profile.Texture));
            m.SetColor("_BaseColor",i==2?new Color(.02f,.62f,.87f,1):Color.white);
            m.SetFloat("_Metallic",.23f);m.SetFloat("_Smoothness",.32f);
            HullSurface.Seal(m);
            m.SetColor("_EmissiveColor",i==2?new Color(.008f,.37f,.56f,1):Color.black);
            if(i==2&&m.HasProperty("_EmissiveExposureWeight"))m.SetFloat("_EmissiveExposureWeight",0f);
        }
        using var r=Read("Runts.mesh","MEK3");
        for(int level=0;level<3;level++){
            var parts=new Part[6];
            for(int i=0;i<6;i++){
                string key=Encoding.ASCII.GetString(r.ReadBytes(12)).TrimEnd('\0');
                Vector3 pivot=new(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                int n=r.ReadInt32(),groups=r.ReadInt32();
                if(n<3||n>65535||groups<1||groups>3)throw new InvalidDataException(key);
                var p=new Vector3[n];var normals=new Vector3[n];var uv=new Vector2[n];
                var buf=r.ReadBytes(32*n);var a=MemoryMarshal.Cast<byte,float>(buf);
                for(int j=0;j<n;j++){
                    int f=j*8;
                    p[j].x=a[f];p[j].y=a[f+1];p[j].z=a[f+2];
                    normals[j].x=a[f+3];normals[j].y=a[f+4];normals[j].z=a[f+5];
                    uv[j].x=a[f+6];uv[j].y=a[f+7];
                }
                var me=new Mesh{name="Mek Gunz | "+key+" LOD"+level,vertices=p,normals=normals,uv=uv,subMeshCount=groups};
                Material[] slots=new Material[groups];
                for(int g=0;g<groups;g++){
                    slots[g]=finish[r.ReadInt32()];int len=r.ReadInt32();
                    if(len<3||len>600000||len%3!=0)throw new InvalidDataException(key);
                    var tri=MemoryMarshal.Cast<byte,int>(r.ReadBytes(len*4)).ToArray();
                    if(tri.Length!=len||tri.Any(index=>index<0||index>=n))throw new InvalidDataException(key);
                    me.SetTriangles(tri,g);
                }
                me.RecalculateBounds();me.RecalculateTangents();me.UploadMeshData(true);
                parts[i]=new Part(key,pivot,me,slots);
            }
            levels[level]=parts;
        }
        Plugin.Msg.LogInfo($"Loaded three cart LODs, paint {2048>>(2-profile.Texture)}, queues={finish[0].renderQueue}/{finish[1].renderQueue}/{finish[2].renderQueue}");
    }
    internal static void Free(){
        for(int i=0;i<3;i++){
            if(levels[i]!=null)foreach(var p in levels[i])if(p.Mesh!=null)U.Destroy(p.Mesh);
            levels[i]=null;
            if(finish[i]!=null){
                if(i!=2 && finish[i].GetTexture("_BaseColorMap")!=null)U.Destroy(finish[i].GetTexture("_BaseColorMap"));
                U.Destroy(finish[i]);finish[i]=null;
            }
        }
    }
}
