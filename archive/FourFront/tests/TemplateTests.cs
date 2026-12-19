using System;
using System.Collections.Generic;
using System.Linq;

namespace FourFront;

internal static class TemplateTests
{
    enum Slot { Native=4, Other=5, Added=7 }
    sealed record Start(Slot BattleSlotId,string StructureIdentifier);
    sealed record Cell(string StructureIdentifier,bool IsLegal,bool IsInsidePlot,Pt Position,float Rotation);
    sealed class Plot
    {
        public Plot(short id) { Id=id; }
        public short Id {get;}
        public string Identifier {get;set;}="p";
        public Pt Position {get;set;}
        public float Rotation {get;set;}
        public Pt Direction=>new(MathF.Cos(Rotation),MathF.Sin(Rotation));
        public List<Start> StartingStructures {get;set;}=new();
        public List<Cell> StructureLegalResults {get;set;}=new();
    }
    sealed record Template(string Identifier,string BattlefieldIdentifier)
    {
        public int Version {get;set;}=42;
        public List<Plot> Plots {get;set;}=new();
    }
    sealed class Operator { public Template? BaseTemplate {get;set;} }

    internal static void Run()
    {
        var old=new Template("template","map");
        var src=new Pt(20,30);
        var dst=new Pt(95,85);
        var offset=new Pt(-3,6);
        old.Plots.Add(new Plot(1){Position=src,StartingStructures={new(Slot.Native,"hq")}});
        old.Plots.Add(new Plot(2){Position=src+offset,Rotation=.2f,
            StartingStructures={new(Slot.Native,"gun"),new(Slot.Other,"gun")},
            StructureLegalResults={new("gun",true,true,src+offset,.2f)}});
        old.Plots.Add(new Plot(3){Position=src-offset});
        old.Plots.Add(new Plot(4){Position=src+new Pt(80,0),StartingStructures={new(Slot.Other,"hq")}});
        foreach(bool rotate in new[]{false,true})
        {
            var op=new Operator{BaseTemplate=old};
            Slot target=rotate ? Slot.Native : Slot.Added;
            if(Templates.Relocate(op,null,Slot.Native,target,src,dst,rotate,null) ||
               Templates.Relocate(op,old,Slot.Added,target,src,dst,rotate,null) || op.BaseTemplate!=old)
                throw new Exception("Template fallback modified operator");
            if(!Templates.Relocate(op,old,Slot.Native,target,src,dst,rotate,Console.WriteLine))
                throw new Exception("Template relocation failed");
            var plots=op.BaseTemplate!.Plots;
            var gun=plots.Single(p=>p.StartingStructures.Contains(new Start(target,"gun")));
            Pt delta=rotate ? -offset : offset;
            if(plots.Count!=5 || plots.Select(p=>p.Id).Distinct().Count()!=5 ||
               plots.Single(p=>p.Id==1).Position!=dst || gun.Position!=dst+delta ||
               gun.StructureLegalResults.Single().Position!=dst+delta ||
               gun.Rotation!=.2f+(rotate ? MathF.PI : 0) ||
               plots.Single(p=>p.Id==3).Position!=dst-delta ||
               plots.Single(p=>p.Id==2).StartingStructures.Single().BattleSlotId!=Slot.Other ||
               plots.Single(p=>p.Id==4).Position!=old.Plots[3].Position ||
               old.Plots[1].StartingStructures.Count!=2 || old.Plots[0].Position!=src)
                throw new Exception("Inconsistent template copy");
        }
    }
}
