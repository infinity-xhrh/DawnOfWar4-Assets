using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using V=System.Numerics.Vector3;
using Q=System.Numerics.Quaternion;
namespace PrimarchAtelier;

// The asset reader and pose solver have no Unity dependencies and run identically
// in the verification harness and the IL2CPP plug-in.
internal sealed class FigureData {
    internal readonly struct Mount {
        internal readonly string Name;
        internal readonly bool Native;
        internal readonly V Bind;
        internal readonly Q Axis;
        internal readonly int Parent;
        internal Mount(string n, int k, bool isSocket, V p, Q q) {
            Name=n; Parent=k; Native=isSocket; Bind=p; Axis=Q.Normalize(q);
        }
    }
    internal readonly struct Pigment {
        internal readonly byte R,G,B,Metal,Rough,Light;
        internal Pigment(BinaryReader f) {
            R=f.ReadByte();G=f.ReadByte();B=f.ReadByte();Metal=f.ReadByte();Rough=f.ReadByte();Light=f.ReadByte();
        }
    }
    internal readonly struct Point {
        internal readonly V Pos,Normal;
        internal readonly byte First,Second,Paint,Occlusion;
        internal readonly ushort Mix;
        internal Point(BinaryReader f, int bones, int colors){
            Pos=ReadVector(f);
            V n=new V(f.ReadInt16(),f.ReadInt16(),f.ReadInt16())/32767f;
            Verify(n.LengthSquared()>.94f&&n.LengthSquared()<1.06f,"normal");
            Normal=V.Normalize(n);
            First=f.ReadByte();Second=f.ReadByte();Mix=f.ReadUInt16();
            Paint=f.ReadByte();Occlusion=f.ReadByte();
            Verify(First<bones&&Second<bones&&Paint<colors,"vertex index");
        }
    }
    internal sealed class Surface {
        internal readonly Point[] Vertices;
        internal readonly int[] Indices;
        internal Surface(BinaryReader f,int bones,int colors) {
            int n=f.ReadInt32(),i=f.ReadInt32();
            Verify(n>10&&n<=65534&&i>30&&i<=600000&&i%3==0,"surface size");
            Vertices=new Point[n];Indices=new int[i];
            for(int j=0;j<n;j++)Vertices[j]=new Point(f,bones,colors);
            for(int j=0;j<i;j++){int k=f.ReadInt32();Verify((uint)k<n,"triangle index");Indices[j]=k;}
        }
    }
    internal readonly char Code;
    internal readonly Mount[] Bones;
    internal readonly Pigment[] Paints;
    internal readonly Surface[] Levels;
    internal readonly Dictionary<string,int> Id=new(StringComparer.Ordinal);
    internal int Index(string name)=>Id[name];
    internal static void Verify(bool b,string field){if(!b)throw new InvalidDataException("Invalid P4M4 "+field);}
    internal static V ReadVector(BinaryReader f) {
        var p=new V(f.ReadSingle(),f.ReadSingle(),f.ReadSingle());
        Verify(p.LengthSquared()<144f,"position");return p;
    }
    internal static Q ReadRotation(BinaryReader f) {
        var q=new Q(f.ReadSingle(),f.ReadSingle(),f.ReadSingle(),f.ReadSingle());
        Verify(MathF.Abs(q.LengthSquared()-1f)<.018f,"orientation");return Q.Normalize(q);
    }
    internal FigureData(Stream file,char role) {
        using var f=new BinaryReader(file,Encoding.ASCII,true);
        Verify(f.ReadUInt32()==0x344d3450,"magic");
        Code=(char)f.ReadByte();
        Verify(Code==role&&"GSK".IndexOf(Code)>=0,"character");
        int n=f.ReadByte(),k=f.ReadByte(),l=f.ReadByte();
        Verify(n>=17&&n<=36&&k>3&&k<=128&&l==3,"header");
        Bones=new Mount[n];Paints=new Pigment[k];Levels=new Surface[l];
        int sockets=0;
        for(int i=0;i<n;i++){
            int bytes=f.ReadByte();Verify(bytes>0&&bytes<=54,"name length");
            string name=Encoding.ASCII.GetString(f.ReadBytes(bytes));
            int par=f.ReadByte(),flag=f.ReadByte();
            Verify((i==0?par==255:par<i)&&flag<=1&&Id.TryAdd(name,i),"hierarchy");
            var p=ReadVector(f);var q=ReadRotation(f);
            Bones[i]=new Mount(name,par==255?-1:par,flag!=0,p,q);
            sockets+=flag;
        }
        Verify(sockets==11,"animation socket count");
        for(int j=0;j<k;j++)Paints[j]=new Pigment(f);
        for(int j=0;j<l;j++){
            Levels[j]=new Surface(f,n,k);
            Verify(j==0||Levels[j].Vertices.Length<Levels[j-1].Vertices.Length,"detail sequence");
        }
        Verify(file.ReadByte()==-1,"trailing data");
    }
}

