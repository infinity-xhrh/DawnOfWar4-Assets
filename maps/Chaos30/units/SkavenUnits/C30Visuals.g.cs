namespace SkavenUnits;
public static class C30Visuals {
    public static bool Loaded(string id)=>Factory.Active && Roster.ByModel(id) is {} p && Garage.For(p).Ready && !Garage.For(p).Failed;
    public static UnityEngine.Sprite Card(string id)=>Factory.Active && Roster.ByUnit(id) is {} p ? Garage.For(p).Icon : null;
}
