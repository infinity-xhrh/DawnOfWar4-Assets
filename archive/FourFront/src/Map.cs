using System;
using System.Linq;

namespace FourFront;

internal readonly record struct Pt(float X, float Y)
{
    public static Pt operator +(Pt a, Pt b) => new(a.X + b.X, a.Y + b.Y);
    public static Pt operator -(Pt a, Pt b) => new(a.X - b.X, a.Y - b.Y);
    public static Pt operator -(Pt a) => new(-a.X, -a.Y);
    public static Pt operator *(Pt a, float k) => new(a.X * k, a.Y * k);
    public static Pt operator *(float k, Pt a) => a * k;
    public float Distance(Pt other)
    {
        double dx = (double)X - other.X, dy = (double)Y - other.Y;
        return (float)Math.Sqrt(dx * dx + dy * dy);
    }
}

internal sealed record Layout(Pt Home, Pt Away, Pt Center)
{
    private const float Clearance = 44f;
    private const int Steps = 60; // Includes centroid and edge midpoints.

    public static Layout Build(Pt[] home, Pt[] away)
    {
        Pt[] a = Ordered(home), b = Ordered(away);
        if (a.Concat(b).Distinct().Count() != 6)
            throw new InvalidOperationException("原生出生点重复");

        // Use the same search order even if peers enumerate the two teams in reverse.
        bool flip = a[0].X > b[0].X || (a[0].X == b[0].X && a[0].Y > b[0].Y);
        if (flip) (a, b) = (b, a);
        Pt ca = Mean(a), cb = Mean(b), center = (ca + cb) * 0.5f;
        float separation = ca.Distance(cb);
        if (!float.IsFinite(separation) || separation < Clearance)
            throw new InvalidOperationException("双方出生区域的中心无效或过近");
        Pt forward = (cb - ca) * (1f / separation);
        ValidateSide(a, center, forward);
        ValidateSide(b, center, -forward);

        // Search the shared footprint of the two triangles after rotating one 180 degrees.
        // This constraint is geometric only. Terrain and structure placement need game checks.
        double best = double.NegativeInfinity;
        Pt chosen = default;
        for (int i = 0; i <= Steps; ++i)
        for (int j = 0; j <= Steps - i; ++j)
        {
            Pt p = a[0] + (a[1] - a[0]) * ((float)i / Steps) + (a[2] - a[0]) * ((float)j / Steps);
            Pt q = 2f * center - p;
            if (!Inside(b, q) || p.Distance(q) < Clearance) continue;
            float da = Nearest(a, p), db = Nearest(b, q);
            if (Math.Min(da, db) < Clearance || Nearest(a, q) < Clearance || Nearest(b, p) < Clearance)
                continue;

            // Reward shared clearance. Penalize unequal support, forward starts and isolation.
            double advance = Math.Max(0, Dot(p - ca, forward));
            double score = Math.Min(da, db) - 0.7 * Math.Abs(da - db)
                           - 0.8 * advance - 0.18 * p.Distance(ca);
            if (score > best) { best = score; chosen = p; }
        }
        if (!double.IsFinite(best))
            throw new InvalidOperationException("无法在两侧原生出生区内找到间距至少 44 的对称出生点");
        Pt opposite = 2f * center - chosen;
        return flip ? new(opposite, chosen, center) : new(chosen, opposite, center);
    }

    private static Pt[] Ordered(Pt[] points)
    {
        if (points is not { Length: 3 } || points.Any(p => !float.IsFinite(p.X) || !float.IsFinite(p.Y)))
            throw new InvalidOperationException("每队需要三个有效的原生出生坐标");
        return points.OrderBy(p => p.X).ThenBy(p => p.Y).ToArray();
    }

    private static Pt Mean(Pt[] t) => (t[0] + t[1] + t[2]) * (1f / 3f);
    private static double Dot(Pt a, Pt b) => (double)a.X * b.X + (double)a.Y * b.Y;
    private static float Nearest(Pt[] t, Pt p) =>
        Math.Min(t[0].Distance(p), Math.Min(t[1].Distance(p), t[2].Distance(p)));

    private static void ValidateSide(Pt[] points, Pt center, Pt forward)
    {
        if (points.Any(p => Dot(center - p, forward) <= 0))
            throw new InvalidOperationException("原生分队跨越了双方中线");
        Pt across = new(-forward.Y, forward.X);
        if (points.Max(p => Dot(p, across)) - points.Min(p => Dot(p, across)) < 0.001)
            throw new InvalidOperationException("原生出生区没有横向空间");
    }

    // All directed edges must put p on the same side. Bound collinear rows as segments.
    private static bool Inside(Pt[] t, Pt p)
    {
        const double epsilon = 0.001;
        if (p.X < t[0].X - epsilon || p.X > t[2].X + epsilon ||
            p.Y < Math.Min(t[0].Y, Math.Min(t[1].Y, t[2].Y)) - epsilon ||
            p.Y > Math.Max(t[0].Y, Math.Max(t[1].Y, t[2].Y)) + epsilon) return false;
        bool left = false, right = false;
        for (int i = 0; i < 3; ++i)
        {
            Pt a = t[i], b = t[(i + 1) % 3], edge = b - a;
            double side = Dot(new(-edge.Y, edge.X), p - a);
            double tolerance = epsilon * a.Distance(b);
            left |= side > tolerance;
            right |= side < -tolerance;
            if (left && right) return false;
        }
        return true;
    }
}
