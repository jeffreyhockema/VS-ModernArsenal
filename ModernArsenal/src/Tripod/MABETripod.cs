using System;
using System.Collections.Generic;
using System.Text;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using ModernArsenal.Firearms;
using ModernArsenal.Shared;

namespace ModernArsenal.Tripod
{
    /// <summary>
    /// M192 tripod block entity: holds the mounted gun (one slot, the gun keeps every attribute: rounds, attachments, finish, wear)
    /// and is the vanilla mount seat of its gunner (IMountableSeat / IMountable, the same mechanism as the vanilla bed:
    /// <c>EntityAgent.TryMount</c> syncs the mount through the player's watched attribute "mountedOn", the physics keep the
    /// gunner on <see cref="SeatPosition"/>, the seat's own controls receive his movement keys).
    ///
    /// Authority: every change happens on the server (<see cref="OnInteract"/>) and reaches clients through MarkDirty; the client
    /// never mounts on its own. One operator at a time (<see cref="CanMount"/> only admits the entity the server armed it for).
    /// The gun lives ONLY in this slot while mounted: breaking / removing the block drops it once (<see cref="DropGun"/> empties
    /// the slot first), a disconnect, death, teleport or chunk unload ends manning (TripodModSystem watchdog + events), and a
    /// mount is never restored from a save (<see cref="GetMountable"/> refuses stale server-side lookups).
    /// </summary>
    public class MABETripod : BlockEntity, IMountableSeat, IMountable
    {
        public const string MountableClass = "matripod";
        private const string LogCtx = "tripod";

        internal static readonly HashSet<MABETripod> ServerLive = new HashSet<MABETripod>();
        internal static readonly HashSet<MABETripod> ClientLive = new HashSet<MABETripod>();

        private readonly InventoryGeneric inv;
        private readonly EntityControls controls = new EntityControls();
        private readonly EntityPos seatPos = new EntityPos();
        private readonly Vec3f eye = new Vec3f();
        private static readonly AnimationMetaData SitMeta = new AnimationMetaData { Code = "sitflooridle", Animation = "sitflooridle", BlendMode = EnumAnimationBlendMode.Average, EaseInSpeed = 2f, EaseOutSpeed = 4f }.Init();

        private long operatorId;
        private string operatorUid;
        private TripodStance stance;
        private string side = "north";
        private long armedFor;            // server: the entity a pending TryMount is for (the only one CanMount admits)
        private bool released;            // block removed / unloaded: no more MarkDirty
        private TripodGunRenderer renderer;

        /// <summary>The entity mounted on this seat (both sides; set by DidMount / DidUnmount).</summary>
        public EntityAgent MountedBy;

        public MABETripod()
        {
            inv = new InventoryGeneric(1, null, null);
        }

        public ItemSlot GunSlot => inv[0];
        public bool HasGun => !inv[0].Empty;
        public long OperatorId => operatorId;
        public TripodStance Stance => stance;
        public string Side => side;
        public TripodArc Arc => TripodConfig.Current.ArcFor(TripodArc.YawOfFacing(side));

        /// <summary>True when <paramref name="e"/> is this tripod's gunner (mounted on it and registered as its operator).</summary>
        public bool IsOperator(EntityAgent e) => e != null && MountedBy == e && operatorId == e.EntityId;

        // ================================================================== lifecycle

        public override void Initialize(ICoreAPI api)
        {
            base.Initialize(api);
            side = Block?.Variant?["side"] ?? "north";
            inv.LateInitialize("matripod-" + Pos, api);
            inv.Pos = Pos;
            inv.SlotModified += OnSlotModified;
            controls.OnAction = OnSeatControls;
            if (api.Side == EnumAppSide.Server)
            {
                // A freshly loaded tripod has no gunner: mounts are never restored from a save (GetMountable refuses them too).
                if (MountedBy == null) { operatorId = 0; operatorUid = null; }
                ServerLive.Add(this);
            }
            else if (api is ICoreClientAPI capi)
            {
                ClientLive.Add(this);
                renderer = new TripodGunRenderer(capi, this);
            }
        }

        private void OnSlotModified(int slotId)
        {
            // Every shot changes the gun's attributes (rounds, seq, wear): data-only sync, the block mesh never changes.
            if (Api?.Side == EnumAppSide.Server) MarkDirty(false);
        }

        public override void OnBlockBroken(IPlayer byPlayer = null)
        {
            ReleaseOperator();
            base.OnBlockBroken(byPlayer);
        }

