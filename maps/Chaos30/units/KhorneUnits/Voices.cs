using System.Collections.Concurrent;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using KingArt.Application;
using KingArt.Audio;
using KingArt.BattleLib.Entities.Control;
using KingArt.BattleLib.Messages.Public;
using KingArt.RTSCamera.Public;
using UnityEngine.Audio;
using Watch=System.Diagnostics.Stopwatch;
using Selection=KingArt.Events.SelectionChangeMessage;

namespace KhorneUnits;

// Presentation only. The listener observes accepted actions, never requests one.
// A line can be skipped if a clip, a visible speaker or a channel is unavailable.
internal static partial class Voices
{
    sealed class Native
    {
        internal readonly Ticket Ticket;
        internal Vector3 Position;
        internal bool Seen,Fell;
        internal Native(Ticket ticket)=>Ticket=ticket;
    }
    sealed class Speaker
    {
        internal readonly int Owner,Type;
        internal readonly VoicePolicy Policy=new();
        internal Vector3 Sum,Position;
        internal int Count;
        internal Heard Flags;
        internal bool InView;
        internal float Focus,Pan,Gain,Seen;
        internal Speaker(int id,int type){Owner=id;Type=type;Seen=now;}
        internal void Reset(){Count=0;Sum=Vector3.zero;Flags=Heard.None;}
    }
    sealed class Channel
    {
        internal AudioSource Source;
        internal Speaker User;
        internal Cue Playing;
        internal float Gain,Pan;
        internal bool Paused;
    }
    const int Channels=3;
    static readonly Channel[] pool=new Channel[Channels];
    static readonly AudioClip[] bank=new AudioClip[VoiceStream.Count];
    static readonly int[,] cycle=new int[VoiceStream.Types,9];
    static readonly float[,] nextGroup=new float[VoiceStream.Types,9];
    static readonly bool[] preferRoar=new bool[VoiceStream.Types];
    static readonly Dictionary<IntPtr,Native> native=new();
    static readonly List<IntPtr> retired=new();
    static readonly Dictionary<int,Speaker> actors=new();
    static readonly List<int> stale=new();
    static volatile ConcurrentQueue<(int owner,Cue cue)> orders;
    static VoiceStream loader;
    static AudioMixerGroup bus;
    static ICameraManager camera;
    static int uploaded,warmed,pace;
    static bool failed;
    static float now,nextLine,nextEffect;
    static long started;
    internal static void Hook(Harmony api)
    {
        void After(string original,string method)
        {
            try{
                var fn=AccessTools.Method(typeof(ShoutTriggerListener),original)??throw new MissingMethodException(original);
                api.Patch(fn,postfix:new HarmonyMethod(typeof(Voices),method));
            }catch(Exception e){Msg.LogWarning("Voice event unavailable "+original+": "+e.Message);}
        }
        After("HandleSelectionChanged",nameof(Selected));
        After("HandleGivenOrderAccepted",nameof(Accepted));
    }
    static void Selected(RelayMessage<Selection> __0)
    {
        if(orders==null)return;
        try{if(__0?.RelayedMessage is {MainSelectionChanged:true} msg)Input(msg.MainSelection,Cue.Select);}
        catch(Exception e){EventError(e);}
    }
    static void Accepted(RelayMessage<GivenOrderAcceptedMessage> __0)
    {
        if(orders==null)return;
        try{
            var msg=__0?.RelayedMessage;if(msg==null)return;
            switch(msg.AcceptedOrderType){
                case GivenOrderType.Move:Input(msg.EntityId,Cue.Move);break;
                case GivenOrderType.AttackMelee:case GivenOrderType.AttackRanged:Input(msg.EntityId,Cue.Attack);break;
                case GivenOrderType.Stop:Input(msg.EntityId,Cue.Halt);break;
            }
        }catch(Exception e){EventError(e);}
    }
    static int warnings;
    static void EventError(Exception e)
    {
        if(Interlocked.Increment(ref warnings)==1)Msg.LogWarning("Voice event: "+e.Message);
    }
    static void Input(int owner,Cue cue)
    {
        var box=orders;
        if(box!=null&&box.Count<64)box.Enqueue((owner,cue));
    }
    static void Mixer()
    {
        var mixer=AudioManager.Mixer;
        if(mixer==null)throw new InvalidOperationException("No game mixer");
        var groups=mixer.FindMatchingGroups("");
        int best=0;
        foreach(var g in groups)
        {
            if(g==null)continue;
            string s=g.name.ToLowerInvariant().Replace("_","").Replace("-","").Replace(" ","");
            int rank=s switch{
                "vogameplay" or "gameplayvo"=>5,
                "vogameplaysettings"=>4,
                "unitshouts" or "shouts"=>2,
                _=>s.Contains("vogameplay")?3:0};
            if(rank>best){bus=g;best=rank;}
        }
        if(bus==null)throw new InvalidOperationException("Gameplay VO group missing");
    }
    static void Source()
    {
        var go=new GameObject("KU voice "+warmed);
        try{
            go.hideFlags=HideFlags.HideAndDontSave;
            var s=go.AddComponent<AudioSource>();
            s.playOnAwake=false;s.loop=false;s.dopplerLevel=0;
            s.spatialBlend=0;s.priority=warmed==0?68:128;
            s.outputAudioMixerGroup=bus;
            if(s.outputAudioMixerGroup!=bus)throw new InvalidOperationException("VO routing");
            pool[warmed]=new Channel{Source=s};
            warmed++;
        }catch{U.Destroy(go);throw;}
    }
    static void Upload(VoiceStream.Sample data)
    {
        int i=VoiceStream.Slot(data.Type,data.Cue,data.Variant);
        string name=$"KU_{Roster.All[data.Type].Art}_{data.Cue}_{data.Variant}_{data.Media}";
        var clip=AudioClip.Create(name,data.PCM.Length,1,VoiceStream.Rate,false);
        if(clip==null)throw new InvalidDataException("Could not create "+name);
        try{
            clip.hideFlags=HideFlags.HideAndDontSave;
            var pcm=new Il2CppStructArray<float>(data.PCM.Length);
            data.PCM.AsSpan().CopyTo(pcm.AsSpan());
            if(!clip.SetData(pcm,0)||clip.samples!=data.PCM.Length||bank[i]!=null)
                throw new InvalidDataException("Could not upload "+name);
            bank[i]=clip;uploaded++;
        }catch{U.Destroy(clip);throw;}
    }
    // Grant the first three introductions a small share during model preload.
    // All later variants use only frames free of art uploads and rig bindings.
    internal static bool Pump(bool spare)
    {
        if(failed||uploaded==bank.Length)return false;
        try
        {
            if(loader==null){
                started=Watch.GetTimestamp();loader=new VoiceStream(Folder);
                orders=new();return true;
            }
            if(!spare&&(uploaded>=3||++pace%9!=0))return false;
            if(bus==null){
                Mixer();
            }else if(warmed<Channels){
                Source();
            }else{
                if(!loader.Take(out object obj))return false;
                if(obj is Exception error)throw error;
                if(obj is not VoiceStream.Sample data)throw new InvalidDataException("Voice data type");
                Upload(data);
            }
            if(uploaded==bank.Length){
                loader.Stop();loader=null;
                Info($"VO_READY clips={uploaded} mixer={bus.name} channels={warmed} ms={(Watch.GetTimestamp()-started)*1000d/Watch.Frequency:F1}");
            }
            return true;
        }catch(Exception e){Disable(e);return true;}
    }

