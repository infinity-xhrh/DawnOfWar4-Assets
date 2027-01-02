namespace NurgleReserve;
public static class C30Visuals {
    public static bool Loaded(string id)=>Plugin.C30 && Plugin.Active && Theatre.Ours(id) is {} p && Theatre.Get(p.Key)!=null;
    public static UnityEngine.Sprite Card(string id)=>Plugin.C30 && Roster.Find(id) is {} p && Theatre.Get(p.Key) is {} a ? a.Cards[1] : null;
}
