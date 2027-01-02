using BepInEx;
using BepInEx.Unity.IL2CPP;
using UnityEngine;
using KingArt.Data;
using KingArt.BattleLib.Data;
using KingArt.BattleLib.Config;
using KingArt.GameLib;
using HarmonyLib;
using KingArt.ListWrapper;
using U=UnityEngine.Object;
namespace UnitFoundry;

[HarmonyPatch(typeof(KingArt.Localization.Internal.Text.LocalizationTextManager),"LocalizeString")]
static class Text{
 static bool Prefix(string __0, ref string __result){
  if(Forge.Active&&Panel.Explain(__0,-1,out var title,out var body)){
   __result=__0.Contains("description",StringComparison.OrdinalIgnoreCase)?body:title;
   return false;
  }
  if(!Forge.Active || __0==null || !__0.StartsWith(Forge.M+"_",StringComparison.Ordinal))return true;
  __result=__0 switch {
   Forge.M+"_description"=>$"移动虚空盾 10000 点，半径 {VoidField.Radius:0.#}。铁拳抓敌，特制力场供炮击。可补员，捡废料可呼叫屁精维修。",
   Forge.M+"_role"=>"超重型步行机甲",
   _=>"毛哥机甲"
  };
  return false;
 }
}
static class Forge{
 internal const string G="unit_ork_gorkanaut_megashoota_default", K="unit_adm_knightcastellan_standard_default", M="unit_ork_morkanaut_kustom_default",V="ork_morkanaut_kustom", H="bdg_ork_hq_s1",Cannon="wpn_adm_knightcastellan_plasmadecimator";
 static UnitData m;
 static VehicleData v;
 static UnitBuildOptionData opt;
 static StructureData hq;
 static volatile bool attached;
 internal static bool Active=>attached;
 static void Info(object s)=>Plugin.Msg.LogInfo(s);
 static IEnumerable<T> Parts<T>(SystemDataList list) where T:Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase{
  foreach(var entry in list._list){
   var part=entry?.TryCast<T>();
   if(part!=null)yield return part;
  }
 }
 static void Make(){
  var g=UnitData.DataByName[G];
  var k=UnitData.DataByName[K];
  var gs=g.Vehicles[0].Vehicle;
  var vehicle=U.Instantiate(gs);
  var unit=U.Instantiate(g);
  var knight=U.Instantiate(k);
  Info("Cloned "+unit.Identifier+" "+unit.UnitySystemData.Count+" "+unit.SimulationData?.SystemData?.Count+" "+vehicle.UnitySystemData.Count);
  if(unit.SimulationData.Pointer==g.SimulationData.Pointer || vehicle.SimulationData.Pointer==gs.SimulationData.Pointer || unit.Vehicles[0].Pointer==g.Vehicles[0].Pointer)throw new Exception("Unsafe shallow clone");
  vehicle.name=V;vehicle._identifier=V;
  unit.name=M;unit._identifier=M;
  unit.Vehicles[0].Vehicle=vehicle;
  unit.BaseUnitIdentifier=g.BaseUnitIdentifier;
  var ui=Parts<UIEntityData>(unit.UnitySystemData).Single();
  ui.GridElementsNew=Parts<UIEntityData>(knight.UnitySystemData).Single().GridElementsNew;
  ui.LocaKeyNameOverride=M;ui.LocaKeyDescriptionOverride=M;ui.LocaKeyRoleOverride=M;
  ui._cachedLocaKeyName=null;ui._cachedLocaKeyDescription=null;ui._cachedLocaKeyRole=null;
  ui.SubFactionOverrides?.Clear();
  ui.CardIdentifier=ui.CardSquareIdentifier=Portrait.Card;ui.CutOutImageIdentifier=Portrait.Cutout;
  Parts<AbilityLinkData>(unit.UnitySystemData).Single().Ability=Parts<AbilityLinkData>(knight.UnitySystemData).Single().Ability;
  Panel.Configure(unit,Parts<UpgradeSlotsData>(unit.UnitySystemData).Single(),Parts<UpgradeSlotsData>(knight.UnitySystemData).Single());
  var guns=Parts<WeaponData>(vehicle.UnitySystemData).ToList();
  var main=guns.Single(w=>w.WeaponSharedData.Identifier.EndsWith("_megashoota"));
  var claw=guns.Single(w=>w.WeaponSharedData.Identifier.EndsWith("_twinbigshoota"));
  var stock=Parts<WeaponData>(knight.Vehicles[0].Vehicle.UnitySystemData).GroupBy(w=>w.WeaponSharedData.Identifier).ToDictionary(x=>x.Key,x=>x.First());
  var rokkit=guns.Single(w=>w.Name=="Rokkit Launcha");
  var charge=guns.Single(w=>w.WeaponSharedData.Identifier.EndsWith("_charge"));
  // Preserve all four twin-shoota effects and its burst schedule. Only the
  // projectile visual borrows the large plasma bolt, not its splash damage.
  var quad=U.Instantiate(claw.WeaponSharedData);
  quad.name=quad._identifier="wpn_ork_morkanaut_quad";
  quad.VisualWeapon=WeaponSharedData.DataByName[Cannon].VisualWeapon ?? stock[Cannon].VisualRangeWeapon;
  quad.SpawnSfxForEachBarrel=false;
  quad.Register();
  claw.Name="Quad Kustom Shootas";claw.WeaponSharedData=quad;
  claw.VisualRangeWeapon=quad.VisualWeapon;
  claw.SimulationData.Enabled=true;

  // Six firing indices converge on the eye. Keep the original MG identity
  // and a separate weapon simulation from the shoulder cannon.
  var eye=main.MemberwiseClone().Cast<WeaponData>();
  eye.SimulationData=main.SimulationData.MemberwiseClone().Cast<WeaponSimulationDataEx>();
  var rapid=U.Instantiate(main.WeaponSharedData);
  rapid.name=rapid._identifier="wpn_ork_morkanaut_eye";
  rapid.VisualWeapon=WeaponSharedData.DataByName["wpn_adm_skivanguard_plasmacaliv"].VisualWeapon;
  rapid.MainWeapon=false;
  rapid.Register();
  eye.Name="Kustom rapid eye";eye.WeaponSharedData=rapid;eye.VisualRangeWeapon=rapid.VisualWeapon;
  eye.SimulationData.Enabled=true;
  vehicle.UnitySystemData._list.Add(eye.Cast<IAbstractSystemData>());
  main.Id=stock[Cannon].Id;
  main.Name="Plasma Decimator";main.WeaponSharedData=WeaponSharedData.DataByName[Cannon];
  main.VisualRangeWeapon=main.WeaponSharedData.VisualWeapon;
  main.SimulationData.CGuid=stock[Cannon].SimulationData.CGuid;
  main.EffectBones=new string[]{"JNT_GRP/ROOT/hip_JNT/back_JNT/L_arm_JNT/L_elbow_JNT/eff_weapon_megaShoota"};
  Info($"Weapon sockets: eye={eye.EffectBones.Length}, claw={claw.EffectBones.Length}, shoulder={main.EffectBones.Length}, distinct IDs={eye.Id!=main.Id && eye.Id!=claw.Id && main.Id!=claw.Id}.");
  vehicle.UnitySystemData._list.Remove(charge.Cast<IAbstractSystemData>());
  foreach(var key in new[]{Cannon+"_supercharged","wpn_adm_knightcastellan_shieldbreakermissile"}){
   var original=stock[key];var target=key==Cannon+"_supercharged"?main:rokkit;
   var w=target.MemberwiseClone().Cast<WeaponData>();
   w.SimulationData=target.SimulationData.MemberwiseClone().Cast<WeaponSimulationDataEx>();
   w.Name=original.Name;w.WeaponSharedData=original.WeaponSharedData;w.VisualRangeWeapon=original.VisualRangeWeapon;
   w.Id=original.Id;w.SimulationData.CGuid=original.SimulationData.CGuid;
   w.SimulationData.Parent=original.SimulationData.Parent;
   w.SimulationData.Enabled=original.SimulationData.Enabled;
   vehicle.UnitySystemData._list.Add(w.Cast<IAbstractSystemData>());
  }
  Info("Register vehicle "+vehicle.Identifier+" "+vehicle.SimulationData.Identifier);
  vehicle.Register();
  Info("vehicle registered "+VehicleData.DataByName.ContainsKey(V)+" sim "+VehicleSimulationData.HasEntry(V)+" "+vehicle.SimulationData.SystemData?.Count);
  Info($"Weapon links: {eye.SimulationData.WeaponSharedIdentifier}, {claw.SimulationData.WeaponSharedIdentifier}, {main.SimulationData.WeaponSharedIdentifier}.");
  unit.Register();
  Info($"weapon count {WeaponSimulationData.AllEntries(V).Count} upgrades {UpgradeSlotsSimulationData.AllEntries(M).Count} build {unit.SimulationData.Vehicles[0].VehicleDataIdentifier}");
  Info("unit registered "+UnitData.DataByName.ContainsKey(M)+" sim "+UnitSimulationData.HasEntry(M)+" "+unit.SimulationData.SystemData?.Count);
  if(!UnitSimulationData.HasEntry(M)||!VehicleSimulationData.HasEntry(V)||!UnitData.DataByName.ContainsKey(M)||!VehicleData.DataByName.ContainsKey(V))throw new Exception("Missing registry entry");
  if(unit.SimulationData.Vehicles[0].VehicleDataIdentifier!=V||g.Vehicles[0].Vehicle.Identifier!=gs.Identifier)throw new Exception("Vehicle binding failed");
  v=vehicle;m=unit;
  U.Destroy(knight);
 }
 internal static void Install(){
  if(attached)throw new InvalidOperationException("Mork production already active");
  VoidField.Reset();
  Skills.Reset();
  Info("Checking Morkanaut definitions");
  Panel.Validate();
  VoidField.Register();
  Fields.Register();
  Info("Registered field definitions");
  if(m==null || !UnitSimulationData.HasEntry(M))Make();
  hq=StructureData.DataByName[H];
  if(Parts<UnitBuildOptionData>(hq.UnitySystemData).Any(x=>x.UnitIdentifier==M))
   throw new InvalidOperationException("Duplicate Mork build option");
  var src=Parts<UnitBuildOptionData>(hq.UnitySystemData).Single(x=>x.UnitIdentifier==G);
  var b=src.MemberwiseClone().Cast<UnitBuildOptionData>();
  b.SimulationData=src.SimulationData.MemberwiseClone().Cast<UnitBuildOptionSimulationData>();
  b.Id="b7ce7319-1a31-41a1-a518-6c3eb7f52cc8";
  b.Unit=m;b.SimulationData.UnitIdentifier=M;
  b.AlwaysHide=false;b.HideIfConditionsFail=false;
  b.SimulationData.SpawnsBuildingInsteadOfUnit=false;
  Info($"Gork production hidden={src.AlwaysHide} hideOnFail={src.HideIfConditionsFail} structure={src.SimulationData.SpawnsBuildingInsteadOfUnit} base={m.BaseUnitIdentifier}");
  if(b.UnitIdentifier!=M||src.UnitIdentifier!=G)throw new Exception("Bad production copy");
  opt=b;attached=true;
  Info($"Build before {hq.UnitySystemData.Count} / {hq.SimulationData.SystemData.Count} / {UnitBuildOptionSimulationData.AllEntries(H).Count} / {UnitBuildOptionData.GetAllEntries(H).Count}");
  hq.UnitySystemData._list.Add(b.Cast<IAbstractSystemData>());
  int prev=UnitBuildOptionSimulationData.AllEntries(H).Count;
  b.Register(hq.SimulationData.SystemData,H);
  b.SimulationData.SpawnsBuildingInsteadOfUnit=false;
  if(UnitBuildOptionSimulationData.AllEntries(H).Count==prev)b.SimulationData.Register(H);
  if(UnitBuildOptionSimulationData.AllEntries(H).Count!=prev+1)throw new Exception("Production registration failed");
  Info($"Build after {hq.UnitySystemData.Count} / {hq.SimulationData.SystemData.Count} / {UnitBuildOptionSimulationData.AllEntries(H).Count} / {UnitBuildOptionData.GetAllEntries(H).Count} {b.SimulationData.BuildTime}");
 }
 internal static void Detach(){
  if(!attached)return;
  attached=false;
  WorkshopMenu.Reset();
  ExtraRow.Reset();
  try{
   hq.UnitySystemData._list.Remove(opt.Cast<IAbstractSystemData>());
   hq.SimulationData.SystemData.Remove(opt.SimulationData);
   UnitBuildOptionSimulationData.DataByOwner.Remove(H,opt.SimulationData);
   UnitBuildOptionData.DataByIdentifier.Remove(H,opt);
   Info($"Build restored {hq.UnitySystemData.Count} / {hq.SimulationData.SystemData.Count} / {UnitBuildOptionSimulationData.AllEntries(H).Count} / {UnitBuildOptionData.GetAllEntries(H).Count}");
  }finally{
   opt=null;hq=null;
   VoidField.Reset();
   Skills.Reset();
   UnitStreaming.CardImages.Clear();
   try{Hangar.Clear();}catch(Exception e){Plugin.Msg.LogWarning("Mork cleanup: "+e);}
  }
 }
}
