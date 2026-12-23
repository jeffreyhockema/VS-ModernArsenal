using System;
using System.Collections.Concurrent;
using Vintagestory.API.Common;

namespace ModernArsenal.Shared
{
    /// <summary>
    /// One exception guard for every mod entry point (render frames, tick listeners, packet handlers, hotkeys, scheduled callbacks).
    /// Why: on the CLIENT any exception that escapes a renderer / tick listener / callback is fatal ("Critical error occurred in the
    /// following mod"); on a dedicated SERVER a packet-handler exception disconnects the player and a tick-listener exception is
    /// re-run every tick until VS shuts the server down after too many Errors.
    /// Rules: recoverable problems are logged as WARNING only (never Error: Errors count towards DieAboveErrorCount); the log is
    /// throttled (first failure, then at most one line per <see cref="LogIntervalMs"/> per context); a context that fails
    /// <see cref="TripAfter"/> times in a row is switched off (the optional <c>onTrip</c> callback runs once, e.g. to restore
    /// settings) until <see cref="Reset"/> / <see cref="ResetAll"/>. The state is process-wide: a dedicated server lives as long as its world;
    /// a game client calls <see cref="ResetAll"/> whenever it starts a world (ModernArsenalSystem.StartClientSide, which in singleplayer also
    /// covers the integrated server's contexts), and some components reset their own contexts in their constructors.
    /// Context keys must be unique per side (e.g. "client.frame", "server.tick") because singleplayer runs both in one process.
    /// </summary>
    public static class SafeRun
    {
        public const int TripAfter = 50;
        public const long LogIntervalMs = 10000;

        private sealed class Entry
        {
            public int Consecutive;
            public int Total;
            public long LastLog = long.MinValue / 2;
            public bool Tripped;
        }

        private static readonly ConcurrentDictionary<string, Entry> entries = new ConcurrentDictionary<string, Entry>();

        public static bool IsTripped(string context) => entries.TryGetValue(context, out Entry e) && e.Tripped;

        public static void Reset(string context) => entries.TryRemove(context, out _);

        public static void ResetAll() => entries.Clear();

        /// <summary>Runs <paramref name="action"/>; never throws. Returns true when it ran without an exception.</summary>
        public static bool Guard(ILogger log, string context, Action action, Action onTrip = null)
        {
            Entry e = entries.GetOrAdd(context, _ => new Entry());
            if (e.Tripped) return false;
            try
            {
                action();
                e.Consecutive = 0;
                return true;
            }
            catch (Exception ex)
            {
                Failed(log, context, e, ex, onTrip);
                return false;
            }
        }

        /// <summary>Wraps a tick-listener / callback body so the delegate itself can be registered once and reused.</summary>
        public static Action<float> Wrap(ILogger log, string context, Action<float> body, Action onTrip = null)
        {
            return dt => Guard(log, context, () => body(dt), onTrip);
        }

        /// <summary>The errorHandler for <c>RegisterGameTickListener(action, errorHandler, ms)</c>: one throttled Warning.</summary>
        public static Action<Exception> ErrorHandler(ILogger log, string context)
        {
            return ex =>
            {
                Entry e = entries.GetOrAdd(context, _ => new Entry());
                Failed(log, context, e, ex, null, trip: false);
            };
        }

        /// <summary>Logs a recoverable problem (throttled per key) without affecting any circuit breaker.</summary>
        public static void Warn(ILogger log, string key, string message, Exception ex = null)
        {
            Entry e = entries.GetOrAdd("warn:" + key, _ => new Entry());
            long now = Environment.TickCount64;
            e.Total++;
            if (e.Total != 1 && now - e.LastLog < LogIntervalMs) return;
            e.LastLog = now;
            // review-2026-12: the first occurrence of a key logs the whole exception (stack trace); throttled repeats only its message
            log?.Warning("[ModernArsenal] {0}{1}", message, ex == null ? "" : ": " + (e.Total == 1 ? ex.ToString() : ex.Message));
        }

        private static void Failed(ILogger log, string context, Entry e, Exception ex, Action onTrip, bool trip = true)
        {
            e.Consecutive++;
            e.Total++;
            long now = Environment.TickCount64;
            if (e.Total == 1 || now - e.LastLog >= LogIntervalMs)
            {
                e.LastLog = now;
                log?.Warning("[ModernArsenal] {0} failed ({1}x so far): {2}", context, e.Total, ex);
            }
            if (trip && e.Consecutive >= TripAfter && !e.Tripped)
            {
                e.Tripped = true;
                log?.Warning("[ModernArsenal] {0} disabled until the next world start after {1} consecutive errors.", context, e.Consecutive);
                if (onTrip != null)
                {
                    try { onTrip(); } catch (Exception) { /* nothing more to do */ }
                }
            }
        }
    }
}
