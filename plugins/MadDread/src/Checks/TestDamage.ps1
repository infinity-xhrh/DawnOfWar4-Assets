# Run the real damage, repair and rampage code with a tiny in-memory battle.
# This exercises same-tick ordering without launching the game or touching a save.
$ErrorActionPreference='Stop'
$src=Get-Content -LiteralPath "$PSScriptRoot\..\Simulation.cs" -Raw
function Read-Fragment([string]$first,[string]$end){
 $i=$src.IndexOf($first,[StringComparison]::Ordinal)
 $j=$src.IndexOf($end,$i,[StringComparison]::Ordinal)
 if($i -lt 0 -or $j -le $i){throw "Missing simulation section starting with $first"}
 return $src.Substring($i,$j-$i)
}
$head=Read-Fragment 'internal static class Simulation' ' static V Towards'
$hit=Read-Fragment ' static class Shield' ' static void Damage('
$step=Read-Fragment ' static void Advance' ' [HarmonyPatch(typeof(Battle)'
$source=@"
using System;
using System.Linq;
using System.Collections.Generic;
using System.Collections.Concurrent;
using BattleSlotId=System.Int32;
namespace TestDamage {
record struct V(float X,float Y);
class Squad{
 public int EntityId,DamageModelId;
 public V Position=new V(0,0);
 public Squad[] Members=Array.Empty<Squad>();
 public bool HasVehicleMember()=>true;
}
class DamageModel {
 public int EntityId,MetricsId=1;
 public float CurrentHealth=4750,MaxHealth=4750;
}
class Metrics{
 public Metrics Outgoing=>this;
 public float AccumulatedAppliedDamage=0,AppliedDamagePerTick=0;
}
class Engine{
 public Dictionary<int,Squad> Units=new();
 public Dictionary<int,DamageModel> Models=new();
 public Metrics Metrics=new();
 public bool TryGetUnit(int n,out Squad u)=>Units.TryGetValue(n,out u);
 public DamageModel GetDamageModel(int n)=>Models[n];
 public void ApplyHealing(int n,float amount,int type)=>Models[n].CurrentHealth+=amount;
 public bool HasSteeringId(int n,out int s){s=0;return false;}
 public void SetSteeringIgnoreAvoidanceVelocityThisTick(int s){}
 public Metrics GetDamageMetrics(int n)=>Metrics;
}
static class Battle{
 public static Engine UnitSystem=new(),CombatSystem=UnitSystem,NavigationSystem=UnitSystem;
}
static class Factory{public static bool Active=true;}
static class DamageMetricsId{public const int Invalid=-1;}
static class UnitAttachmentTargeting{public const int MainOnly=0;}
$head
$hit
$step
 static void Info(object o){}
 static bool Dig(Squad u,State s,out Pose p){p=default;return false;}
 static Pose Swing(Squad u,State s)=>default;
 static Engine game=Battle.UnitSystem;
 static Squad Add(int n){
  game.Models[n]=new DamageModel{EntityId=n};
  return game.Units[n]=new Squad{EntityId=n,DamageModelId=n};
 }
 static void Hit(int n,float amount){
  var dm=game.Models[n];float floor=0;
  Shield.Prefix(dm,ref amount,ref floor);
  dm.CurrentHealth=Math.Max(floor,dm.CurrentHealth-amount);
  Loss.Postfix(dm);
 }
 static void Require(bool valid,string name){if(!valid)throw new Exception(name);}
 public static string Check(){
  tick=100;hz=16;failed=false;
  var u=Add(10);var s=walkers[10]=new State{PhaseUntil=0,From=new V(0,0)};
  var hp=game.Models[10];
  Add(9);Add(8);
  Hit(9,6000);Hit(8,6000);
  s.Underground=true;Hit(10,6000);Require(hp.CurrentHealth==4750,"underground");
  s.Underground=false;Hit(10,6000);Hit(10,150);Advance(u,s);
  Require(s.Rage&&s.Shield==1100&&hp.CurrentHealth==1&&scrap.Count==2,"barrier or salvage during rampage");
  game.Metrics.AppliedDamagePerTick=500;Advance(u,s);
  Require(s.Fury==300,"rage credit");
  game.Metrics.AppliedDamagePerTick=1200;Advance(u,s);
  Require(!s.Rage&&hp.CurrentHealth==1676&&scrap.ContainsKey(9)&&!scrap.ContainsKey(8),"tied wreck priority");
  Advance(u,s);
  Require(hp.CurrentHealth==1976&&scrap.Count==0,"second wreck");
  for(int i=0;i<32;i++){Hit(8,8);Hit(9,2);Advance(u,s);}
  Require(hp.CurrentHealth==1976&&scrap.Count==0,"duplicate pickup");
  tick+=25*hz;Advance(u,s);Hit(10,6000);Require(s.Rage,"rearm");
  Hit(10,1250);Add(11);Hit(11,6000);
  for(int i=0;i<120;i++)Advance(u,s);
  Require(hp.CurrentHealth==0&&scrap.ContainsKey(10)&&scrap.ContainsKey(11),"death or self-repair");
  var other=Add(12);walkers[12]=new State();Hit(12,700);
  Advance(other,walkers[12]);Require(game.Models[12].CurrentHealth==4350&&!scrap.ContainsKey(10),"second walker can salvage");
  return "PASS barrier, damage credit, timed rearm, ties, repeated damage, zero-health guard, other walker pickup";
 }
}
public static class Runner{public static string Run()=>Simulation.Check();}
}
"@
$source=$source.Replace(' static void Prefix(DamageModel',' internal static void Prefix(DamageModel').Replace(' static void Postfix(DamageModel',' internal static void Postfix(DamageModel')
$source=$source -replace '(?m)^ +\[HarmonyPatch.*$',''
Add-Type -TypeDefinition $source -IgnoreWarnings -WarningAction SilentlyContinue
[TestDamage.Runner]::Run()