        public override void OnBlockRemoved()
        {
            released = true;
            ReleaseOperator();
            DropGun();   // broken, exploded or replaced: the gun drops exactly once (the slot is emptied first)
            Forget();
            base.OnBlockRemoved();
        }

        public override void OnBlockUnloaded()
        {
            released = true;
            ReleaseOperator();
            Forget();
            base.OnBlockUnloaded();
        }

        /// <summary>Client: releases the renderer (its GPU meshes) without removing the block entity.</summary>
        internal void DisposeRenderer()
        {
            renderer?.Dispose();
            renderer = null;
        }

        private void Forget()
        {
            ServerLive.Remove(this);
            ClientLive.Remove(this);
            renderer?.Dispose();
            renderer = null;
        }

        /// <summary>Server: spawns the mounted gun as an item at the tripod (idempotent).</summary>
        internal void DropGun()
        {
            if (Api?.Side != EnumAppSide.Server || inv[0].Empty) return;
            ItemStack st = inv[0].TakeOutWhole();
            if (st == null) return;
            Api.World.SpawnItemEntity(st, Pos.ToVec3d().Add(0.5, 0.6, 0.5));
            Api.Logger.Audit("[ModernArsenal] tripod at {0} dropped its {1}", Pos, st.Collectible?.Code);
        }

        // ================================================================== save / sync

        public override void ToTreeAttributes(ITreeAttribute tree)
        {
            base.ToTreeAttributes(tree);
            if (inv[0].Itemstack != null) tree.SetItemstack("gun", inv[0].Itemstack);
            else tree.RemoveAttribute("gun");
            tree.SetLong("op", operatorId);
            if (operatorUid != null) tree.SetString("opuid", operatorUid); else tree.RemoveAttribute("opuid");
            tree.SetInt("stance", (int)stance);
        }

        public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor worldForResolving)
        {
            base.FromTreeAttributes(tree, worldForResolving);
            ItemStack st = tree.GetItemstack("gun");
            if (st != null && !st.ResolveBlockOrItem(worldForResolving)) st = null;
            inv[0].Itemstack = st;   // direct set: no MarkDirty loop
            operatorId = tree.GetLong("op");
            operatorUid = tree.GetString("opuid");
            int s = tree.GetInt("stance");
            stance = s >= 0 && s <= 2 ? (TripodStance)s : TripodStance.None;
            renderer?.MarkGunChanged();
        }

        public override void OnStoreCollectibleMappings(Dictionary<int, AssetLocation> blockIdMapping, Dictionary<int, AssetLocation> itemIdMapping)
        {
            base.OnStoreCollectibleMappings(blockIdMapping, itemIdMapping);
            ItemStack st = inv[0].Itemstack;
            if (st?.Collectible == null) return;
            if (st.Class == EnumItemClass.Item) itemIdMapping[st.Item.Id] = st.Item.Code; else blockIdMapping[st.Block.Id] = st.Block.Code;
            st.Collectible.OnStoreCollectibleMappings(Api.World, inv[0], blockIdMapping, itemIdMapping);
        }

        public override void OnLoadCollectibleMappings(IWorldAccessor worldForNewMappings, Dictionary<int, AssetLocation> oldBlockIdMapping, Dictionary<int, AssetLocation> oldItemIdMapping, int schematicSeed, bool resolveImports)
        {
            base.OnLoadCollectibleMappings(worldForNewMappings, oldBlockIdMapping, oldItemIdMapping, schematicSeed, resolveImports);
            ItemStack st = inv[0].Itemstack;
            if (st == null) return;
            if (!st.FixMapping(oldBlockIdMapping, oldItemIdMapping, worldForNewMappings)) { inv[0].Itemstack = null; return; }
            st.Collectible?.OnLoadCollectibleMappings(worldForNewMappings, inv[0], oldBlockIdMapping, oldItemIdMapping, resolveImports);
        }

        public override void GetBlockInfo(IPlayer forPlayer, StringBuilder dsc)
        {
            base.GetBlockInfo(forPlayer, dsc);
            ItemStack st = inv[0].Itemstack;
            if (st == null) { dsc.AppendLine(Lang.Get("modernarsenal:tripod-info-empty")); return; }
            dsc.AppendLine(Lang.Get("modernarsenal:tripod-info-gun", st.GetName(), GunStackUtil.GetAmmo(st)));
            if (operatorId != 0)
            {
                string who = (Api.World.GetEntityById(operatorId) as EntityPlayer)?.Player?.PlayerName ?? "?";
                dsc.AppendLine(Lang.Get("modernarsenal:tripod-info-manned", who));
            }
        }

