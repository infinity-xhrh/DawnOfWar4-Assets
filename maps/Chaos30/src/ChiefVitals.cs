using System;
using System.Threading;
namespace ChaosGuard;

// Single simulation writer, read-only consumers. No Unity API on this side.
internal sealed record ChiefReading(int Id,int Tick,int Health,int Max,bool Alive,bool Pulse);
internal static class ChiefVitals {
    static readonly ChiefReading?[] slots=new ChiefReading?[3];
    internal static int Target(int lane)=>lane==0?200000:lane==1?250000:300000;
    internal static void Reset(){for(int lane=0;lane<3;lane++)Volatile.Write(ref slots[lane],null);}
    internal static ChiefReading? Read(int lane)=>Volatile.Read(ref slots[lane]);
    internal static void Publish(int lane,int id,int tick,int age,bool alive,float hp,float max,bool pulse){
        int goal=Target(lane);
        int capacity=max>0?(int)MathF.Round(max):goal;
        if(age==12){
            DraftPlugin.Info($"C30 vital check lane={lane} id={id} hp={hp:F1}/{max:F1} goal={goal} T={tick}");
            if(!alive||MathF.Abs(max-goal)>.05f)DraftPlugin.Error($"C30 chief maximum differs on lane {lane}");
        }
        // Report only a settled value, retaining the last maximum on death.
        if(age<3&&alive&&capacity!=goal)return;
        int current=alive?Math.Clamp((int)MathF.Ceiling(hp),1,Math.Max(1,capacity)):0;
        var prev=Read(lane);
        if(prev!=null&&prev.Health==current&&prev.Max==capacity&&prev.Id==id&&prev.Pulse==pulse&&prev.Alive==alive)return;
        Volatile.Write(ref slots[lane],new ChiefReading(id,tick,current,capacity,alive,pulse));
    }
}
