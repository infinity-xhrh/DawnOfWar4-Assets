using System.Numerics;
using System.Runtime.InteropServices;
namespace UnitFoundry;

// Same seven packed floats as the sampled WZM1 clip. Blend in managed memory;
// only the final pose of a changing joint crosses the Unity boundary.
[StructLayout(LayoutKind.Sequential,Pack=4)]
internal readonly record struct LocalPose(Vector3 Point,Quaternion Turn)
{
    internal LocalPose Mix(LocalPose b,float t)
    {
        if(t<=0)return this;
        if(t>=1)return b;
        return new(Vector3.Lerp(Point,b.Point,t),Quaternion.Slerp(Turn,b.Turn,t));
    }
    // Compare with the last pose actually applied, not the last sample, so
    // sub-threshold motion accumulates and cannot drift over a long idle.
    internal bool Unchanged(in LocalPose b)
    {
        if(Vector3.DistanceSquared(Point,b.Point)>1e-12f)return false;
        var d=Turn-b.Turn;
        return d.LengthSquared()<=1e-12f;
    }
}
