using Assets.Code.Data.EntityOrders;
using KingArt.BattleLib.Data.Overrides;
using KingArt.BattleLib.Production;
using KingArt.BattleLib.Upgrades;
using KingArt.ListWrapper;
using TypeReference=Rotorz.Games.Reflection.TypeReference;
using Tag=KingArt.BattleLib.Combat.DamageModel.DamageModelTag;
using Combat=KingArt.Data.CombatData;
namespace NurgleReserve;

// Source data is a navigation and puppet fallback. Only private clones are edited.
// This module never adds an item to a faction, producer, hero loadout or slot.
internal static class Factory {
    internal const string Foot="unit_ork_choppaboy_choppa_default";
    internal const string Claw="unit_ork_deffdread_melee";
    internal const string Gun="unit_ork_deffdread_rokkit";
    const string MissileTemplate="wpn_ork_meganob_rokkitlauncha";
    internal static string Template(Profile p)=>p.Infantry?Foot:p.Ranged?Gun:Claw;
    internal static IEnumerable<T> Find<T>(SystemDataList d) where T:Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase{
        foreach(var x in d._list)if(x?.TryCast<T>() is T o)yield return o;
    }
    static readonly Dictionary<string,UnitData> defined=new(StringComparer.Ordinal);
    internal static void Require(bool test,string what){
        if(!test)throw new InvalidDataException(what);
    }
    internal static void RegisterAll(){
        Roster.Validate();
        foreach(string key in new[]{Foot,Gun,Claw})Require(UnitData.DataByName.TryGetValue(key,out var u)&&u!=null,"Missing native movement source "+key);
        foreach(string key in new[]{"wpn_ork_deffdread_saw","wpn_ork_choppaboy_choppa",MissileTemplate})
            Require(WeaponSharedData.TryGetData(key,out var w)&&w!=null,"Missing native weapon "+key);
        foreach(var p in Roster.Units){
            if(UnitData.DataByName.TryGetValue(p.UnitId,out var u)&&u!=null)
                Require(defined.TryGetValue(p.UnitId,out var ours)&&ours==u,"Duplicate "+p.UnitId);
            else{
                Require(!UnitSimulationData.HasEntry(p.UnitId)&&!WeaponSharedData.TryGetData(p.MeleeId,out _)
                  &&(!p.Ranged||!WeaponSharedData.TryGetData(p.RangedId,out _)),"Reserved weapon/unit ID conflict: "+p.Key);
                Require(!ModelData.DataByName.ContainsKey(p.MemberId)&&!VehicleData.DataByName.ContainsKey(p.MemberId),"Member ID conflict: "+p.Key);
            }
        }
        foreach(var p in Roster.Units){
            if(!defined.TryGetValue(p.UnitId,out var u)||u==null||!UnitSimulationData.HasEntry(p.UnitId)){
                u=Define(p);defined[p.UnitId]=u;
            }
            Validate(p,u);
        }
    }
    static WeaponSharedData Weapon(Profile p,bool ranged){
        var src=WeaponSharedData.DataByName[ranged?MissileTemplate:p.Infantry?"wpn_ork_choppaboy_choppa":"wpn_ork_deffdread_saw"];
        var w=U.Instantiate(src);
        Require(w.SimulationData.Pointer!=src.SimulationData.Pointer,"Shared weapon");
        w._identifier=w.name=ranged?p.RangedId:p.MeleeId;
        w._skirmishOverrides=new SkirmishOverrideCollection();
        w.SimulationData._skirmishOverrides=new SkirmishOverrideCollection();
        w.SimulationData._cachedCombinedDamageEfficiency=null;
        w.DamageEfficiencies=new();
        w.MainWeapon=!p.Ranged||ranged;
        w.DamagePerMinute=!ranged;w.Damage=ranged?0:60*p.MeleeDps;
        w.DamagePerSec=0;w.AreaBlastDamage=0;
        w.ArmorPenetration=ranged?p.Penetration:p.MeleePen;
        w.CooldownDurationRandomness=0;
        if(ranged){
            var shot=U.Instantiate(src.Projectile);
            var s=shot.SimulationData;
            Require(s.Pointer!=src.Projectile.SimulationData.Pointer,"Shared projectile");
            shot.name=shot._identifier=p.ProjectileId;
            s._skirmishOverrides=new SkirmishOverrideCollection();
            s._impactDamage=p.Impact;s._blastDamage=p.Blast;s._armorPenetration=p.Penetration;s.ImpactRadius=p.Radius;
            s._damageEfficiencies=new();s._cachedCombinedDamageEfficiencies=null;
            s._damageEfficiencies.Add(new DamageEfficiencyEntry(Tag.Infantry,p.Key=="kugath"?1.15f:.86f));
            s._damageEfficiencies.Add(new DamageEfficiencyEntry(Tag.LightInfantry,p.Key=="kugath"?1.2f:.8f));
            s._damageEfficiencies.Add(new DamageEfficiencyEntry(Tag.HeavyVehicle,p.Key=="grinder"?1.2f:.68f));
            s._damageEfficiencies.Add(new DamageEfficiencyEntry(Tag.Vehicle,p.Key=="grinder"?1.12f:.82f));
            s._damageEfficiencies.Add(new DamageEfficiencyEntry(Tag.Structure,.8f));
            // Retain the shared projectile simulation and the fallback visual puppet.
            // These copied fields only spawn the original launch flare, orange
            // detonation, scorch mark and weapon sounds on the client.
            shot.ShurikenImpactEffectAssignment=null;
            shot.SFXImpactEffectAssignment=null;
            shot.DecalEffect=null;
            shot.DecalVFXAssignments=null;
            w.SFXAssignment=null;
            shot.Register();w.Projectile=shot;
            w.EnablingState=CombatState.Standing;w.DisabledInCombatStyle=CombatStyle.Melee;
            w.MaxRange=w.CombatRangeOverride=p.Range;w.AttackConeAngle=115;
            w.CooldownDuration=p.Period;w.ChargeDuration=p.Key=="kugath"?1.35f:.65f;
            var pulse=w.BurstIntervalV2[0];
            Require(pulse.Pointer!=src.BurstIntervalV2[0].Pointer&&w.BurstIntervalV2.Count==1,"Burst shape");
            pulse.Min=pulse.Max=p.Period;w.HideBarrelMeshes=false;w.HideBarrelMesh=new();
        }else{
            w.DisabledInCombatStyle=CombatStyle.None;
            w.AttackConeAngle=p.Infantry?160:175;
            w.RangeBasedOnModelCenter=false;
            w.MaxRange=w.CombatRangeOverride=-1;
            w.MovingDamageReduction=false;w.UsesShootIntoMeleeFightMultiplier=false;
            w.Extensions|=WeaponExtensionType.DamageEfficiency;
            foreach(var tag in new[]{Tag.LightInfantry,Tag.Infantry,Tag.HeavyInfantry,Tag.LightVehicle,Tag.Vehicle,Tag.HeavyVehicle,Tag.Monster,Tag.Hero,Tag.Structure})
                w.DamageEfficiencies.Add(new DamageEfficiencyEntry(tag,1));
            w.ChargeDuration=w.CooldownDuration=0;
        }
        w.Register();return w;
    }
    static void RangedPresentation(Profile p,WeaponData mount){
        var weapon=mount.WeaponSharedData;
        var original=weapon.VisualWeapon??mount.VisualRangeWeapon;
        if(original==null)return;
        var copy=U.Instantiate(original);
        Require(copy.Pointer!=original.Pointer,"Shared projectile display");
        copy.name="NRV "+p.Key+" attack";
        copy.ShurikenWeaponEffectConfigs=new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<KingArt.VisualWeapon.WeaponEffectConfig>(0);
        copy.VFXGraphWeaponEffectConfigs=new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<KingArt.VisualWeapon.WeaponEffectConfig>(0);
        copy._shurikenWeaponEffectConfigs=null;copy._visualEffectWeaponEffects=null;
        copy.ShurikenImpactEffectsAssignments=null;copy.VisualEffectImpactAssignments=null;
        copy.DecalImpactAssignments=null;copy.DecalVFXAssignments=null;
        copy.AdditionalImpactAssignments=null;copy.AdditionalImpactChance=0;
        copy.ImpactSFXAssignment=null;
        mount.VisualRangeWeapon=weapon.VisualWeapon=copy;
    }
    static void Equip(Profile p,SystemDataList holder,SystemDataList original){
        var weapons=Find<WeaponData>(holder).ToArray();
        var originals=Find<WeaponData>(original).ToArray();
        string hand=p.Infantry?"Choppa":p.Ranged?"CoDi Melee DPS":"Saw L";
        Require(weapons.Count(w=>w.Name==hand)==1&&(!p.Ranged||weapons.Count(w=>w.Name=="Rokkit L")==1),"Unsupported weapon set "+p.Key);
        foreach(var mount in weapons){
            Require(originals.All(w=>w.Pointer!=mount.Pointer&&w.SimulationData.Pointer!=mount.SimulationData.Pointer),"Shared mount");
            bool ranged=p.Ranged&&mount.Name=="Rokkit L";
            if(!ranged&&mount.Name!=hand){holder._list.Remove(mount.Cast<IAbstractSystemData>());continue;}
            mount.WeaponSharedData=Weapon(p,ranged);
            if(ranged)RangedPresentation(p,mount);
            mount.CanBeSharedWithOtherMembers=false;
            mount.SimulationData.Enabled=true;
            mount.SimulationData.AimLeftAngle=mount.SimulationData.AimRightAngle=ranged?65:180;
            mount.SimulationData.MountDirection=0;
        }
    }
    static UIBalancingData Balance(Profile p){
        int d=p.Ranged?(int)Math.Round((p.Impact+p.Blast)/p.Period):p.MeleeDps;
        return new UIBalancingData{LightInfantryMinDamage=d,LightInfantryMaxDamage=d,HeavyInfantryMinDamage=d,HeavyInfantryMaxDamage=d,
            VehicleMinDamage=d,VehicleMaxDamage=d,StructureMinDamage=d,StructureMaxDamage=d};
    }
    static ModelData Footman(Profile p,ModelData src){
        var m=U.Instantiate(src);var s=m.SimulationData;
        Require(m.UnitySystemData.Pointer!=src.UnitySystemData.Pointer&&s.Pointer!=src.SimulationData.Pointer,"Shared infantry");
        m.name=m._identifier=p.MemberId;m.ShowInArmyPainter=false;m.Shouts=null;
        m.ShootWhileCharging=false;
        // IV uses the native combat director for stationary melee. Removing this reference
        // leaves an active order and target but suppresses melee hit records against walkers.
        Require(m.CombatDirectorConfig!=null,"Missing melee configuration "+p.Key);
        m.Corpses=new();m.FragmentsPrefabs=new();m.IsHero=false;s._armourOfContempt=0;
        m.VerticalHitPositionOffset=p.Key=="nurglings"?.76f:1.4f;
        s._skirmishOverrides=new SkirmishOverrideCollection();
        s._maxHealth=p.Health;s.BodyRadius=p.Spacing;s.BodyMass=p.Key=="nurglings"?2:p.Key=="chosen"?6:4;
        s.BodyToSpacing=p.Key=="nurglings"?3.4f:3;
        m.CombatSpeed=m.RunSpeed=p.Speed;m.ChargeSpeed=p.Speed*1.3f;
        m.HoveredWidth=m.HoveredLenght=p.Spacing*3.8f;
        m.FallbackColliderHeight=p.Key=="nurglings"?1.55f:2.9f;
        m.FallbackColliderRadius=p.Spacing;
        m.MeleeAttackRange=p.Reach;m.ChargeAttackRange=Math.Max(p.Reach+2,10);
        m.VisualMeleeDamagePerMinute=p.MeleeDps*60;m.VisualRangedDamagePerMinute=0;
        m.SFXAssignment=null;
        m.UIBalancingData=Balance(p);
        Equip(p,m.UnitySystemData,src.UnitySystemData);
        m.Register();return m;
    }
    static VehicleData Large(Profile p,VehicleData src){
        var v=U.Instantiate(src);var s=v.SimulationData;
        Require(v.UnitySystemData.Pointer!=src.UnitySystemData.Pointer&&s.Pointer!=src.SimulationData.Pointer,"Shared monster");
        v.name=v._identifier=p.MemberId;v.BaseVehicleIdentifier="";
        v.Shouts=null;v.ShowInArmyPainter=false;v.IsHero=false;s._armourOfContempt=0;
        Require(v.CodiConfig!=null,"Missing walker combat configuration "+p.Key);
        v.DestructionSetData=null;v.DeathExplosionData=null;
        v.VFXConfigurations=new UnityEngine.AddressableAssets.AssetReferenceGameObject("");
        s.DestructionSetIdentifier="";s.DeathExplosionIdentifier="";
        if(p.Key!="grinder"){
            var creature=UnitData.DataByName["unit_ork_alphasquiguniq_default"].Vehicles[0].Vehicle;
            v.Material=creature.Material;v.AudioImpactMaterial=creature.AudioImpactMaterial;v.SFXAssignment=creature.SFXAssignment;
        }
        s._skirmishOverrides=new SkirmishOverrideCollection();
        s._maxHealth=p.Health;s.BodyLength=p.Spacing*2.2f;s.BodyWidth=p.Spacing*2;
        s.BodyToSpacing=p.Spacing;s.BodyMass=p.Key=="kugath"?50:p.Key=="beast"?17:33;
        s.MotionSpeed=p.Speed;s.RotationSpeed=p.Key=="beast"?110:78;
        float h=p.Key=="kugath"?11.6f:p.Key=="grinder"?6.4f:5.1f;
        v.HoveredWidth=p.Spacing*2.5f;v.HoveredHeight=h;v.VerticalHitPositionOffset=h*.47f;
        v.FallbackColliderCenter=new Vector3(0,h*.45f,0);v.FallbackColliderSize=new Vector3(p.Spacing*2,h*.9f,p.Spacing*2);
        v.UIBalancingData=Balance(p);
        Equip(p,v.UnitySystemData,src.UnitySystemData);
        v.Register();return v;
    }
    static UnitData Define(Profile p){
        var src=UnitData.DataByName[Template(p)];
        var u=U.Instantiate(src);var s=u.SimulationData;
        Require(u.UnitySystemData.Pointer!=src.UnitySystemData.Pointer&&s.Pointer!=src.SimulationData.Pointer,"Shared squad");
        u.name=u._identifier=p.UnitId;u.BaseUnitIdentifier="";u._DisplayName_k__BackingField=p.Name;
        // This enum's zero value is the unassigned data sentinel. There is no player, AI side or neutral army.
        s.Faction=Faction.Neutral;s.IsHeroUnit=false;
        u.VeterancyData=u.VeterancyDataSkirmish=null;
        if(!p.Ranged)u.CombatStyleChange=CombatStyleChange.Forbidden;
        u.GameplayTags=new();u.AiTags=new();u.SpawnlordTags=new();u.ShoutTags=new();u.ShoutIdentifier="";
        foreach(string tag in new[]{p.Key=="chosen"?"Type_HeavyInfantry":p.Infantry?"Type_Infantry":p.Key=="grinder"?"Type_Vehicle":"Type_Monster",p.Key=="grinder"?"Flag_Mechanical":"Flag_Biological"})
            u.GameplayTags.Add(new TypeReference("KingArt.BattleLib.Public.Tag+"+tag+", KingArt.BattleLib.Public"));
        // Only generic squadding, orders, conquest, population and UI. Drop building, character,
        // reinforcement extras and faction-specific ability links from the private copy.
        var list=u.UnitySystemData._list;
        for(int i=list.Count-1;i>=0;i--){
            var x=list[i];
            if(x.TryCast<Combat>()==null&&x.TryCast<PopulationCostOptionData>()==null&&x.TryCast<UIEntityData>()==null&&
               x.TryCast<UpgradeSlotsData>()==null&&(!p.Infantry||x.TryCast<ConquerorData>()==null))list.RemoveAt(i);
        }
        T Local<T>() where T:Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase {
            var a=Find<T>(u.UnitySystemData).Single();Require(a.Pointer!=Find<T>(src.UnitySystemData).Single().Pointer,"Shared system "+typeof(T).Name);return a;
        }
        var combat=Local<Combat>().SimulationData;
        var pop=Local<PopulationCostOptionData>().SimulationData;
        Require(combat.Pointer!=Find<Combat>(src.UnitySystemData).Single().SimulationData.Pointer&&pop.Pointer!=Find<PopulationCostOptionData>(src.UnitySystemData).Single().SimulationData.Pointer,"Shared values");
        combat.Tag=p.Key switch {"nurglings"=>Tag.LightInfantry,"plaguebearers"=>Tag.Infantry,"chosen"=>Tag.HeavyInfantry,"grinder"=>Tag.HeavyVehicle,_=>Tag.Monster};
        if(!p.Infantry)combat.Size=DamageModel.ModelSize.Big;
        pop._amount=p.Population;pop._skirmishOverrides=new SkirmishOverrideCollection();
        Local<UpgradeSlotsData>().UpgradeSlots=new UpgradeSlotList();
        var ui=Local<UIEntityData>();
        ui.SubFactionOverrides=new();
        var nativeUi=Find<UIEntityData>(src.UnitySystemData).Single();
        Require(ui.GridElementsNew.Pointer!=nativeUi.GridElementsNew.Pointer,"Shared order grid");
        for(int j=0;j<ui.GridElementsNew._list.Count;j++){
            var orders=ui.GridElementsNew._list[j].Orders._list;
            Require(orders.Pointer!=nativeUi.GridElementsNew._list[j].Orders._list.Pointer,"Shared orders");
            for(int n=orders.Count-1;n>=0;n--)if(orders[n].TryCast<ExecuteAbilityOrder>()!=null)orders.RemoveAt(n);
        }
        ui.LocaKeyNameOverride=ui.LocaKeyDescriptionOverride=ui.LocaKeyRoleOverride=ui.LocaKeyProfileOverride=p.UnitId;
        ui._cachedLocaKeyName=ui._cachedLocaKeyDescription=ui._cachedLocaKeyRole=ui._cachedLocaKeyProfileName=null;
        ui.CardIdentifier=ui.CardSquareIdentifier="NRV_"+p.Key;ui.CutOutImageIdentifier="NRV_full_"+p.Key;
        float h=p.Key switch {"kugath"=>12.8f,"grinder"=>7.4f,"beast"=>6.15f,"nurglings"=>2.2f,_=>3.6f};
        ui.HealthBarVerticalOffset=h;ui.MarkerVerticalOffset=h+.4f;
        s._skirmishOverrides=new SkirmishOverrideCollection();s._armor=p.Armor;s._invulnerabilitySave=0;
        s._rangedCombatRange=p.Ranged?p.Range:0;s.MeleeCombatRange=p.Reach;s.RelativeAttackRange=p.Infantry?-4:p.Ranged?-3:0;
        s.VisionRange=Math.Max(60,p.Range+10);s.RetreatSpeed=p.Speed*1.3f;
        s.DefaultStyle=p.Ranged?CombatStyle.Ranged:CombatStyle.Melee;s.IsMeleeSpecialist=!p.Ranged;
        s._rating=s.RatingForSkirmish=p.Rating;s.Repairable=false;s._requisitionUpkeep=s._powerUpkeep=s._dominionUpkeep=0;
        if(p.Infantry){
            Require(u.Models.Count==1&&u.Models[0].Pointer!=src.Models[0].Pointer,"Shared model amount");
            u.Models[0].Amount=p.Count;u.Models[0].Model=Footman(p,src.Models[0].Model);
            s._firstDeathHealthPercent=100f*(p.Count-1)/p.Count;
        }else{
            Require(u.Vehicles.Count==1&&u.Vehicles[0].Pointer!=src.Vehicles[0].Pointer,"Shared vehicle amount");
            u.Vehicles[0].Amount=1;u.Vehicles[0].Vehicle=Large(p,src.Vehicles[0].Vehicle);
        }
        u.Register();
        Require(src.Faction!=Faction.Neutral&&(p.Infantry?src.Models[0].Amount==10&&src.Models[0].Model.SimulationData.MaxHealth==140:
            src.Vehicles[0].Vehicle.Identifier!=p.MemberId),"Changed source");
        return u;
    }
    internal static void Validate(Profile p,UnitData u){
        var s=u.SimulationData;
        var ident=p.Infantry?s.GetDefaultModelIdentifier():s.Vehicles[0].VehicleDataIdentifier;
        int hp=s.GetMaxHealth(),mounts=WeaponSimulationData.AllEntries(p.MemberId).Count;
        Require(UnitSimulationData.HasEntry(p.UnitId)&&u.Identifier==p.UnitId&&s.Faction==Faction.Neutral&&
            u.Faction==Faction.Neutral&&ident==p.MemberId&&mounts==(p.Ranged?2:1)&&hp==p.TotalHealth&&s.Armor==p.Armor&&
            u.SpawnlordTags.Count==0&&u.AiTags.Count==0&&Find<UpgradeSlotsData>(u.UnitySystemData).Single().UpgradeSlots._list.Count==0,
            $"Rejected {p.UnitId}, F={s.Faction}/{u.Faction}, member={ident}, mounts={mounts}, hp={hp}, armor={s.Armor}");
        Info($"Unassigned {p.UnitId} member={ident} hp={hp} armor={s.Armor} weapons={mounts} faction={(int)s.Faction}");
    }
}
