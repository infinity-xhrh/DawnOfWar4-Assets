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
internal class Mailbox
{
    internal sealed class End {}
    readonly BlockingCollection<object> mailbox = new(1);
    readonly CancellationTokenSource cancel = new();
    internal bool HasData => mailbox.Count != 0;
    internal volatile bool Finished;
    internal Mailbox(string name,Action<Action<object>,CancellationToken> decode)
    {
        var thread = new Thread(() => Work(decode)) {
            IsBackground = true, Name = name + " art", Priority = System.Threading.ThreadPriority.BelowNormal };
        thread.Start();
    }

    void Work(Action<Action<object>,CancellationToken> decode)
    {
        var token = cancel.Token;
        void Post(object part) { token.ThrowIfCancellationRequested(); mailbox.Add(part, token); }
        try
        {
            decode(Post,token);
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
