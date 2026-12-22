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
        wingTime=lastSample=-1;trailing=Q.Identity;GuardWeight=counter=leftCarry=rightCarry=0;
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
    // Local hilt-to-tip axis of the curved White Tiger compared with
    // the straight blade. The hilt remains seated in the same palm.
    private static readonly Q TulwarLight=Between(new V(-.22605f,.79618f,1.95742f),new V(-.449f,1.60893f,1.48526f));
    internal Q LightAxis=>Data.Code=='K'?TulwarLight:Q.Identity;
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
    // Upper-body retargeting is local to the trial render rig. Read the current
    // eleven game sockets first. Do not write any of the results back to them.
    // Hand positions are in model coordinates (front = +Z, height = +Y).
    private float lastSample=-1, counter, leadLast, sweepPhase, draw, drape, tail, gust;
    private float lastTwist, leftCarry, rightCarry;
    private Q lastCut=Q.Identity, lastGrip=Q.Identity;
    private V priorSword,priorGrip;
    internal float GuardWeight{get;private set;}
    internal float DriveWeight=>counter;
    private static float Ease(float lo,float hi,float value){
        float t=Math.Clamp((value-lo)/(hi-lo),0f,1f);return t*t*(3f-2f*t);
    }
    private static V SafeDir(V v,V fallback)=>v.LengthSquared()>.0000005f?V.Normalize(v):fallback;
    private static Q DampTurn(Q previous, Q next,float dt,float radiansPerSecond){
        float gap=2f*MathF.Acos(Math.Clamp(MathF.Abs(Q.Dot(previous,next)),0f,1f));
        return gap>dt*radiansPerSecond&&gap>.0001f?Toward(previous,next,dt*radiansPerSecond/gap):next;
    }
    private static V LimitStep(V previous,V next,float step){
        V delta=next-previous;float gap=delta.Length();
        return gap>step&&gap>.0001f?previous+delta*(step/gap):next;
    }
    private V SocketOrigin(in Side arm)
        =>V.Lerp(Move(spine,Rest(arm.Arm)),Move(arm.Pauldron,Rest(arm.Arm)),.72f);
    private void Pivot(int id,V origin,Q rotation){
        Frame f=Pose[id];
        Pose[id]=new Frame(origin+V.Transform(f.P-origin,rotation),Q.Normalize(rotation*f.D));
    }
    private void PivotArm(in Side arm,V origin,Q delta){
        Pivot(arm.Pauldron,origin,delta);Pivot(arm.Elbow,origin,delta);Pivot(arm.Hand,origin,delta);
    }
    // A two-link solve with a stable elbow pole. The exposed native attachment
    // lies beyond the rigid cuff. Meet the glove at the end of the new cuff.
    private void Reach(in Side arm,V goal,V pole,Q grip,float weight) {
        V a=SocketOrigin(arm);
        V b=Pose[arm.Elbow].P;
        V fore=Rest(arm.Hand)-Rest(arm.Elbow);
        float upper=(Rest(arm.Elbow)-Rest(arm.Arm)).Length(),lower=fore.Length();
        V delta=goal-a;float length=Math.Clamp(delta.Length(),MathF.Abs(upper-lower)+.078f,upper+lower-.006f);
        V line=SafeDir(delta,-V.UnitY);
        V normal=pole-line*V.Dot(line,pole);
        if(normal.LengthSquared()<.0025f)normal=V.Cross(line,V.UnitZ);
        V bend=SafeDir(normal,V.UnitX*arm.Sign);
        float axis=(length*length+upper*upper-lower*lower)/(2f*length);
        V hinge=a+line*axis+bend*MathF.Sqrt(MathF.Max(0f,upper*upper-axis*axis));
        V w=a+line*length;
        // Blend the elbow itself with native timing at the start and end.
        // At full extension both links retain their authored lengths.
        V elbow=V.Lerp(b,hinge,weight);
        Q orient=Pose[spine].D;
        Q cuff=Q.Normalize(Between(V.Transform(fore,orient),w-hinge)*orient);
        Pose[arm.Elbow]=new Frame(elbow,Toward(Pose[arm.Elbow].D,cuff,weight));
        Pose[arm.Hand]=new Frame(V.Lerp(Pose[arm.Hand].P,w,weight),Toward(Pose[arm.Hand].D,grip,weight));
    }
    private void ContinuousHand(in Side arm,float dt,bool start,float factor,ref V oldP,ref Q oldQ,ref float carry){
        Frame wrist=Pose[arm.Hand];
        float residual=0;
        if(!start&&MathF.Max(factor,carry)>.006f){
            V pivot=Pose[arm.Elbow].P;
            V local=wrist.P-pivot;
            var next=LimitStep(oldP,local,dt*8.65f);
            var q=DampTurn(oldQ,wrist.D,dt,18.5f);
            // Keep any small motion limit correction rigidly attached to the wrist.
            V tip=SafeDir(next,SafeDir(local,-V.UnitY))*local.Length();
            if(factor>.999f) {
                Q adjust=Between(local,tip);
                Pose[arm.Elbow]=new Frame(pivot,Q.Normalize(adjust*Pose[arm.Elbow].D));
            }
            Pose[arm.Hand]=new Frame(pivot+tip,q);
            // Keep damping active on the return until the wrist itself has
            // caught up. The guard signal can vanish in one animation tick.
            if(MathF.Abs(Q.Dot(q,wrist.D))<.999985f||(tip-local).LengthSquared()>.000009f)residual=.35f;
        }
        oldP=Pose[arm.Hand].P-Pose[arm.Elbow].P;
        oldQ=Pose[arm.Hand].D;carry=MathF.Max(factor,residual);
    }
    internal bool Unshielded(float t,float speed,float strike) {
        for(int key=0;key<Pose.Length;key++)if(Data.Bones[key].Native&&!Pose[key].Valid)return false;
        float dt=t-lastSample;
        bool start=lastSample<0f||dt<0f||dt>.24f;
        lastSample=t;
        Side left=sides[1],right=sides[0];
        bool fist=Data.Code=='G',angel=Data.Code=='S';
        V origin=Pose[spine].P;
        V l=Pose[left.Hand].P-origin,r=Pose[right.Hand].P-origin;
        V front=V.Transform(V.UnitZ,Pose[spine].D);
        float turn=MathF.Atan2(front.X,front.Z);
        V up=V.Transform(V.UnitY,Pose[spine].D);
        float stand=Ease(.25f,.74f,up.Y);
        // The raised shield leads the torso, with the weapon drawn back. A
        // normal backswing or a running hand by itself must not initiate a parry.
        float forward=Ease(.335f,.812f,l.Z),lead=Ease(.42f,1.16f,l.Z-r.Z)*(1f-Ease(-.09f,.48f,r.Z));
        float height=Ease(-.55f,-.085f,l.Y);
        float readiness=stand*forward*lead*(.79f+.21f*height);
        float pace=Math.Clamp(speed,0f,1f);
        float feed=start||dt<=.001f?0f:Math.Clamp((l.Z-leadLast)/dt,0f,7.5f);
        float push=readiness*MathF.Max(.68f*Ease(.84f,1.165f,l.Z),Ease(.47f,4.45f,feed));
        float knees=Math.Clamp((Pose[right.Knee].P.Z-Pose[left.Knee].P.Z)*1.43f,-1f,1f);
        float twist=V.Transform(V.UnitZ,Pose[spine].D).X;
        if(start) {
            GuardWeight=readiness;counter=push;sweepPhase=knees*pace;
            draw=pace;drape=pace;tail=pace;gust=0;
        }else if(dt>0) {
            GuardWeight=Track(GuardWeight,readiness,dt,readiness>GuardWeight?23f:14.5f);
            counter=Track(counter,push,dt,push>counter?31f:8.4f);
            sweepPhase=Track(sweepPhase,knees*pace,dt,14.1f);
            draw=Track(draw,pace,dt,13f);drape=Track(drape,draw,dt,8.5f);tail=Track(tail,drape,dt,6.9f);
            gust=Track(gust,Math.Clamp((twist-lastTwist)/dt*.17f,-1,1),dt,8.5f);
        }
        leadLast=l.Z;lastTwist=twist;
        // Hand priority switches back to an actual sword strike as its
        // cutting edge crosses the player. Keep that event on the native beat.
        float guard=GuardWeight*(1f-.93f*Ease(.28f,.94f,r.Z-l.Z));
        float impulse=counter*guard;
        if(!fist&&guard>.00025f){
            float yaw=-(.11f+Math.Clamp(turn,0f,1.57f)*(angel?.71f:.89f))*guard;
            Q q=Rotate((angel?-.054f:.059f)*guard,yaw,guard*(angel?.057f:-.102f));
            Pivot(spine,origin,q);
            var face=Pose[head];
            Pose[head]=new Frame(origin+V.Transform(face.P-origin,q),Q.Normalize(Toward(Q.Identity,q,.23f)*face.D));
            PivotArm(left,origin,q);PivotArm(right,origin,q);
        }
        Q chest=Pose[spine].D;
        V leftRoot=SocketOrigin(left);
        V Relative(V v)=>V.Transform(v,chest);
        V pole=Relative(new V(-1f,-.47f,-.65f));
        V goal; Q grip;
        float useLeft;
        if(fist){
            // XIII. A leading knuckle line with the bolter aimed ahead. Brace
            // near the gorget, straighten on impact, then recover into the elbow.
            float force=Math.Clamp(.62f*counter+.27f*strike+.21f*pace,0f,1f);
            goal=leftRoot+new V(.097f+.09f*force,-.139f+.112f*force,.575f+.36f*force);
            Q basis=Between(V.Normalize(new V(.223f,-.139f,.965f)),V.UnitZ);
            grip=Q.Normalize(Rotate(.157f-.19f*force,.035f+.16f*force,.27f-.54f*force)*basis);
            useLeft=Ease(.008f,.84f,guard);
        }else if(angel){
            // IX. Keep the unarmed palm low and outside the wing roots.
            // A high oblique blade meets the blow and deflects it upwards.
            V rest=Relative(new V(-.27f-.055f*sweepPhase,-.774f,.13f-.163f*sweepPhase));
            V drawBack=Relative(new V(-.413f-.145f*impulse,-.596f+.085f*impulse,-.294f-.139f*impulse));
            goal=leftRoot+V.Lerp(rest,drawBack,guard);
            grip=Q.Normalize(chest*Rotate(.38f+guard*.35f,-.15f-.37f*guard,-.29f-.31f*guard));
            useLeft=Math.Clamp(.25f+.35f*forward+.78f*guard+.24f*strike,0f,1f)*stand;
        }else{
            // V. Keep the scabbard low at the left hip; the empty shield
            // socket must never drive the scabbard into the target.
            // Use gravity as the vertical reference for the scabbard rather
            // than pitching it through the cloak when the wearer leans down.
            V fore=Relative(V.UnitZ);
            Q level=Q.CreateFromAxisAngle(V.UnitY,MathF.Atan2(fore.X,fore.Z));
            // Follow the wearer's bank through a pivot. Otherwise rapid
            // unwinding leaves the ferrule inside the trailing left hem.
            float bank=MathF.Max(0f,-Relative(V.UnitX).Y);
            level=Toward(level,chest,.11f+.68f*Ease(.04f,.39f,bank));
            V low=new V(-.414f-.094f*guard,-.746f-.03f*draw+.085f*guard,.259f-.045f*sweepPhase+.044f*guard);
            goal=leftRoot+V.Transform(low,level);
            V ferrule=new V(-.611f,.135f,-1.484f);
            V aim=new V(-.787f-.048f*guard,-.479f+.098f*drape+.035f*sweepPhase,-.375f-.044f*guard);
            grip=Q.Normalize(level*Between(ferrule,aim));
            useLeft=stand;
        }
        if(useLeft>.0001f)Reach(left,goal,pole,grip,useLeft);
        ContinuousHand(left,dt,start,useLeft,ref priorGrip,ref lastGrip,ref leftCarry);
        if(!fist){
            float take=Ease(.025f,.82f,guard);
            if(take>.0001f){
                V root=SocketOrigin(right);
                // Both targets are specified in forward space. The body turns
                // under the weapon, without pointing the tip through the face.
                V w=root+(angel?new V(-.178f+.15f*impulse,-.178f+.172f*impulse,.773f+.096f*impulse)
                    :new V(.084f-.45f*impulse,-.407f+.162f*impulse,.698f+.071f*impulse));
                V axis=V.Transform(-V.UnitZ,Data.Bones[handR].Axis);
                V direction=V.Normalize(angel?new V(-.68f+.18f*impulse,.79f-.326f*impulse,.286f+.514f*impulse)
                    :new V(-.977f+.41f*impulse,.48f-.472f*impulse,.39f+.437f*impulse));
                Q wrist=Q.Normalize(Q.CreateFromAxisAngle(direction,(angel?.22f:-.48f)+impulse*.32f)*Between(axis,direction));
                Reach(right,w,Relative(new V(1,-.64f,-.31f)),wrist,take);
            }
            ContinuousHand(right,dt,start,take,ref priorSword,ref lastCut,ref rightCarry);
        }
        return true;
    }

    private Q Back(float t,float speed,float strike){
        float dt=t-wingTime;
        bool reset=wingTime<0||dt<0||dt>.19f;
        wingTime=t;
        float stride=speed*Math.Clamp((Pose[sides[0].Knee].P.Z-Pose[sides[1].Knee].P.Z)*1.43f,-1,1);
        float brace=MathF.Max(strike,.48f*GuardWeight)*(1f-.9f*speed);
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
            trailing=Toward(trailing,support,1f-MathF.Exp(-dt*15.1f));
            // Stop the vanes trailing across a shoulder in a sudden combo.
            float distance=2f*MathF.Acos(Math.Clamp(MathF.Abs(Q.Dot(support,trailing)),0,1));
            if(distance>.352f)trailing=Toward(support,trailing,.352f/distance);
        }
        return trailing;
    }
    private void GroundWing(in Side s,Q support,float t){
        float side=s.Sign;
        float step=side*heel,tip=side*drag;
        float breathe=Wave(1.84f*t+.12f*side)*(1f-.81f*walkFold);
        Q q=Rotate(.009f*breathe-.022f*walkFold+.018f*step,
            side*(.075f*walkFold+.012f*step-.042f*load),
            -side*(.028f+.009f*breathe-.018f*walkFold+.072f*load));
        Pose[s.Wing]=new Frame(Move(spine,Rest(s.Wing)),Q.Normalize(support*q));
        Child(s.WingElbow,Rotate(.019f*walkFold-.010f*step,
            side*(.067f*walkFold-.056f*load),side*(.019f-.013f*step-.032f*load)));
        Child(s.Feathers,Rotate(.071f*walkFold-.023f*tip+.079f*load,
            side*(-.039f-.072f*walkFold-.026f*load),
            side*(.196f-.137f*walkFold+.012f*breathe+.311f*load+.021f*tip)));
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
            // The coat follows the step, then the hem follows the coat. Use
            // the direct inputs for authored poses that bypass Unshielded.
            float cloth=lastSample<0?speed:drape;
            float lag=lastSample<0?speed:tail;
            float pull=lastSample<0?0:gust;
            Child(cape,Rotate(m*(.034f*Wave(2.66f*t)+.211f*cloth+.035f*sweepPhase),
                m*(.049f*Wave(t*2.6f)+.061f*strike-.13f*pull),m*(.023f*Wave(3.62f*t)+.065f*sweepPhase)));
            Child(hem,Rotate(m*(.052f*Wave(2.66f*t-.673f)+.143f*lag-.071f*sweepPhase),
                m*(.079f*Wave(2.6f*t-.76f)-.121f*pull),m*(.046f*Wave(3.62f*t-1.3f)-.048f*sweepPhase)));
            Child(knot,Rotate(m*(.058f*Wave(t*3.15f)+.079f*sweepPhase),m*(-.062f*Wave(t*3.6f)+.32f*cloth-.23f*pull),m*(.05f*Wave(t*4.3f)-.073f*sweepPhase)));break;
        case 'G':
            Child(chain,Rotate(m*(.048f*Wave(3.04f*t)-.124f*speed+.108f*sweepPhase),m*(.028f*Wave(3.68f*t)-.087f*gust),m*(.035f*Wave(3.82f*t)+.106f*gust+.052f*counter)));
            Child(fire,Rotate(.017f*m*Wave(14*t),.022f*m*Wave(16*t),.014f*m*Wave(19.6f*t)));break;
        }
        for(int j=0;j<Pose.Length;j++)if(!Pose[j].Valid)return false;
        return true;
    }
}