        // ================================================================== interaction (server authoritative)

        /// <summary>Right click on the tripod. Client: true when the server should hear about it. Server: does it.</summary>
        private long lastServerActMs = long.MinValue / 2;   // v06-integration: server interaction throttle

        public bool OnInteract(IPlayer byPlayer)
        {
            EntityPlayer ep = byPlayer?.Entity;
            if (ep == null || !ep.Alive) return false;
            ItemSlot hand = byPlayer.InventoryManager?.ActiveHotbarSlot;
            ItemStack held = hand?.Itemstack;
            var input = new TripodInput
            {
                Enabled = TripodConfig.Current.Enabled,
                HasGun = HasGun,
                Manned = Api.Side == EnumAppSide.Server ? OperatorAlive() : operatorId != 0,
                Sneaking = ep.Controls.ShiftKey || ep.Controls.Sneak,
                HandEmpty = held == null,
                HandIsGun = held?.Collectible is MAItemFirearm,
                HandFits = Fits(held),
                PlayerMounted = ep.MountedOn != null,
                Stance = DetectStance(),
            };
            TripodAction act = TripodRules.Resolve(input);
            if (act == TripodAction.None) return false;
            if (byPlayer.WorldData?.CurrentGameMode == EnumGameMode.Spectator) return false;

            if (Api.Side == EnumAppSide.Client)
            {
                string err = ErrorKey(act);
                if (err != null && Api is ICoreClientAPI capi) capi.TriggerIngameError(this, "matripod-" + act, Lang.Get("modernarsenal:" + err));
                return true;   // the server decides; the BE / mount sync redraws
            }
            if (byPlayer is not IServerPlayer sp) return true;
            // v06-integration (v06-reliability pattern): only Playing players, and at most one server action per 150 ms per tripod (interaction spam
            // would mount / unmount and sync the block entity per packet)
            if (sp.ConnectionState != EnumClientState.Playing) return true;
            long nowMs = Api.World.ElapsedMilliseconds;
            if (nowMs - lastServerActMs < 150) return true;
            lastServerActMs = nowMs;
            try { ServerAct(sp, act, hand); }
            catch (Exception e) { SafeRun.Warn(Api.Logger, "server." + LogCtx, "Tripod interaction failed at " + Pos, e); }
            return true;
        }

        private static string ErrorKey(TripodAction act) => act switch
        {
            TripodAction.Busy => "tripod-err-busy",
            TripodAction.NoRoom => "tripod-err-noroom",
            TripodAction.WrongGun => "tripod-err-wronggun",
            TripodAction.Disabled => "tripod-err-disabled",
            _ => null,
        };

        private void ServerAct(IServerPlayer sp, TripodAction act, ItemSlot hand)
        {
            if (ErrorKey(act) != null) return;   // the client already showed why
            EntityPlayer ep = sp.Entity;
            // reach: vanilla checks block interaction range too; this guards against a stale or forged selection
            if (ep.Pos.XYZ.Add(ep.LocalEyePos).SquareDistanceTo(Pos.ToVec3d().Add(0.5, 0.5, 0.5)) > 7 * 7) return;
            var access = act == TripodAction.PickUp ? EnumBlockAccessFlags.BuildOrBreak : EnumBlockAccessFlags.Use;
            if (!Api.World.Claims.TryAccess(sp, Pos, access)) return;

            switch (act)
            {
                case TripodAction.MountGun:
                {
                    if (hand?.Itemstack == null || !Fits(hand.Itemstack) || HasGun) return;
                    ItemStack one = hand.TakeOut(1);
                    if (one == null) return;
                    inv[0].Itemstack = one;
                    hand.MarkDirty();
                    inv[0].MarkDirty();
                    Sound("game:sounds/player/build", 0.7f);
                    Api.Logger.Audit("[ModernArsenal] {0} mounted {1} on the tripod at {2}", sp.PlayerName, one.Collectible?.Code, Pos);
                    break;
                }
                case TripodAction.TakeGun:
                {
                    if (!HasGun || OperatorAlive()) return;
                    ItemStack st = inv[0].TakeOutWhole();
                    inv[0].MarkDirty();
                    if (st != null && !sp.InventoryManager.TryGiveItemstack(st, true)) Api.World.SpawnItemEntity(st, Pos.ToVec3d().Add(0.5, 0.6, 0.5));
                    Sound("game:sounds/player/build", 0.6f);
                    Api.Logger.Audit("[ModernArsenal] {0} took {1} from the tripod at {2}", sp.PlayerName, st?.Collectible?.Code, Pos);
                    break;
                }
                case TripodAction.PickUp:
                {
                    if (HasGun || OperatorAlive()) return;
                    Block item = Api.World.GetBlock(new AssetLocation(ArsenalIds.ModId, "tripod-m192-north")) ?? Block;
                    var st = new ItemStack(item);
                    Api.World.BlockAccessor.SetBlock(0, Pos);
                    Api.World.BlockAccessor.TriggerNeighbourBlockUpdate(Pos);
                    if (!sp.InventoryManager.TryGiveItemstack(st, true)) Api.World.SpawnItemEntity(st, Pos.ToVec3d().Add(0.5, 0.3, 0.5));
                    Sound("game:sounds/block/heavymetal-hit", 0.4f);
                    break;
                }
                case TripodAction.Man:
                {
                    if (!HasGun || OperatorAlive() || ep.MountedOn != null) return;
                    if (!TripodConfig.Current.Enabled) return;
                    TripodStance s = DetectStance();
                    if (s == TripodStance.None) return;
                    stance = s;
                    armedFor = ep.EntityId;
                    bool ok;
                    try { ok = ep.TryMount(this); }
                    finally { armedFor = 0; }
                    if (!ok) { stance = TripodStance.None; return; }
                    MarkDirty(false);
                    break;
                }
            }
        }

