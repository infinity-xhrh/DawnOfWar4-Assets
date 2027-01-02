namespace GreatUncleanOne;
public static class C30Visuals {
    public static bool Loaded(string id)=>Factory.Active && Factory.Ours(id) && Garage.Art.Ready;
}
