namespace PlagueMarines;
public static class C30Visuals {
    public static bool Loaded(string id)=>Factory.Active && (id=="md_c30_plaguemarines_bolter" || id=="md_c30_plaguemarines_launcher") && Garage.Art.Ready;
}
