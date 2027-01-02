namespace UnitFoundry;

// Cooldown and range checks live in the native ability system. This class owns the
// secondary state for one vehicle, with no shared charges, frame timer or art state.
internal enum Skill { Fist,Recall,Field,Blast,Repair,Loot }
internal static class Rules
{
    internal const int MainHP=4500,MiniHP=1500,Cost=1500,FieldSeconds=15;
    internal const int Pulse=125,SmallPulse=150,Blast=500;
    internal const int CoreHit=2000,Shock=100,Stun=2,CoreStun=5;
    internal const int MaxCrew=4,ChargeSeconds=45;
    internal const float MainRadius=15,SmallRadius=10,FistRadius=10,CoreRadius=4,
        BlastRadius=6,Grip=4,LootRange=7;
    internal static readonly string[] Key={"fist","recall","field","blast","repair","loot"};
    internal static readonly string[] Label={"火箭铁拳","回收火箭铁拳","特制力场","大爆炸","屁精维修小队","捡拾废料"};
    internal static readonly int[] Cooldown={45,0,60,0,10,1};
    internal static readonly int[] Range={60,0,0,50,0,7};
    internal static readonly float[] Duration={.65f,.4f,.45f,.75f,1.15f,.4f};
    internal static bool Closer(int id,float d,int bestId,float best)=>d<best||(d==best&&(bestId<0||id<bestId));
    internal static int Flight(float distance,int hz,float speed,float acceleration)
    {
        // Solve d = vt + at²/2, then round up to a shared simulation tick.
        float end=MathF.Sqrt(speed*speed+2*acceleration*distance);
        return Math.Max(1,(int)MathF.Ceiling(2*distance*hz/(speed+end)));
    }
    internal static float Ease(int tick,int start,int end)=>Math.Clamp((tick-start)/(float)Math.Max(1,end-start),0,1);
    internal static float Segment(float x,float y,float ax,float ay,float bx,float by)
    {
        float dx=bx-ax,dy=by-ay;
        float t=Math.Clamp(((x-ax)*dx+(y-ay)*dy)/Math.Max(.0001f,dx*dx+dy*dy),0,1);
        x-=ax+dx*t;y-=ay+dy*t;
        return x*x+y*y;
    }
}
internal sealed class Engine
{
    internal int Crew {get;private set;}=Rules.MaxCrew;
    internal int Progress {get;private set;}
    internal int Until {get;private set;}=-1;
    internal int NextPulse {get;private set;}=-1;
    internal int FieldHP {get;private set;}
    internal int Launch=-1,Land=-1,Recall=-1,Return=-1;
    internal bool Out=>Land>=0;
    internal bool Returning=>Return>=0;
    internal bool Shield=>FieldHP>0;
    int seen,previous=-1;
    internal bool Edge(int index,bool casting)
    {
        int mask=1<<index;
        if(!casting){seen&=~mask;return false;}
        if((seen&mask)!=0)return false;
        seen|=mask;return true;
    }
    internal bool Can(Skill skill,int t)=>skill switch{
        Skill.Fist=>!Out,
        Skill.Recall=>Out&&!Returning&&t>=Land,
        Skill.Field=>!Shield,
        Skill.Blast=>Shield && t<Until,
        Skill.Repair=>Crew>0,
        Skill.Loot=>Crew<Rules.MaxCrew,
        _=>false
    };
    internal bool Advance(int tick,int hz)
    {
        if(tick<=previous)return false;
        previous=tick;
        if(Crew<Rules.MaxCrew && ++Progress>=Rules.ChargeSeconds*hz){Crew++;Progress=0;}
        return true;
    }
    internal bool Salvage()
    {
        if(Crew>=Rules.MaxCrew)return false;
        if(++Crew==Rules.MaxCrew)Progress=0;
        return true;
    }
    internal bool SpendCrew()
    {
        if(Crew==0)return false;
        Crew--;return true;
    }
    internal void Raise(int tick,int hz)
    {
        Until=tick+Rules.FieldSeconds*hz;NextPulse=tick+hz;FieldHP=Rules.MainHP;
    }
    internal void ReadShield(int hp)=>FieldHP=Math.Clamp(hp,0,FieldHP);
    internal bool Spend()
    {
        if(!Shield)return false;
        FieldHP=Math.Max(0,FieldHP-Rules.Cost);return true;
    }
    internal bool PulseDue(int t,int hz)
    {
        if(!Shield||t<NextPulse||t>Until)return false;
        NextPulse+=hz;return true;
    }
    internal void Drop(){Until=NextPulse=-1;FieldHP=0;}
    internal void Fire(int t,int hz,float distance)
    {
        Launch=t+Math.Max(1,hz/2);Land=Launch+Rules.Flight(distance,hz,30,5);
        Recall=Return=-1;
    }
    internal void BringBack(int t,int hz,float distance)
    {
        Recall=t;Return=t+Math.Max(hz/2,Rules.Flight(distance,hz,.04f,50));
    }
    internal void Dock()=>Launch=Land=Recall=Return=-1;
}
