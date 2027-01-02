namespace KhorneUnits;

[Flags]
internal enum Heard:byte {None=0,Present=1,Moving=2,Charging=4,Fighting=8,Hit=16,Retreat=32,Fell=64}
internal readonly record struct Call(Cue Cue,int Priority,float At,float Until)
{
    internal bool Valid(float now)=>Priority>0&&now<=Until;
}

// One observer per squad, irrespective of how many models, reactions or
// synchronized combat puppets represented it this frame. All time is local.
internal sealed class VoicePolicy
{
    internal Call Line,Effect;
    internal float LastSeen=-100,LastFall=-100,LastPlayed=-100;
    internal bool Introduced;
    readonly float[] allowed=new float[9];
    float marched=-1,quietSince=-100,engaged=-100,charging=-100,retreating=-100;
    bool hit,moved;
    internal static float Cooldown(Cue cue)=>cue switch{
        Cue.Select=>3.2f,Cue.Move=>4,Cue.Attack=>5,Cue.Halt=>2.2f,Cue.Withdraw=>4,
        Cue.Charge=>6,Cue.Melee=>3.4f,Cue.Pain=>4.2f,_=>2.7f};
    // Nearby squads of one type should not keep introducing themselves in turn.
    internal static float GroupCooldown(Cue cue)=>cue switch{
        Cue.Select=>9,Cue.Move=>3.5f,Cue.Attack or Cue.Charge=>4,
        Cue.Melee=>1.8f,Cue.Pain=>2.2f,_=>2};
    void Offer(Cue cue,int priority,float t,float ttl)
    {
        if(t<allowed[(int)cue])return;
        ref Call request=ref (cue<Cue.Charge?ref Line:ref Effect);
        if(request.Valid(t)&&(request.Priority>priority||request.Priority==priority&&request.Cue==cue))return;
        request=new(cue,priority,t,t+ttl);
    }
    internal void Input(Cue cue,float t)
    {
        if(t-LastSeen>.2f||cue>Cue.Withdraw)return;
        // An accepted order supersedes a pending automatic response, even if
        // the new line itself is still on cooldown.
        if(Line.Cue!=cue)Line=default;
        Offer(cue,8,t,1.45f);
    }
    internal void Observe(Heard events,float t)
    {
        if((events&Heard.Fell)!=0){
            LastFall=t;
            Offer(Cue.Death,7,t,.85f);
        }
        if((events&Heard.Present)==0){
            if(t-LastSeen>.16f){
                Line=default;if(Effect.Cue!=Cue.Death)Effect=default;
                marched=-1;hit=moved=false;
            }
            return;
        }
        LastSeen=t;
        bool close=(events&Heard.Fighting)!=0, rush=(events&Heard.Charging)!=0;
        bool retreat=(events&Heard.Retreat)!=0,hurt=(events&Heard.Hit)!=0;
        if(!Introduced){
            Introduced=true;
            if(!close&&!rush&&!retreat)Offer(Cue.Select,2,t,5.6f);
        }
        if(retreat){
            if(t-retreating>1.4f)Offer(Cue.Withdraw,6,t,1.8f);
            retreating=t;
        }else if(rush||close){
            if(Line.Cue==Cue.Move&&Line.Priority<8)Line=default;
            if(t-engaged>2.8f)Offer(Cue.Attack,5,t,2.5f);
            if(rush){
                if(t-charging>1.5f)Offer(Cue.Charge,5,t,.95f);
                charging=t;
            }else if(close&&t-charging>.7f)Offer(Cue.Melee,1,t,.42f);
            engaged=t;
        }
        if(hurt&&!hit)Offer(Cue.Pain,4,t,.5f);
        hit=hurt;
        if((events&Heard.Moving)!=0&&!close&&!rush&&!retreat&&t-engaged>2.2f){
            if(marched<0)marched=t;
            if(!moved&&t-marched>=.17f){
                moved=true;
                if(t-LastPlayed>1.5f)Offer(Cue.Move,3,t,1.9f);
            }
            quietSince=t;
        }else if(t-quietSince>.4f){moved=false;marched=-1;}
    }
    internal void Played(Cue cue,float now)
    {
        LastPlayed=now;
        allowed[(int)cue]=now+Cooldown(cue);
        if(cue<Cue.Charge)Line=default;
        else Effect=default;
        if(cue==Cue.Charge&&Line.Cue==Cue.Attack&&Line.Priority<8)Line=default;
        if(cue==Cue.Attack&&Effect.Cue==Cue.Charge)Effect=default;
    }
}