        /// <summary>True when the stack is a gun this tripod takes (block attribute mountableGuns, by gun id: the M249).</summary>
        public bool Fits(ItemStack st)
        {
            if (st?.Collectible is not MAItemFirearm) return false;
            string id = FirearmProps.FromStack(st).GunId;
            string[] ok = Block?.Attributes?["mountableGuns"].AsArray<string>(null);
            if (ok == null || ok.Length == 0) return id == "m249";
            return Array.IndexOf(ok, id) >= 0;
        }

        /// <summary>The stance a gunner would take now, from the column behind the tripod (TripodGeometry.StanceFor).</summary>
        public TripodStance DetectStance()
        {
            BlockFacing f = BlockFacing.FromCode(side) ?? BlockFacing.NORTH;
            BlockPos b = Pos.AddCopy(f.Opposite);
            IBlockAccessor ba = Api.World.BlockAccessor;
            bool Free(BlockPos p)
            {
                Cuboidf[] boxes = ba.GetBlock(p).GetCollisionBoxes(ba, p);
                return boxes == null || boxes.Length == 0;
            }
            bool Solid(BlockPos p)
            {
                Cuboidf[] boxes = ba.GetBlock(p).GetCollisionBoxes(ba, p);
                if (boxes == null) return false;
                foreach (Cuboidf c in boxes) if (c.Y2 >= 0.5f) return true;
                return false;
            }
            BlockPos below = b.DownCopy(), below2 = b.DownCopy(2);
            return TripodGeometry.StanceFor(Free(b), Free(below), Solid(below), Solid(below2));
        }

        private void Sound(string path, float vol)
        {
            ModernArsenal.Shared.SoundUtil.PlayTunedAt(Api.World, new AssetLocation(path), Pos.X + 0.5, Pos.Y + 0.4, Pos.Z + 0.5, null, true, 16f, vol);
        }

        /// <summary>Server: a live operator is mounted here (stale state is cleared on the way).</summary>
        private bool OperatorAlive()
        {
            if (MountedBy == null) { if (operatorId != 0) ClearOperator(); return false; }
            if (!MountedBy.Alive || MountedBy.MountedOn != this) { ReleaseOperator(); return false; }
            return true;
        }

        // ================================================================== operator bookkeeping

        /// <summary>Ends manning (both sides; on the server the unmount syncs to the client through the watched attribute).</summary>
        public void ReleaseOperator()
        {
            EntityAgent m = MountedBy;
            if (m != null && m.MountedOn == this)
            {
                try { m.TryUnmount(); }
                catch (Exception e) { SafeRun.Warn(Api?.Logger, "tripod.unmount", "Tripod unmount failed at " + Pos, e); }
            }
            if (MountedBy != null || operatorId != 0) ClearOperator();
        }

        private void ClearOperator()
        {
            MountedBy = null;
            operatorId = 0;
            operatorUid = null;
            if (Api?.Side == EnumAppSide.Server && !released) MarkDirty(false);
        }

