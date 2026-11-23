using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using ModernArsenal.Shared;

namespace ModernArsenal.Gore.Body
{
    /// <summary>
    /// W3 (server). The pose of every shape element at hit time, as model matrices (16 floats per element, BodyShapeInfo order).
    ///
    /// Dead entities and players have fresh poses on the server (AnimationManager.OnServerTick sets CalculateMatrices for
    /// them). Living creatures do not, and forcing the live animator (GORE_ARCHITECTURE risk #1: OnFrame(dt 0) can stop an
    /// animation a tick early and fire its stop listener) could disturb the creature. Instead a private SHADOW animator over the
    /// same shape is synced to the live running-animation state (frame, easing, weights) and evaluated: the live animator is
    /// only read, never written. If anything fails the rest pose is used (<see cref="UseShadowAnimator"/> = false forces it).
    /// </summary>
    internal sealed class ServerPose
    {
        /// <summary>Code switch for risk #1 (true: shadow animator; false: rest pose only for living creatures).</summary>
        public static bool UseShadowAnimator = true;

        private sealed class Shadow
        {
            public IAnimator Live;
            public ServerAnimator Anim;
            public long LastUseMs;
        }

        private readonly Dictionary<long, Shadow> shadows = new Dictionary<long, Shadow>();
        private readonly Dictionary<string, AnimationMetaData> dict = new Dictionary<string, AnimationMetaData>(StringComparer.OrdinalIgnoreCase);
        private readonly List<ElementPose> flat = new List<ElementPose>(128);
        private readonly float[] bindTmp = new float[16];   // v06p-gorefix
        private readonly ILogger log;
        private const int MaxShadows = 24;

        public ServerPose(ILogger log) { this.log = log; }

        public enum Source { Live, Shadow, Rest }

        /// <summary>Fills <paramref name="mats"/> (length >= 16 * info.Count). Never throws.</summary>
        public Source Evaluate(Entity e, BodyShapeInfo info, float[] mats, long nowMs) => Evaluate(e, info, mats, nowMs, false);

        /// <summary>Like <see cref="Evaluate(Entity, BodyShapeInfo, float[], long)"/> but always through the shadow animator (an entity that died during this event: its server matrices were never computed).</summary>
        public Source EvaluateShadow(Entity e, BodyShapeInfo info, float[] mats, long nowMs) => Evaluate(e, info, mats, nowMs, true);

        private Source Evaluate(Entity e, BodyShapeInfo info, float[] mats, long nowMs, bool forceShadow)
        {
            try
            {
                if (e?.AnimManager?.Animator is AnimatorBase live && live.RootPoses != null)
                {
                    // v0.5: on a client (shot prediction) the live animator is the one being drawn: always use it
                    bool client = e.World?.Side == EnumAppSide.Client;
                    bool useLive = !forceShadow && (client || !e.Alive || e.requirePosesOnServer);
                    // v06p-gorefix: a pose tree shared through the AnimationCache (every unsevered corpse of a type) holds the pose
                    // of the type's entity ticked LAST, not this one's (PoseMatrices): on the server use the shadow for those
                    if (useLive && !client && PoseMatrices.IsSharedTree(e.Api, live.RootPoses)) useLive = false;
                    if (useLive)
                    {
                        // v06p-gorefix: on the client, this entity's own joint matrices (what its mesh is drawn with)
                        if (client && PoseMatrices.FillAll(live, info, mats, flat, bindTmp)) return Source.Live;
                        if (client && PoseMatrices.IsSharedTree(e.Api, live.RootPoses)) { Array.Copy(info.RestMats, mats, Math.Min(info.RestMats.Length, mats.Length)); return Source.Rest; }   // v06r-gorebal GORE-1: a shared tree holds another creature's pose
                        if (CopyPoses(live.RootPoses, info, mats)) return Source.Live;
                    }
                    else if (UseShadowAnimator && live is ClientAnimator ca)
                    {
                        ServerAnimator sh = GetShadow(e, ca, nowMs);
                        if (sh != null && Sync(ca, sh) && CopyPoses(sh.RootPoses, info, mats)) return Source.Shadow;
                    }
                }
            }
            catch (Exception ex)
            {
                SafeRun.Warn(log, "server.gore-pose", "Gore: pose evaluation failed, using the rest pose", ex);
                shadows.Remove(e?.EntityId ?? 0);
            }
            Array.Copy(info.RestMats, mats, Math.Min(info.RestMats.Length, mats.Length));
            return Source.Rest;
        }

