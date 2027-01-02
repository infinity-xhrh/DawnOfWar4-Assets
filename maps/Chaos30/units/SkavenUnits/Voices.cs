using KingArt.Audio;
using KingArt.Application;
using KingArt.RTSCamera.Public;
using UnityEngine.Audio;
using System.Runtime.InteropServices;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Results=Il2CppSystem.Collections.Generic.IReadOnlyList<KingArt.Audio.ShoutDatabase.Result>;

namespace SkavenUnits;

// Transient presentation state only. One foreground order, two nearby calls,
// three efforts, three looping weapons, and three short effects at most.
internal static class Voices
{
    const int N=12;
    sealed class Channel {
        internal AudioSource Source;
        internal int Owner=-1;
        internal Definition Type;
        internal Cue Cue;
        internal float Until;
        internal void Stop(){
            if(Source!=null){Source.Stop();Source.clip=null;}
            Owner=-1;Type=null;Until=0;
        }
    }
    static readonly Channel[] channels=new Channel[N];
    static readonly AudioClip[,,] clips=new AudioClip[Roster.Count,(int)Cue.Count,4];
    static readonly int[,] count=new int[Roster.Count,(int)Cue.Count],index=new int[Roster.Count,(int)Cue.Count];
    static readonly IntPtr[] assignments=new IntPtr[Roster.Count];
    static readonly Dictionary<(int,Cue),float> cooldown=new();
    static readonly List<(int,Cue)> retired=new();
    static readonly float[] throttle=new float[4];
    static (int owner,Cue cue,float until) lastCommand;
    static AudioMixerGroup voices,effects;
    static ICameraManager camera;
    static bool failed,init;
    static int made,ready;
    static Results empty;
    internal static void Register(Definition d,ShoutAssignment shouts)=>assignments[d.Index]=shouts.Pointer;
    internal static void Load(ArtStream.Sample pcm){
        if(failed)return;
        int d=pcm.Type,k=(int)pcm.Category;
        if(count[d,k]!=pcm.Take)throw new InvalidDataException("Audio order");
        string name=$"WH3 | {Roster.All[d].Id} {pcm.Category} {pcm.Take}";
        var clip=AudioClip.Create(name,pcm.Data.Length,1,ArtStream.AudioHz,false);
        clips[d,k,pcm.Take]=clip;
        clip.hideFlags=HideFlags.DontUnloadUnusedAsset;
        var samples=new Il2CppStructArray<float>(pcm.Data.Length);
        pcm.Data.AsSpan().CopyTo(samples.AsSpan());
        if(!clip.SetData(samples,0)||clip.samples!=pcm.Data.Length||clip.frequency!=ArtStream.AudioHz)
            throw new InvalidDataException(name);
        count[d,k]++;
        if(++ready==VoiceHashes.Count)Info($"WH3 audio {ready} clips loaded at {ArtStream.AudioHz} Hz, {made} sources");
    }
    internal static void Disable(Exception e){
        if(!failed)Msg.LogWarning("Skaven audio unavailable: "+e.Message);
        failed=true;
    }
    static void Buses(){
        var mixer=AudioManager.Mixer;
        if(mixer==null)throw new InvalidDataException("Game mixer");
        AudioMixerGroup[] groups=mixer.FindMatchingGroups("");
        AudioMixerGroup Match(params string[] names){
            foreach(string s in names){
                foreach(var g in groups)if(g.name.Equals(s,StringComparison.OrdinalIgnoreCase))return g;
                foreach(var g in groups)if(g.name.Contains(s,StringComparison.OrdinalIgnoreCase))return g;
            }
            return null;
        }
        voices=Match("VO_Gameplay","Gameplay_VO","Gameplay VO","Unit_Shouts","Shouts","UnitVoice","VO Gameplay","Voice");
        effects=Match("InGameSFX","SFX_InGame","SFX_Weapons","Weapons","SFX","InGame");
        Info($"WH3 audio routes voices={voices?.name} effects={effects?.name}");
        if(voices==null||effects==null)throw new InvalidDataException("No matching VO/SFX groups");
        init=true;
    }
    internal static bool Warm(){
        if(failed||ready==0||made>=N)return false;
        try{
            if(!init)Buses();
            else{
                var obj=new GameObject("Skaven | battle audio "+made);
                var s=obj.AddComponent<AudioSource>();s.playOnAwake=false;s.loop=false;
                s.dopplerLevel=0;s.spatialBlend=0;s.reverbZoneMix=.33f;
                s.priority=made==0?58:made<=5?92:143;
                channels[made++]=new Channel{Source=s};
            }
        }catch(Exception e){Disable(e);}
        return true;
    }
    internal static void Clear(){
        foreach(var player in channels)if(player!=null&&player.Source!=null){
            player.Stop();U.Destroy(player.Source.gameObject);
        }
        foreach(var clip in clips)if(clip!=null)U.Destroy(clip);
        Array.Clear(channels);Array.Clear(clips);Array.Clear(count);Array.Clear(index);Array.Clear(throttle);
        cooldown.Clear();retired.Clear();lastCommand=default;made=ready=0;
        effects=voices=null;camera=null;failed=init=false;empty=null;
    }
    static int Group(Cue cue,bool command)=>command?0:cue<=Cue.Withdraw?1:cue<=Cue.Death?2:3;
    static bool InView(Vector3 pos,float radius=4){
        camera??=ServiceLocator.GetService<ICameraManager>();
        return camera!=null&&camera.IsSphereOnScreen(pos,radius);
    }
    static bool Ready(Definition d,Cue cue)=>made==N&&!failed&&count[d.Index,(int)cue]>0;
    static float VoiceGain(Cue cue,bool command)=>command?.66f:cue switch{
        Cue.Melee=>.31f,Cue.Pain=>.31f,Cue.Death=>.36f,Cue.Fire=>.32f,Cue.Sustain=>.29f,
        Cue.Release=>.27f,Cue.Impact=>.23f,_=>.54f
    };
    static float Gap(Cue cue)=>cue switch{
        Cue.Attack=>10,Cue.Move=>13,Cue.Withdraw=>8,Cue.Melee=>2.68f,Cue.Pain=>2.4f,
        Cue.Death=>.75f,Cue.Impact=>.6f,Cue.Fire=>.34f,Cue.Release=>.24f,_=>1.1f
    };
    static float Now=>Time.time;
    internal static void Call(Definition d,Cue cue,int owner,Vector3 pos,bool command=false){
        if(!Ready(d,cue)||AudioListener.pause)return;
        try{
            float now=Now;
            var key=(owner,cue);
            int group=Group(cue,command);
            bool burst=cue==Cue.Fire||cue==Cue.Release;
            if(!burst&&now<throttle[group])return;
            if(command){
                if(lastCommand.owner==owner&&lastCommand.cue==cue&&now<lastCommand.until)return;
            }else if(now<cooldown.GetValueOrDefault(key)||!InView(pos))return;
            (int start,int end)=group switch{0=>(0,1),1=>(1,3),2=>(3,6),_=>(9,12)};
            Channel player=null;
            for(int i=start;i<end;i++){
                var ch=channels[i];
                if(ch.Owner<0||ch.Until<=now||command){player=ch;break;}
            }
            if(burst&&player==null){
                // Prioritize the start/stop edge over a fading impact, then
                // the same weapon's old tail, then the shortest remaining edge.
                float best=float.MaxValue;
                for(int i=start;i<end;i++){
                    var old=channels[i];
                    float score=old.Until-now-(old.Cue==Cue.Impact?10:old.Owner==owner?5:0);
                    if(score<best){player=old;best=score;}
                }
            }
            if(player==null)return;
            Play(player,d,cue,owner,pos,command);
            cooldown[key]=now+Gap(cue);
            if(command)lastCommand=(owner,cue,now+.46f);
            throttle[group]=now+(command?.20f:group==1?.93f:group==2?.18f:.074f);
        }catch(Exception e){Disable(e);}
    }
    static void Play(Channel p,Definition d,Cue cue,int owner,Vector3 pos,bool command=false){
        var src=p.Source;
        if(src==null)throw new InvalidOperationException("Lost audio source");
        p.Stop();
        int k=(int)cue,i=d.Index,v=index[i,k]++%count[i,k];
        var clip=clips[i,k,v];
        src.clip=clip;src.loop=cue==Cue.Sustain;
        src.outputAudioMixerGroup=k<=(int)Cue.Death?voices:effects;
        src.transform.position=pos;
        src.spatialBlend=command?0:.47f;
        src.rolloffMode=AudioRolloffMode.Linear;src.minDistance=8;src.maxDistance=125;
        src.volume=VoiceGain(cue,command);
        p.Type=d;p.Owner=owner;p.Cue=cue;p.Until=Now+(src.loop?.24f:clip.length);
        src.Play();
    }
    internal static void Barrel(Definition d,int owner,Vector3 pos,Vector3 target){
        if(!Ready(d,Cue.Sustain)||AudioListener.pause)return;
        try{
            if(!InView(pos,5))return;
            float now=Now;
            Channel open=null;
            for(int i=6;i<9;i++){
                var p=channels[i];
                if(p.Owner==owner){
                    p.Until=now+.235f;p.Source.transform.position=pos;
                    if(InView(target))Call(d,Cue.Impact,owner,target);
                    return;
                }
                if(open==null&&p.Owner<0)open=p;
            }
            if(open==null)return;
            Call(d,Cue.Fire,owner,pos);
            Play(open,d,Cue.Sustain,owner,pos);
        }catch(Exception e){Disable(e);}
    }
    internal static void Pump(){
        if(made==0)return;
        float now=Now;
        for(int i=0;i<made;i++){
            var p=channels[i];
            if(p.Owner<0)continue;
            if(failed){p.Stop();continue;}
            if(p.Source==null)continue;
            if(p.Cue==Cue.Sustain){
                if(now<p.Until)continue;
                var pos=p.Source.transform.position;
                var owner=p.Owner;var type=p.Type;
                p.Stop();Call(type,Cue.Release,owner,pos);
            }else if(now>=p.Until&&!p.Source.isPlaying)p.Stop();
        }
        if((Time.frameCount&127)==0||cooldown.Count>384){
            retired.Clear();
            foreach(var entry in cooldown)if(entry.Value<now)retired.Add(entry.Key);
            foreach(var k in retired)cooldown.Remove(k);
            if(cooldown.Count>384)cooldown.Clear();
        }
    }
    static Results Empty()=>empty??=new Il2CppSystem.Collections.Generic.List<ShoutDatabase.Result>().Cast<Results>();
    static Definition Entity(ShoutDatabase db,int member,out int owner){
        owner=member;
        var service=db.EntityService;
        if(member<0||service==null||!service.DoesEntityStillExist(member))return null;
        if(service.TryGetTopEntity(member,out int top)&&top>=0&&service.DoesEntityStillExist(top))owner=top;
        string name=service.GetEntityIdentifier(owner);
        return Roster.ByUnit(name)??Roster.ByModel(name);
    }
    static void Effort(ShoutDatabase db,int owner,int member,Definition d,Cue cue){
        var service=db.EntityService;
        if(d==null||!Ready(d,cue)||service==null||owner<0||
           !service.IsVisibleInFogOfWar(owner,out bool fog)||fog)return;
        if(db.SpatialService.TryGetFloorPosition(member,out var pos)||db.SpatialService.TryGetFloorPosition(owner,out pos))
            Call(d,cue,owner,pos);
    }
    [HarmonyPatch(typeof(ShoutDatabase),nameof(ShoutDatabase.RequestCoDiBark))]
    static class Efforts {
        static bool Prefix(ShoutDatabase __instance,int __0,string __1,ref Results __result){
            if(!Factory.Active)return true;
            try{
                var d=Entity(__instance,__0,out int owner);
                if(d==null)return true;
                Effort(__instance,owner,__0,d,__1=="guttural_melee"?Cue.Melee:Cue.Pain);
                __result=Empty();return false;
            }catch(Exception e){Disable(e);return true;}
        }
    }
    [HarmonyPatch(typeof(ShoutDatabase),nameof(ShoutDatabase.RequestDeathShout))]
    static class Death {
        static bool Prefix(ShoutDatabase __instance,int __0,string __2,int __4,ref Results __result){
            if(!Factory.Active)return true;
            try{
                var d=Roster.ByUnit(__2)??Roster.ByModel(__2);
                int owner=__4;
                d??=Entity(__instance,__0,out owner);
                if(d==null)return true;
                Effort(__instance,owner,__0,d,Cue.Death);
                __result=Empty();return false;
            }catch(Exception e){Disable(e);return true;}
        }
    }
    // Redirect *only* this component's private assignments. Empty native results
    // avoid simultaneous donor barks. No team, order, target or entity is changed.
    internal static Cue? Order(string key){
        if(string.IsNullOrWhiteSpace(key))return null;
        if(key.StartsWith("guttural_")||key.StartsWith("notify_"))return null;
        if(key.Contains("select"))return Cue.Select;
        if(key.Contains("retreat")||key.Contains("withdraw"))return Cue.Withdraw;
        if(key.Contains("stop")||key.Contains("halt"))return Cue.Halt;
        if(key.Contains("attack")||key.Contains("charge")||key.Contains("melee"))return Cue.Attack;
        if(key.Contains("move")||key.Contains("advance")||key.Contains("capture"))return Cue.Move;
        return null;
    }
    static bool Command(ShoutDatabase db,int entity,Cue cue,ref Results result){
        if(!Factory.Active)return true;
        try{
            var d=Entity(db,entity,out int owner);
            if(d==null)return true;
            if(db.EntityService.IsOwner(owner))Call(d,cue,owner,Vector3.zero,true);
            result=Empty();return false;
        }catch(Exception ex){Disable(ex);return true;}
    }
    // The native dispatcher chooses the speaker. Do not derive ownership from
    // a camera focus or change who's selected to produce a line.
    [HarmonyPatch(typeof(ShoutDatabase),nameof(ShoutDatabase.RequestSelectionShout))]
    static class Selected {
        static bool Prefix(ShoutDatabase __instance,int __0,ref Results __result)=>Command(__instance,__0,Cue.Select,ref __result);
    }
    [HarmonyPatch(typeof(ShoutDatabase),nameof(ShoutDatabase.RequestMoveOrderShout))]
    static class Move {
        static bool Prefix(ShoutDatabase __instance,int __0,ref Results __result)=>Command(__instance,__0,Cue.Move,ref __result);
    }
    [HarmonyPatch(typeof(ShoutDatabase),nameof(ShoutDatabase.RequestAttackOrderShout))]
    static class Assault {
        static bool Prefix(ShoutDatabase __instance,int __0,ref Results __result)=>Command(__instance,__0,Cue.Attack,ref __result);
    }
    [HarmonyPatch(typeof(ShoutDatabase),nameof(ShoutDatabase.RequestStopOrderShout))]
    static class Stop {
        static bool Prefix(ShoutDatabase __instance,int __0,ref Results __result)=>Command(__instance,__0,Cue.Halt,ref __result);
    }
    [HarmonyPatch(typeof(ShoutDatabase),nameof(ShoutDatabase.RequestRetreatOrderShout))]
    static class Retreat {
        static bool Prefix(ShoutDatabase __instance,int __0,ref Results __result)=>Command(__instance,__0,Cue.Withdraw,ref __result);
    }
    [HarmonyPatch(typeof(ShoutDatabase),nameof(ShoutDatabase.QueryShout))]
    static class Spoken {
        static bool Prefix(ShoutDatabase __instance,Il2CppSystem.Collections.Generic.List<string> __0,int __1,
                           ShoutAssignment __4,ref Results __result){
            if(!Factory.Active)return true;
            try{
                int i=__4==null?-1:Array.IndexOf(assignments,__4.Pointer);
                var service=__instance.EntityService;
                Definition d=i>=0?Roster.All[i]:null;
                if(d==null&&__4==null)d=Entity(__instance,__1,out _);
                if(d==null)return true;
                if(__0!=null&&service!=null&&__1>=0&&service.DoesEntityStillExist(__1)&&service.IsOwner(__1)){
                    for(int j=0;j<__0.Count;j++)if(Order(__0[j]) is Cue cue){
                        Call(d,cue,__1,Vector3.zero,true);break;
                    }
                }
                __result=Empty();return false;
            }catch(Exception ex){Disable(ex);return true;}
        }
    }
    // Model engine loops include the donor's idle Ork voice. These biological
    // actors use independent battle voices and no engine sound. Keep footsteps.
    [HarmonyPatch(typeof(ModelEngineSoundModule),nameof(ModelEngineSoundModule.RegisterEntity))]
    static class Organics {
        static bool Prefix(ModelEngineSoundModule __instance,int __0){
            if(!Factory.Active)return true;
            try{
                var s=ModelEngineSoundModule.EntityService;
                return s==null||!s.DoesEntityStillExist(__0)||Roster.ByUnit(s.GetEntityIdentifier(__0))==null;
            }catch{return true;}
        }
    }
    [HarmonyPatch(typeof(CombatSoundModule),nameof(CombatSoundModule.PlayRangedAttackSfxAsync))]
    static class Shots {
        static bool Prefix(WeaponSharedData __3){
            if(!Factory.Active||__3==null||failed||made!=N)return true;
            try{
                string name=__3.Identifier;
                if(!name.StartsWith("wpn_skv_",StringComparison.Ordinal))return true;
                foreach(var d in Roster.All)if(d.Shoots&&d.Far==name&&Ready(d,Cue.Sustain))return false;
            }catch{return true;}
            return true;
        }
    }
}
