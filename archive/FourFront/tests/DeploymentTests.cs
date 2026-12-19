using System;
using System.Collections.Generic;
using System.Linq;
namespace FourFront;

internal static partial class VariantTests
{
    sealed class Sim
    {
        public Sim EntitySystem=>this;
        public Sim StructureSystem=>this;
        int seq=200;
        public int NextEntityId(int root)=>++seq;
        public void GetHqEntitiesOfBattleSlot(SlotId id,List<int> list) { }
    }
    sealed class ActionStub
    {
        public static List<ActionStub> Emitted=new();
        public SlotId _battleSlotId;
        public string _identifier;
        public int _entityId;
        public Pt _position;
        public float _direction, _damageRatio;
        public int _structurePhase, _origin, _source;
        public bool _skipTransitionAnimation, _isInvulnerable, _legalizePosition;
        public ActionStub(int entity,string name,SlotId id,Pt at,float dir=0,int phase=6,
            bool legal=false,float damage=0,bool skip=false,int origin=0,bool protect=false,int old=-1,int source=0)
        {
            _battleSlotId=id; _identifier=name; _entityId=entity; _position=at; _direction=dir;
            _structurePhase=phase; _legalizePosition=legal; _damageRatio=damage; _skipTransitionAnimation=skip;
            _origin=origin; _isInvulnerable=protect; _source=source;
        }
        public void Execute()=>Emitted.Add(this);
    }

    static void DeploymentTests(Variant v)
    {
        var plan=v.Match;
        foreach(bool moved in new[]{true,false})
        foreach(bool nativeSeven in new[]{true,false})
        {
            ActionStub.Emitted.Clear();
            var sim=new Sim();
            var deploy=new Deployment(v);
            var anchor=moved ? plan.Map.Home : plan.Fourth.Start;
            int seq=0;
            ActionStub Spawn(int seat,string name,Pt where)
            {
                var cmd=new ActionStub(++seq,name,(SlotId)seat,where);
                deploy.Capture(cmd);
                return cmd;
            }
            for (int i=1;i<=6;i++)
            {
                bool fourth=i==plan.Fourth.Id;
                var at=fourth ? anchor : plan.Seats[i-1].Start;
                var cmd=Spawn(i,"bdg_nec_hq_s1",at);
                Check(cmd._position==(fourth ? plan.Map.Home : at),"HQ relocation");
            }
            if(nativeSeven) Spawn(7,"bdg_nec_hq_s1",plan.Fourth.Start);
            Check(!deploy.TryFinish(sim),"do not deploy half a base");
            Spawn(plan.Fourth.Id,"bdg_com_requisition_s1",anchor);
            for(int i=1;i<=6;i++)
            {
                var at=i==plan.Fourth.Id ? anchor : plan.Seats[i-1].Start;
                Spawn(i,"bdg_nec_start_a",at+new Pt(10,12));
                Spawn(i,"bdg_nec_start_b",at-new Pt(10,12));
            }
            Check(deploy.TryFinish(sim) && deploy.TryFinish(sim),"deploy once");
            var emitted=ActionStub.Emitted;
            Check(emitted.Count==(nativeSeven ? 3:6) && emitted.All(x=>x._legalizePosition),"full placement, no duplicate or neutral objects");
            foreach(var group in emitted.GroupBy(x=>(int)x._battleSlotId))
            {
                var at=group.Key==7 ? plan.Fourth.Start : plan.Map.Away;
                Check(group.First()._position==at && group.Count()==3,"AI anchor");
                Check(group.Last()._position==at-new Pt(10,12),"relative layout");
            }
        }
        var unexpected=new Deployment(v);
        Reject(()=>unexpected.Capture(new ActionStub(500,"bdg_nec_hq_s1",(SlotId)plan.Fourth.Id,new Pt(9000,9000))));
        MixedDeployment(v,false);
        MixedDeployment(v,true);
        Console.WriteLine("Staged HQ deployment, mixed factions and no-duplicate tests passed");
    }

