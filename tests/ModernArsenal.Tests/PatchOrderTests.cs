using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>
    /// v0.700: the game applies patch files in the order the disk lists them (by name on Windows, any order on Linux). So every patch on a file of this mod must
    /// find its parent in the file itself or in an earlier patch of the SAME patch file, never in one that another patch file adds.
    /// </summary>
    public class PatchOrderTests
    {
        private const string Own = "modernarsenal:";

        [Fact]
        public void NoPatchNeedsAnotherPatchFileToRunFirst()
        {
            var bad = new List<string>();
            int seen = 0;
            foreach (string file in Directory.GetFiles(Path.Combine(BTest.AssetDir(), "patches"), "*.json"))
            {
                var targets = new Dictionary<string, JObject>();
                foreach (JObject p in JArray.Parse(File.ReadAllText(file)).OfType<JObject>())
                {
                    string target = (string)p["file"];
                    if (target == null || !target.StartsWith(Own) || target.EndsWith("*")) continue;
                    string rel = target.Substring(Own.Length);
                    if (!rel.EndsWith(".json")) rel += ".json";
                    if (!targets.TryGetValue(rel, out JObject doc)) targets[rel] = doc = JObject.Parse(File.ReadAllText(Path.Combine(BTest.AssetDir(), rel)));
                    seen++;
                    if (!TryAdd(doc, ((string)p["path"]).Trim('/').Split('/'), p["value"])) bad.Add(Path.GetFileName(file) + ": " + p["path"] + " in " + rel);
                }
            }
            Assert.True(seen > 100, "only " + seen + " patches checked");
            Assert.True(bad.Count == 0, string.Join("\n", bad));
        }

        /// <summary>False when the parent of the path is missing; otherwise the value is put there, for the patches that follow.</summary>
        private static bool TryAdd(JToken at, string[] path, JToken value)
        {
            foreach (string key in path.Take(path.Length - 1))
            {
                at = at is JArray list ? (int.TryParse(key, out int i) && i < list.Count ? list[i] : null) : (at as JObject)?[key];
                if (at == null) return false;
            }
            string last = path[path.Length - 1];
            if (at is JArray a) { if (last == "-") a.Add(value?.DeepClone()); return true; }
            if (!(at is JObject o)) return false;
            if (o[last] == null) o[last] = value?.DeepClone();
            return true;
        }
    }
}
