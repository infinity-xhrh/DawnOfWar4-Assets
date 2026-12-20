using System;
using System.Collections.Generic;
using System.Threading;
using KingArt.BattleLib;
using KingArt.BattleLib.Entities;
using KingArt.BattleLib.Factions;
using TrinityGuard.Figures;
using Pack=Il2CppSystem.Collections.Generic.List<KingArt.BattleLib.Public.Stats.StatsHandle>;

namespace TrinityGuard;

// The simulation writes immutable events. Camera, volume and frame time never
// enter a combat decision. There is no additional remote command channel.
internal readonly record struct Transmission(int Wave,int Tick,int Type,int Lane,char Profile,int Rank,int Cue=-1,int Due=0);
internal static class Broadcast {
    static readonly System.Collections.Concurrent.ConcurrentQueue<Transmission> queue=new();
    internal static void Post(int wave,int tick,int type,int lane=-1,char profile='N',int rank=0,int cue=-1,int due=0)
        =>queue.Enqueue(new Transmission(wave,tick,type,lane,profile,rank,cue,due));
    internal static bool Read(out Transmission t)=>queue.TryDequeue(out t);
    internal static void Reset()=>queue.Clear();
}

internal sealed partial class Siege {
    private const BattleSlotId Enemy=(BattleSlotId)5;
    const string AP="buff_adm_skimarshaluniq_attach_buff_ap", Armour="buff_crsd_sample_skill",
        Armour2="buff_crsd_sample_armor_buff", Shield="buff_adm_kastelan_protocol_aegis",
        Fort="tls_buff_ork_warbossuniq_deflectdamage_buff", Fire="buff_spm_chflibruniq_rapid",
        Power="buff_adm_kastelan_protocol_protector", Blade="buff_adm_tchnoarchuniq_servoclaw",
        Rush="buff_spm_termcptuniq_charge";
    private static readonly string[] Standing={AP,Armour,Blade}, Pulse={Fire,Shield,Rush};
    private static string[] Orders(char code)=>code switch {
        'N'=>Array.Empty<string>(), 'A'=>new[]{Armour},'P'=>new[]{AP},'W'=>new[]{Shield},
        'F'=>new[]{Power},'D'=>new[]{Armour,Fort},'H'=>new[]{AP,Power},
        'E'=>new[]{Armour,AP,Shield},'V'=>new[]{Fire},'T'=>new[]{Armour2,Fort,Power},
        'S'=>new[]{AP,Shield,Fire},_=>throw new FormatException("Invalid order "+code)
    };
    static string[] Orders(char code,int tier){
        var keys=new List<string>(10);
        if(tier>=2){
            keys.Add("battle_slot_health_buff_sample");
            keys.Add("battle_slot_damage_buff_sample");
        }
        if(tier==1||tier>=3)keys.Add("buff_spm_c04m13_boost_units");
        if(tier>=4)keys.Add("battle_slot_health_buff_major");
        if(tier>=5)keys.Add("battle_slot_tls_player_buff_damage");
        if(tier>=6)keys.Add("battle_slot_health_buff_minor");
        keys.AddRange(Orders(code));
        return keys.ToArray();
    }
    sealed class Entry {
        internal int Group,Lane,Rank,Count,Found;
        internal bool Boss;
    }
    sealed class Guard {
        internal readonly int Id;
        internal Pack? First,Second;
        internal bool Retired;
        internal Guard(int id){Id=id;}
        // AddMultipleBuffs resets its output list. Never recycle one list for
        // two active effects or the original modifiers will be orphaned.
        private void Apply(ref Pack? handles,string key,bool enable){
            if((handles!=null)==enable)return;
            if(enable){
                var list=new Pack();
                Battle.BuffSystem.AddMultipleBuffs(Id,key,list);
                handles=list;
            }else{
                if(handles!.Count!=0)Battle.BuffSystem.RemoveBuffs(handles);
                handles=null;
            }
        }
        internal void Set(int side,bool alive,bool active){
            if(Retired||((First!=null)==alive && (Second!=null)==active))return;
            if(!Living(Id,out _,out _)){Retired=true;First=Second=null;return;}
            Apply(ref First,Standing[side],alive);
            Apply(ref Second,Pulse[side],active);
        }
    }
    sealed class Column {
        internal readonly List<Guard> Roster=new();
        internal int Chief=-1,Born,Phase,End;
        internal bool On,Lost;
        internal void Link(int id,bool lead,int tick){
            if(lead){Chief=id;Born=tick;}
            Roster.Add(new Guard(id));
        }
        internal void Update(int side,int tick,bool joined){
            if(Chief<=0||Lost)return;
            bool alive=Living(Chief,out float hp,out float max);
            bool pulse=false;
            int age=tick-Born;
            if(alive) {
                if(side==0) {
                    // A disciplined firing window following a four-second warning.
                    pulse=age>=64&&(age-64)%(24*16)<8*16;
                }else if(side==1) {
                    // The shield responds to damage. Allow a broken line to recover
                    // between thresholds instead of stacking invulnerability.
                    if(Phase==0||tick>=End+4*16&&Phase<3&&hp*100<=max*(Phase==1?65:30)){
                        End=tick+(Phase==0?10:12)*16;
                        Phase++;
                    }
                    pulse=tick<End;
                }else{
                    // Swift flanking passes. Critical health shortens the interval.
                    if(Phase==0||tick>=End+(hp*2<=max?7:14)*16){
                        End=tick+6*16;Phase++;
                    }
                    pulse=tick<End;
                }
            }else Lost=true;
            if(!alive||On!=pulse||joined||age==0){
                for(int j=0;j<Roster.Count;j++)Roster[j].Set(side,alive,pulse);
                if(!alive || On!=pulse || age==0) {
                    DraftPlugin.Info($"TG5 T{tick} lane={side} boss={Chief} live={alive} pulse={pulse} assigned={Roster.Count}");
                    if(!alive)Broadcast.Post(20,tick,3,side);
                    else if(age==0)Broadcast.Post(20,tick,2,side);
                }
                On=pulse;
            }
        }
    }
    static bool Living(int id,out float hp,out float max){
        hp=max=0;
        if(id<=0||!Battle.UnitSystem.TryGetUnit(id,out Unit u)||u==null||u.BattleSlotId!=Enemy)return false;
        if(!Battle.CombatSystem.TryGetDamageModel(u.DamageModelId,out var model)||model==null)return false;
        hp=model.CurrentHealth;max=model.MaxHealth;
        return hp>0 && max>0;
    }
    readonly Column[] lanes={new(),new(),new()};
    readonly List<Entry> pending=new();
    readonly HashSet<int> seen=new();
    int wave,goal,tier,started,expected,done,ranked;
    char profile;
    string[] effects=Array.Empty<string>();
    bool ended,reported;
    static void Say(string msg)=>DraftPlugin.Info("TG5 "+msg);
    internal Siege(){
        Atelier.Begin();
        Broadcast.Reset();
        // An opening line is queued at the start only if the opening is long enough.
    }
    void Leave(){
        if(started!=0) {
            foreach(var key in effects)Battle.BuffSystem.ToggleBattleSlotBuff(Enemy,key,false);
            Say($"W{wave} off {seen.Count}/{expected} veteran={ranked} T{started}");
        }
        effects=Array.Empty<string>();
        started=0;
    }
    int nextStart,warning,cue;
    void Prepare(int n,int tick) {
        Leave();
        wave=n;profile='\0';goal=expected=done=ranked=0;reported=false;
        pending.Clear();seen.Clear();
        if(n==18)Atelier.Prime();
        var sys=Battle.BattlePlanSystem;
        var plan=sys.BattlePlanConfig.Data.WaveSequences[0].Waves[n-1];
        var list=plan.WaveGroups;
        int delay=Math.Max(0,plan.SpawnDelay);
        nextStart=tick+16*delay;
        warning=Math.Max(tick,nextStart-12*16);
        cue=(plan.Identifier??"").EndsWith("_Alt",StringComparison.Ordinal)?27+(n-1)%4:n;
        if(n==1&&delay>=27&&tick<=16)Broadcast.Post(0,tick,0);
        for(int i=0;i<list.Count;i++){
            var row=list[i];var key=row.Identifier;
            if(key==null||key.Length!=15||key[0]!='T'||key[4]<'0'||key[4]>'2'||(key[5]!='B'&&key[5]!='E'))
                throw new FormatException("Unknown group "+key);
            int level=(key[7]-'0')*10+key[8]-'0';
            tier=key[11]-'0';
            if(tier<0||tier>6)throw new FormatException("Invalid tier "+key);
            bool boss=key[5]=='B';
            if(level<0||level>10||boss&&(n!=20||level!=10||key[10]!='B'))throw new FormatException("Invalid level "+key);
            if(!boss){
                if(profile!='\0'&&(profile!=key[10]||goal!=level))throw new FormatException("Mismatched group "+key);
                profile=key[10];goal=level;
            }
            if(!sys.GetScriptGroupBySUID(row.ScriptGroupData.ScriptGroupSUID,out var group,out int id)||group==null)
                throw new InvalidOperationException("Unknown script group "+key);
            int count=row.Cast<KingArt.BattleLib.BattlePlan.UnitWaveGroupConfig>().WaveSpawns.Value.Count;
            pending.Add(new Entry{Group=id,Lane=key[4]-'0',Rank=level,Boss=boss,Count=count});
            expected+=count;
        }
        effects=Orders(profile,tier);
    }
    int Spawn(int tick){
        int joined=0;
        if(done==pending.Count)return joined;
        var sys=Battle.BattlePlanSystem;
        for(int i=0;i<pending.Count;i++){
            var row=pending[i];
            if(row.Found>=row.Count)continue;
            var group=sys.GetScriptGroup(row.Group);
            if(group==null||group.MembersCount==0)continue;
            var ids=group.MemberEntityIds;
            for(int j=0;j<ids.Count;j++){
                int id=ids[j];
                if(seen.Contains(id)||!Battle.UnitSystem.TryGetUnit(id,out Unit unit)||unit==null||unit.BattleSlotId!=Enemy)continue;
                if(row.Boss!=(unit.Identifier==Honours.Lion))throw new InvalidOperationException("Actor mismatch in "+wave);
                seen.Add(id);row.Found++;
                if(started==0){
                    started=tick;
                    foreach(var key in effects)Battle.BuffSystem.ToggleBattleSlotBuff(Enemy,key,true);
                    Say($"T{tick} W{wave} on {profile} tier={tier} level={goal} count={expected}");
                    // Arrival is announced by the native banner. No second voice.
                }
                // The standard Necron shard has no veterancy track. Preserve its native stats and apply shared orders only.
                if(row.Rank>0&&unit.Identifier!="unit_nec_voiddragon_standard_default"){
                    if(row.Boss)Honours.Command(unit,row.Lane);
                    bool ok=Honours.Rank(unit,row.Rank,row.Boss,out int got);
                    if(ok)ranked++;else DraftPlugin.Warn($"TG5 W{wave} {unit.Identifier} requested={row.Rank} returned={got}");
                    if(row.Boss)Say($"W20 leader={row.Lane} id={id} level={got}");
                }
                if(wave==20){
                    lanes[row.Lane].Link(id,row.Boss,tick);
                    joined|=1<<row.Lane;
                }
#if OATH_TEST
                RecordSpawn(tick,row,unit);
#endif
            }
            if(row.Found>=row.Count)done++;
        }
        if(!reported&&seen.Count==expected){
            reported=true;
            Say($"T{tick} W{wave} arrived={seen.Count}/{expected} veteran={ranked} orders={profile}");
        }
        return joined;
    }
    internal void Step(int tick,int cleared){
        if(ended)return;
        if(cleared>=20||Battle.OutcomeSystem.GameIsEnding){
            ended=true;Leave();Atelier.Clear();return;
        }
        if((tick&3)!=0)return;
        int n=cleared+1;
        if(wave!=n)Prepare(n,tick);
        if(warning>=0&&tick>=warning&&started==0){
            Broadcast.Post(n,tick,1,-1,profile,goal,cue,nextStart);
            Say($"warn W{n} T{tick} eta={nextStart} cue={cue}");
            warning=-1;
        }
        int joined=Spawn(tick);
        if(wave==20 && started>0){
            byte bits=0;
            for(int i=0;i<3;i++){
                var lane=lanes[i];
                lane.Update(i,tick,(joined&(1<<i))!=0);
                if(lane.On)bits|=(byte)(1<<i);
                if(lane.Lost)bits|=(byte)(8<<i);
            }
            int Alive(int i)=>lanes[i].Lost?-1:lanes[i].Chief;
            Atelier.Publish(Alive(0),Alive(1),Alive(2),bits);
        }
#if OATH_TEST
        Rehearse(tick);
#endif
    }
}
