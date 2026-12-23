using KingArt.BattleLib.Resources;
using KingArt.BattleLib.Data.Conditions;
using KingArt.ListWrapper;
namespace Solemnace;

// Adds the custom commander to the four Necron HQ stages as a normal hero
// production option. The game handles the button, cost, cap, queue and revive.
internal static class Recruitment {
 const float BuildTime=30f, BuildCost=50f;
 static readonly string[] Stages={"bdg_nec_hq_s1","bdg_nec_hq_s2","bdg_nec_hq_s3","bdg_nec_hq_s4"};
 static readonly List<(string id,StructureData hq,UnitBuildOptionData opt)> added=new();
 static bool installed;
 internal static void Install(){
  if(installed)return;
  installed=true;
  try{
   if(Vault.hero==null)throw new Exception("Trazyn UnitData not ready");
   foreach(var id in Stages){
    if(!StructureData.DataByName.TryGetValue(id,out var hq))throw new Exception("HQ missing "+id);
    if(Parts<UnitBuildOptionData>(hq.UnitySystemData).Any(x=>x.UnitIdentifier==Lord))continue;
    var src=Parts<UnitBuildOptionData>(hq.UnitySystemData).SingleOrDefault(x=>x.UnitIdentifier==Source);
    if(src==null)throw new Exception("Chronomancer build option missing on "+id);
    var b=src.MemberwiseClone().Cast<UnitBuildOptionData>();
    b.SimulationData=src.SimulationData.MemberwiseClone().Cast<UnitBuildOptionSimulationData>();
    b.Id="8314cbb7-ed51-4f35-9921-28d2be7d501"+id[^1];
    b.Unit=Vault.hero;
    var s=b.SimulationData;
    s.UnitIdentifier=Lord;
    s._skirmishOverrides=new KingArt.BattleLib.Data.Overrides.SkirmishOverrideCollection();
    s._buildTime=BuildTime;
    s._buildCost=new ResourceCost[]{new(ResourceType.Dominion,BuildCost)};
    s._cachedCombinedBuildCost=null;
    var conditions=new ConditionDataList();bool heroGuard=false;
    foreach(var raw in src.Conditions._list){
     if(raw.TryCast<IsHeroUnspawnedConditionData>() is {} heroCond){
      var c=heroCond.MemberwiseClone().Cast<IsHeroUnspawnedConditionData>();
      c.Id="8314cbb7-ed51-4f35-9921-28d2be7d502"+id[^1];
      c.HeroUnit=Vault.hero;
      c.SimulationData=heroCond.SimulationData.MemberwiseClone().Cast<IsHeroUnspawnedSimulationData>();
      c.SimulationData.UnitIdentifier=Lord;
      c.ModifySimulationData();
      conditions._list.Add(c);heroGuard=true;
     }else conditions._list.Add(raw);
    }
    if(!heroGuard)throw new Exception("No hero-unspawned condition on "+id);
    b.Conditions=conditions;
    added.Add((id,hq,b));
    hq.UnitySystemData._list.Add(b.Cast<IAbstractSystemData>());
    var prev=UnitBuildOptionSimulationData.AllEntries(id).Count;
    b.Register(hq.SimulationData.SystemData,id);
    if(UnitBuildOptionSimulationData.AllEntries(id).Count==prev)b.SimulationData.Register(id);
    if(UnitBuildOptionSimulationData.AllEntries(id).Count!=prev+1)throw new Exception("Production registration failed on "+id);
    var fee=s.BuildCost;var fees="";
    if(fee!=null)foreach(var f in fee)fees+=f.ToString()+" ";
    Info($"HQ option {id} unit={b.UnitIdentifier} cost=[{fees.Trim()}] time={s.BuildTime} cond={conditions.Count}");
    if(fee==null||fee.Length!=1||fee[0].TypeOfResource!=ResourceType.Dominion||fee[0].Amount!=BuildCost||s.BuildTime!=BuildTime)throw new Exception("HQ production values invalid "+id);
   }
  }catch{Detach();throw;}
 }
 internal static void Detach(){
  if(!installed&&added.Count==0)return;
  installed=false;
  foreach(var (id,hq,b) in added){
   try{
    hq.UnitySystemData._list.Remove(b.Cast<IAbstractSystemData>());
    hq.SimulationData.SystemData.Remove(b.SimulationData);
    UnitBuildOptionSimulationData.DataByOwner.Remove(id,b.SimulationData);
    UnitBuildOptionData.DataByIdentifier.Remove(id,b);
   }catch(Exception e){log.LogWarning(e);}
  }
  added.Clear();
 }
}
