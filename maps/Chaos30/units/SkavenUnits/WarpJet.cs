using Vector2=System.Numerics.Vector2;
using Vector3=System.Numerics.Vector3;
using static SkavenUnits.FlipBook;
namespace SkavenUnits;

// Kinematic, camera-facing flipbooks for the WH3 layers. This code has no
// simulation handles. It only reads the two endpoints of an already active shot.
internal sealed class WarpJet
{
    internal const int Max=208,Count=Max*4;
    internal readonly Vector3[] Points=new Vector3[Count];
    internal readonly Vector2[] UV=new Vector2[Count];
    internal static readonly int[] Indices=Topology();
    internal int Used{get;private set;}
    Vector3 right,up;
    int previous;
    const float Tau=2*MathF.PI;
    static int[] Topology()
    {
        int[] tris=new int[Max*6];
        for(int j=0;j<Max;j++){
            int p=j*4,k=j*6;
            tris[k]=p;tris[k+1]=p+1;tris[k+2]=p+2;
            tris[k+3]=p;tris[k+4]=p+2;tris[k+5]=p+3;
        }
        return tris;
    }
    internal void Begin(Vector3 r,Vector3 u){
        right=r;up=u;Used=0;
    }
    internal void End(){
        if(Used<previous)Array.Clear(Points,Used*4,(previous-Used)*4);
        previous=Used;
    }
    static float Wrap(float f)=>f-MathF.Floor(f);
    static float Unit(float f)=>Math.Clamp(f,0,1);
    static float Sin(float f)=>MathF.Sin(f);
    static float Cos(float f)=>MathF.Cos(f);
    float Angle(Vector3 v)=>MathF.Atan2(-Vector3.Dot(v,right),Vector3.Dot(v,up));
    internal void Sprite(Flip layer,Vector3 centre,float w,float h,float roll,float age,bool flip=false)
    {
        if(MathF.Min(w,h)<.002f||Used>=Max)return;
        float sn=Sin(roll),cs=Cos(roll);
        var side=(right*cs+up*sn)*(.5f*w);var top=(up*cs-right*sn)*(.5f*h);
        int j=Used++*4;
        Points[j]=centre-side-top;Points[j+1]=centre-side+top;
        Points[j+2]=centre+side+top;Points[j+3]=centre+side-top;
        int t=layer.First+Math.Clamp((int)(age*layer.Count),0,layer.Count-1);
        const float dx=1/2048f;
        float u=(100*(t%20)+2.5f)*dx,v=1-(100*(t/20)+2.5f)*dx;
        float a=u+95*dx,b=v-95*dx;
        if(flip)(a,u)=(u,a);
        UV[j]=new(u,b);UV[j+1]=new(u,v);UV[j+2]=new(a,v);UV[j+3]=new(a,b);
    }
    // A packet travels along a cone, expanding and decelerating. Each layer
    // uses its own source speed and texture; smoke rises outside the hot core.
    internal void Flame(int side,Vector3 start,Vector3 axis,Vector3 lateral,Vector3 rise,float reach,float time,int id,float on,float off)
    {
        float seed=(side==0?.065f:.573f)+.0419f*(id&31);
        float lean=Angle(axis);
        float end=Unit(reach/6f);
        float cone=MathF.Tan(Roster.ConeDegrees*MathF.PI/360f);
        float width=end*Math.Min(3.35f,.186f*reach+.35f);
        float phase=Tau*seed;
        float flare=Unit((on-.04f)*5)*Unit(1-off*4.2f);
        // When firing stops, the last hot particles travel out, then fade into ash.
        bool Visible(float t,float speed)=>t*reach<=on*speed+.05f && t*reach>=off*speed;
        for(int i=0;i<14;i++){
            float t=Wrap(time*(1.06f+i*.048f)+seed+i*.618034f);
            float dist=t*1.12f;
            if(!Visible(dist,FlipBook.Char.Speed*.88f))continue;
            float a=phase+2.4f*i+Sin(time+t*5);
            float radius=t*reach*cone*(.41f+.52f*Wrap(i*.7281f+seed));
            var p=start+axis*(Math.Min(1,dist)*reach)+lateral*(Cos(a)*radius)
                +rise*(Sin(a)*radius*.81f+end*t*t*3.05f);
            float size=width*(.48f+1.85f*t)*Unit(9*t)*Unit(5*(1-t))*Unit(1-off*2.4f);
            Sprite(i%3==0?Plume:i%3==1?FlipBook.Char:Ash,p,size,size*1.15f,phase+a+t,t,(i&1)==1);
        }
        // Hot gases at the impact, in a separate time domain from the muzzle.
        if(on*Core.Speed>=reach&&flare>0){
            for(int j=0;j<5;j++){
                float a=Wrap(seed+.236f*j+time*(1.4f+j*.076f));
                float bend=2.4f*j+phase;
                float size=width*(.65f+.64f*a)*Sin(MathF.PI*a)*flare;
                var impact=start+axis*(reach*(.92f-.068f*a))+lateral*(.48f*width*Cos(bend)*a)+rise*(width*.84f*a*a);
                Sprite(j%3==0?Glow:Ignite,impact,size,size*1.45f,.42f*Sin(a+phase+j),a,(j&1)==0);
            }
        }
        for(int pass=0;pass<4;pass++){
            Flip clip=pass switch{0=>Ball,1=>Fingers,2=>Tongue,_=>Core};
            int count=pass switch{0=>9,1=>13,2=>12,_=>14};
            float speed=Math.Min(4.6f,clip.Speed*.65f/(reach+1));
            for(int i=count-1;i>=0;i--){
                float a=Wrap(time*speed+seed*(pass+1)+i/(float)count);
                float t=a*(1.34f-.34f*a);
                if(!Visible(t,clip.Speed))continue;
                float mark=Wrap(i*.59941f+pass*.137f+seed);
                float angle=phase+2.399963f*i+pass*1.61f+2.6f*a+Sin(a*5+mark*Tau)*.48f;
                float outer=pass==3?.105f:pass==0?.315f:pass==1?.92f:.59f;
                float outward=t*reach*cone*outer*(.35f+.65f*mark);
                float lift=width*(.32f+.25f*mark)*t*t*(pass==3?.33f:1);
                var p=start+axis*(reach*t)+lateral*(outward*Cos(angle))+rise*(outward*.7f*Sin(angle)+lift);
                float jitter=.88f+.27f*mark+.085f*Sin(14*a+i*2.83f);
                float amount=(.40f*end+width*(pass==3?.46f:.89f)*t)*jitter*Unit((1-a)*5.1f);
                if(pass==0)amount*=1.65f;
                float longAxis=(pass==3?3.12f:1.79f)+.25f*Cos(angle);
                float texture=pass==0?Wrap(a+mark):Wrap(.91f*a+.37f*mark);
                Sprite(clip,p,amount,amount*longAxis,lean+(pass==3?.24f:.72f)*Sin(angle),texture,(i&1)==0);
            }
        }
        if(off<=.034f){
            float size=end*(.73f+.14f*Sin(time*33+phase));
            Sprite(Corona,start+axis*.15f,size*1.5f,size*1.56f,lean,0);
            Sprite(Blaze,start+axis*.38f,size*1.15f,size*2.15f,lean,Wrap(time*2.6f+seed));
            Sprite(Pilot,start+axis*.85f,size*1.34f,size*3.18f,lean,Wrap(time*2.08f+phase),true);
        }
        // A few late tongues break the silhouette and rise past the target.
        if(flare>0&&on*Core.Speed>reach*.80f){
            for(int i=0;i<5;i++){
                float a=Wrap(time*(1.55f+.112f*i)+seed+i*.609f);
                float bend=(i%2==0?1:-1)*(.37f+.46f*Wrap(i*.481f+seed));
                float d=.54f+.42f*Wrap(seed+.237f*i);
                var p=start+axis*(reach*(d+.09f*a))+lateral*(width*bend*d*(.63f+a*.56f))
                    +rise*(width*(.14f+.68f*a*a+.21f*Sin(i+phase)));
                float w=width*d*(.32f+.29f*Wrap(i*.341f+seed))*Sin(MathF.PI*a)*flare;
                Sprite(i%2==0?Tongue:Ignite,p,w,w*(1.72f+a),lean*(1-a)*.69f+.21f*Sin(phase+i+a),a);
            }
        }
        for(int i=0;i<20;i++){
            float a=Wrap(time*(1.27f+i%5*.26f)+seed+i*.618034f);
            if(!Visible(a,Core.Speed))continue;
            float angle=phase+i*2.4f+2*a;
            float r=a*reach*cone*(.59f+.41f*Wrap(i*.337f+seed));
            var point=start+axis*(a*reach)+lateral*(r*Cos(angle))+rise*(r*.58f*Sin(angle)+toss(a,end));
            float s=end*(.081f+.086f*Wrap(i*.3729f))*Sin(MathF.PI*a);
            Sprite(Ember,point,s,s*(1.8f+1.6f*Cos(angle)*Cos(angle)),lean+.25f*Cos(angle),a);
        }
        static float toss(float a,float size)=>size*a*a*1.32f;
    }
    internal void Gun(int socket,bool heavy,Vector3 start,Vector3 axis,Vector3 lateral,Vector3 rise,float reach,float time,int id)
    {
        float seed=.0125f*(id&31)+socket*.324f;
        float roll=Angle(axis),t=time*(heavy?12.04f:9.43f)+seed;
        float pulse=Wrap(t),burst=(heavy?1.22f:.83f)*(.90f+.19f*Cos(MathF.Floor(t)*8.9f));
        float size=burst*(1-.75f*pulse);
        var front=start+axis*(size*.58f);
        Sprite(GunSmoke,start+axis*.94f+rise*(.43f+.41f*pulse),1.2f*burst,1.7f*burst,roll+.43f,pulse);
        Sprite(Furnace,start+axis*.1f,size*1.44f,size*1.5f,roll,pulse);
        Sprite(heavy?Cannon:Ratling,front,size*.97f,size*1.89f,roll,pulse,((int)t&1)==1);
        if(heavy)Sprite(Flares,front,size*.51f,size*2.23f,roll+.035f,pulse);
        for(int i=0;i<5;i++){
            float a=Wrap(t*.3f+i*.618034f);
            float angle=6*i+MathF.Floor(t*.3f+i*.618034f)*3.7f+seed;
            var pos=start+(axis*(.24f+1.08f*a)+lateral*(.62f*Sin(angle)*a)+rise*(.54f*a*Cos(angle)))*burst;
            Sprite(heavy?Flint:Splinter,pos,.081f*burst*(1-a),.41f*burst*(1-a),roll+Sin(angle)*.48f,a);
        }
        int traces=heavy?3:4;
        for(int i=0;i<traces;i++){
            float a=Wrap(time*(heavy?4.01f:3.4f)+seed+i/(float)traces);
            float taper=Unit(MathF.Min(a,1-a)*9);
            var p=start+axis*(reach*a)+lateral*(Sin((i+socket)*2.17f)*a*.19f)+rise*(Cos(i*2.71f)*a*.17f);
            float len=Math.Min(2.2f,reach*.102f)*(.82f+seed*.32f)*taper;
            Sprite(Bolt,p,(heavy?.145f:.115f)*taper,len,roll,a);
        }
        var hit=start+axis*reach;
        if(socket==0){
            Sprite(Hit,hit,1.26f*burst,1.35f*burst,roll+1.1f,pulse);
            if(pulse<.38f)Sprite(Arc,hit,.93f*burst,.84f*burst,t,pulse);
        }
        for(int j=0;j<4;j++){
            float a=Wrap(t*.41f+.29f*j);
            float angle=j*2.4f+MathF.Floor(t*.41f+.29f*j);
            Sprite(Splinter,hit+burst*(lateral*Sin(angle)+rise*(.56f+.62f*Cos(angle))-axis*.27f)*a,
                .093f*(1-a),.47f*(1-a),-angle,a);
        }
    }
    // Local-space endpoints measured on the bound WH3 weapons. The gallery
    // samples the exact same points and draw functions as the IV component.
    internal static (int bone,Vector3 tip) Contact(Kind type,int attack,bool second=false){
        // The three attack clips do not alternate arms. Pick the hand that
        // reaches forward on each clip's actual WH3 contact event.
        return type switch {
            Kind.Verminking when second=>(98,new Vector3(-1.265f,0,.15f)),
            Kind.Verminking=>(99,new Vector3(attack==6?3.2f:-3.2f,0,0)),
            Kind.Warlord=>(71,new Vector3(.84f,0,.02f)),
            Kind.Ogres=>(attack==8?25:26,new Vector3(.47f,0,0)),
            Kind.Cannons=>(attack==8?33:32,new Vector3(.94f,.83f,0)),
            Kind.Projectors=>(attack==7?32:33,new Vector3(1.51f,0,0)),
            Kind.GunTeams when attack==7=>(128,new Vector3(.455f,0,0)),
            Kind.GunTeams=>(126,new Vector3(-.18f,.03f,0)),
            Kind.Spears=>(64,new Vector3(1.97f,0,0)),
            _=>(61,new Vector3(.76f,0,0))
        };
    }
    internal void StrikeAt(Kind kind,Vector3 tip,Vector3 prior,float age,float twist)
    {
        if(age<0||age>=1)return;
        bool king=kind==Kind.Verminking, heavy=kind is Kind.Ogres or Kind.Cannons or Kind.Projectors;
        float size=(king?2.3f:heavy?1.85f:kind==Kind.Warlord?1.06f:.79f)*MathF.Sin(MathF.PI*age);
        float roll=Angle(tip-prior);
        if(king){
            Sprite(Glaive,tip,size*1.47f,size*1.68f,roll+twist,age);
            Sprite(Sickle,Vector3.Lerp(tip,prior,.42f),size,size*1.6f,roll,age);
        }else if(heavy)Sprite(kind==Kind.Ogres?Dust:Stomp,tip,size*1.2f,size*1.1f,twist,age);
        else Sprite(kind==Kind.Warlord?Strike:Wisp,tip,size*1.12f,size*1.25f,roll,age);
        for(int j=0;j<(king?11:6);j++){
            float a=j*2.4f+twist;
            var vec=(Cos(a)*right+Sin(a)*up)*(.26f+.29f*Wrap(j*.517f))*size;
            float w=(king?.096f:.069f)*Unit(size*1.72f);
            Sprite(king?Gleam:heavy?Clash:Sparks,tip+vec,w,w*3.36f,a-1.57f,age);
        }
    }
}
