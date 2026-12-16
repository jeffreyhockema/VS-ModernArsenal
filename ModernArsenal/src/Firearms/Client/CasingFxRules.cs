using System;

namespace ModernArsenal.Firearms.Client
{
    /// <summary>
    /// v060-fix-items: the pure rules of the ejected case meshes (<see cref="CasingFx"/>): which case shape a gun throws, its size, and the
    /// bounce. No game API here, so the tests can pin it.
    /// </summary>
    public static class CasingFxRules
    {
        /// <summary>The cases that have a shape at <c>modernarsenal:shapes/item/casing/fx/&lt;name&gt;.json</c> (tools/modelgen-misc.js).</summary>
        public static readonly string[] Shapes =
        {
            "9mm", "45acp", "50ae", "556", "762x39", "762x51", "50bmg", "22lr", "3030", "3006", "357", "38spl", "303", "762x25", "762x54r", "792x57", "12ga",
        };

        public const string Fallback = "556";

        /// <summary>Shape units per metre in the fx shapes (32 u = 1 m); the tesselator puts 16 u in a block, so 0.5 is true size.</summary>
        public const float TrueScale = 0.5f;
        /// <summary>A little above true size so a 9 mm case still reads at arm's length.</summary>
        public const float Oversize = 1.3f;
        public const float Scale = TrueScale * Oversize;

        /// <summary>Gravity in blocks/s^2: the old case particle's arc (about 1 block out and 1.4 down in ~0.45 s, which the landing sound waits for).</summary>
        public const float Gravity = 24f;
        /// <summary>Vertical speed kept by a bounce, and the horizontal speed kept on each ground contact.</summary>
        public const float Restitution = 0.35f, GroundFriction = 0.55f;
        /// <summary>Below this impact speed (blocks/s) the case stops bouncing and lies down; never more than MaxBounces bounces.</summary>
        public const float RestSpeed = 0.8f;
        public const int MaxBounces = 3;
        /// <summary>Seconds a case lies on the ground before it goes, the shrink at the end, and the hard cap of a case's life (falling into the void, unloaded chunks).</summary>
        public const float RestSeconds = 4f, FadeSeconds = 0.35f, MaxLifeSeconds = 9f;
        public const int PoolSize = 96;

        /// <summary>
        /// Index into <see cref="Shapes"/> of the case a gun ejects, or -1 for none (launchers, rockets). Simple Ammo class names map to a
        /// typical case (pistol 9 mm, rifle 5.56); a shotgun gauge to the hull; anything unknown to <see cref="Fallback"/>.
        /// </summary>
        public static int ShapeIndexFor(string caliber, string category)
        {
            string c = (caliber ?? "").Trim().ToLowerInvariant();
            int i = Array.IndexOf(Shapes, c);
            if (i >= 0) return i;
            if (c == "40mm" || c == "rocket" || c.StartsWith("rocket") || Launchers.LauncherIds.IsLauncherCaliber(c) || category == "launcher") return -1;
            if (c == "pistol") return Array.IndexOf(Shapes, "9mm");
            if (c == "rifle") return Array.IndexOf(Shapes, Fallback);
            if (category == "shotgun" || c.EndsWith("ga") || c.EndsWith("gauge")) return Array.IndexOf(Shapes, "12ga");
            if (category == "pistol" || category == "smg") return Array.IndexOf(Shapes, "9mm");
            return Array.IndexOf(Shapes, Fallback);
        }

        public static string ShapeFor(string caliber, string category)
        {
            int i = ShapeIndexFor(caliber, category);
            return i < 0 ? null : Shapes[i];
        }

        /// <summary>
        /// A ground contact at downward speed <paramref name="impactSpeed"/> (positive, blocks/s), after <paramref name="bounces"/> earlier
        /// bounces. True with the upward speed of the bounce, false when the case should come to rest instead.
        /// </summary>
        public static bool Bounce(float impactSpeed, int bounces, out float upSpeed)
        {
            upSpeed = 0f;
            if (bounces >= MaxBounces || impactSpeed < RestSpeed) return false;
            upSpeed = impactSpeed * Restitution;
            return true;
        }

        /// <summary>The nearest multiple of <paramref name="step"/> to <paramref name="angle"/> (radians): a blocky case comes to rest on a face.</summary>
        public static float Snap(float angle, float step) => (float)(Math.Round(angle / step) * step);
    }
}
