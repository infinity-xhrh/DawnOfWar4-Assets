// Linked into each assembly. This file is also compiled without any Unity references.
using System.Collections.Concurrent;
using System.Diagnostics;
namespace UnitStreaming;

// All counters except readerCount are render-thread only. Store just BCL objects in the
// process slot so independent plugins do not need to load a new shared DLL.
internal static class FrameBudget
{
    const string Key = "local.dow4.unitstream.1";
    static readonly (int[] state, Dictionary<string,(int order,int seen)> requests) shared = Get();
    static (int[],Dictionary<string,(int,int)>) Get()
    {
        var domain = AppDomain.CurrentDomain;
        if (domain.GetData(Key) is ValueTuple<int[],Dictionary<string,(int,int)>> current) return current;
        var data = (new int[] {-1, 0, 0}, new Dictionary<string,(int,int)>(StringComparer.Ordinal));
        domain.SetData(Key, data);
        return data;
    }

    internal static bool EnterReader()
    {
        if (Interlocked.Increment(ref shared.state[2]) <= 3) return true;
        ExitReader();
        return false;
    }
    internal static void ExitReader() => Interlocked.Decrement(ref shared.state[2]);
    internal static void Forget(string id) => shared.requests.Remove(id);
    internal static bool Spend(string id, int frame)
    {
        // FIFO among modules with data, independent of Harmony patch order. A dormant
        // system loses its turn after one missed frame. Never wait for another plugin.
        var queue = shared.requests;
        var state = shared.state;
        if (!queue.TryGetValue(id, out var item) || frame - item.seen > 1)
            item.order = ++state[1];
        queue[id] = (item.order, frame);
        if (state[0] == frame) return false;
        foreach (var other in queue.Values)
            if (other.order < item.order && frame - other.seen <= 1) return false;
        state[0] = frame;
        queue.Remove(id);
        return true;
    }
}

// One private mailbox per load. Neither a late error nor a partial mesh can cross
// a scene boundary. Only the producer is allowed to block on a full mailbox.
internal sealed class Reader
{
    internal sealed class End {}
    readonly BlockingCollection<object> mailbox = new(1);
    readonly CancellationTokenSource cancel = new();
    internal bool HasData => mailbox.Count != 0;
    internal volatile bool Finished;
    internal Reader(string name, string folder, Action<Source> decode)
    {
        var thread = new Thread(() => Work(folder, decode)) {
            IsBackground = true, Name = name + " art", Priority = System.Threading.ThreadPriority.BelowNormal };
        thread.Start();
    }

    void Work(string folder, Action<Source> decode)
    {
        var token = cancel.Token;
        void Post(object part) { token.ThrowIfCancellationRequested(); mailbox.Add(part, token); }
        try
        {
            decode(new Source(folder, Post, token));
            Post(new End());
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) {}
        catch (Exception ex) { try { Post(ex); } catch (OperationCanceledException) {} }
        finally
        {
            mailbox.CompleteAdding();
            FrameBudget.ExitReader();
            Finished = true;
        }
    }

    internal bool Take(out object part)
    {
        part = null;
        return !cancel.IsCancellationRequested && mailbox.TryTake(out part);
    }

    internal void Stop()
    {
        cancel.Cancel();
        while (mailbox.TryTake(out _)) {}
    }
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
