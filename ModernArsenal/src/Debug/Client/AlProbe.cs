using System;
using System.Linq;
using System.Reflection;
using Vintagestory.API.Client;

namespace ModernArsenal.Debug.Client
{
    /// <summary>
    /// v052-gunfire (dev only, sound-test trace): reads back what OpenAL itself holds for a loaded sound's source: AL_GAIN (4106),
    /// AL_ROLLOFF_FACTOR (4129), AL_REFERENCE_DISTANCE (4128), AL_MAX_DISTANCE (4131), by reflection on the engine's LoadedSoundNative
    /// (private <c>sourceId</c>) and OpenTK's <c>AL.GetSource(int, ALSourcef, out float)</c>. Main thread only (the AL context is current
    /// there). Any failure (another engine version, the source not created yet) gives a short "n/a" text, never an exception.
    /// </summary>
    internal static class AlProbe
    {
        private static bool looked;
        private static FieldInfo sourceIdField;
        private static MethodInfo getSourceF;
        private static Type alSourcef;

        public static string Describe(ILoadedSound s)
        {
            if (s == null) return "";
            try
            {
                if (!looked)
                {
                    looked = true;
                    sourceIdField = s.GetType().GetField("sourceId", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                    Assembly oal = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "OpenTK.Audio.OpenAL");
                    Type al = oal?.GetType("OpenTK.Audio.OpenAL.AL");
                    alSourcef = oal?.GetType("OpenTK.Audio.OpenAL.ALSourcef");
                    getSourceF = al?.GetMethods(BindingFlags.Public | BindingFlags.Static).FirstOrDefault(m =>
                    {
                        if (m.Name != "GetSource") return false;
                        ParameterInfo[] p = m.GetParameters();
                        return p.Length == 3 && p[0].ParameterType == typeof(int) && p[1].ParameterType == alSourcef && p[2].ParameterType == typeof(float).MakeByRefType();
                    });
                }
                if (sourceIdField == null || getSourceF == null) return " | AL readback n/a";
                int id = Convert.ToInt32(sourceIdField.GetValue(s));
                if (id == 0) return " | AL source not created yet (sample still loading)";
                float F(int param)
                {
                    object[] a = { id, Enum.ToObject(alSourcef, param), 0f };
                    getSourceF.Invoke(null, a);
                    return (float)a[2];
                }
                return string.Format(System.Globalization.CultureInfo.InvariantCulture, " | OpenAL source: AL_GAIN {0:0.000}, AL_ROLLOFF_FACTOR {1:0.000}, AL_REFERENCE_DISTANCE {2:0.00}, AL_MAX_DISTANCE {3:0}",
                    F(4106), F(4129), F(4128), F(4131));
            }
            catch (Exception e) { return " | AL readback n/a (" + e.GetType().Name + ")"; }
        }
    }
}
