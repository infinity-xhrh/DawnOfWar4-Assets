using KingArt.BattleLib.Control;
using KingArt.BattleLib.Control.Commands;
using KingArt.BattleLib.Control.Executors;
using KingArt.BattleLib.Messages.Public;
using KingArt.BattleLib.Factions;
using KingArt.BattleLib.Config.OperatorConfigs;
using Squad=KingArt.BattleLib.Entities.Unit;
using V=Vectrics.Vector2D;
namespace WraithKnight;

// Local controls only issue requests. The simulation accepts the native executor's
// sender and the entity in the battle, never the sender's projected UI state.
internal static class Orders {
    internal readonly record struct Request(int Actor,int Side,int Action,V Point,float? Angle);
    static readonly Queue<Request> pending=new();
    static readonly OrderRules.Receipts receipts=new();
    static uint serial;

    internal static void Send(int actor,int side,int action,Vector3 target){
        if(!Factory.Active || actor<=0 || action is <1 or >5 || !OrderRules.ValidPoint(target.x,target.z))return;
        var game=ServiceLocator.GetService<Game>();
        if(game==null || !game.IsBattleRunning || side!=(int)game.LocalPlayerBattleSlotId)return;
        Battle.Instance.RequestTriggerNotificationReceived(IngameNotificationType.ContentReveal,actor,
            new V(target.x,-target.z),OrderRules.Encode(action,++serial));
    }
    internal static void Clear(){
        serial=0;pending.Clear();receipts.Clear();
    }
    internal static bool Take(out Request request)=>pending.TryDequeue(out request);

    static bool Authorized(int op,int actor,out int side){
        side=-1;
        if(op<0 || actor<=0)return false;
        var player=Battle.BattleParticipantSystem.GetOperator(op);
        var slot=player?.AssignedSlot;
        var cfg=player?.OperatorConfig;
        if(slot==null || cfg==null || player.Id!=op || cfg.Id!=op || cfg.BattleSlotId!=slot.Id)return false;
        // Native solitary skirmishes can assign the sender an AIOperatorConfig.
        // Never consult the local player or the camera here. Private sessions
        // require a human sender, and both paths require current registration.
        if(cfg.TryCast<HumanOperatorConfig>()==null &&
           (Factory.Network || cfg.TryCast<AIOperatorConfig>()==null))return false;
        var occupants=slot.RegisteredOperators;
        if(occupants==null)return false;
        bool registered=false;
        for(int i=0;i<occupants.Count;++i)if(occupants[i]?.Id==op){registered=true;break;}
        if(!registered || !Battle.UnitSystem.TryGetUnit(actor,out Squad u) || u==null)return false;
        side=(int)slot.Id;
        return OrderRules.Owner(registered,side,(int)u.BattleSlotId,
            !u.IsMarkedForDelayedDeath && Battle.CombatSystem.GetDamageModel(u.DamageModelId).CurrentHealth>0,
            u.Identifier==UnitKey);
    }
    [HarmonyPatch(typeof(TriggerNotificationReceivedCommandExecutor),"Execute")]
    static class Notification {
        static void Postfix(TriggerNotificationReceivedCommand __0){
            if(!Factory.Active || __0==null || __0.Type!=IngameNotificationType.ContentReveal ||
               !OrderRules.Decode(__0.Identifier,out int action,out uint nonce))return;
            var p=__0.Position;int actor=__0.EntityId;
            if(!OrderRules.ValidPoint(p.X,p.Y) || !Authorized(__0.OperatorId,actor,out int side) ||
               !receipts.Accept(side,actor,nonce))return;
            pending.Enqueue(new(actor,side,action,p,null));
            Info($"WK receipt slot={side} id={actor} command={__0.Identifier}");
        }
    }

    // Only our reserved knight is delayed. Other factions, reserve cards and
    // normal deployment validation stay with the game's original executor.
    [HarmonyPatch(typeof(DeployReservistCommandExecutor),"Execute")]
    static class Card {
        static bool Prefix(DeployReservistCommand __0){
            if(!Factory.Active || __0==null || !Webway.AnyAboard)return true;
            var rs=Battle.ReserveSystem;
            var did=__0.DeployableReservistId;
            if(!rs.TryGetDeployableReservistModel(did,out var r) || r==null || !Webway.Busy(r.UnitEntityId))return true;
            int actor=r.UnitEntityId;var p=__0.Position;var a=__0.RotationRadians;
            if(!Authorized(__0.OperatorId,actor,out int side) || side!=(int)r.BattleSlotId ||
               !rs.IsUnitInReserve(actor) || rs.GetDeployableForUnitEntityId(actor)!=did ||
               !r.ReadyToDeploy || r.DeploymentTriggered || !OrderRules.ValidPoint(p.X,p.Y) ||
               !float.IsFinite(a) || MathF.Abs(a)>1000)return false;
            pending.Enqueue(new(actor,side,OrderRules.Return,p,a));
            Info($"WK card receipt slot={side} id={actor} radians={a}");
            return false;
        }
    }
}
