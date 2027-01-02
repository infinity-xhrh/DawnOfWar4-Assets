namespace KhorneUnits;
public static class C30Visuals {
    public static bool Loaded(string id)=>Factory.Active && Roster.ByBody(id) is {} p && Garage.For(p).Ready && !Garage.For(p).Failed;
    public static UnityEngine.Sprite Card(string id)=>Factory.Active && Roster.ByKey(id) is {} p ? Portrait.faces[p.Index] : null;
    public static bool Fitting(IntPtr puppet,int member,string id,IntPtr root)=>Fleet.Fitting(puppet,member,id,root);
}
