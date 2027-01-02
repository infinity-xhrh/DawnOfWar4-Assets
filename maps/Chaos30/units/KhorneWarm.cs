using UnityEngine;
namespace KhorneUnits;

// Only the rendering thread touches this pool. A shell has never been attached
// to a unit. It owns no movement, target, combat, voice or lifetime state.
// Warm one per idle frame and retain at most one squad per infantry type.
internal static class ReadyBlades
{
    internal sealed class Shell
    {
        internal readonly Transform Body;
        internal readonly SkinnedMeshRenderer Skin;
        internal readonly Transform[] Bones;
        internal readonly int Generation;
        internal Shell(Garage kit)
        {
            Generation=kit.Generation;
            Body=U.Instantiate(kit.Prototype).transform;
            try
            {
                Skin=Body.GetComponent<SkinnedMeshRenderer>();
                var joints=Skin.bones;
                if(Skin.rootBone!=Body||joints.Length!=kit.Rig.Names.Length||joints[0].parent!=Body)
                    throw new InvalidDataException("Shared or incomplete armature");
                Bones=new Transform[joints.Length];
                for(int i=0;i<Bones.Length;i++)
                {
                    Bones[i]=joints[i];
                    if(Bones[i]==null)throw new InvalidDataException("Missing joint");
                }
            }
            catch { Release();throw; }
        }
        internal void Release(){if(Body!=null)U.Destroy(Body.gameObject);}
        internal bool Valid(Garage kit)=>Generation==kit.Generation&&Body!=null&&Skin!=null;
    }
    static readonly Stack<Shell>[] pool={new(),new(),new()};
    static readonly bool[] failed=new bool[3];
    static int cursor;
    internal static bool Active;
    internal static void Invalidate(Kind kind)
    {
        var q=pool[kind.Index];
        while(q.Count>0)q.Pop().Release();
    }
    internal static void Clear()
    {
        Active=false;cursor=0;
        foreach(var k in Roster.All)Invalidate(k);
        Array.Clear(failed);
    }
    internal static bool Available(Kind kind)
    {
        if(!Active||kind.Giant)return false;
        var kit=Garage.For(kind);
        if(!kit.Ready||kit.Failed)return false;
        var q=pool[kind.Index];
        while(q.Count>0&&!q.Peek().Valid(kit))q.Pop().Release();
        return q.Count!=0;
    }
    internal static Shell Take(Kind kind)=>Available(kind)?pool[kind.Index].Pop():new Shell(Garage.For(kind));
    internal static void Step()
    {
        if(!Active||!Factory.Active)return;
        for(int n=0;n<2;n++)
        {
            int at=1+cursor;cursor^=1;
            var k=Roster.All[at];
            var kit=Garage.For(k);
            if(failed[at]||!kit.Ready||kit.Failed||pool[at].Count>=k.Members)continue;
            try { pool[at].Push(new Shell(kit)); }
            catch(Exception ex)
            {
                failed[at]=true;Invalidate(k);
                Msg.LogWarning("C30 standby rig unavailable "+k.Art+" "+ex.Message);
            }
            return;
        }
    }
}

internal static partial class Fleet
{
    // A busy frame can exceed the short startup grace period. Only a valid
    // queued ticket for the same body and member may prolong that lease.
    internal static bool Fitting(IntPtr puppet,int member,string id,IntPtr root)
    {
        if(!ReadyBlades.Active||!Factory.Active||failed||!waiting.TryGetValue(puppet,out var t)
           ||t.Entity!=member||t.Kind.Giant||t.Kind.Body!=id)return false;
        var kit=Garage.For(t.Kind);
        if(!kit.Ready||kit.Failed)return false;
        var r=t.Root;
        return r!=null&&r.Pointer==root&&r.gameObject.activeInHierarchy&&t.Visible;
    }
}