        /// <summary>Server watchdog (TripodModSystem, 1 s): drops a gunner who left, died, teleported or lost his mount.</summary>
        internal void Watch()
        {
            if (MountedBy == null) { if (operatorId != 0) ClearOperator(); return; }
            bool online = MountedBy is not EntityPlayer ep || (ep.Player is IServerPlayer sp && sp.ConnectionState == EnumClientState.Playing);
            EntityPos seat = SeatPosition;
            double dist = MountedBy.Pos.XYZ.DistanceTo(seat.XYZ);
            if (!TripodRules.OperatorValid(online, MountedBy.Alive, MountedBy.MountedOn == this, dist, TripodConfig.Current.Enabled)) ReleaseOperator();
        }

        // ================================================================== geometry

        /// <summary>The gun's current yaw: the operator's look yaw clamped to the traverse, or straight ahead.</summary>
        public double GunYaw(out double elevation)
        {
            TripodArc arc = Arc;
            EntityAgent op = MountedBy;
            if (op == null) { elevation = 0; return arc.CentreYaw; }
            elevation = arc.ElevationOf(op.Pos.Pitch);
            return arc.ClampYaw(op.Pos.Yaw);
        }

        /// <summary>World position of a point of the mounted gun's shape (units), e.g. the muzzle / eject mount points (effects).</summary>
        public Vec3d GunPointWorld(double sx, double sy, double sz)
        {
            double yaw = GunYaw(out double elev);
            TripodGeometry.GunPoint(sx, sy, sz, yaw, elev, out double x, out double y, out double z);
            return new Vec3d(Pos.X + x, Pos.InternalY + y, Pos.Z + z);
        }

        // ================================================================== IMountableSeat / IMountable

        public EntityPos SeatPosition
        {
            get
            {
                double yaw = GunYaw(out _);
                TripodGeometry.SeatOffset(yaw, stance == TripodStance.None ? TripodStance.Ground : stance, out double x, out double y, out double z);
                seatPos.SetPos(Pos);
                seatPos.Add(x, y, z);
                // constant: vanilla pushes the camera by changes of the seat yaw (first person), so it must not follow the gunner
                seatPos.Yaw = (float)Arc.CentreYaw;
                seatPos.Pitch = 0f;
                seatPos.Roll = 0f;
                return seatPos;
            }
        }

        public EntityPos Position => SeatPosition;
        public double StepPitch => 0.0;
        public Entity Controller => MountedBy;
        public Entity OnEntity => null;
        public EntityControls ControllingControls => null;
        private IMountableSeat[] seats;
        public IMountableSeat[] Seats => seats ??= new IMountableSeat[] { this };
        public bool AnyMounted() => MountedBy != null;

        public SeatConfig Config { get => null; set { } }
        public string SeatId { get => "tripod-0"; set { } }
        public long PassengerEntityIdForInit { get => operatorId; set { } }
        public bool DoTeleportOnUnmount { get; set; } = true;
        public Entity Entity => null;
        Entity IMountableSeat.Passenger => MountedBy;
        public IMountable MountSupplier => this;
        public bool CanControl => false;
        public EnumMountAngleMode AngleMode => EnumMountAngleMode.Unaffected;
        /// <summary>Ground: vanilla floor-sit body; emplaced: none (the gun's third-person aim / hold pose stands the gunner up).</summary>
        public AnimationMetaData SuggestedAnimation => stance == TripodStance.Ground ? SitMeta : null;
        public bool SkipIdleAnimation => true;
        public float FpHandPitchFollow => 1f;
        public Vec3f LocalEyePos
        {
            get
            {
                eye.Set(0f, (float)TripodGeometry.EyeHeight(stance == TripodStance.None ? TripodStance.Ground : stance), 0f);
                return eye;
            }
        }
        public Matrixf RenderTransform => null;
        public EntityControls Controls => controls;

        public void MountableToTreeAttributes(TreeAttribute tree)
        {
            tree.SetString("className", MountableClass);
            tree.SetInt("posx", Pos.X);
            tree.SetInt("posy", Pos.InternalY);
            tree.SetInt("posz", Pos.Z);
            if (operatorUid != null) tree.SetString("uid", operatorUid);
        }

        /// <summary>
        /// Server: only the entity <see cref="OnInteract"/> armed this mount for, and only while nobody mans it. Client: follows the
        /// server (an observer's client mounts other players from their synced watched attribute) unless someone else is seated.
        /// </summary>
        public bool CanMount(EntityAgent entityAgent)
        {
            if (entityAgent == null) return false;
            if (MountedBy != null && MountedBy != entityAgent) return false;
            if (Api?.Side == EnumAppSide.Server) return armedFor != 0 && armedFor == entityAgent.EntityId && HasGun;
            return true;
        }

