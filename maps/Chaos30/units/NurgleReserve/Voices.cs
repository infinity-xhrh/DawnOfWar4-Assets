using UnityEngine.Audio;
using KingArt.Audio;
using KingArt.Entities;
using KingArt.RTSCamera.Public;
using KingArt.BattleLib.Messages.Public;
using KingArt.BattleLib.Entities.Control;
using System.Collections.Concurrent;
using Squad=KingArt.BattleLib.Entities.Unit;
using KingArt.Selection;
namespace NurgleReserve;

// Speech never issues an order. Every cue is triggered by a local selection,
// an already accepted command, a visible puppet, or the native shot timeline.
internal static class Voices {
    const int Channels=10,Speech=3;
    const string Daemon="unit_c30_greatuncleanone_default",Marines="unit_c30_plaguemarines_default";
    static readonly Dictionary<(string,SoundCue),List<AudioClip>> clips=new();
    static readonly Dictionary<(string,SoundCue),int> next=new();
    static readonly Dictionary<int,Speaker> speakers=new();
    static readonly ConcurrentQueue<(int epoch,int id,string key)> seen=new();
    static readonly ConcurrentQueue<(int epoch,int id,string key)> deaths=new();
    static readonly List<int> gone=new();
    static readonly AudioSource[] pool=new AudioSource[Channels];
    static readonly int[] users=new int[Channels];
    static readonly float[] busy=new float[Channels];
    static readonly SoundCue[] playing=new SoundCue[Channels];
    static readonly bool[] check=new bool[Channels];
    static AudioMixerGroup speechGroup,sfxGroup;
    static int warmed,frame,lastOrderId=-1;
    static bool want,disabled;
    static float recentCommand=-10,ambientAt=-10;
    static SoundCue lastOrder;
    static readonly Queue<(int id,SoundCue kind,float until)> delayed=new();
    sealed class Speaker {
        internal string Key;
        internal float Born,Last=-10,LastPain=-10,LastMelee=-10,LastDeath=-10;
        internal bool Introduced,Seen;
        internal float Health=-1;
        internal Vector3 Pos;
        internal int VisibleAt=-1000;
        internal int RoutineAt=-1;
    }
    internal static bool Warming=>want&&!disabled&&warmed<Channels;
    internal static void Disable(){disabled=true;}
    static string Key(string id)=>id switch {
        Daemon=>"unclean",Marines=>"marines",
        _=>id!=null&&id.StartsWith("unit_nrv_",StringComparison.Ordinal)?Roster.Find(id)?.Key:null
    };
    static int Score(string name,bool speech){
        string s=name.ToLowerInvariant().Replace(" ","").Replace("_","").Replace("-","");
        if(speech){
            if(s=="vogameplay")return 100;
            if(s.Contains("vogameplay"))return 90;
            if(s.Contains("gameplayvo"))return 84;
            if(s=="shouts"||s=="unitshouts")return 70;
            if(s.Contains("shout")&&!s.Contains("radio"))return 60;
            if(s=="vo"||s=="voices")return 30;
        }else{
            if(s=="ingamesfx"||s=="sfxingame")return 100;
            if(s=="sfx"||s=="gameplaysfx")return 85;
            if(s.Contains("ingamesfx"))return 70;
            if(s.Contains("weapon")&&!s.Contains("ui"))return 55;
        }
        return 0;
    }
    static void Mixer(){
        var mixer=AudioManager.Mixer;
        if(mixer==null)throw new InvalidOperationException("Native audio mixer unavailable");
        int a=0,b=0;
        var groups=mixer.FindMatchingGroups("");
        foreach(var g in groups){
            if(g==null)continue;
            int s=Score(g.name,true),fx=Score(g.name,false);
            if(s>a){speechGroup=g;a=s;}
            if(fx>b){sfxGroup=g;b=fx;}
        }
        if(speechGroup==null||sfxGroup==null)throw new InvalidOperationException($"No suitable mixer groups. VO={speechGroup?.name} SFX={sfxGroup?.name}");
        Info($"Audio output follows VO {speechGroup.name} and SFX {sfxGroup.name}.");
    }
    internal static void Warm(){
        if(warmed==0)Mixer();
        int i=warmed;
        var go=new GameObject("NRV voice "+i);
        try{
            go.hideFlags=HideFlags.HideAndDontSave;
            var source=go.AddComponent<AudioSource>();
            source.playOnAwake=false;source.loop=false;source.dopplerLevel=0;
            source.rolloffMode=AudioRolloffMode.Linear;
            source.minDistance=18;source.maxDistance=85;source.spread=34;
            source.priority=i==0?40:i<Speech?81:111;
            source.outputAudioMixerGroup=i<Speech?speechGroup:sfxGroup;
            pool[i]=source;users[i]=-1;busy[i]=-1;warmed++;
        }catch{U.Destroy(go);throw;}
    }
    internal static void Receive(string key,object item){
        if(disabled)return;
        if(item is Complete){
            Info("Voice ready "+key+" clips="+clips.Where(p=>p.Key.Item1==key).Sum(p=>p.Value.Count));
            return;
        }
        var sound=(SoundBlock)item;
        var code=(key,sound.Kind);
        if(!clips.TryGetValue(code,out var list))clips.Add(code,list=new());
        var clip=AudioClip.Create("NRV_"+key+"_"+sound.Kind+"_"+list.Count,sound.Data.Length,1,24000,false);
        if(clip==null)throw new InvalidOperationException("AudioClip unavailable");
        clip.hideFlags=HideFlags.HideAndDontSave;
        try{
            var pcm=new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<float>(sound.Data.Length);
            sound.Data.AsSpan().CopyTo(pcm.AsSpan());
            if(!clip.SetData(pcm,0)||clip.samples!=sound.Data.Length||clip.frequency!=24000)throw new InvalidDataException("Audio upload "+clip.name);
            list.Add(clip);want=true;
        }catch{U.Destroy(clip);throw;}
    }
    static Speaker Register(int id,string key){
        if(!speakers.TryGetValue(id,out var s)||s.Key!=key){
            if(speakers.Count>=512)return null;
            speakers[id]=s=new Speaker{Key=key,Born=Time.unscaledTime};
            Media.Want(key);
        }
        return s;
    }
    // The two existing projects are optional. No type reference, rewrite or
    // registration of their definitions. Observe their model identifiers only.
    internal static void Legacy(int id,string model){
        if(!Active||seen.Count>=256)return;
        var k=model switch {"c30_greatuncleanone"=>"unclean","md_c30_plaguemarines_bolter" or "md_c30_plaguemarines_launcher"=>"marines",_=>null};
        if(k!=null)seen.Enqueue((Theatre.Epoch,id,k));
    }
    internal static void LegacyDeath(int id,string identifier){
        if(!Active||deaths.Count>=256)return;
        if(identifier==Daemon||identifier==Marines)
            deaths.Enqueue((Theatre.Epoch,id,identifier==Daemon?"unclean":"marines"));
    }
    static Cue LegacyAction(int id){
        var combat=Battle.CombatSystem;
        const WeaponIterationMode members=WeaponIterationMode.IncludeMembers;
        if(combat.IsInCombat(id,members,CombatInteractionType.Melee))return Cue.Melee;
        return combat.IsInCombat(id,members,CombatInteractionType.Ranged)?Cue.Fire:Cue.Rest;
    }
    static bool Audible(Vector3 point){
        var cam=ServiceLocator.GetService<ICameraManager>();
        return cam!=null&&cam.IsSphereOnScreen(point,5);
    }
    static bool Play(string key,int id,SoundCue cue,Vector3 point,bool command=false){
        if(!Active||disabled||warmed<Channels)return false;
        var code=(key,cue);
        if(!clips.TryGetValue(code,out var sounds)||sounds.Count==0)return false;
        if(AudioManager.Instance==null||AudioManager.Instance.SoundSystemDisabled||AudioListener.pause)return false;
        bool sfx=cue is SoundCue.Launch or SoundCue.Flight or SoundCue.Impact;
        if(!command&&!Audible(point))return false;
        float now=Time.unscaledTime;
        if(!command&&!sfx&&now<ambientAt)return false;
        int ch=command?0:-1;
        if(command){
            if(now-recentCommand<.24f||id==lastOrderId&&lastOrder==cue&&now-recentCommand<1.25f)return false;
        }else{
            for(int i=sfx?Speech:1;i<(sfx?Channels:Speech);i++){
                if(busy[i]<=now||!pool[i].isPlaying){ch=i;break;}
                if(!sfx&&users[i]==id&&cue==SoundCue.Death){ch=i;break;}
            }
            if(ch<0)return false;
        }
        int pick=next.TryGetValue(code,out int previous)?previous%sounds.Count:0;
        var clip=sounds[pick];if(clip==null)return false;
        var channel=pool[ch];
        if(channel==null||channel.outputAudioMixerGroup==null)return false;
        if(command){
            lastOrderId=id;lastOrder=cue;recentCommand=now;
            for(int i=1;i<Speech;i++)if(users[i]==id&&busy[i]>now)Stop(i);
        }else if(!sfx){
            if(users[0]==id&&busy[0]>now)return false;
            for(int i=1;i<Speech;i++)if(i!=ch&&users[i]==id&&busy[i]>now)return false;
        }
        if(channel.isPlaying)channel.Stop();
        channel.clip=clip;channel.transform.position=point;
        channel.spatialBlend=command?0:sfx?.87f:.71f;
        channel.volume=cue switch {
            SoundCue.Flight=>.21f,SoundCue.Launch=>.62f,SoundCue.Impact=>.72f,
            SoundCue.Pain=>.39f,SoundCue.Melee=>.48f,SoundCue.Death=>.60f,
            _=>command?.86f:.56f
        };
        channel.Play();
        users[ch]=id;playing[ch]=cue;next[code]=pick+1;busy[ch]=now+clip.length;
        if(!sfx)ambientAt=now+(command?.50f:.80f);
        return true;
    }
    internal static void Effect(string key,int id,SoundCue cue,Vector3 p){
        try{Play(key,id,cue,p);}catch(Exception ex){Media.Warn(ex);}
    }
    static void Stop(int i){
        if(pool[i]!=null){pool[i].Stop();pool[i].clip=null;}
        busy[i]=-1;users[i]=-1;check[i]=false;
    }
    internal static void FollowFlight(int id,Vector3 pos){
        if(!Active||disabled)return;
        for(int i=Speech;i<warmed;i++)if(users[i]==id&&playing[i]==SoundCue.Flight&&pool[i]!=null){
            pool[i].transform.position=pos;break;
        }
    }
    internal static void EndFlight(int id){
        for(int i=Speech;i<warmed;i++)if(users[i]==id&&playing[i]==SoundCue.Flight)Stop(i);
    }
    // Poll the local UI state after selection messages have been applied.
    // A battle selection relay can describe a remote slot or an intermediate
    // selection with no main entity. It is not a reliable local click signal.
    static int selected=-1,expected=-1;
    static float expectedUntil=-1;
    static SoundCue requested;
    static bool attackMove;
    static void Selection(){
        if(!Active||disabled||speakers.Count==0)return;
        var ui=ServiceLocator.GetService<ISelectionManager>();
        if(ui==null)return;
        int next=ui.MainSelection;
        if(next==selected)return;
        selected=next;
        if(next>=0)Input(next,SoundCue.Select);
    }
    // The simulation also sends these same acknowledgements for auto-acquire,
    // rally and AI. Match at most one acknowledgement to an actual local order.
    internal static void Request(SoundCue cue,bool either=false){
        if(!Active||disabled)return;
        expected=-1;
        try{
            var ui=ServiceLocator.GetService<ISelectionManager>();
            var id=ui?.MainSelection??-1;
            if(id<0||!Battle.UnitSystem.TryGetUnit(id,out Squad actor)||Key(actor.Identifier)==null)return;
            requested=cue;attackMove=either;
            expectedUntil=Time.unscaledTime+2.5f;expected=id;
        }catch(Exception e){Media.Warn(e);}
    }
    internal static void Accepted(int id,SoundCue cue){
        if(!Active||disabled||id<0||id!=expected||Time.unscaledTime>expectedUntil||cue!=requested&&!attackMove)return;
        expected=-1;
        Input(id,requested);
    }
    static void Input(int id,SoundCue cue){
        if(!Active||disabled)return;
        try{
            if(!Battle.UnitSystem.TryGetUnit(id,out Squad actor)||Key(actor.Identifier) is not {} key)return;
            bool mine=PuppetFactory.Instance?.EntityService?.IsOwner(id)==true;
            if(!mine)return;
            var speaker=Register(id,key);if(speaker==null)return;
            speaker.Introduced=true;
            if(warmed==Channels&&clips.ContainsKey((key,cue)))Play(key,id,cue,default,true);
            else if(delayed.Count<8)delayed.Enqueue((id,cue,Time.unscaledTime+1.1f));
        }catch(Exception ex){Media.Warn(ex);}
    }
    internal static bool Replaced(int id){
        // These legacy squads inherit Ork responses. Keep them until their own
        // bank is available. Never mute a stock squad or an unrelated shout.
        if(!Active||disabled||warmed<Channels||!speakers.TryGetValue(id,out var s)||s.Key!="marines")return false;
        try{return clips.ContainsKey((s.Key,SoundCue.Attack))&&Battle.UnitSystem.TryGetUnit(id,out Squad actor)&&actor.Identifier==Marines;}
        catch{return false;}
    }
    internal static void Observe(string key,int owner,Vector3 p,Cue action){
        if(!Active||disabled)return;
        try{
            var s=Register(owner,key);if(s==null)return;
            var now=Time.unscaledTime;
            s.VisibleAt=frame;s.Pos=p;s.Seen=true;
            if(!s.Introduced){
                if(now-s.Born>2.7f||action is Cue.Melee or Cue.Duel or Cue.Fire)s.Introduced=true;
                else if(action==Cue.Rest&&s.RoutineAt!=frame){
                    s.RoutineAt=frame;
                    if(Play(key,owner,key=="marines"?SoundCue.Ready:SoundCue.Select,p))s.Introduced=true;
                }
            }
            // An earlier squad can own the ambient slot when a shot begins.
            // Keep the opportunity open during aim/fire, once per squad/frame.
            if(s.RoutineAt==frame||now<ambientAt)return;
            bool melee=action is Cue.Melee or Cue.Duel;
            if(melee&&now-s.LastMelee>6.7f&&now-s.Last>.65f){
                s.RoutineAt=frame;
                if(Play(key,owner,s.LastMelee<0?SoundCue.Attack:SoundCue.Melee,p)){s.LastMelee=now;s.Last=now;}
            }else if(action==Cue.Fire&&now-s.Last>8f){
                s.RoutineAt=frame;
                if(Play(key,owner,SoundCue.Attack,p))s.Last=now;
            }
        }catch(Exception ex){Media.Warn(ex);}
    }
    internal static void Fallen(string key,int owner,Vector3 p){
        if(!Active||disabled)return;
        try{
            if(!speakers.TryGetValue(owner,out var s)||frame-s.VisibleAt>15)return;
            float now=Time.unscaledTime;
            if(now-s.LastDeath<4)return;
            s.LastDeath=now;Play(key,owner,SoundCue.Death,p);
        }catch(Exception ex){Media.Warn(ex);}
    }
    static void Process(){
        frame++;
        for(int i=0;i<32&&seen.TryDequeue(out var e);i++)
            if(e.epoch==Theatre.Epoch)Register(e.id,e.key);
        for(int i=0;i<32&&deaths.TryDequeue(out var hit);i++){
            if(hit.epoch!=Theatre.Epoch||!speakers.TryGetValue(hit.id,out var listener)||listener.Key!=hit.key)continue;
            Fallen(hit.key,hit.id,listener.Pos);
        }
        if(!Active||disabled)return;
        float now=Time.unscaledTime;
        Selection();
        if(delayed.Count>0){
            var job=delayed.Peek();
            if(now>job.until||!speakers.TryGetValue(job.id,out var who))delayed.Dequeue();
            else if(warmed==Channels&&clips.ContainsKey((who.Key,job.kind))){delayed.Dequeue();Input(job.id,job.kind);}
        }
        for(int i=0;i<warmed;i++){
            if(users[i]<0)continue;
            if(busy[i]<=now&&!pool[i].isPlaying)Stop(i);
        }
        if(speakers.Count==0)return;
        gone.Clear();
        foreach(var pair in speakers){
            int id=pair.Key;
            if((id&7)!=(frame&7))continue;
            var s=pair.Value;
            if(!Battle.UnitSystem.TryGetUnit(id,out Squad unit)||Key(unit.Identifier)!=s.Key){
                if(now-s.Born>.55f)gone.Add(id);
                continue;
            }
            var hp=Battle.CombatSystem.GetDamageModel(unit.DamageModelId).CurrentHealth;
            if(s.Key is "marines" or "unclean"&&hp>0){
                var pos=unit.Position;var p=new Vector3(pos.X,0,-pos.Y);
                var system=PuppetFactory.Instance?.EntityService;
                if(system!=null&&system.IsVisibleInFogOfWar(id,out bool fog)&&!fog&&Audible(p)){
                    p.y=Assets.Code.BattleUtil.BattlefieldUtilExtension.GetFloorHeight(pos)+1.4f;
                    var cam=ServiceLocator.GetService<ICameraManager>()?.MainCamera??Camera.main;
                    if(cam!=null){
                        var v=cam.WorldToViewportPoint(p);
                        if(v.x>=0&&v.x<=1&&v.y>=0&&v.y<=1&&v.z>0)Observe(s.Key,id,p,LegacyAction(id));
                    }
                }
            }
            if(s.Seen&&frame-s.VisibleAt<=12){
                if(hp<=0&&s.Health>0)Fallen(s.Key,id,s.Pos);
                else if(hp>0&&s.Health>hp&&now-s.LastPain>9&&now-s.Last>2){
                    if(Play(s.Key,id,SoundCue.Pain,s.Pos))s.LastPain=now;
                }
            }
            s.Health=hp;
        }
        foreach(int id in gone)speakers.Remove(id);
    }
    internal static void Pump(){try{Process();}catch(Exception ex){Media.Warn(ex);Disable();}}
    internal static void Clear(){
        for(int i=0;i<warmed;i++){
            Stop(i);if(pool[i]!=null)U.Destroy(pool[i].gameObject);pool[i]=null;
        }
        foreach(var group in clips.Values)foreach(var clip in group)if(clip!=null)U.Destroy(clip);
        clips.Clear();next.Clear();speakers.Clear();seen.Clear();deaths.Clear();delayed.Clear();gone.Clear();
        expected=selected=-1;expectedUntil=-1;attackMove=false;
        speechGroup=sfxGroup=null;disabled=want=false;warmed=frame=0;lastOrderId=-1;ambientAt=recentCommand=-10;
    }
}

