using System.Text;
using V3=System.Numerics.Vector3;
using Q=System.Numerics.Quaternion;

namespace Kommandos;

// Reader for the supplied nob_kommando_2hand_range RHKA (Havok 2014.2).
// Keep it independent of Unity so tests exercise the identical runtime reader.
internal sealed class RelicRig
{
    public const string FileName = "nob_kommando_2hand_range.rhka";
    public const int Count = 63;
    public readonly int[] Parents = new int[Count];
    public readonly string[] Names = new string[Count];
    public readonly record struct Joint(V3 Position, Q Rotation);
    public sealed record Clip(string Key, int Frames, float Seconds, Joint[] Samples);
    public readonly Dictionary<string, Clip> Tracks = new(StringComparer.Ordinal);

    public static RelicRig Load(string folder,CancellationToken token=default)
    {
        token.ThrowIfCancellationRequested();
        string file=Path.Combine(folder,FileName);
        Require(new FileInfo(file).Length==994496,"file size");
        return new RelicRig(File.ReadAllBytes(file),token);
    }
    static void Require(bool ok, string where)
    {
        if(!ok) throw new InvalidDataException("Kommando RHKA: "+where);
    }

    internal RelicRig(byte[] file,CancellationToken token=default)
    {
        Require(file.Length==994496 && Encoding.ASCII.GetString(file,40,10)=="hk_2014.2." &&
            Encoding.ASCII.GetString(file,192,8)=="__data__", "format");
        int Header(int index)=>BitConverter.ToInt32(file,212+4*index);
        int start=Header(0), local=Header(1), shared=Header(2), types=Header(3);
        Require(start==464 && local>0 && local<shared && shared<types && types<=file.Length-start,"sections");
        int I(int p)=>BitConverter.ToInt32(file,start+p);
        int H(int p)=>BitConverter.ToUInt16(file,start+p);
        float F(int p)=>BitConverter.ToSingle(file,start+p);
        string Name(int p)
        {
            int end=Array.IndexOf(file,(byte)0,start+p,64);
            Require(end>start+p,"empty name");
            return Encoding.ASCII.GetString(file,start+p,end-start-p).ToLowerInvariant();
        }
        var pointers=new Dictionary<int,int>();
        void Fixups(int begin,int end,int stride)
        {
            for(int p=begin;p+stride<=end;p+=stride)
                if(I(p)>=0) pointers[I(p)]=I(p+stride-4);
        }
        Fixups(local,shared,8);
        Fixups(shared,types,12);
        int Link(int offset) => pointers.TryGetValue(offset,out int p) && p>=0 && p<local
            ? p : throw new InvalidDataException("RHKA pointer "+offset);
        Require(Name(Link(16))=="nob_kommando_2hand_range" && I(32)==39,"archetype");
        var raw=new float[Count*12];
        int table=Link(24);
        for(int t=0;t<I(32);t++)
        {
            token.ThrowIfCancellationRequested();
            int entry=table+24*t;
            string key=Name(Link(entry));
            int skeleton=Link(entry+16);
            // Knockback uses a different skeleton lacking the hand joint. The
            // game's own knockback controller retains ownership of that motion.
            if(key.StartsWith("damage\\knockback_",StringComparison.Ordinal)) continue;
            Require(I(skeleton+32)==Count && I(skeleton+48)==Count && I(skeleton+64)==Count,key);
            int parents=Link(skeleton+24), bones=Link(skeleton+40), rest=Link(skeleton+56);
            for(int j=0;j<Count;j++)
            {
                int parent=(short)H(parents+2*j);
                string name=Name(Link(bones+16*j));
                Require(parent<j && parent>=(j==0?-1:0),"parent");
                if(t>0) Require(Names[j]==name && Parents[j]==parent,key+" skeleton");
                Parents[j]=parent;
                Names[j]=name;
            }
            int a=Link(Link(Link(entry+8)+24)+56);
            int size=H(a), frames=H(a+6), fixedFloats=H(a+12), channels=H(a+20), rotations=H(a+22);
            int stride=H(a+28), staticIds=a+H(a+30), ids=a+H(a+32), values=a+H(a+34);
            int minimum=a+H(a+36), step=a+H(a+38);
            float duration=F(a+8);
            Require(H(a+2)==Count && H(a+14)==0 && frames>=2 && frames<=301 &&
                Math.Abs(duration*30-(frames-1))<.001f && stride>=channels*2+rotations*6 &&
                a+size+frames*stride<=local,key+" layout");
            var poses=new Joint[Count*frames];
            Buffer.BlockCopy(file,start+rest,raw,0,raw.Length*4);
            for(int k=0;k<fixedFloats;k++) raw[H(staticIds+2*k)]=F(values+4*k);
            for(int f=0;f<frames;f++)
            {
                int data=a+size+stride*f;
                for(int k=0;k<channels;k++)
                    raw[H(ids+2*k)]=F(minimum+4*k)+F(step+4*k)*H(data+2*k);
                for(int k=0;k<rotations;k++)
                {
                    int id=H(ids+2*(channels+k));
                    Require(id%3==1,"rotation channel");
                    int p=data+2*channels+k*6;
                    Decode(H(p),H(p+2),H(p+4),raw,id/3*12+4);
                }
                for(int j=0;j<Count;j++)
                {
                    int k=j*12;
                    // Reflect the original right-handed local transforms on X.
                    var pos=new V3(-raw[k],raw[k+1],raw[k+2]);
                    var q=new Q(raw[k+4],-raw[k+5],-raw[k+6],raw[k+7]);
                    Require(pos.LengthSquared()<144 && Math.Abs(q.LengthSquared()-1)<.001f,"invalid joint");
                    poses[f*Count+j]=new Joint(pos,Q.Normalize(q));
                }
            }
            Tracks.Add(key,new Clip(key,frames,duration,poses));
        }
        Require(Tracks.Count==35 && Names.Distinct().Count()==Count && Names[62]=="shotgunbarrel_r","rig");
    }

    // Smallest-three compression. The high bits select the omitted component
    // and its sign. Translation, rotation and rest pose are local to the parent.
    static void Decode(int a,int b,int c,float[] target,int offset)
    {
        int missing=(a>>15)|((b>>15)<<1);
        int n=0;
        float remaining=1;
        for(int j=0;j<4;j++)
        {
            if(j==missing)continue;
            int bits=n++ switch {0=>a,1=>b,_=>c};
            float x=((bits&32767)-16383)/(16383f*1.41421356237f);
            target[offset+j]=x;
            remaining-=x*x;
        }
        target[offset+missing]=(c>=32768?-1:1)*MathF.Sqrt(MathF.Max(0,remaining));
    }
}
