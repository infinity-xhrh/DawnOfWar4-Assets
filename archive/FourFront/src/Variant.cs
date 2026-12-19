using System;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using static FourFront.Api;
using static FourFront.Plan;

namespace FourFront;

// Prepare replacement collections before committing any change. Only the battle
// uses them. The original roster and lobby configuration are never edited.
internal sealed class Variant
{
    readonly List<(object Owner,string Key,object Before,object After)> edits = new();
    int applied;
    internal readonly Plan Match;
    internal readonly object IdTypeSample;
    internal object Id(int id) => EnumLike(IdTypeSample,id);

    static object CopySlot(object original)
    {
        var slot=Copy(original,Create(original.GetType()),"BattleSlotId","ChosenFaction","ChosenTeam",
            "ChosenHeroIdentifiers","NoHeroFallback","ChosenDamageModifierLevel","AIType","AIDifficulty",
            "SetSchemeIdentifier","ModelVariantScheme","SubFactionOverride","SubFactionDefinitions");
        var mods=Get(original,"ScenarioModifiersConfig");
        Set(slot,"ScenarioModifiersConfig",Create(mods.GetType(),mods));
        return slot;
    }
    static Dictionary<int,object> Playable(object configs) =>
        Items(Call(configs,"GetPlayableBattleSlotConfigs")).ToDictionary(c=>Int(c,"BattleSlotId"));
    static bool Separate(object a,object b) => !ReferenceEquals(a,b) && !Equals(Get(a,"Pointer"),Get(b,"Pointer"));
    // The game's generic operator list returns base-class wrappers. The type on
    // the slot is a difficulty preset, even for humans on build 7087.
    [DllImport("GameAssembly")]
    static extern IntPtr il2cpp_object_get_class(IntPtr instance);
    [DllImport("GameAssembly")]
    static extern IntPtr il2cpp_class_get_name(IntPtr klass);
    static bool IsBot(object op,Type ai)
    {
        if(ai.IsInstanceOfType(op)) return true;
        if(op.GetType().FullName!="KingArt.BattleLib.Config.OperatorConfig") return false;
        var ptr=(IntPtr)Get(op,"Pointer");
        Require(ptr!=IntPtr.Zero,"未能确认控制者身份");
        var name=Marshal.PtrToStringUTF8(il2cpp_class_get_name(il2cpp_object_get_class(ptr)));
        Require(name is "HumanOperatorConfig" or "AIOperatorConfig","未知控制者类型 "+name);
        return name=="AIOperatorConfig";
    }
    internal Variant(object scenario,object setup,bool online,Type aiOperator,Action<string>? trace=null,bool twin=false)
    {
        var original=Get(scenario,"BattleSlotsConfig");
        var source=Playable(original);
        var slots=Get(setup,"Slots");
        var all=Items(slots);
        var choices=all.Where(x=>source.ContainsKey(Int(x,"BattleSlotId"))).ToDictionary(x=>Int(x,"BattleSlotId"));
        Require(source.Count==6 && choices.Count==6 && all.All(x=>Int(x,"BattleSlotId") is not (7 or 8)),
                "场景不是原生六席或新增位置已被占用");
        var operators=Get(setup,"OperatorsConfig");
        var roster=Get(operators,"Operators");
        var ops=Items(roster);
        trace?.Invoke("Slots "+string.Join(", ",all.Select(c=>Int(c,"BattleSlotId")))+" operators "+
            string.Join(", ",ops.Select(o=>o.GetType().Name+" "+Int(o,"Id")+"->"+Int(o,"BattleSlotId"))));
        Require(ops.Length==6 && ops.Select(o=>Int(o,"Id")).Distinct().Count()==6,
                "控制者数量不符或 ID 重复");
        var byId=ops.ToDictionary(o=>Int(o,"BattleSlotId"));
        Require(source.Keys.All(byId.ContainsKey),"有席位未分配控制者");
        IdTypeSample=Get(all[0],"BattleSlotId");
        Match=Make(choices.Select(pair=>{
            var (i,c)=pair;
            string ai=Text(c,"AIType");
            bool bot=IsBot(byId[i],aiOperator);
            trace?.Invoke($"Seat {i} team={Text(c,"ChosenTeam")} bot={bot} difficulty={Text(c,"AIDifficulty")} faction={Text(c,"ChosenFaction")} start={Point(Get(source[i],"CameraStartPosition"))}");
            Require(!bot || ai=="Skirmish","只允许标准遭遇战 AI");
            return new Seat(i,Int(c,"ChosenTeam"),bot,Text(c,"ChosenFaction"),
                            Text(c,"AIDifficulty"),Settings(c),Point(Get(source[i],"CameraStartPosition")));
        }),online,twin);

        var configs=Call(original,"GetCopy");
        trace?.Invoke($"New starts home={Match.Map.Home} away={Match.Map.Away}");
        var working=Playable(configs);
        Require(Separate(configs,original) && working.Count==6 &&
                working.All(p=>Separate(p.Value,source[p.Key])), "游戏没有提供独立的出生配置副本");
        int mover=Match.Fourth.Id;
        var moved=CopySlot(choices[mover]);
        var updated=all.Select(x=>Int(x,"BattleSlotId")==mover ? moved : x).ToList();
        var added=ops.ToList();
        var friendly=EnumLike(Get(moved,"ChosenTeam"),Match.HomeTeam);
        Set(moved,"ChosenTeam",friendly);
        Set(working[mover],"ChosenTeam",friendly);
        Set(working[mover],"CameraStartPosition",Vector(Get(source[mover],"CameraStartPosition"),Match.Map.Home));
        // Retain the five unchanged stock cameras. AI 7 inherits the vacated base.

        int nextOp=ops.Max(o=>Int(o,"Id"));
        var oldTemplate=Maybe(byId[mover],"BaseTemplate");
        var holder=Create(aiOperator);
        if(!twin && oldTemplate!=null && Templates.Relocate(holder,oldTemplate,Id(mover),Id(mover),
                Match.Fourth.Start,Match.Map.Home,true,trace))
            edits.Add((byId[mover],"BaseTemplate",oldTemplate,Get(holder,"BaseTemplate")));
        for(int i=0;i<2;i++)
        {
            int donor=Match.Donors[i].Id, n=7+i;
            var cfg=Playable(Call(original,"GetCopy"))[donor];
            Require(Separate(cfg,source[donor]),"额外基地配置不是独立副本");
            var choice=CopySlot(choices[donor]);
            var op=Create(aiOperator);
            var destination=Match.Seats.Single(s=>s.Id==n);
            var id=Id(n);
            Set(cfg,"BattleSlotId",id);
            Set(cfg,"AssignedPlayerId",checked(++nextOp));
            Set(cfg,"ChosenTeam",Get(choice,"ChosenTeam"));
            Set(cfg,"ChosenFaction",Get(choice,"ChosenFaction"));
            Set(cfg,"CameraStartPosition",Vector(Get(cfg,"CameraStartPosition"),destination.Start));
            Set(cfg,"DisplayName","AI "+n);
            var tint=Get(cfg,"Color").GetType();
            Set(cfg,"Color",i==0 ? Create(tint,1f,.52f,.08f,1f) : Create(tint,.73f,.35f,1f,1f));
            Set(choice,"BattleSlotId",id);
            Set(op,"Id",nextOp);
            Set(op,"PlayerName","AI "+n);
            Set(op,"BattleSlotId",id);
            Set(op,"AIType",Get(choice,"AIType"));
            Set(op,"AIDifficulty",Get(choice,"AIDifficulty"));
            // Some scenarios have a global plot template, filtered by battle slot.
            // Initialization below handles only structures the game did not supply.
            var template=Maybe(byId[donor],"BaseTemplate");
            if(twin || !Templates.Relocate(op,template,Id(donor),id,Match.Donors[i].Start,destination.Start,false,trace))
                Set(op,"BaseTemplate",template);
            Call(configs,"AddBattleSlotConfig",cfg);
            added.Add(op);
            updated.Add(choice);
        }
        Require(Playable(configs).Count==8 && added.Count==8,"新增席位注册失败");
        var finalSlots=ListLike(slots,updated);
        var finalRoster=ListLike(roster,added);
        Require(Int(finalRoster,"Count")==8 && Int(finalSlots,"Count")==all.Length+2,"八席列表校验失败");
        edits.Add((scenario,"BattleSlotsConfig",original,configs));
        edits.Add((setup,"Slots",slots,finalSlots));
        edits.Add((operators,"Operators",roster,finalRoster));
    }

    internal void Commit()
    {
        Require(applied==0,"不能重复应用地图");
        try
        {
            foreach (var change in edits)
            {
                applied++;
                Set(change.Owner,change.Key,change.After);
            }
        }
        catch { Restore(); throw; }
    }

    internal void Restore()
    {
        Exception? failure=null;
        while (applied>0)
        {
            var change=edits[--applied];
            try { Set(change.Owner,change.Key,change.Before); }
            catch (Exception ex) { failure=ex; }
        }
        if(failure!=null) throw failure;
    }
}
