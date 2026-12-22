using System;
using System.Collections.Generic;
using ProtoBuf;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using ModernArsenal.Gore.Shared;
using ModernArsenal.Shared;

namespace ModernArsenal.Gore.Decals
{
    /// <summary>Server -> nearby clients: an explosion happened here (scorch marks). Sent for every blast, with or without victims.</summary>
    [ProtoContract]
    public class DecalScorchPacket
    {
        [ProtoMember(1)] public double X;
        [ProtoMember(2)] public double Y;
        [ProtoMember(3)] public double Z;
        [ProtoMember(4)] public float Radius;
        [ProtoMember(5)] public int Seed;
    }

    /// <summary>
    /// W2's own small channel. The GoreFxPacket of an explosion is only sent when creatures were hit and is consumed by W1, so the
    /// scorch marks travel separately: the server adds a second listener to <see cref="GoreServerHooks.ExplosionHandler"/>
    /// (a multicast delegate; W1's handler stays first) and broadcasts this packet; clients call IGoreDecals.OnExplosion.
    /// </summary>
    public static class DecalNet
    {
        public const string Channel = "modernarsenal-decals";
        // v06r-client GORE-8: range = GoreSettings.Server.FxBroadcastRange (was a fixed 128 here, 96 for the targets)

        public static void Register(ICoreAPI api)
        {
            api.Network.RegisterChannel(Channel).RegisterMessageType<DecalScorchPacket>();
        }

        // ---------------------------------------------------------------- server

        private static ICoreServerAPI sapi;
        private static Action<GoreExplosionContext> listener;

        public static void StartServer(ICoreServerAPI api)
        {
            sapi = api;
            listener = OnExplosion;
            GoreServerHooks.ExplosionHandler += listener;
        }

        public static void StopServer()
        {
            if (listener != null) GoreServerHooks.ExplosionHandler -= listener;
            listener = null;
            sapi = null;
        }

        private static void OnExplosion(GoreExplosionContext ctx)
        {
            try
            {
                if (sapi == null || ctx?.Center == null) return;
                var pkt = new DecalScorchPacket { X = ctx.Center.X, Y = ctx.Center.Y, Z = ctx.Center.Z, Radius = ctx.InjureRadius, Seed = sapi.World.Rand.Next() };
                var ch = sapi.Network.GetChannel(Channel);
                double range = GoreSettings.Server.FxBroadcastRange, r2 = range * range;
                List<IServerPlayer> to = null;
                foreach (IPlayer p in sapi.World.AllOnlinePlayers)
                {
                    if (p is IServerPlayer sp && sp.Entity != null && sp.ConnectionState == EnumClientState.Playing && sp.Entity.Pos.SquareDistanceTo(ctx.Center) <= r2)
                        (to ??= new List<IServerPlayer>()).Add(sp);
                }
                if (to != null) ch.SendPacket(pkt, to.ToArray());   // review-2026-12: serialized once for all receivers (was once per player)
            }
            catch (Exception e) { SafeRun.Warn(sapi?.Logger, "server.gore-scorch", "Scorch packet failed", e); }
        }

        // ---------------------------------------------------------------- client

        public static void StartClient(ICoreClientAPI capi)
        {
            capi.Network.GetChannel(Channel).SetMessageHandler<DecalScorchPacket>(p =>
            {
                try
                {
                    if (p == null) return;
                    GoreClientServices.Decals?.OnExplosion(new Vec3d(p.X, p.Y, p.Z), p.Radius, p.Seed);
                }
                catch (Exception e) { SafeRun.Warn(capi.Logger, GoreIds.CtxClientDecals, "Scorch packet handling failed", e); }
            });
        }
    }
}
