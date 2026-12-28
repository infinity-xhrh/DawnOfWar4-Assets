// Exercise the shipping mask, grant lifetime and pulse code with deterministic
// test doubles for public game services. No Unity or game executable needed.
using TrinityGuard;
using KingArt.BattleLib;
using KingArt.BattleLib.Entities;
using KingArt.BattleLib.Factions;
namespace Il2CppSystem.Collections.Generic {public class List<T>:System.Collections.Generic.List<T>{}}
namespace KingArt.BattleLib.Factions {public enum BattleSlotId {None}}
namespace KingArt.BattleLib.Public.Stats {public record StatsHandle(int Id,string Key);}
namespace KingArt.BattleLib.Entities {
    public class Unit{
        public BattleSlotId BattleSlotId;
        public bool IsMarkedForDelayedDeath,IsActive=true,Vehicle;
        public int MemberCount=1;
        public bool HasVehicleMember()=>Vehicle;
    }
}
namespace KingArt.BattleLib {
    public static class Battle{
        internal static readonly Fake EntitySystem=new(),StructureSystem=EntitySystem,UnitSystem=EntitySystem,BuffSystem=EntitySystem;
    }
    class Fake {
        public Dictionary<int,Unit> units=new();
        public Dictionary<int,BattleSlotId> bases=new();
        public HashSet<(int,string)> effects=new();
        public int changes;
        public bool ContainsEntity(int id)=>units.ContainsKey(id)||bases.ContainsKey(id);
        public void GetBattleSlotStructuresEntityIds(BattleSlotId id,List<int> b){b.AddRange(bases.Where(p=>p.Value==id).Select(p=>p.Key));}
        public bool IsStructure(int id,out int key){key=id;return bases.ContainsKey(id);}
        public BattleSlotId GetBattleSlotId(int id)=>bases[id];
        public void GetBattleSlotUnitsEntityIds(BattleSlotId id,List<int> b){b.AddRange(units.Where(p=>p.Value.BattleSlotId==id).Select(p=>p.Key));}
        public bool TryGetUnit(int id,out Unit u)=>units.TryGetValue(id,out u!);
        public void AddMultipleBuffs(int id,string key,List<Public.Stats.StatsHandle> list){
            if(!effects.Add((id,key)))throw new Exception($"Duplicate {key} on {id}");
            list.Add(new(id,key));changes++;
        }
        public void RemoveBuffs(List<Public.Stats.StatsHandle> list){
            foreach(var p in list){if(!effects.Remove((p.Id,p.Key)))throw new Exception("Bad removal");changes++;}
        }
    }
}
namespace TrinityGuard {
    internal sealed partial class Siege {
        int expected=4,started=32;
        static readonly HashSet<int> dead=new();
        static void Say(string s){}
        static bool Living(int id,out float hp,out float max){hp=id==601?40:100;max=100;return !dead.Contains(id);}
        static void Check(bool b,string error="Test failure"){if(!b)throw new Exception(error);}
        static void Main(){
            int[] seen=new int[8];
            for(int m=0;m<4096;m++){
                int seed=unchecked((int)Dice.Mix((uint)m));
                var prev=new Pressures(seed,1);
                for(int n=1;n<=20;n++){
                    var p=new Pressures(seed,n);var clone=new Pressures(seed,n);
                    Check(p.Lane>=0&&p.Lane<3&&p.Lane==clone.Lane&&p.Flags==clone.Flags);
                    if(n>1)Check(p.Lane!=prev.Lane&&(p.Flags&prev.Flags)==0,"Repeating affix");
                    Check(p.Warnings().Length==(n==1?0:n<8?1:n<16?2:3));
                    for(int k=0;k<8;k++)if((p.Flags&(1<<k))!=0)seen[k]++;
                    Check((p.Active(p.Lane,0,true,true,false,false)&1)==0);
                    Check((p.Active(p.Lane,0,false,false,false,false)&1)==0);
                    Check((p.Active(p.Lane,0,false,true,false,false)&1)==(p.Flags&1));
                    Check((p.Active(p.Lane,255,false,true,false,false)&2)==(p.Flags&2));
                    Check((p.Active(p.Lane,256,false,true,false,false)&2)==0);
                    Check((p.Active(p.Lane,559,false,true,false,false)&4)==0);
                    Check((p.Active(p.Lane,560,false,true,false,false)&4)==(p.Flags&4));
                    Check((p.Active(p.Lane,192,false,true,false,false)&8)==(p.Flags&8));
                    Check((p.Active(p.Lane,320,false,true,false,false)&8)==0);
                    Check((p.Active((p.Lane+1)%3,320,false,true,false,false)&16)==0);
                    Check((p.Active(p.Lane,671,false,true,false,false)&32)==0);
                    Check((p.Active(p.Lane,672,false,true,false,false)&32)==(p.Flags&32));
                    Check((p.Active(p.Lane,640,false,true,true,true)&192)==(p.Flags&192));
                    prev=p;
                }
            }
            Check(seen.All(x=>x>0));
            Console.WriteLine("PASS 81920 seeded wave profiles, lanes, counters, deadlines, shield target. Occurrences "+string.Join("/",seen));
            var b=Battle.EntitySystem;
            for(int i=600;i<604;i++)b.units[i]=new Unit{BattleSlotId=(BattleSlotId)5};
            for(int seed=1;seed<=80;seed++){
                var run=new Siege();
                run.ResetPressure(seed,16);
                for(int i=600;i<604;i++)run.Enlist(i,run.pressure.Lane);
                for(int t=0;t<900;t+=4){
                    if(t==80)dead.Add(600);if(t==400){dead.Add(601);dead.Add(602);}
                    run.PulsePressure(32+t);
                    if(t==112)Check(!b.effects.Any(p=>p.Item2==Grant.Aegis&&p.Item1>600),"Dead anchor");
                }
                run.ResetPressure(seed,17);Check(b.effects.Count==0,"Carried attack");dead.Clear();
            }
            var players=new Seat[5];
            for(int i=1;i<=4;i++)players[i]=new Seat(i,77,"BMFDTG");
            var rules=new Boons();
            for(int i=1;i<=4;i++){
                int group=(i-1)%3;
                var s=players[i];s.Open(1,60,null);
                Check(s.Hand.All(c=>Creeds.Special(c.Key)));
                s.Choose(Array.FindIndex(s.Hand,c=>c.School==group),null);
                b.bases[i]=(BattleSlotId)i;
                b.units[100+i]=new Unit{BattleSlotId=(BattleSlotId)i};
                b.units[200+i]=new Unit{BattleSlotId=(BattleSlotId)i,Vehicle=true};
            }
            for(int tick=0;tick<17;tick++)rules.Step(tick,players);
            Check(b.effects.Count==4&&b.effects.Select(e=>e.Item1).OrderBy(x=>x).SequenceEqual(new[]{1,4,102,203}),"Wrong faction / type");
            int before=b.changes;
            for(int tick=17;tick<500;tick++)rules.Step(tick,players);
            Check(before==b.changes,"Repeated grants");
            b.bases[9]=(BattleSlotId)1;b.bases[1]=(BattleSlotId)3;
            b.units[104].BattleSlotId=(BattleSlotId)2;
            for(int t=500;t<532;t++)rules.Step(t,players);
            Check(!b.effects.Any(x=>x.Item1==1)&&b.effects.Any(x=>x.Item1==9)&&b.effects.Any(x=>x.Item1==104),"Ownership");
            for(int g=0;g<3;g++){
                var s=players[g+1];
                s.Counts[g]=4;Check((Creeds.Mask(s,g)&192)==64);
                s.Counts[g]=8;Check((Creeds.Mask(s,g)&192)==192);
                Check(Grant.Creeds[g].Distinct().Count()==8);
            }
            Console.WriteLine("PASS 80 actual effect lifecycles, four seats, type isolation, new units, capture, no duplicate grant, 4/8 tiers");
        }
    }
}