        public void Forget(long entityId) => shadows.Remove(entityId);

        public void Clear() => shadows.Clear();

        private ServerAnimator GetShadow(Entity e, ClientAnimator live, long nowMs)
        {
            if (shadows.TryGetValue(e.EntityId, out Shadow s) && ReferenceEquals(s.Live, live))
            {
                s.LastUseMs = nowMs;
                return s.Anim;
            }
            RunningAnimation[] la = live.Animations;
            var animations = new Animation[la?.Length ?? 0];
            for (int i = 0; i < animations.Length; i++) animations[i] = la[i].Animation;
            var anim = new ServerAnimator(() => 1.0, animations, live.RootElements, live.jointsById, null, true);
            if (shadows.Count >= MaxShadows)
            {
                long oldestId = 0, oldestMs = long.MaxValue;
                foreach (var kv in shadows) if (kv.Value.LastUseMs < oldestMs) { oldestMs = kv.Value.LastUseMs; oldestId = kv.Key; }
                shadows.Remove(oldestId);
            }
            shadows[e.EntityId] = new Shadow { Live = live, Anim = anim, LastUseMs = nowMs };
            return anim;
        }

        /// <summary>
        /// Copies the live running state into the shadow and computes its matrices. Pass 1 activates every live running
        /// animation (StartFrameOnce = the live frame), pass 2 patches easing / iterations / flags and evaluates with dt 0.
        /// </summary>
        private bool Sync(ClientAnimator live, ServerAnimator sh)
        {
            RunningAnimation[] la = live.Animations, sa = sh.Animations;
            if (la == null || sa == null || la.Length != sa.Length) return false;
            dict.Clear();
            for (int i = 0; i < la.Length; i++)
            {
                RunningAnimation l = la[i];
                RunningAnimation s = sa[i];
                if (s.Active || s.Running) s.Stop();
                s.Active = false; s.Running = false;
                if (l == null || l.meta == null || !(l.Running || l.Active)) continue;
                AnimationMetaData m = l.meta.Clone();
                m.StartFrameOnce = l.CurrentFrame;
                dict[l.Animation.Code] = m;
            }
            sh.CalculateMatrices = false;
            sh.OnFrame(dict, 0f);
            for (int i = 0; i < la.Length; i++)
            {
                RunningAnimation l = la[i], s = sa[i];
                if (l == null || !(l.Running || l.Active)) continue;
                s.CurrentFrame = l.CurrentFrame;
                s.EasingFactor = l.EasingFactor;
                s.BlendedWeight = l.BlendedWeight;
                s.Iterations = l.Iterations;
                s.ShouldRewind = l.ShouldRewind;
                s.ShouldPlayTillEnd = l.ShouldPlayTillEnd;
                s.Running = true;
                s.Active = l.Active;
                if (!l.Active) dict.Remove(l.Animation.Code);
            }
            sh.CalculateMatrices = true;
            sh.OnFrame(dict, 0f);
            return true;
        }

        private bool CopyPoses(List<ElementPose> roots, BodyShapeInfo info, float[] mats)
        {
            flat.Clear();
            Flatten(roots);
            if (flat.Count != info.Count) return false;
            for (int i = 0; i < flat.Count; i++)
            {
                ElementPose p = flat[i];
                if (!ReferenceEquals(p.ForElement, info.Elements[i]) || p.AnimModelMatrix == null) return false;
                Array.Copy(p.AnimModelMatrix, 0, mats, i * 16, 16);
            }
            return true;
        }

        private void Flatten(List<ElementPose> poses)
        {
            if (poses == null) return;
            for (int i = 0; i < poses.Count; i++)
            {
                flat.Add(poses[i]);
                Flatten(poses[i].ChildElementPoses);
            }
        }
    }
}
