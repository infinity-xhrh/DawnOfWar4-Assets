using System.Collections;
using System.Reflection;
using V=Vectrics.Vector2D;
namespace UnitFoundry;

// The stable Mad Dread module owns all vehicle casualties. Use its authoritative
// simulation map, never a mesh or the marker snapshot, to claim a wreck.
internal static class Salvage
{
    static IDictionary sites;
    static FieldInfo snapshot;
    static Type siteType;
    static PropertyInfo point,expiry,identifier;
    internal static void Bind()
    {
        const BindingFlags flags=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
        var t=AppDomain.CurrentDomain.GetAssemblies().Single(a=>a.GetName().Name=="MadDread").GetType("MadDread.Simulation",true);
        sites=t.GetField("scrap",flags)?.GetValue(null) as IDictionary;
        snapshot=t.GetField("SalvageSites",flags);
        siteType=snapshot?.FieldType.GetElementType();
        identifier=siteType?.GetProperty("Id");
        point=siteType?.GetProperty("Point");
        expiry=siteType?.GetProperty("Until");
        if(sites==null||snapshot==null||siteType==null||identifier?.PropertyType!=typeof(int)||point?.PropertyType!=typeof(V)||expiry?.PropertyType!=typeof(int)
           ||sites.GetType()!=typeof(SortedDictionary<,>).MakeGenericType(typeof(int),siteType))
            throw new InvalidDataException("Morkanaut requires the matching Mad Dread salvage registry.");
    }
    internal static IEnumerable<(int Id,V Position)> Markers()
    {
        // Mad Dread publishes an immutable array for the display thread. Keep the
        // snapshot for this traversal only, including through scene transitions.
        if(snapshot?.GetValue(null) is not Array markers)yield break;
        foreach(var item in markers)yield return ((int)identifier.GetValue(item),(V)point.GetValue(item));
    }
    internal static bool Collect(int t,V source,V target)
    {
        int id=-1;
        float best=25;
        foreach(DictionaryEntry e in sites)
        {
            if((int)expiry.GetValue(e.Value)<=t)continue;
            V p=(V)point.GetValue(e.Value);
            float d=Skills.Sq(p,target);
            if(!Rules.Closer((int)e.Key,d,id,best)||Skills.Sq(p,source)>Rules.LootRange*Rules.LootRange)continue;
            id=(int)e.Key;best=d;
        }
        if(id<0)return false;
        sites.Remove(id);
        var copy=Array.CreateInstance(siteType,sites.Count);
        int i=0;
        foreach(var site in sites.Values)copy.SetValue(site,i++);
        snapshot.SetValue(null,copy);
        return true;
    }
}