// A pose is the new origin plus the change from the rest basis.
// Deformation is p' = position + delta * (p - restOrigin).
internal readonly struct Frame {
    internal readonly V P;
    internal readonly Q D;
    internal Frame(V location,Q delta){P=location;D=delta;}
    internal V Map(V restPivot,V v)=>P+V.Transform(v-restPivot,D);
    internal bool Valid=>P.LengthSquared()<180f&&MathF.Abs(D.LengthSquared()-1f)<.015f;
}
internal sealed class RigSolver {
    internal readonly FigureData Data;
    internal readonly Frame[] Pose;
    private readonly int hip,spine,head,handR,chain,fire,ribbon,locks,cape,hem,knot;
    private readonly Side[] sides;
    private readonly struct Side {
        internal readonly int Sign,Pauldron,Arm,Elbow,Hand,Leg,Knee,Foot,Wing,WingElbow,Feathers,Tip;
        internal Side(FigureData d,string q,int s) {
            Sign=s;
            int K(string term)=>d.Index(q+"_"+term+"_JNT");
            Pauldron=K("shoulderpauldron");Arm=K("arm");Elbow=K("elbow");Hand=d.Index("att_"+q+"_hand");
            Leg=K("leg");Knee=K("knee");Foot=K("ankle");
            Wing=d.Code=='S'?d.Index(q+"_wing"):-1;
            WingElbow=d.Code=='S'?d.Index(q+"_elbow_wing"):-1;
            Tip=d.Code=='S'?d.Index(q+"_bladelets"):-1;
            Feathers=d.Code=='S'?d.Index(q+"_pinions"):-1;
        }
    }
    internal RigSolver(FigureData d){
        Data=d;Pose=new Frame[d.Bones.Length];
        hip=d.Index("root_JNT");spine=d.Index("spline03_JNT");head=d.Index("head_JNT");
        sides=new[]{new Side(d,"R",1),new Side(d,"L",-1)};
        handR=sides[0].Hand;
        int Find(string name)=>d.Id.TryGetValue(name,out int i)?i:-1;
        chain=Find("G_chain");fire=Find("G_flare");ribbon=Find("S_ribbon");locks=Find("S_locks");
        cape=Find("K_cape");hem=Find("K_hem");knot=Find("K_knot");
        Reset();
    }
    internal void Reset(){
        wingTime=-1;trailing=Q.Identity;
        for(int i=0;i<Pose.Length;i++)Pose[i]=new Frame(Rest(i),Q.Identity);
    }
    private V Rest(int i)=>Data.Bones[i].Bind;
    private V Move(int i,V v)=>Pose[i].Map(Rest(i),v);
    internal V Skin(int i,V local)=>Move(i,local);
    internal V Skin(in FigureData.Point p) {
        V a=Move(p.First,p.Pos);
        return p.Mix==0?a:V.Lerp(a,Move(p.Second,p.Pos),p.Mix/65535f);
    }
    internal void Sample(int i,V p,Q localRotation){
        Pose[i]=new Frame(p,Q.Normalize(localRotation*Q.Conjugate(Data.Bones[i].Axis)));
    }
    private static Q Rotate(float pitch,float yaw,float roll)=>Q.CreateFromYawPitchRoll(yaw,pitch,roll);
    private static Q Between(V from,V to){
        float a=from.LengthSquared(),b=to.LengthSquared();
        if(!(a>1e-9f&&b>1e-9f))return Q.Identity;
        V x=from/MathF.Sqrt(a),y=to/MathF.Sqrt(b);
        float dot=Math.Clamp(V.Dot(x,y),-1f,1f);
        if(dot<-.99992f){
            V side=V.Normalize(V.Cross(x,MathF.Abs(x.X)<.91f?V.UnitX:V.UnitY));
            return Q.CreateFromAxisAngle(side,MathF.PI);
        }
        return Q.Normalize(new Q(V.Cross(x,y),1f+dot));
    }
    private void Span(int segment,int end,V near,Q twist) {
        V rest=Rest(end)-Rest(segment);
        Q d=Q.Normalize(Between(V.Transform(rest,twist),Pose[end].P-near)*twist);
        // Preserve armour length. Any clavicle error is absorbed by the shoulder
        // cup. The visible elbow and knee hinges always stay exactly connected.
        Pose[segment]=new Frame(Pose[end].P-V.Transform(rest,d),d);
    }
    private void Child(int id,Q local) {
        int par=Data.Bones[id].Parent;
        Pose[id]=new Frame(Move(par,Rest(id)),Q.Normalize(Pose[par].D*local));
    }
    // The root is attached to the thorax. The folded wing is braced along the
    // back, so part of its turn follows the pelvis. A turn about the vertical
    // axis is unrestricted; only banking and displacement against gravity are
    // reduced. Follow the native knee separation instead of a timer-driven flap.
    private float wingTime=-1,walkFold,load,heel,drag;
    private Q trailing=Q.Identity;
    private static Q Toward(Q a,Q b,float amount)=>Q.Normalize(Q.Slerp(a,b,amount));
    private static float Track(float old,float next,float dt,float damping)
        =>old+(next-old)*(1f-MathF.Exp(-dt*damping));
    private Q Back(float t,float speed,float strike){
        float dt=t-wingTime;
        bool reset=wingTime<0||dt<0||dt>.19f;
        wingTime=t;
        float stride=speed*Math.Clamp((Pose[sides[0].Knee].P.Z-Pose[sides[1].Knee].P.Z)*1.43f,-1,1);
        float brace=strike*(1f-.90f*speed);
        var spineQ=Pose[spine].D;var hipQ=Pose[hip].D;
        var support=Toward(spineQ,hipQ,.19f+.09f*speed);
        V vertical=V.Transform(V.UnitY,support);
        float upright=Math.Clamp((vertical.Y-.34f)*2.5f,0,1);
        support=Toward(support,Between(vertical,V.UnitY)*support, (.47f+.07f*speed)*upright);
        if(reset) {
            trailing=support;heel=drag=stride;walkFold=speed;load=brace;
        }else if(dt>0){
            heel=Track(heel,stride,dt,20f);
            drag=Track(drag,heel,dt,13f);
            walkFold=Track(walkFold,speed,dt,13.8f);
            load=Track(load,brace,dt,brace>load?11.6f:7.4f);
            trailing=Toward(trailing,support,1f-MathF.Exp(-dt*17.5f));
            // Stop the vanes trailing across a shoulder in a sudden combo.
            float distance=2f*MathF.Acos(Math.Clamp(MathF.Abs(Q.Dot(support,trailing)),0,1));
            if(distance>.41f)trailing=Toward(support,trailing,.41f/distance);
        }
        return trailing;
    }
    private void GroundWing(in Side s,Q support,float t){
        float side=s.Sign;
        float step=side*heel,tip=side*drag;
        float breathe=Wave(1.84f*t+.12f*side)*(1f-.81f*walkFold);
        Q q=Rotate(.009f*breathe-.022f*walkFold+.018f*step,
            side*(.075f*walkFold+.012f*step-.042f*load),
            -side*(.028f+.009f*breathe-.018f*walkFold+.084f*load));
        Pose[s.Wing]=new Frame(Move(spine,Rest(s.Wing)),Q.Normalize(support*q));
        Child(s.WingElbow,Rotate(.019f*walkFold-.010f*step,
            side*(.067f*walkFold-.056f*load),side*(.019f-.013f*step-.032f*load)));
        Child(s.Feathers,Rotate(.071f*walkFold-.019f*tip+.092f*load,
            side*(-.039f-.072f*walkFold-.026f*load),
            side*(.196f-.137f*walkFold+.012f*breathe+.425f*load+.016f*tip)));
        Child(s.Tip,Rotate(.025f*walkFold-.024f*tip+.014f*breathe,
            side*(.017f*tip+.026f*walkFold),side*(-.073f+.037f*walkFold+.077f*load-.014f*tip)));
    }
    private static float Wave(float r)=>MathF.Sin(r);
    internal bool Solve(float t,float speed,float strike,bool movingParts=true) {
        speed=Math.Clamp(speed,0f,1f);strike=Math.Clamp(strike,0f,1f);
        float m=movingParts?1f:0f;
        for(int j=0;j<Pose.Length;j++)if(Data.Bones[j].Native&&!Pose[j].Valid)return false;
        Q support=Data.Code=='S'&&movingParts?Back(t,speed,strike):Q.Identity;
        foreach(var s in sides){
            V shoulder=V.Lerp(Move(spine,Rest(s.Arm)),Move(s.Pauldron,Rest(s.Arm)),.72f);
            Span(s.Arm,s.Elbow,shoulder,Pose[spine].D);
            Span(s.Leg,s.Knee,Move(hip,Rest(s.Leg)),Pose[hip].D);
            V p=Move(s.Knee,Rest(s.Foot));
            // The model is optimized; ankles are not public transforms. Follow
            // the knee rigidly in flight and bring the sole level at foot plant.
            Q d=Pose[s.Knee].D;
            V z=V.Transform(V.UnitZ,d);
            float yaw=z.X*z.X+z.Z*z.Z>.03f?MathF.Atan2(z.X,z.Z):0f;
            float grounded=Math.Clamp((.545f-p.Y)/.252f,0f,1f);
            float up=V.Dot(V.UnitY,V.Transform(V.UnitY,Pose[hip].D));
            grounded*=Math.Clamp((up-.41f)*2.8f,0f,1f);
            Q flat=Q.CreateFromAxisAngle(V.UnitY,yaw);
            var footD=Q.Normalize(Q.Slerp(d,flat,grounded));
            if(p.Y<Rest(s.Foot).Y&&grounded>.75f)p.Y=Rest(s.Foot).Y;
            Pose[s.Foot]=new Frame(p,footD);
            if(s.Wing>=0){
                if(movingParts)GroundWing(s,support,t);
                else {
                    Child(s.Wing,Q.Identity);Child(s.WingElbow,Q.Identity);
                    Child(s.Feathers,Q.Identity);Child(s.Tip,Q.Identity);
                }
            }
        }
        switch(Data.Code) {
        case 'S':
            float gait=speed*Math.Clamp((Pose[sides[0].Knee].P.Z-Pose[sides[1].Knee].P.Z)*1.43f,-1,1);
            Child(ribbon,Rotate(m*(.021f*Wave(t*2.76f)+.254f*speed+.054f*gait),
                m*(.036f*Wave(t*2.31f)+.073f*strike),m*(.024f*Wave(t*2.63f)-.068f*gait)));
            Child(locks,Rotate(m*(.014f*Wave(t*2.36f)+.082f*speed+.028f*gait),
                m*(.013f*Wave(t*2.73f)+.077f*strike),-.038f*m*gait));break;
        case 'K':
            Child(cape,Rotate(m*(.064f*Wave(3.4f*t)+.226f*speed),
                m*(.096f*Wave(t*2.6f)+.115f*strike),m*.04f*Wave(4.2f*t)));
            Child(hem,Rotate(m*(.091f*Wave(3.4f*t-.901f)+.164f*speed),
                m*.14f*Wave(2.6f*t-.76f),m*.089f*Wave(4.2f*t-1.3f)));
            Child(knot,Rotate(.125f*m*Wave(t*4.1f),m*(-.16f*Wave(t*4.8f)+.42f*speed),m*.103f*Wave(t*4.3f)));break;
        case 'G':
            Child(chain,Rotate(m*(.144f*Wave(3.58f*t)-.16f*speed),m*.063f*Wave(4.28f*t),m*.11f*Wave(5.94f*t)));
            Child(fire,Rotate(.017f*m*Wave(14*t),.022f*m*Wave(16*t),.014f*m*Wave(19.6f*t)));break;
        }
        for(int j=0;j<Pose.Length;j++)if(!Pose[j].Valid)return false;
        return true;
    }
}
