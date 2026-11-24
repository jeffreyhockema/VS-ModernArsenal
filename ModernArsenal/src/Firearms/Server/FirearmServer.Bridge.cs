using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using ModernArsenal.Bridge;
using ModernArsenal.Config;
using ModernArsenal.Firearms.Net;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Server
{
    /// <summary>v07-bridge: the server's corroded-round misfire and the bridge noise push of a shot (hooks in FirearmServer.cs / .Launchers.cs).</summary>
    public partial class FirearmServer
    {
        /// <summary>
        /// A corroded round that misfires: the round is already taken out of the magazine, nothing leaves the gun, and the gun jams (R clears
        /// it, like any jam). The roll is the shot seed's (server salt + server-counted shot index) so the shooter's client predicts it. Does
        /// the bookkeeping the normal path does after consuming a round (Seq, shot index, last shot time). Returns true when the shot is over.
        /// </summary>
        private bool MisfireNow(IServerPlayer player, ItemSlot slot, ItemStack stack, FirearmProps props, FirePacket p, ShooterState st, long now, string loadedType, int shotSeed, Vec3d origin)
        {
            if (!CorrodedRounds.IsCorroded(loadedType) || !CorrodedRounds.Misfires(shotSeed, ArsenalConfig.Current.CorrodedMisfireChance)) return false;
            GunStackUtil.SetSeq(stack, p.Seq);
            ShotSeq.CommitShot(stack, sapi.World.Rand);
            st.LastShotMs = now;
            GunStackUtil.SetJammed(stack, true);
            slot.MarkDirty();
            SendEvent(player, GunEvent.Jammed);
            PlayRemote(props.Sounds.Jam, origin.X, origin.Y, origin.Z, null, 16f, 1f);
            return true;
        }


    }
}
