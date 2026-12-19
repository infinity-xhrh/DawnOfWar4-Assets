using System;
using System.Linq;

namespace FourFront;

internal static class MapTests
{
    private static void Check(bool ok, string reason)
    {
        if (!ok) throw new Exception("Map test failed: " + reason);
    }

    private static void Reject(Pt[] a, Pt[] b)
    {
        try { Layout.Build(a, b); }
        catch (InvalidOperationException) { return; }
        throw new Exception("Map test accepted invalid starts.");
    }

    private static Layout Verify(Pt[] a, Pt[] b)
    {
        Layout layout = Layout.Build(a, b);
        Check((layout.Home + layout.Away).Distance(layout.Center * 2f) < 0.001f, "symmetry");
        Check(layout.Home.Distance(layout.Away) >= 44, "new pair too close");
        foreach (Pt p in a.Concat(b))
            Check(layout.Home.Distance(p) >= 44 && layout.Away.Distance(p) >= 44, "old start too close");
        Check(Layout.Build(new[] { a[2], a[0], a[1] }, b.Reverse().ToArray()) == layout, "order");
        Check(Layout.Build(b, a) == new Layout(layout.Away, layout.Home, layout.Center), "team swap");
        return layout;
    }

    public static void Run()
    {
        Pt[] a = { new(40, -180), new(40, 0), new(40, 180) };
        Pt[] b = { new(640, 180), new(640, 0), new(640, -180) };
        Layout line = Verify(a, b);
        Check(line.Center == new Pt(340, 0) && line.Home.X == 40 && line.Away.X == 640, "rows");
        Check(Math.Abs(line.Home.Y) == 90, "maximize clearance along row");
        Check(a[0].Y == -180 && b[0].Y == 180, "input mutation");

        Pt[] shaped = { new(-240, -190), new(-300, 0), new(-240, 190) };
        Pt[] other = { new(230, 185), new(305, 5), new(245, -190) };
        Layout triangle = Verify(shaped, other);
        Check(triangle.Home.X >= -300 && triangle.Home.X <= -240 &&
              triangle.Away.X >= 230 && triangle.Away.X <= 305, "spawn strip");
        Pt Transform(Pt p) => new(275f + 0.8f * p.X - 0.6f * p.Y, -152f + 0.6f * p.X + 0.8f * p.Y);
        Verify(shaped.Select(Transform).ToArray(), other.Select(Transform).ToArray());

        Pt[] edge = { new(-100, -88), new(-100, 0), new(-100, 88) };
        Verify(edge, edge.Select(p => -p).ToArray());
        Pt[] tight = { new(-100, -87), new(-100, 0), new(-100, 87) };
        Reject(tight, tight.Select(p => -p).ToArray());
        Reject(Array.Empty<Pt>(), b);
        Reject(new[] { a[0], a[0], a[2] }, b);
        Reject(new[] { a[0], b[1], a[2] }, b);
        Reject(new[] { new Pt(float.NaN, 0), a[1], a[2] }, b);
        Reject(a, new[] { new Pt(0, float.PositiveInfinity), b[1], b[2] });
        Reject(new[] { a[0], b[1], a[2] }, new[] { b[0], a[1], b[2] });
        Pt[] axisOnly = { new(-150, 0), new(-250, 0), new(-350, 0) };
        Reject(axisOnly, axisOnly.Select(p => -p).ToArray());
    }
}
