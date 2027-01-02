// Linked into each assembly. This file is also compiled without any Unity references.
using System.Collections.Concurrent;
using System.Diagnostics;
namespace UnitStreaming;

internal sealed class Reader : Mailbox
{
    internal Reader(string name,string folder,Action<Source> decode)
        :base(name,(post,token)=>decode(new Source(folder,post,token))) {}
}

// Methods on this object are called only by presentation code on the render thread.
// No Unity types, shader lookups, logging callbacks or game entities enter Source.
internal sealed class ArtLoad
{
    readonly string id;
    readonly Action<string> info, warn;
    Reader reader;
    int nextCheck, steps, binds, failures, lastPump = -1;
    long started;
    double peak, total;
    string slowest;
    internal bool Ready { get; private set; }
    internal bool Failed { get; private set; }

    internal ArtLoad(string id, Action<string> info, Action<string> warn)
    {
        this.id = id; this.info = info; this.warn = warn;
    }

    internal bool Check(int frame)
    {
        if (!Ready || frame < nextCheck) return false;
        nextCheck = frame + 90;
        return true;
    }

    internal bool Pump(int frame, string folder, Action<Source> decode, Action<object> upload,
                       Action complete, Action clear, Action deferred = null)
    {
        if (Ready || Failed || lastPump == frame) return Ready;
        lastPump = frame;
        try
        {
            if (reader == null)
            {
                if (!FrameBudget.EnterReader()) return false;
                try
                {
                    started = Stopwatch.GetTimestamp();
                    reader = new Reader(id, folder, decode);
                }
                catch { FrameBudget.ExitReader(); throw; }
                return false;
            }
            if (deferred != null)
            {
                if (!FrameBudget.Spend(id, frame)) return false;
                long before = Stopwatch.GetTimestamp();
                deferred();
                Measure(before, "TextureApply");
                return false;
            }
            if (!reader.HasData || !FrameBudget.Spend(id, frame) || !reader.Take(out var part)) return false;
            if (part is Exception ex) throw new InvalidDataException("Art read failed", ex);
            long at = Stopwatch.GetTimestamp();
            bool done = part is Reader.End;
            if (done) complete();
            else upload(part);
            Measure(at, part.GetType().Name);
            if (done)
            {
                reader = null;
                Ready = true;
                nextCheck = frame + 90;
                info($"Art ready {id} frame={frame} steps={steps} peakMs={peak:F2} item={slowest} uploadMs={total:F2} readyMs={Milliseconds(started):F2}");
            }
        }
        catch (Exception error) { Fail(error, clear); }
        return Ready;
    }

    void Measure(long at, string name)
    {
        double ms = Milliseconds(at);
        steps++;
        total += ms;
        if (ms > peak) { peak = ms; slowest = name; }
    }

    internal bool TryBind(int frame) => Ready && FrameBudget.Spend(id, frame);
    internal static double Milliseconds(long at) => (Stopwatch.GetTimestamp() - at) * 1000.0 / Stopwatch.Frequency;
    internal T Bind<T>(int frame, Func<T> build)
    {
        long at = Stopwatch.GetTimestamp();
        T result = build();
        if (++binds <= 6) info($"Art bind {id} frame={frame} number={binds} ms={Milliseconds(at):F2}");
        return result;
    }
    internal void Report(Exception error)
    {
        if (++failures <= 3) warn($"Art {id} kept native model. {error}");
    }
    internal void Fail(Exception error, Action clear)
    {
        if (Failed) return;
        Reset();
        Failed = true;
        try { clear(); } catch (Exception cleanup) { Report(cleanup); }
        Report(error);
    }
    internal void Reset()
    {
        FrameBudget.Forget(id);
        reader?.Stop();
        reader = null;
        Ready = Failed = false;
        binds = steps = failures = nextCheck = 0;
        lastPump = -1;
        peak = total = 0;
        slowest = null;
    }
}
