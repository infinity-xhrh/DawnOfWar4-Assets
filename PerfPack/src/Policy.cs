using System;

namespace CoopRender;

internal readonly record struct Profile(int Percent, bool Shadows, bool Post)
{
    internal static Profile Original => new(100,false,false);

    internal static Profile Resolve(bool bypass, bool scale, int percent, bool shadows, bool post)
    {
        if (bypass) return Original;
        return new(scale && percent is >= 50 and <= 100 ? percent : 100, shadows, post);
    }

    internal static bool Target(string name) =>
        name.Equals("CAM_Ingame_RTS", StringComparison.Ordinal) ||
        name.Equals("CAM_Ingame_RTS(Clone)", StringComparison.Ordinal);
}

// Only the bits owned by this module may be overwritten or restored.
internal readonly record struct Bits(ulong Low, ulong High)
{
    internal Bits With(int i)
    {
        if ((uint)i >= 128) throw new ArgumentOutOfRangeException(nameof(i));
        return i < 64 ? new(Low | 1UL << i,High) : new(Low, High | 1UL << (i-64));
    }
    internal Bits Merge(Bits original, Bits owned) =>
        new((Low & ~owned.Low) | (original.Low & owned.Low),
            (High & ~owned.High) | (original.High & owned.High));
    internal Bits Set(Bits owned) => new(Low | owned.Low, High | owned.High);
    internal Bits Clear(Bits owned) => new(Low & ~owned.Low, High & ~owned.High);
}
