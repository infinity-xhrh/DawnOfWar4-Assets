namespace PlagueMarines;

internal static class PlagueRules
{
    internal const int CloudRadius=8,AuraRadius=6,Heal=150,Damage=80;
    internal const int AuraSeconds=3,MissileSeconds=10;
    internal const float AuraSlow=-.30f,MissileSlow=-.40f;
    internal static bool InRange(float dx,float dy,int radius)=>dx*dx+dy*dy<=radius*radius;
    internal static float Regen(int living)=>.5f*Math.Clamp(living,0,4);
    internal static int Renew(int current,int now,int hz,bool missile)=>Math.Max(current,now+hz*(missile?MissileSeconds:AuraSeconds));
}