    static void MixedDeployment(Variant v,bool mechanicus)
    {
        var p=v.Match;
        var ork=p.Donors[0];
        var other=p.Donors[1];
        var plan=Plan.Make(p.Seats.Take(6).Select(s=>
            s.Id==p.Fourth.Id ? p.Fourth :
            s.Id==ork.Id ? s with {Faction="Ork"} :
            s.Id==other.Id ? s with {Faction=mechanicus ? "AdeptusMechanicus" : "SpaceMarine"} : s),true);
        var deploy=new Deployment(plan,v.Id);
        var sim=new Sim();
        ActionStub.Emitted.Clear();
        int seq=0;
        ActionStub Spawn(Seat s,string name,Pt offset,float dir=0)
        {
            var cmd=new ActionStub(++seq,name,(SlotId)s.Id,s.Start+offset,dir);
            deploy.Capture(cmd);
            return cmd;
        }
        var humanOffset=new Pt(13,4);
        foreach(var s in plan.Seats.Take(6).Where(s=>!s.Bot))
        {
            var origin=s.Id==p.Fourth.Id ? p.Fourth : s;
            Spawn(origin,"bdg_nec_hq_s1",default);
            var defense=Spawn(origin,"bdg_nec_start_a",humanOffset);
            Spawn(origin,"bdg_nec_start_b",default(Pt)-humanOffset);
            if(origin.Id==p.Fourth.Id)
                Check(defense._position==plan.Map.Home-humanOffset,"fourth human defenses mirrored");
        }
        string prefix=mechanicus ? "bdg_adm_" : "bdg_spm_";
        Spawn(ork,"bdg_ork_hq_s1",default,7);
        Spawn(other,prefix+"hq_s1",default,8);
        var banner=Spawn(ork,"bdg_ork_banner_s1",new Pt(-3,10),17);
        deploy.Capture(banner);
        Spawn(other,prefix+"start_a",new Pt(15,-2),18);
        Spawn(ork,"bdg_ork_mekgun_megakannon_s1",new Pt(5,11),27);
        Spawn(other,prefix+"start_b",new Pt(-5,-7),28);
        Check(!deploy.TryFinish(sim) && ActionStub.Emitted.Count==0,"wait for second Ork banner");
        Spawn(ork,"bdg_ork_banner_s1",new Pt(4,-10),37);
        if(mechanicus)
        {
            Check(!deploy.TryFinish(sim),"allow time for unknown starting group");
            Spawn(other,prefix+"extra",new Pt(6,3),38);
            Check(!deploy.TryFinish(sim),"new building resets quiet tick");
        }
        Check(deploy.TryFinish(sim) && deploy.TryFinish(sim),"mixed packages deploy once");
        var a=ActionStub.Emitted.Where(x=>(int)x._battleSlotId==7).ToArray();
        var b=ActionStub.Emitted.Where(x=>(int)x._battleSlotId==8).ToArray();
        Check(a.Length==4 && a.All(x=>x._identifier.StartsWith("bdg_ork_")) &&
              a[1]._position==p.Fourth.Start+new Pt(-3,10) && a[1]._direction==17 &&
              a[3]._direction==37,"seat 7 retains first AI's own base and orientation");
        Check(b.Length==(mechanicus ? 4 : 3) && b.All(x=>x._identifier.StartsWith(prefix)) &&
              b[2]._position==p.Map.Away+new Pt(-5,-7) && b[2]._direction==28,
              "seat 8 retains second AI's own base and orientation");
        a[1]._direction=0;
        Check(banner._direction==17 && banner._position==ork.Start+new Pt(-3,10) &&
              !banner._legalizePosition && ActionStub.Emitted.Select(x=>x._entityId).Distinct().Count()==a.Length+b.Length,
              "copies own independent entities and leave source intact");
    }
}
