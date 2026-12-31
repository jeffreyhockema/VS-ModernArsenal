using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace ModernArsenal.Debug.Client
{
    // v06-reliability: DEV ONLY (MA_AUTOSHOT). Crash sweeps run in the real client: every Modern Arsenal handbook page ("sweep": "handbook")
    // and every creative-inventory tooltip ("sweep": "tooltips"). Other mods' handbook pages crashed clients (and servers), so this
    // opens each page the way a click does, waits a few frames so the grid recipe / "also found in" sections render, and records every
    // exception and every Error / Fatal / Warning log line the client wrote meanwhile. Result: <out>/sweep-<kind>.json (+ autoshot.log),
    // summarized by tools/reliability/summarize-sweep.js. Shot list entry:
    //   { "name": "sweep_handbook", "sweep": "handbook", "frames": 4, "domain": "modernarsenal", "limit": 0 }
    public partial class AutoShotRunner
    {
        private sealed class SweepEntry
        {
            public string Page;
            public string Kind;       // item / block / guide / other
            public string Exception;
            public readonly List<string> LogLines = new List<string>();
            public bool Failed => Exception != null || LogLines.Count > 0;
        }

        private List<string> sweepLog;
        private bool sweepHooked;

        private void OnSweepLogEntry(EnumLogType type, string message, params object[] args)
        {
            if (sweepLog == null || type == EnumLogType.Notification || type == EnumLogType.Event || type == EnumLogType.Debug || type == EnumLogType.Audit || type == EnumLogType.Build) return;
            try
            {
                string text = args != null && args.Length > 0 ? string.Format(CultureInfo.InvariantCulture, message, args) : message;
                if (text.IndexOf("AutoShot", StringComparison.Ordinal) >= 0) return;   // our own warnings are not findings
                lock (sweepLog) sweepLog.Add(type + ": " + text);
            }
            catch (Exception) { }
        }

        private IEnumerable<object> RunSweep(string kind, JObject s, string name)
        {
            if (!sweepHooked) { capi.Logger.EntryAdded += OnSweepLogEntry; sweepHooked = true; }
            sweepLog = new List<string>();
            string domain = S(s, "domain", "modernarsenal");
            int frames = Math.Max(1, (int)J(s, "frames", 4f));
            int limit = (int)J(s, "limit", 0f);
            var results = new List<SweepEntry>();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            if (kind == "handbook") foreach (object o in SweepHandbook(domain, frames, limit, results)) yield return o;
            else if (kind == "tooltips") foreach (object o in SweepTooltips(domain, frames, limit, results)) yield return o;
            else Log("  unknown sweep " + kind);
            capi.Logger.EntryAdded -= OnSweepLogEntry;
            sweepHooked = false;
            sweepLog = null;

            int failed = 0;
            var arr = new JArray();
            foreach (SweepEntry e in results)
            {
                if (e.Failed) failed++;
                var jo = new JObject { ["page"] = e.Page, ["kind"] = e.Kind, ["ok"] = !e.Failed };
                if (e.Exception != null) jo["exception"] = e.Exception;
                if (e.LogLines.Count > 0) jo["log"] = new JArray(e.LogLines);
                arr.Add(jo);
            }
            var root = new JObject { ["sweep"] = kind, ["domain"] = domain, ["pages"] = results.Count, ["failed"] = failed, ["seconds"] = sw.Elapsed.TotalSeconds, ["results"] = arr };
            try { File.WriteAllText(Path.Combine(outDir, "sweep-" + kind + ".json"), root.ToString()); }
            catch (Exception e) { Log("  sweep result write failed: " + e.Message); }
            Log("SWEEP " + kind + ": " + results.Count + " checked, " + failed + " failed (" + sw.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s)");
        }

        private static string PageKind(string code)
        {
            if (code.StartsWith("item-", StringComparison.Ordinal)) return "item";
            if (code.StartsWith("block-", StringComparison.Ordinal)) return "block";
            if (code.StartsWith("entity-", StringComparison.Ordinal)) return "entity";
            return "guide";
        }

        private int DrainSweepLog(SweepEntry e)
        {
            lock (sweepLog)
            {
                foreach (string l in sweepLog) if (e.LogLines.Count < 20) e.LogLines.Add(l);
                int n = sweepLog.Count;
                sweepLog.Clear();
                return n;
            }
        }

        // ---------------------------------------------------------------- handbook

        private IEnumerable<object> SweepHandbook(string domain, int frames, int limit, List<SweepEntry> results)
        {
            // Opening any page loads the dialog and its page list (async on a worker thread).
            OpenHandbook("modernarsenal-handloading");
            yield return 2.0;
            GuiDialog dlg = null;
            foreach (GuiDialog d in capi.Gui.OpenedGuis) if (d.ToggleKeyCombinationCode == "handbook") dlg = d;
            if (dlg == null) { Log("  SWEEP: handbook dialog did not open"); results.Add(new SweepEntry { Page = "(dialog)", Kind = "guide", Exception = "handbook dialog did not open" }); yield break; }
            var pagesField = dlg.GetType().GetField("allHandbookPages", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
            var openDetail = dlg.GetType().GetMethod("OpenDetailPageFor", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(string) }, null);
            if (pagesField == null || openDetail == null) { Log("  SWEEP: handbook API not found"); results.Add(new SweepEntry { Page = "(dialog)", Kind = "guide", Exception = "handbook reflection failed" }); yield break; }
            var codes = new List<string>();
            double until = now + 20;
            int last = -1, stable = 0;
            while (now < until && stable < 30)   // wait until the async page load stops growing
            {
                var list = pagesField.GetValue(dlg) as System.Collections.IList;
                int n = list?.Count ?? 0;
                if (n > 0 && n == last) stable++; else stable = 0;
                last = n;
                yield return null;
            }
            foreach (object page in (System.Collections.IEnumerable)pagesField.GetValue(dlg))
            {
                string code = page.GetType().GetProperty("PageCode")?.GetValue(page) as string;
                if (code != null && code.Contains(domain)) codes.Add(code);
            }
            Log("  SWEEP handbook: " + last + " pages in total, " + codes.Count + " of '" + domain + "'");
            if (limit > 0 && codes.Count > limit) codes.RemoveRange(limit, codes.Count - limit);
            // the guide pages first/last do not matter; every page is opened once
            int i = 0;
            foreach (string code in codes)
            {
                i++;
                var e = new SweepEntry { Page = code, Kind = PageKind(code) };
                results.Add(e);
                Log("  [" + i + "/" + codes.Count + "] " + code);   // flushed before the page opens: a hard crash leaves the culprit as the last line
                lock (sweepLog) sweepLog.Clear();
                try { openDetail.Invoke(dlg, new object[] { code }); }
                catch (Exception ex) { e.Exception = (ex.InnerException ?? ex).ToString(); }
                for (int f = 0; f < frames; f++) yield return null;
                if (dlg.IsOpened() == false)
                {
                    // an exception closed the dialog: reopen for the next page
                    e.LogLines.Add("handbook dialog was closed by the page");
                    try { dlg.TryOpen(); } catch (Exception) { }
                    yield return 0.3;
                }
                DrainSweepLog(e);
                if (e.Failed) Log("  FAIL " + code + ": " + (e.Exception ?? e.LogLines[0]));
            }
        }

        // ---------------------------------------------------------------- creative inventory tooltips

        private IEnumerable<object> SweepTooltips(string domain, int frames, int limit, List<SweepEntry> results)
        {
            var targets = new List<CollectibleObject>();
            foreach (Item it in capi.World.Items) if (it?.Code != null && it.Code.Domain == domain) targets.Add(it);
            foreach (Block b in capi.World.Blocks) if (b?.Code != null && b.Code.Domain == domain) targets.Add(b);
            Log("  SWEEP tooltips: " + targets.Count + " collectibles of '" + domain + "'");
            int checkedN = 0;
            foreach (CollectibleObject co in targets)
            {
                if (limit > 0 && checkedN >= limit) break;
                var stacks = new List<ItemStack>();
                if (co.CreativeInventoryStacks != null)
                    foreach (CreativeTabAndStackList cts in co.CreativeInventoryStacks)
                        if (cts?.Stacks != null)
                            foreach (JsonItemStack js in cts.Stacks)
                            {
                                try { if (js.ResolvedItemstack == null) js.Resolve(capi.World, "tooltip sweep", co.Code, false); }
                                catch (Exception) { }
                                if (js.ResolvedItemstack != null) stacks.Add(js.ResolvedItemstack.Clone());
                            }
                if (stacks.Count == 0) stacks.Add(new ItemStack(co));
                int v = 0;
                foreach (ItemStack st in stacks)
                {
                    v++;
                    var e = new SweepEntry { Page = co.Code + (stacks.Count > 1 ? "#" + v : ""), Kind = co is Block ? "block" : "item" };
                    results.Add(e);
                    lock (sweepLog) sweepLog.Clear();
                    try
                    {
                        var slot = new DummySlot(st);
                        var sb = new StringBuilder();
                        sb.Append(slot.GetStackName());
                        sb.Append(slot.GetStackDescription(capi.World, false));
                        co.GetHeldItemInfo(slot, sb, capi.World, false);
                        co.GetHeldInteractionHelp(slot);
                        if (sb.Length == 0) e.LogLines.Add("empty tooltip");
                        if (sb.ToString().Contains("modernarsenal:")) e.LogLines.Add("untranslated key in tooltip: " + Trim(sb.ToString()));
                    }
                    catch (Exception ex) { e.Exception = ex.ToString(); }
                    DrainSweepLog(e);
                    if (e.Failed) Log("  FAIL " + e.Page + ": " + (e.Exception ?? e.LogLines[0]));
                }
                checkedN++;
                if (checkedN % 40 == 0) yield return null;   // keep the window responsive
            }
        }

        private static string Trim(string t)
        {
            int i = t.IndexOf("modernarsenal:", StringComparison.Ordinal);
            return t.Substring(Math.Max(0, i), Math.Min(80, t.Length - Math.Max(0, i))).Replace("\n", " ");
        }
    }
}
