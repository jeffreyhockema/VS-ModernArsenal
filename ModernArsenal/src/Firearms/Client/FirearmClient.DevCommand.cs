using System.Globalization;
using System.Text;
using Vintagestory.API.Common;
using ModernArsenal.Firearms.Client.ViewModel;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Client
{
    /// <summary>
    /// <c>.mavm</c> client command: live-tunes the first-person view model of the held gun (in memory only) and prints the JSON to
    /// paste into <c>config/viewmodel.json</c> → <c>guns.&lt;id&gt;</c> (or a category). Values: pos = [right, up, forward] blocks
    /// of the sight point; rot = [roll, yaw, pitch] degrees.
    ///   .mavm                              print the current settings of the held gun
    ///   .mavm hip x y z [roll yaw pitch]   hip pose
    ///   .mavm sprint x y z [roll yaw pitch]
    ///   .mavm ads dist                     eye -> sight distance at full ADS
    ///   .mavm sight h | sight x y z        sight height above the optic mount, or an absolute sight point (shape units)
    ///   .mavm kick back pitch roll         recoil kick (blocks, degrees, degrees)
    ///   .mavm scale s                      model scale (0.5 = true size)
    ///   .mavm fov hip [ads]                view-model FOV (global)
    ///   .mavm play role|clip [seconds]     preview a clip (reloadEmpty, reloadTactical, unjam, cycle, pumpRack, or a clip name)
    ///   .mavm hands on|off                 show the vanilla first-person hands (debug: they do not follow the gun)
    ///   .mavm legacy ads x y z [rx ry rz] | legacy kick back rot | legacy dip y roll   (legacy/immersive-mode offsets)
    /// </summary>
    public partial class FirearmClient
    {
        private void RegisterDevCommand()
        {
            var parsers = capi.ChatCommands.Parsers;
            capi.ChatCommands.Create("mavm")
                .WithDescription("Modern Arsenal: tune the first-person view model of the held gun (hip|sprint x y z [roll yaw pitch] | ads dist | sight h | kick back pitch roll | scale s | fov hip [ads] | play clip [s] | hands on|off | legacy ...)")
                .WithArgs(parsers.OptionalWord("part"), parsers.OptionalAll("values"))
                .HandleWith(args =>
                {
                    FirearmProps p = props;
                    if (p == null || vmGun == null) return TextCommandResult.Error("Hold a Modern Arsenal gun first.");
                    VmGunConfig g = vmGun;
                    string part = (args[0] as string)?.ToLowerInvariant();
                    string rest = args[1] as string;
                    float[] v = ParseFloats(rest);

                    switch (part)
                    {
                        case "hip": SetPose(g.Hip, v); break;
                        case "sprint": SetPose(g.Sprint, v); break;
                        case "ads": if (v.Length >= 1) g.AdsDist = v[0]; break;
                        case "sight":
                            if (v.Length >= 3) g.Sight = new[] { v[0], v[1], v[2] };
                            else if (v.Length >= 1) { g.SightHeight = v[0]; g.Sight = null; }
                            ViewModelMeshes.Dispose(); // the sight point is baked into the cached mesh set
                            break;
                        case "kick":
                            if (v.Length >= 1) g.KickBack = v[0];
                            if (v.Length >= 2) g.KickPitch = v[1];
                            if (v.Length >= 3) g.KickRoll = v[2];
                            break;
                        case "scale": if (v.Length >= 1 && v[0] > 0.05f) g.Scale = v[0]; break;
                        case "fov":
                            if (v.Length >= 1) vmCfg.Fov = v[0];
                            if (v.Length >= 2) vmCfg.AdsFov = v[1];
                            break;
                        case "hands":
                            devShowHands = rest?.Trim().ToLowerInvariant() == "on";
                            return TextCommandResult.Success("Vanilla FP hands " + (devShowHands ? "shown" : "hidden") + ".");
                        case "play":
                        {
                            string[] w = (rest ?? "").Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
                            if (w.Length == 0) return TextCommandResult.Error("Usage: .mavm play <role|clip> [seconds]");
                            float secs = w.Length > 1 && float.TryParse(w[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float f) ? f : stats?.ReloadTime ?? 2f;
                            if (vmCfg.Clip(w[0]) != null) { g.Clips["_preview"] = w[0]; VmAnim.Play("_preview", secs); }
                            else VmAnim.Play(w[0], secs);
                            return TextCommandResult.Success("Playing " + w[0] + " (" + secs.ToString("0.##", CultureInfo.InvariantCulture) + " s)");
                        }
                        case "legacy":
                            return LegacyCommand(p, v, rest);
                    }

                    string json = Describe(g);
                    capi.Logger.Notification("[ModernArsenal] .mavm {0}: {1}", p.GunId, json);
                    return TextCommandResult.Success(p.GunId + " (paste into config/viewmodel.json guns." + p.GunId + "):\n" + json
                        + "\nfov " + F(vmCfg.Fov) + " / ads " + F(vmCfg.AdsFov));
                });
        }

        private static void SetPose(VmPose pose, float[] v)
        {
            if (v.Length >= 3) { pose.Pos[0] = v[0]; pose.Pos[1] = v[1]; pose.Pos[2] = v[2]; }
            if (v.Length >= 6) { pose.Rot[0] = v[3]; pose.Rot[1] = v[4]; pose.Rot[2] = v[5]; }
        }

        private static string F(float f) => f.ToString("0.###", CultureInfo.InvariantCulture);
        private static string V(float[] a) => "[" + F(a[0]) + ", " + F(a[1]) + ", " + F(a[2]) + "]";

        private static string Describe(VmGunConfig g)
        {
            var sb = new StringBuilder();
            sb.Append("{ \"hip\": { \"pos\": ").Append(V(g.Hip.Pos)).Append(", \"rot\": ").Append(V(g.Hip.Rot)).Append(" }");
            sb.Append(", \"sprint\": { \"pos\": ").Append(V(g.Sprint.Pos)).Append(", \"rot\": ").Append(V(g.Sprint.Rot)).Append(" }");
            sb.Append(", \"adsDist\": ").Append(F(g.AdsDist)).Append(", \"scale\": ").Append(F(g.Scale));
            if (g.Sight != null) sb.Append(", \"sight\": ").Append(V(g.Sight));
            else sb.Append(", \"sightHeight\": ").Append(F(g.SightHeight));
            sb.Append(", \"kick\": { \"back\": ").Append(F(g.KickBack)).Append(", \"pitch\": ").Append(F(g.KickPitch)).Append(", \"roll\": ").Append(F(g.KickRoll)).Append(" } }");
            return sb.ToString();
        }

        /// <summary>The previous transform-based offsets, still used by the legacy path (immersive first person).</summary>
        private TextCommandResult LegacyCommand(FirearmProps p, float[] all, string rest)
        {
            FirearmViewModel vm = p.ViewModel;
            string[] w = (rest ?? "").Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            string sub = w.Length > 0 ? w[0].ToLowerInvariant() : "";
            float[] v = ParseFloats(w.Length > 1 ? string.Join(" ", w, 1, w.Length - 1) : "");
            switch (sub)
            {
                case "ads":
                    if (v.Length >= 3) { vm.AdsX = v[0]; vm.AdsY = v[1]; vm.AdsZ = v[2]; }
                    if (v.Length >= 6) { vm.AdsRotX = v[3]; vm.AdsRotY = v[4]; vm.AdsRotZ = v[5]; }
                    break;
                case "kick": if (v.Length >= 2) { vm.KickBack = v[0]; vm.KickRot = v[1]; } break;
                case "dip": if (v.Length >= 2) { vm.DipY = v[0]; vm.DipRoll = v[1]; } break;
            }
            string json = "\"viewModel\": { \"adsX\": " + F(vm.AdsX) + ", \"adsY\": " + F(vm.AdsY) + ", \"adsZ\": " + F(vm.AdsZ)
                + ", \"adsRotX\": " + F(vm.AdsRotX) + ", \"adsRotY\": " + F(vm.AdsRotY) + ", \"adsRotZ\": " + F(vm.AdsRotZ)
                + ", \"kickBack\": " + F(vm.KickBack) + ", \"kickRot\": " + F(vm.KickRot)
                + ", \"dipY\": " + F(vm.DipY) + ", \"dipRoll\": " + F(vm.DipRoll) + " }";
            return TextCommandResult.Success(p.GunId + " (legacy/immersive path): " + json);
        }

        private static float[] ParseFloats(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return new float[0];
            string[] parts = s.Split(new[] { ' ', ',' }, System.StringSplitOptions.RemoveEmptyEntries);
            var list = new System.Collections.Generic.List<float>();
            foreach (string part in parts)
                if (float.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out float f)) list.Add(f);
            return list.ToArray();
        }
    }
}