        public bool CanUnmount(EntityAgent entityAgent) => true;

        public void DidMount(EntityAgent entityAgent)
        {
            if (MountedBy != null && MountedBy != entityAgent) { entityAgent.TryUnmount(); return; }
            if (MountedBy == entityAgent) return;
            MountedBy = entityAgent;
            operatorId = entityAgent.EntityId;
            operatorUid = (entityAgent as EntityPlayer)?.PlayerUID;
            controls.StopAllMovement();
            if (Api?.Side == EnumAppSide.Server) MarkDirty(false);
            else if (Api is ICoreClientAPI capi && capi.World.Player?.Entity == entityAgent) TripodClient.Instance?.OnLocalMounted(this);
        }

        public void DidUnmount(EntityAgent entityAgent)
        {
            if (MountedBy != entityAgent && MountedBy != null) return;
            MountedBy = null;
            operatorId = 0;
            operatorUid = null;
            controls.StopAllMovement();
            if (Api?.Side == EnumAppSide.Server)
            {
                if (DoTeleportOnUnmount) StepOff(entityAgent);
                if (!released) MarkDirty(false);
            }
            else if (Api is ICoreClientAPI capi && capi.World.Player?.Entity == entityAgent) TripodClient.Instance?.OnLocalUnmounted();
        }

        /// <summary>Server: puts the gunner on his feet behind the tripod (the seat can be a few cm into the floor).</summary>
        private void StepOff(EntityAgent e)
        {
            try
            {
                if (!e.Alive) return;   // dead: the respawn places him
                BlockFacing f = BlockFacing.FromCode(side) ?? BlockFacing.NORTH;
                BlockPos behind = Pos.AddCopy(f.Opposite);
                if (stance == TripodStance.Emplaced) behind = behind.DownCopy();
                var spots = new List<Vec3d> { behind.ToVec3d().Add(0.5, 0.01, 0.5) };
                foreach (BlockFacing h in BlockFacing.HORIZONTALS) spots.Add(behind.AddCopy(h).ToVec3d().Add(0.5, 0.01, 0.5));
                foreach (Vec3d v in spots)
                {
                    if (Api.World.CollisionTester.IsColliding(Api.World.BlockAccessor, e.CollisionBox, v, false)) continue;
                    if (v.DistanceTo(e.Pos.XYZ) < 0.05) return;
                    // a disconnecting player gets no teleport packet: only his saved position moves
                    if (e is EntityPlayer ep && ep.Player is IServerPlayer sp && sp.ConnectionState != EnumClientState.Playing) e.Pos.SetPos(v);
                    else e.TeleportTo(v);
                    return;
                }
            }
            catch (Exception ex) { SafeRun.Warn(Api.Logger, "tripod.stepoff", "Tripod step-off failed at " + Pos, ex); }
        }

        /// <summary>Seat controls (the gunner's movement keys go here while mounted): sneak or any movement key ends manning.</summary>
        private void OnSeatControls(EnumEntityAction action, bool on, ref EnumHandling handled)
        {
            if (!on || !TripodRules.DismountsOn((int)action)) return;
            EntityAgent m = MountedBy;
            controls.StopAllMovement();
            if (m == null) return;
            try { m.TryUnmount(); }
            catch (Exception e) { SafeRun.Warn(Api?.Logger, "tripod.keys", "Tripod dismount failed", e); }
            handled = EnumHandling.PassThrough;
        }

        /// <summary>Mountable instancer (api.RegisterMountable): rebuilds the seat from the player's "mountedOn" watched attribute.</summary>
        public static IMountableSeat GetMountable(IWorldAccessor world, TreeAttribute tree)
        {
            if (world == null || tree == null) return null;
            var pos = new BlockPos(tree.GetInt("posx"), tree.GetInt("posy"), tree.GetInt("posz"));
            if (world.BlockAccessor.GetBlockEntity(pos) is not MABETripod be) return null;
            if (world.Side == EnumAppSide.Server)
            {
                // Never restore a mount on the server from a saved / stale attribute (login after a crash, chunk reload): only the
                // operator that is mounted right now resolves (the watched-attribute echo of a fresh TryMount).
                string uid = tree.GetString("uid");
                if (be.MountedBy == null || uid == null || uid != be.operatorUid) return null;
            }
            return be;
        }
    }
}
