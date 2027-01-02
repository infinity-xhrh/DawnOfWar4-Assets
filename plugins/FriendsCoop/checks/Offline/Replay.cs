using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Globalization;
using V=Vectrics.Vector2D;
using static KingArt.BattleLib.Battle;
using P=WraithKnight.Policy;
using GP=CoopGateCompat.Policy;
using IP=ImperialPaladin.Policy;
using SP=Solaria.Policy;
namespace WraithKnight;
static class Replay {
    static MethodInfo Method(Type owner,string inner,string method){
        var t=inner==null?owner:owner.GetNestedType(inner,BindingFlags.NonPublic);
        return t.GetMethod(method,BindingFlags.NonPublic|BindingFlags.Static);
    }
    static readonly MethodInfo Tick=Method(typeof(Skills),null,"Postfix");
    static readonly MethodInfo Command=Method(typeof(Orders),"Notification","Postfix");
    static readonly MethodInfo Card=Method(typeof(Orders),"Card","Prefix");
    static readonly MethodInfo Cover=Method(typeof(CoverFire),null,"Postfix");
    static readonly MethodInfo Speed=Method(typeof(Guide),"Speed","Prefix");
    static readonly MethodInfo EndSpeed=Method(typeof(Guide),"EndSpeed","Postfix");
    static int assertions=0;
    static void Check(bool ok,string label){assertions++;if(!ok)throw new Exception(label);}
    static void Gates(){
        foreach(var scene in new[]{"Highlands_PrismSite_Custom_Chaos30","Highlands_PrismSite_Custom_Oath20","Highlands_PrismSite_Custom_Trinity","base"}){
            for(int mode=0;mode<16;mode++)for(int flags=0;flags<8;flags++){
                bool network=(flags&1)!=0,ranked=(flags&2)!=0,privateLobby=(flags&4)!=0;
                bool ok=mode is 10 or 11 &&network && !ranked &&privateLobby;
                Check(P.Lobby(scene,mode,network,ranked,privateLobby)==ok&&GP.Lobby(scene,mode,network,ranked,privateLobby)==ok&&
                      IP.Lobby(scene,mode,network,ranked,privateLobby)==ok&&
                      SP.Lobby(scene,mode,network,ranked,privateLobby)==ok,"private-only");
                string confirmed=ok?scene:null;
                bool expected=(!network&&mode==9)||ok;
                Check(P.Allowed(scene,scene,mode,network,confirmed)==expected&&GP.Allowed(scene,scene,mode,network,confirmed)==expected&&
                      IP.Allowed(scene,scene,mode,network,confirmed)==expected&&
                      SP.Allowed(scene,scene,mode,network,confirmed)==expected,"inconsistent gate");
                Check(!P.Allowed(scene,scene+"X",mode,network,confirmed),"field mismatch");
            }
        }
        foreach(var bad in new[]{"","C30.1.00000001","WK1.1.00000000","WK1.6.00000001","WK1.1.0000000z","WK1.2.0000FFFFx","WK1.4.0000000a",null})
            Check(!OrderRules.Decode(bad,out _,out _),"bad receipt");
        foreach(var c in new[]{"fr-FR","ar-SA","zh-CN","en-US"}){
            CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo(c);
            for(int i=1;i<=5;i++)for(uint n=1;n<=128;n++){
                string s=OrderRules.Encode(i,n);
                Check(OrderRules.Decode(s,out int action,out uint seq)&&seq==n&&action==i,"roundtrip");
            }
        }
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
    }
    static void Add(int id,int seat,string key,V p,bool reverse){
        var u=new Unit{EntityId=id,Identifier=key,BattleSlotId=(BattleSlotId)seat,Position=p};
        Battle.UnitSystem.data.Add(id,u);
        CombatSystem.units[id]=new DamageModel{EntityId=id};
        Battle.NavigationSystem._steering.data[(SteeringId)id]=new();
        for(int j=1;j<=3;j++){
            int member=id*100+(reverse?4-j:j);
            var m=new IUnitMember{EntityId=member,UnitEntityId=id,Position=p+new V(0,member%100)};
            u.Members.Add(m);Battle.UnitSystem.members[member]=m;
            if(member%100==1)Battle.NavigationSystem._steering.data[(SteeringId)member]=new();
        }
        Skills.Spawned(u);
    }
    static bool Deploy(int seat,int actor,float offset=0){
        var c=new DeployReservistCommand(seat,actor+300,new V(15+offset,0),0.2f);
        return (bool)Card.Invoke(null,new object[]{c});
    }
    static void Issue(int actor,int seat,int action,uint seq,V point){
        var c=new TriggerNotificationReceivedCommand(seat,actor,IngameNotificationType.ContentReveal,point,OrderRules.Encode(action,seq));
        Command.Invoke(null,new object[]{c});
    }
    static string[] Run(int client,bool reverse,bool noArt,bool aiSolo=false){
        Skills.Clear();events.Clear();hits.Clear();slow.Clear();outgoing.Clear();
        Factory.Network=!aiSolo;
        BattleParticipantSystem.artificial=aiSolo;
        Instance=new();Battle.UnitSystem=new(){reverse=reverse};Battle.NavigationSystem=new();CombatSystem=new();Battle.ReserveSystem=new();
        ServiceLocator.Game.LocalPlayerBattleSlotId=(BattleSlotId)client;
        if(reverse)Array.Reverse(Instance._battleSetup.Slots);
        var roster=new (int id,int side,string key,V pos)[]{
          (9,1,UnitKey,new(0,0)),(10,1,UnitKey,new(-80,0)),(11,2,UnitKey,new(0,100)),
          (18,2,"ally",new(21,1)),(32,3,"target",new(26,0)),(31,3,"target",new(26,0)),(50,5,"target",new(21,0))};
        foreach(var u in reverse?roster.Reverse():roster)Add(u.id,u.side,u.key,u.pos,reverse);
        var rows=new List<string>();
        Orders.Send(9,1,2,new Vector3(10,0,-5));
        Check(outgoing.Count==(client==1?1:0)&&!Orders.Take(out _),"UI changed simulation");
        if(client==1)Check(outgoing.Single().Position==new V(10,5),"world orientation");
        Check(Deploy(1,32),"unrelated deployment blocked");
        Check(!BattleParticipantSystem.GetOperator(1).AssignedSlot.IsOperatedByHuman(),"solo coverage");
        Check(!OrderRules.Owner(false,1,1,true,true)&&!OrderRules.Owner(true,1,2,true,true)&&
              !OrderRules.Owner(true,1,1,false,true)&&!OrderRules.Owner(true,1,1,true,false),"native ownership");
        var me=Battle.UnitSystem.GetUnit(9);
        for(int tick=1;tick<=1060;tick++){
            if(tick==82){
                foreach(var op in new[]{-1,2,5,6,7,8,10,11})Issue(9,op,1,123,new V(50,0));
                if(Factory.Network)Issue(9,9,1,123,new V(50,0));
                Issue(31,3,3,200,new V(12,0));Issue(9,1,3,230,new V(float.NaN,0));
                Issue(9,1,1,111,new V(1e6f,0));Issue(33,1,4,222,default);
                Check(!Orders.Take(out _),"unowned/nonfinite command");
            }
            if(tick==83){
                // The real solo command stream uses operator 0 for battle seat 1.
                Issue(9,0,3,1,new V(20,0));Issue(9,0,3,1,new V(20,0));
                Issue(9,1,4,2,default); // Denied while casting, without preceding the cast.
            }
            if(tick==119){Issue(9,1,4,3,default);Issue(10,1,4,4,default);}
            if(tick==120){
                Check(Webway.First(1)==9,"same-tick tie");
                Check(!Deploy(2,9)&&!Orders.Take(out _),"foreign card");
                Check(!Deploy(0,9)&&!Deploy(0,9,45),"card capture");
                Issue(10,1,5,5,new V(-70,4));
            }
            if(tick==198){
                Check(!Webway.Busy(9)&&!Webway.Busy(10)&&me.Position==new V(15,0),"card timing/duplicate");
                Check(CombatSystem.units[9].CurrentHealth==7800&&me.VeterancyId==3,"lost unit stats");
                Check(Skills.Status[9].E==723,"cooldown reset by deployment");
                Issue(9,1,3,6,new V(20,0));
            }
            if(tick==202)Issue(9,1,2,7,new V(80,0));
            if(tick==310)Issue(9,1,1,8,new V(45,0));
            if(tick>=350&&tick<430)Battle.UnitSystem.GetUnit(18).Position+=new V(.09f,0);
            if(tick==410){Issue(9,1,4,8,default);Issue(9,1,4,7,default);Check(!Orders.Take(out _),"replayed order");}
            if(tick==458)Issue(9,1,4,9,default);
            if(tick==470)Issue(9,1,5,10,new V(10,0));
            if(tick==485){
                Battle.UnitSystem.GetUnit(10).IsMarkedForDelayedDeath=true;
                Issue(10,1,4,11,default);
                Check(!Orders.Take(out _),"delayed death");
            }
            if(tick==600)Issue(9,1,3,12,new V(20,0)); // On cooldown.
            if(tick==724)Issue(9,1,3,13,new V(20,0));
            if(tick==824){Issue(11,2,4,1,default);Issue(9,1,4,14,default);}
            if(tick==830){Issue(11,2,5,2,new V(35,20));Issue(9,1,5,15,new V(28,2));}
            if(tick==870){CombatSystem.units[11].CurrentHealth=0;Battle.UnitSystem.data.Remove(11);}
            if(tick==981){CombatSystem.units[9].CurrentHealth=0;Battle.UnitSystem.data.Remove(9);}
            if(tick==1000){
                // A new incarnation under the same stable ID cannot inherit an old queue or weapon lock.
                Battle.UnitSystem.data.Remove(10);
                Add(10,1,UnitKey,new V(25,21),reverse);
                Issue(10,1,2,4,new V(50,0));
                Check(!Orders.Take(out _),"stale receipt after death");
            }
            if(tick==1001)Check(Webway.Busy(10),"fresh arrival");
            if(tick==1020)Battle.UnitSystem.data.Remove(10);
            Tick.Invoke(null,new object[]{Instance,tick});
            Speed.Invoke(null,new object[]{Battle.NavigationSystem});
            float speed=Battle.NavigationSystem._steering.data[(SteeringId)18].MotionSpeed;
            EndSpeed.Invoke(null,null);
            Check(Battle.NavigationSystem._steering.data[(SteeringId)18].MotionSpeed==4,"speed cleanup");
            object[] args={CombatSystem.units[18],100f,DamageCause.DamageType.WeaponRanged};
            Cover.Invoke(null,args);
            if(tick==84)Check(Skills.Status[9].Mode==3&&!Webway.Busy(9),"casting order");
            if(tick==121)Check(Webway.First(1)==-1,"pending card selected");
            if(tick==355)Check((float)args[1]==70f&&speed==5f,"guide effect");
            if(tick==600)Check(Skills.Status[9].Mode==0,"cooldown");
            if(tick==875)Check(!Webway.Busy(11)&&!Skills.Status.ContainsKey(11),"dead passenger");
            // Different UI sampling frequencies, no camera or gate models on the slow client.
            if(!noArt&&tick%(client+1)==0){_ = Guide.Visual;_ = Webway.First(client);_ = Skills.Status.Values.Count;}
            if(noArt){Guide.Visual=null;Webway.Gates.Clear();}
            string s=string.Join("|",Battle.UnitSystem.data.Values.OrderBy(u=>u.EntityId).Select(u=>
                $"{u.EntityId},{u.Position},{u.SyncIsInReserve},{CombatSystem.units[u.EntityId].CurrentHealth},{Webway.Busy(u.EntityId)},{Skills.Status.GetValueOrDefault(u.EntityId)}"));
            rows.Add($"{tick}:{s}/{speed}/{args[1]}/{Battle.ReserveSystem.releases}/{string.Join(';',hits)}/{string.Join(';',slow)}"+
                $"/{string.Join(';',Battle.UnitSystem.members.OrderBy(m=>m.Key).Select(m=>m.Value.Position.ToString()+m.Value.MotionSpeedScale))}");
        }
        Check(hits.Count>0&&slow.Count>0,"damage and slowdown not exercised");
        Check(events.Count(x=>x.StartsWith("Cast "))==4,"unexpected cast count");
        Check(Battle.ReserveSystem.releases==7,"duplicate reserve release "+Battle.ReserveSystem.releases);
        Check(!Webway.AnyAboard&&Skills.Status.Count==0,"dead unit residue");
        Skills.Clear();
        Check(Battle.UnitSystem.members.Values.All(m=>m.MotionSpeedScale==1)&&!Orders.Take(out _),"reset");
        return rows.ToArray();
    }
    public static void Main(){
        Gates();
        var baseline=Run(1,false,false);
        for(int n=1;n<=8;n++){
            string[] peer=Run((n%4)+1,(n&1)!=0,(n&2)!=0,n==8);
            for(int t=0;t<peer.Length;t++)Check(peer[t]==baseline[t],"mismatch at "+t);
        }
        Console.WriteLine($"PASS 9 managed simulations, 1060 ticks each, {assertions} checks, no live network");
        Console.WriteLine(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n',baseline)))));
    }
}
