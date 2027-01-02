namespace NurgleReserve;
internal enum Cue { Rest, Run, Charge, Melee, Duel, Fire, Guard, Death }
internal static class ViewSize {
    internal static float Scale(string key)=>key switch {"kugath"=>1.03f,"nurglings"=>1.23f,"plaguebearers"=>1.24f,"beast"=>1.08f,"grinder"=>1.56f,"chosen"=>1.34f,_=>1};
}

// Presentation consumes state. It does not execute attacks, award kills or affect movement.
internal sealed class Motion {
    readonly Animation art;
    readonly Joint[] current;
    readonly int salt;
    int walkCycle,attacks;
    string name="idle";
    float phase,blend;
    bool first=true;
    Cue prev;
    internal string Action=>name;
    internal float Phase=>phase;
    internal Joint[] Release(bool rider){
        name="shoot";phase=rider?72f/114:18f/82;
        blend=1;first=false;prev=Cue.Fire;
        return Pose(art.Tracks[name],phase);
    }
    internal Motion(Animation data,int id){
        art=data;current=new Joint[data.Rig.Parents.Length];salt=id&int.MaxValue;
        phase=(salt%61)/61f;
    }
    string Select(Cue cue,float speed,float forward,float deltaYaw){
        if(cue==Cue.Death)return (salt&1)!=0&&art.Tracks.ContainsKey("fall")?"fall":"death";
        if(name=="death"||name=="fall")return name;
        if(cue==Cue.Fire&&art.Tracks.ContainsKey("shoot")){
            if(prev!=Cue.Fire&&name!="shoot"&&name!="salvo")return "shoot";
            if((name=="shoot"||name=="salvo")&&phase<1)return name;
            return name=="shoot"&&art.Tracks.ContainsKey("salvo")?"salvo":"shoot";
        }
        if((name=="shoot"||name=="salvo")&&phase<.96f&&speed<.2f)return name;
        if(cue==Cue.Guard)return "guard";
        if((name is "strike" or "sweep" or "heavy" or "leap")&&phase<.98f&&
            (cue==Cue.Duel||speed<(cue==Cue.Melee?2.6f:.55f)))return name;
        if(cue==Cue.Duel||cue==Cue.Melee&&speed<1.2f){
            int index=(salt+(attacks++))&3;
            return index switch{1=>"heavy",2=>"sweep",3 when art.Tracks.ContainsKey("leap")=>"leap",_=>"strike"};
        }
        if(speed>.16f){
            if(forward<-.32f&&art.Tracks.ContainsKey("back"))return "back";
            if(cue==Cue.Charge&&art.Tracks.ContainsKey("charge"))return "charge";
            return (cue==Cue.Run||speed>4.9f)&&art.Tracks.ContainsKey("run")?"run":"walk";
        }
        if(Math.Abs(deltaYaw)>19)return deltaYaw<0?"left":"right";
        if((name is "idle" or "rest" or "look")&&phase<1)return name;
        return name=="idle"?(((walkCycle++ + salt)&1)==0?"rest":"look"):"idle";
    }
    internal Joint[] Step(float dt,float distance,float forward,float deltaYaw,Cue cue){
        dt=Math.Clamp(dt,0,.085f);
        float speed=dt>.0001f?distance/dt:0;
        string next=Select(cue,speed,forward,dt>.0001f?deltaYaw/dt:0);prev=cue;
        if(next!=name){
            name=next;phase=0;blend=0;
        }
        var clip=art.Tracks[name];
        bool move=name is "walk" or "run" or "back" or "charge";
        bool turn=name is "left" or "right";
        bool death=name is "death" or "fall";
        if(phase>=1&&!death)phase=0;
        float step=dt/clip.Duration;
        if(move&&clip.Distance>.1f)step=Math.Clamp(distance/(ViewSize.Scale(art.Rig.Key)*clip.Distance),step*.48f,step*1.85f);
        if(turn)step=Math.Min(.2f,Math.Abs(deltaYaw)/90);
        phase+=step;
        phase=move||turn?phase%1:Math.Min(phase,1);
        blend=first?1:Math.Min(1,blend+dt*(move||turn?6:8));
        first=false;
        return Pose(clip,phase,blend);
    }
    internal Joint[] Pose(Track clip,float pos,float mix=1){
        float cursor=Math.Clamp(pos,0,1)*(clip.Frames-1);
        int frame=Math.Min((int)cursor,clip.Frames-2),n=current.Length;
        float t=cursor-frame;
        for(int i=0;i<n;i++){
            int j=frame*n+i;var value=clip.Keys[j].Mix(clip.Keys[j+n],t);
            current[i]=mix>=1?value:current[i].Mix(value,mix);
        }
        return current;
    }
}