    // The native visual may already be moving before the replacement rig is
    // attached. Track only that gap. Once attached, Actor supplies the same
    // observations without querying the puppet or fog a second time.
    internal static void Track(Ticket ticket)
    {
        if(failed||orders==null)return;
        if(!native.TryGetValue(ticket.Id,out var old)||old.Ticket.Entity!=ticket.Entity||
           old.Ticket.Owner!=ticket.Owner||old.Ticket.Kind!=ticket.Kind)
            native[ticket.Id]=new Native(ticket);
    }
    internal static void Untrack(IntPtr id,bool dead)
    {
        if(native.Remove(id,out var p)&&dead&&p.Seen&&!p.Fell)See(p.Ticket,p.Position,Heard.Fell);
    }
    static void ObserveNative()
    {
        if(native.Count==0)return;
        retired.Clear();
        float dt=Math.Clamp(Time.deltaTime,0,.095f);
        foreach(var row in native){
            var p=row.Value;var t=p.Ticket;
            try{
                var root=t.Root;
                if(root==null){retired.Add(row.Key);continue;}
                if(p.Fell||!root.gameObject.activeInHierarchy||!t.Visible){p.Seen=false;continue;}
                var point=root.position;
                var diff=p.Seen?point-p.Position:Vector3.zero;diff.y=0;
                if(diff.sqrMagnitude>3.24f)diff=Vector3.zero;
                p.Position=point;p.Seen=true;p.Fell=t.Dead;
                See(t,point,p.Fell?Heard.Fell:t.Activity(diff,dt));
            }catch(Exception e){retired.Add(row.Key);EventError(e);}
        }
        foreach(var id in retired)native.Remove(id);
    }
    internal static void See(Ticket ticket,Vector3 position,Heard state)
    {
        if(failed||orders==null)return;
        if(!actors.TryGetValue(ticket.Owner,out var s)||s.Type!=ticket.Kind.Index)
            actors[ticket.Owner]=s=new Speaker(ticket.Owner,ticket.Kind.Index);
        s.Flags|=state;
        if((state&Heard.Present)!=0){s.Sum+=position;s.Count++;}
        else if(s.Count==0)s.Position=position;
    }
    static bool InRange(Speaker s,Camera view,Vector3 ear)
    {
        var point=s.Position+Vector3.up*(s.Type==0?3.7f:1.3f);
        var v=view.WorldToViewportPoint(point);
        float x=(v.x-.5f)*2,y=(v.y-.5f)*2;
        float edge=Math.Max(Math.Abs(x),Math.Abs(y)),distance=(ear-point).magnitude;
        if(v.z<=0||distance>=95||edge>1.12f)return false;
        s.Pan=Math.Clamp(x*.55f,-.6f,.6f);
        s.Focus=1-Math.Min(1,edge);
        s.Gain=(1-.56f*Math.Clamp((distance-24)/67,0,1))*(.75f+.25f*s.Focus);
        return true;
    }
    static bool Occupied(Speaker s,bool line)
    {
        foreach(var c in pool){
            if(c?.User==s)return true;
            if(!line&&c?.User?.Type==s.Type&&c.Playing>=Cue.Charge)return true;
        }
        return false;
    }
    static bool Choose(int slot)
    {
        bool line=slot==0;
        if((line?nextLine:nextEffect)>now)return false;
        Speaker best=null;float score=-1;
        foreach(var s in actors.Values){
            var request=line?s.Policy.Line:s.Policy.Effect;
            if(!request.Valid(now)||!s.InView||Occupied(s,line))continue;
            bool dying=request.Cue==Cue.Death;
            if(!dying&&(s.Count==0||now-s.Policy.LastPlayed<.7f))continue;
            if(request.Priority<8&&now<nextGroup[s.Type,(int)request.Cue])continue;
            if(line&&s.Policy.Effect.Valid(now)){
                if(s.Policy.Effect.Cue==Cue.Death)continue;
                if(request.Priority<8&&s.Policy.Effect.Cue==Cue.Charge&&(s.Type==2||preferRoar[s.Type]))continue;
            }
            if(!line&&!dying&&request.Cue!=Cue.Charge&&s.Policy.Line.Valid(now))continue;
            int type=s.Type;
            if(bank[VoiceStream.Slot(type,request.Cue,0)]==null)continue;
            float value=request.Priority*10+s.Focus+Math.Min(now-request.At,2);
            if(value>score||value==score&&s.Owner<best.Owner){best=s;score=value;}
        }
        if(best==null)return false;
        var cue=(line?best.Policy.Line:best.Policy.Effect).Cue;
        Play(slot,best,cue);
        return true;
    }
    static void Play(int slot,Speaker best,Cue cue)
    {
        bool line=slot==0;
        int kind=best.Type,variant=cycle[kind,(int)cue];
        var clip=bank[VoiceStream.Slot(kind,cue,variant)];
        if(clip==null){variant=0;clip=bank[VoiceStream.Slot(kind,cue,0)];}
        var c=pool[slot];var source=c.Source;
        if(source==null||source.outputAudioMixerGroup==null)throw new InvalidOperationException("Lost VO source");
        c.User=best;c.Playing=cue;c.Paused=false;
        c.Gain=line?.86f:cue switch{Cue.Death=>.62f,Cue.Charge=>.66f,Cue.Pain=>.37f,_=>.43f};
        c.Pan=best.Pan;
        source.clip=clip;source.panStereo=c.Pan;source.volume=best.Gain*c.Gain;source.Play();
        cycle[kind,(int)cue]=(variant+1)%VoiceStream.Variants(cue);
        nextGroup[kind,(int)cue]=now+VoicePolicy.GroupCooldown(cue);
        if(cue is Cue.Attack or Cue.Charge)preferRoar[kind]=cue==Cue.Attack;
        best.Policy.Played(cue,now);
        if(line)nextLine=now+clip.length+.1f;else nextEffect=now+.31f;
    }
    static void Advance(Channel c,bool paused,float dt)
    {
        if(c?.User is not {} s)return;
        var source=c.Source;
        if(paused){if(!c.Paused){source.Pause();c.Paused=true;}return;}
        if(c.Paused){source.UnPause();c.Paused=false;}
        if(!source.isPlaying){c.User=null;source.clip=null;return;}
        float volume=s.InView?c.Gain*s.Gain:0;
        if(c.Playing!=Cue.Death&&(now-s.Policy.LastSeen>.15f||s.Count==0&&now-s.Policy.LastFall<.2f))volume=0;
        if(c.Playing>=Cue.Charge&&pool[0].User!=null)volume*=.64f;
        source.volume=Mathf.MoveTowards(source.volume,volume,dt*3.8f);
        c.Pan=Mathf.MoveTowards(c.Pan,s.Pan,dt*2.2f);source.panStereo=c.Pan;
        if(volume==0&&source.volume<=.001f){source.Stop();source.clip=null;c.User=null;if(c.Playing<Cue.Charge)nextLine=now+.08f;}
    }
    internal static void Flush()
    {
        if(failed||orders==null)return;
        try{
            ObserveNative();
            if(actors.Count==0){if(!orders.IsEmpty)orders.Clear();return;}
            bool paused=Time.timeScale<=0||AudioListener.pause;
            float dt=paused?0:Math.Min(.3f,Time.unscaledDeltaTime);
            now+=dt;
            camera??=ServiceLocator.GetService<ICameraManager>();
            var view=camera?.MainCamera??Camera.main;
            var ear=AudioManager.Listener;
            bool audible=view!=null&&ear!=null&&ear.isActiveAndEnabled;
            var pos=audible?ear.transform.position:Vector3.zero;
            stale.Clear();
            foreach(var s in actors.Values){
                if(s.Count!=0)s.Position=s.Sum/s.Count;
                if(s.Flags!=Heard.None)s.Seen=now;
                s.InView=audible&&now-s.Seen<4&&InRange(s,view,pos);
                if(!paused)s.Policy.Observe(s.InView?s.Flags:Heard.None,now);
                if(now-s.Seen>10)stale.Add(s.Owner);
            }
            for(int i=0;i<64&&orders.TryDequeue(out var input);i++){
                if(!paused&&actors.TryGetValue(input.owner,out var s)&&s.InView&&s.Count>0)
                    s.Policy.Input(input.cue,now);
            }
            for(int i=0;i<warmed;i++)Advance(pool[i],paused,dt);
            if(!paused&&warmed==Channels){
                {
                if(pool[0].User==null)Choose(0);
                for(int i=1;i<warmed;i++)if(pool[i].User==null&&Choose(i))break;
                }
            }
            foreach(var s in actors.Values)s.Reset();
            foreach(int id in stale)actors.Remove(id);
        }catch(Exception e){Disable(e);}
    }
    static void Disable(Exception e)
    {
        Clear();failed=true;Msg.LogWarning("Khorne voices unavailable for this battle: "+e);
    }
    internal static void Clear()
    {
        orders=null;loader?.Stop();loader=null;
        foreach(var c in pool){
            if(c==null)continue;
            try{if(c.Source!=null){c.Source.Stop();c.Source.clip=null;U.Destroy(c.Source.gameObject);}}
            catch(Exception e){EventError(e);}
        }
        foreach(var clip in bank)try{if(clip!=null)U.Destroy(clip);}catch(Exception e){EventError(e);}
        Array.Clear(pool);Array.Clear(bank);Array.Clear(cycle);
        Array.Clear(nextGroup);Array.Clear(preferRoar);native.Clear();retired.Clear();
        bus=null;camera=null;actors.Clear();stale.Clear();uploaded=warmed=pace=warnings=0;
        now=nextLine=nextEffect=0;failed=false;
    }
}
