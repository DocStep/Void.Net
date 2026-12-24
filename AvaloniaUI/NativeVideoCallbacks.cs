using System;
using System.Collections.Concurrent;
using System.Threading;

namespace AvaloniaUI;


/// <summary>
/// Maps the opaque pointer LibVLC passes to memory-video callbacks back to the
/// managed capture object. Format sets the opaque token; Lock/Unlock/Display
/// resolve it through static delegates, so a callback that arrives after its
/// owner was disposed safely becomes a no-op instead of calling into a dead
/// delegate (which can surface as ExecutionEngineException).
///
/// The registration keeps the owner (and therefore its Format delegate, whose
/// function pointer is stored natively) strongly rooted until the native player
/// is gone and the token is unregistered.
/// </summary>
internal static class NativeVideoCallbacks {
    private static readonly ConcurrentDictionary<int, object> targets = new();
    private static int nextToken;


    public static int Register (object owner) {
        int token;
        do {
            token = Interlocked.Increment(ref nextToken);
        } while (token <= 0);
        targets[token] = owner;
        return token;
    }


    public static void Unregister (int token) {
        if (token != 0) targets.TryRemove(token, out _);
    }


    public static bool TryResolve<T> (IntPtr opaque, out T target) where T : class {
        target = null!;
        long raw = opaque.ToInt64();
        if (raw <= 0 || raw > int.MaxValue) return false;
        if (targets.TryGetValue((int)raw, out object? owner) && owner is T typed) {
            target = typed;
            return true;
        }
        return false;
    }
}
