# PowerShell 7. Run the real Simulation.Clock.Prefix in a fake battle.
# Only engine inputs and outgoing hits are mocked. No game process or save.
$ErrorActionPreference='Stop'
$project=Split-Path -Parent $PSScriptRoot
$sim=Get-Content -LiteralPath "$project\Simulation.cs" -Raw -Encoding UTF8
$sim=$sim.Substring($sim.IndexOf('static class Simulation {',[StringComparison]::Ordinal))
$keys=(Get-Content -LiteralPath "$project\Plugin.cs" -Encoding UTF8 |
    Where-Object {$_ -match 'internal const string (UnitKey|Right|Pod|Barrage) ='}) -join [Environment]::NewLine
$code=@'
using System;
using System.Linq;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Reflection;
using BattleSlotId=System.Int32;
using static SolariaOffline.Plugin;
namespace SolariaOffline {
static class Plugin {
    /* KEYS */
    public static void Info(object value){}
}
static class Msg { public static void LogError(string text)=>throw new Exception(text); }
static class Factory { public static int[] Seats={1,2}; public static bool Active=true; }
class HarmonyPatch:Attribute { public HarmonyPatch(Type t,string method){} }
static class SimulationConversionUtil { public static int SecondsToTicks(float s)=>(int)(s*Runner.Hz); }
record struct V(float X,float Y);
record struct DamageCause(int Owner) { public static DamageCause NonVisual(int owner)=>new(owner); }
record struct WeaponModelId(int Id) { public static WeaponModelId Invalid=>new(-1); }
enum WeaponIterationMode{IncludeMembers}
[Flags] enum WeaponState{Idle=0,Attacking=1,Bursting=2,InDuration=4}
enum AbilityType{MultiStep,TriggerWeapon}
enum AbilityState{Idle,Executing}
record Ability(AbilityState State,V TargetPosition);
record Squad(int EntityId,int BattleSlotId,V Position,string Identifier) {
    public int DamageModelId=>EntityId+1000;
    public bool IsActive=true,IsMarkedForDelayedDeath=false;
    public int MemberCount=1;
}
record Weapon(string Identifier) {
    public WeaponState State=WeaponState.Idle;
    public bool Attacked=false;
    public float DamageEfficiencyMultiplier=1;
}
record Hit(int Tick,int Owner,int Target,float Damage,int AP);
class Battle {
    public static Battle CombatSystem,AbilitySystem,BattleParticipantSystem;
    public Battle _unitSystem=>this;
    public void ComputeTick(){}
    public Dictionary<int,Squad> Units=new();
    public Dictionary<WeaponModelId,Weapon> Weapons=new();
    public Dictionary<(int,AbilityType),Ability> Skills=new();
    public List<Hit> Hits=new();
    public int Time;
    public int GetUnitCountForBattleSlotWithIdentifier(int slot,string key)=>
        Units.Values.Count(u=>u.BattleSlotId==slot&&u.Identifier==key);
    public IEnumerable<int> GetUnitIds()=>Units.Keys.OrderByDescending(i=>i);
    public Squad GetUnit(int id)=>Units[id];
    public bool TryGetUnit(int id,out Squad unit)=>Units.TryGetValue(id,out unit);
    public bool IsEnemy(int owner,int other)=>owner!=other;
    public bool HasAbility(AbilityType kind,int id,string key,out int aid,bool unused){
        aid=id;
        return key==(kind==AbilityType.MultiStep?Barrage:Ironstorm)&&Skills.ContainsKey((id,kind));
    }
    public bool TryGetAbility(AbilityType kind,int aid,out Ability a)=>Skills.TryGetValue((aid,kind),out a);
    public WeaponModelId GetWeapon(int id,WeaponIterationMode mode,string key){
        WeaponModelId wid=new(id*10+(key==Left?1:key==Right?2:key==Pod?3:0));
        return Weapons.ContainsKey(wid)?wid:WeaponModelId.Invalid;
    }
    public Weapon GetWeapon(WeaponModelId wid)=>Weapons.GetValueOrDefault(wid);
    public bool HasWeaponAttacked(WeaponModelId wid)=>Weapons[wid].Attacked;
    public WeaponState GetWeaponState(WeaponModelId wid)=>Weapons[wid].State;
    public void ApplyNonHitDamage(int model,float damage,int ap,int a,int b,ref DamageCause cause)=>
        Hits.Add(new(Time,cause.Owner,model-1000,damage,ap));
}

/* PRODUCTION */

public static class Runner {
    static readonly Action<Battle,int> Prefix=typeof(Simulation)
        .GetNestedType("Clock",BindingFlags.NonPublic)
        .GetMethod("Prefix",BindingFlags.Static|BindingFlags.NonPublic)
        .CreateDelegate<Action<Battle,int>>();
    internal static int Hz;
    static int checks;
    static Battle game;
    static Weapon left,right,pod;
    static Simulation.Display View=>Simulation.View(4);
    static void Require(bool ok,string why){
        ++checks;
        if(!ok)throw new Exception(why+" at "+game.Time+" ticks / "+Hz+" Hz: "+View);
    }
    static Squad Add(int id,float x,float y,int slot=2,string key="other")=>
        game.Units[id]=new(id,slot,new(10+x,-20+y),key);
    static void Reset(){
        Simulation.Clear();
        game=Battle.CombatSystem=Battle.AbilitySystem=Battle.BattleParticipantSystem=new Battle();
        Add(4,0,0,1,UnitKey);Add(1,3,0,1,UnitKey);
        foreach(int id in new[]{1,4}){
            game.Weapons[new(10*id+1)]=new(Left){DamageEfficiencyMultiplier=.75f};
            game.Weapons[new(10*id+2)]=new(Right){DamageEfficiencyMultiplier=1.5f};
            game.Weapons[new(10*id+3)]=new(Pod);
        }
        left=game.Weapons[new(41)];right=game.Weapons[new(42)];pod=game.Weapons[new(43)];
        Require(!View.Hot&&View.Heat==0&&View.Sweep<0&&View.Salvo<0,"old battle state");
    }
    static void Step(int count=1){
        for(int i=0;i<count;i++,game.Time++){
            Prefix(game,game.Time);
            // A duplicate callback at the same time cannot deal a second pulse.
            Prefix(game,game.Time);
        }
    }
    static void CheckBoost(float factor){
        Require(left.DamageEfficiencyMultiplier==.75f*factor&&right.DamageEfficiencyMultiplier==1.5f*factor,
                "cannon multiplier "+factor);
        Require(pod.DamageEfficiencyMultiplier==1&&game.Weapons[new(11)].DamageEfficiencyMultiplier==.75f
                &&Simulation.View(1).Heat==0,"unrelated weapons or units affected");
    }
    static void HeatUp(){
        left.State=WeaponState.Bursting;
        Step(8*Hz-1);
        Require(!View.Hot&&View.Heat==99&&View.Firing,"before overheat threshold");CheckBoost(1);
        Step();left.State=WeaponState.Idle;
        Require(View.Hot&&View.Heat==100&&View.Remaining==10,"overheat threshold");CheckBoost(1.25f);
    }
    static void Thermal(){
        Reset();
        right.State=WeaponState.Attacking;Step(Hz);right.State=WeaponState.Idle;
        Require(View.Heat==12,"one second fire");
        Step(Hz-1);
        int peak=Hz+Hz/4-1;
        Require(!View.Firing&&View.Heat==peak*100/(8*Hz),"post-shot grace");
        Step();Require(View.Heat==(peak-2)*100/(8*Hz),"cooldown start");
        Step(2*Hz);Require(View.Heat==0,"cooldown floor");
        for(int repeat=0;repeat<2;repeat++){
            HeatUp();Step(10*Hz-1);
            Require(View.Hot&&View.Remaining==1f/Hz,"last hot tick");CheckBoost(1.25f);
            Step();Require(!View.Hot&&View.Remaining==0&&View.Heat==0,"expiry");CheckBoost(1);
        }
        left.State=WeaponState.InDuration;Step();
        Require(View.Firing,"in-duration shot");
        game.Units[4].IsActive=false;Step();Require(!View.Firing&&View.Sweep<0,"retired unit");
    }
    static void Sweep(bool hot){
        Reset();if(hot)HeatUp();
        // +X, both cone edges, max range, and points just beyond each boundary.
        Add(19,40,0);Add(12,20,-20);Add(18,20,20);Add(7,5,0);
        Add(8,40.1f,0);Add(9,20,20.1f);Add(10,20,-20.1f);Add(11,-10,0);
        Add(15,2,0,1);Add(16,3,0).IsMarkedForDelayedDeath=true;
        Add(17,4,0).MemberCount=0;Add(20,5,0).IsActive=false;
        int start=game.Time;
        game.Skills[(4,AbilityType.MultiStep)]=new(AbilityState.Executing,new(40,-20));
        Step(Hz);
        var want=new List<Hit>();
        if(hot)foreach(int id in new[]{7,11})want.Add(new(start,4,id,300,8));
        Require(game.Hits.SequenceEqual(want),"windup and steam");
        Require(View.SweepDirection==new V(1,0),"normalized direction");
        Step(5*Hz);
        for(int i=0;i<8;i++)foreach(int id in new[]{7,12,18,19})
            want.Add(new(start+Hz+i*(Hz/2),4,id,hot?112.5f:90,8));
        Require(game.Hits.SequenceEqual(want),"sector, pulse interval, damage, attribution or entity order");
        game.Skills.Clear();Step();Require(View.Sweep<0,"sweep reset");
    }
    static void Salvo(bool hot,bool fired){
        Reset();if(hot)HeatUp();
        Add(13,49,0);Add(5,49,7);Add(6,49,7.1f);Add(14,49,0,1);
        game.Skills[(4,AbilityType.TriggerWeapon)]=new(AbilityState.Executing,new(59,-20));
        Step(Hz);game.Skills.Clear();
        int impact=game.Time+Hz;
        pod.Attacked=fired;Step(Hz);pod.Attacked=false;
        Require(game.Hits.Count==0,"damage before impact");
        Step(5*Hz+1);
        var want=new List<Hit>();
        if(hot&&fired)for(int i=0;i<5;i++)foreach(int id in new[]{5,13})
            want.Add(new(impact+i*Hz,4,id,65,8));
        Require(game.Hits.SequenceEqual(want)&&View.Burn<0&&View.Salvo<0,
                "salvo shot confirmation, travel time, burn radius, duration or expiry");
    }
    public static string Run(){
        checks=0;
        foreach(int hz in new[]{16,32}){
            Hz=hz;Thermal();Sweep(false);Sweep(true);
            Salvo(false,true);Salvo(true,false);Salvo(true,true);
        }
        Simulation.Clear();
        return "PASS "+checks+" offline assertions at 16 and 32 Hz. Heat, cooling, two boost/restore cycles, "+
               "90 degree sweep, steam, hit order, missile burn and repeated ticks. Native shots and damage resolution are mocked.";
    }
}
}
'@
Add-Type -TypeDefinition ($code.Replace('/* KEYS */',$keys).Replace('/* PRODUCTION */',$sim))
[SolariaOffline.Runner]::Run()