[HarmonyPatch]
static class LocalIntent {
    static IEnumerable<System.Reflection.MethodBase> TargetMethods()=>typeof(Game)
        .GetMethods(System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public)
        .Where(m=>m.Name is nameof(Game.Move) or nameof(Game.Attack) or nameof(Game.AttackMove));
    static void Prefix(System.Reflection.MethodBase __originalMethod){
        if(!Active)return;
        Voices.Request(__originalMethod.Name==nameof(Game.Move)?SoundCue.Move:SoundCue.Attack,
            __originalMethod.Name==nameof(Game.AttackMove));
    }
}
[HarmonyPatch(typeof(ShoutTriggerListener),"HandleGivenOrderAccepted")]
static class SpokenOrder {
    static void Postfix(RelayMessage<GivenOrderAcceptedMessage> __0){
        if(!Active)return;
        try{
            var msg=__0?.RelayedMessage;if(msg==null)return;
            switch(msg.AcceptedOrderType){
                case GivenOrderType.Move:Voices.Accepted(msg.EntityId,SoundCue.Move);break;
                case GivenOrderType.AttackMelee:case GivenOrderType.AttackRanged:Voices.Accepted(msg.EntityId,SoundCue.Attack);break;
            }
        }catch(Exception e){Media.Warn(e);}
    }
}
[HarmonyPatch(typeof(ShoutDatabase),"TryGetShoutItem")]
static class ReplacedResponse {
    static bool Prefix(int __1,ref bool __result){
        if(!Voices.Replaced(__1))return true;
        __result=false;return false;
    }
}
