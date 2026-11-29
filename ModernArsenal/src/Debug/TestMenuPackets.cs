using ProtoBuf;

namespace ModernArsenal.Debug
{
    public static class TestMenuIds
    {
        /// <summary>Network channel of the test menu (registered on both sides).</summary>
        public const string Channel = "modernarsenal-testmenu";
        /// <summary>Hotkey code of the dialog (rebindable in Settings, Controls).</summary>
        public const string Hotkey = "modernarsenal-testmenu";
        /// <summary>Entity attribute: the entity was spawned by the test menu (removed by "Clear spawned").</summary>
        public const string AttrSpawned = "ma:testspawned";
        /// <summary>Entity attribute (string): creature mode, "inert", "passive", "normal" or "aggressive".</summary>
        public const string AttrMode = "ma:testmode";
        /// <summary>Entity attribute (string): UID of the player the creature was spawned for (aggressive target).</summary>
        public const string AttrOwner = "ma:testowner";
    }

    /// <summary>Operation ids of <see cref="TestMenuActionPacket"/>.</summary>
    public static class TestOp
    {
        public const int StateRequest = 0;
        /// <summary>Code = gun item path ("gun-m4a1"): the gun loaded to a full magazine + 2 stacks of its ammo.</summary>
        public const int GiveGun = 1;
        public const int GiveAllGuns = 2;
        public const int RefillHeld = 3;
        /// <summary>A = max stacks.</summary>
        public const int MaxAmmoHeld = 4;
        /// <summary>Code = item/block path or "game:linensack" style whitelisted code, A = stacks.</summary>
        public const int GiveItem = 5;
        public const int EquipBags = 6;
        public const int FullKit = 7;
        public const int SpawnDummy = 8;
        /// <summary>Code = creature entity code, A = count, B = distance, C = mode (0 inert, 1 passive, 2 normal, 3 aggressive).</summary>
        public const int SpawnCreature = 9;
        /// <summary>A = radius in blocks (0 = unlimited), B = 1 also removes other players' test entities (default: only your own).</summary>
        public const int ClearSpawned = 10;
        /// <summary>A = toggle (TestToggle), B = 0/1.</summary>
        public const int SetToggle = 11;
        /// <summary>A = 0 day, 1 night.</summary>
        public const int SetTime = 12;
        public const int ClearWeather = 13;
        /// <summary>v052-soundtest: Code = sound test id; overwrites hotbar slots 1..N with the test's loadout (gun loaded, ammo, grenades ...).</summary>
        public const int SoundTestEquip = 14;
        /// <summary>v052-soundtest: Code = sound test id; replaces the player's own spawned test entities by the test's setup (dummy, creature, targets).</summary>
        public const int SoundTestSetup = 15;
    }

    public static class TestToggle
    {
        public const int InfiniteAmmo = 0;
        public const int NoDurability = 1;
        public const int God = 2;
    }

    public static class CreatureMode
    {
        public const int Inert = 0;
        public const int Passive = 1;
        public const int Normal = 2;
        public const int Aggressive = 3;
        public const int Count = 4;
    }

    /// <summary>Client to server: one test-menu action. The server re-validates the privilege and every parameter.</summary>
    [ProtoContract]
    public class TestMenuActionPacket
    {
        [ProtoMember(1)] public int Op;
        [ProtoMember(2)] public string Code;
        [ProtoMember(3)] public int A;
        [ProtoMember(4)] public int B;
        [ProtoMember(5)] public int C;
    }

    /// <summary>Server to client: the player's toggle state plus a short feedback line (already localised).</summary>
    [ProtoContract]
    public class TestMenuReplyPacket
    {
        [ProtoMember(1)] public bool InfiniteAmmo;
        [ProtoMember(2)] public bool NoDurability;
        [ProtoMember(3)] public bool God;
        [ProtoMember(4)] public string Message;
    }

    /// <summary>Server to client: open the dialog (used by <c>/arsenal menu</c>, so it also works on a dedicated server).</summary>
    [ProtoContract]
    public class TestMenuOpenPacket
    {
    }

    /// <summary>Server to nearby clients: a hit on a target dummy (the client shows floating numbers and the stats line).</summary>
    [ProtoContract]
    public class DummyHitPacket
    {
        [ProtoMember(1)] public long EntityId;
        [ProtoMember(2)] public float Damage;
        [ProtoMember(3)] public bool Headshot;
        /// <summary>Hit height above the dummy's feet in blocks.</summary>
        [ProtoMember(4)] public float HitY;
    }
}
