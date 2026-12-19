using System;
using System.Collections.Generic;
using System.Linq;
using static FourFront.Api;

namespace FourFront;

internal static class Templates
{
    // A template can span the whole battlefield. Only change the operator's own
    // opening and the unoccupied plots belonging to that base.
    internal static bool Relocate(object op,object? originalTemplate,object fromId,object toId,
                                  Pt origin,Pt destination,bool rotate,Action<string>? trace)
    {
        if(originalTemplate==null) return false;
        try
        {
            int from=Convert.ToInt32(fromId), to=Convert.ToInt32(toId);
            var plots=Get(originalTemplate,"Plots");
            var rows=Items(plots,8192).Select(p=>{
                var starts=Maybe(p,"StartingStructures");
                return new { Plot=p, At=Point(Get(p,"Position")), Starts=starts,
                             Entries=starts==null ? Array.Empty<object>() : Items(starts,512) };
            }).ToArray();
            bool Mine(object entry)=>Int(entry,"BattleSlotId")==from;
            var own=rows.Where(r=>r.Entries.Any(Mine)).ToArray();
            if(own.Length==0 || (from!=to && rows.Any(r=>r.Entries.Any(e=>Int(e,"BattleSlotId")==to))))
            {
                trace?.Invoke($"Template {from}->{to} skipped, {rows.Length} plots, {own.Length} matching");
                return false;
            }
            var other=rows.Where(r=>r.Entries.Length>0 && !r.Entries.Any(Mine)).ToArray();
            var copy=Create(originalTemplate.GetType(),Maybe(originalTemplate,"Identifier"),
                            Maybe(originalTemplate,"BattlefieldIdentifier"));
            Set(copy,"Version",Maybe(originalTemplate,"Version"));
            var result=new List<object>();
            int nextId=rows.Max(r=>Int(r.Plot,"Id"));
            int shifted=0;
            // Different wrappers expose angle units via the computed Direction.
            // Probe the clone only, never a live shared plot.
            float? turn=rotate ? null : 0f;
            object Move(object v)=>Vector(v,destination+(rotate ? origin-Point(v) : Point(v)-origin));
            foreach(var r in rows)
            {
                bool mine=r.Entries.Any(Mine);
                bool shared=mine && r.Entries.Any(e=>!Mine(e));
                bool nearby=r.Entries.Length==0 && r.At.Distance(origin)<44 &&
                    other.All(o=>o.At.Distance(r.At)>r.At.Distance(origin));
                void Append(bool move,bool split)
                {
                    var plot=r.Plot;
                    var id=checked((short)(split ? ++nextId : Int(plot,"Id")));
                    var p=Create(plot.GetType(),id);
                    Set(p,"Identifier",split ? Text(plot,"Identifier")+"_"+to : Maybe(plot,"Identifier"));
                    var pos=Get(plot,"Position");
                    Set(p,"Position",move ? Move(pos) : pos);
                    float angle=Convert.ToSingle(Get(plot,"Rotation"));
                    if(move && turn==null)
                    {
                        Set(p,"Rotation",angle+MathF.PI);
                        turn=Point(Get(p,"Direction")).Distance(-Point(Get(plot,"Direction")))<0.01f
                            ? MathF.PI : 180f;
                    }
                    float delta=move ? turn.GetValueOrDefault() : 0f;
                    Set(p,"Rotation",angle+delta);
                    if(r.Starts!=null)
                    {
                        var entries=r.Entries.Where(e=>!shared || Mine(e)==move).Select(e=>
                            Create(e.GetType(),move && Mine(e) ? toId : Get(e,"BattleSlotId"),
                                   Get(e,"StructureIdentifier")));
                        Set(p,"StartingStructures",ListLike(r.Starts,entries));
                    }
                    // Cached build positions are in world coordinates too.
                    var legal=Maybe(plot,"StructureLegalResults");
                    if(legal!=null)
                    {
                        var cells=Items(legal,4096).Select(c=>!move ? c :
                            Create(c.GetType(),Get(c,"StructureIdentifier"),Get(c,"IsLegal"),Get(c,"IsInsidePlot"),
                                   Move(Get(c,"Position")),Convert.ToSingle(Get(c,"Rotation"))+delta));
                        Set(p,"StructureLegalResults",ListLike(legal,cells));
                    }
                    result.Add(p);
                    if(move) shifted++;
                }
                if(shared) Append(false,false);
                Append(mine || nearby,shared);
            }
            Set(copy,"Plots",ListLike(plots,result));
            trace?.Invoke($"Template {from}->{to} moved {shifted}/{rows.Length} plots, starts={own.Length}, rotation={turn}");
            Set(op,"BaseTemplate",copy);
            return true;
        }
        catch(Exception error)
        {
            trace?.Invoke($"Template {fromId}->{toId} skipped: {error.GetBaseException().Message}");
            return false;
        }
    }
}
