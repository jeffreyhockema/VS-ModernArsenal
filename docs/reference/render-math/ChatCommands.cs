// Extracted from CmdGive.cs (VS 1.22.7, ilspycmd), starting at line 11. Read-only reference.
	public CmdGive(ServerMain server)
	{
		IChatCommandApi chatCommands = server.api.ChatCommands;
		CommandArgumentParsers parsers = server.api.ChatCommands.Parsers;
		_ = server.api;
		chatCommands.Create("giveitem").RequiresPrivilege(Privilege.gamemode).WithDescription("Give items to target")
			.WithArgs(parsers.Item("item code"), parsers.OptionalInt("quantity", 1), parsers.OptionalEntities("target"), parsers.OptionalAll("attributes"))
			.HandleWith((TextCommandCallingArgs args) => args.Parsers[2].IsMissing ? give(args.Caller.Entity, args) : CmdUtil.EntityEach(args, (Entity e) => give(e, args), 2));
		chatCommands.Create("giveblock").RequiresPrivilege(Privilege.gamemode).WithDescription("Give blocks to target")
			.WithArgs(parsers.Block("block code"), parsers.OptionalInt("quantity", 1), parsers.OptionalEntities("target"), parsers.OptionalAll("attributes"))
			.HandleWith((TextCommandCallingArgs args) => args.Parsers[2].IsMissing ? give(args.Caller.Entity, args) : CmdUtil.EntityEach(args, (Entity e) => give(e, args), 2));
	}


// Extracted from IChatCommand.cs (VS 1.22.7, ilspycmd), starting at line 133. Read-only reference.
	IChatCommand RequiresPrivilege(string privilege);

	/// <summary>
	/// This command can only be run if the caller is a player
	/// </summary>
	/// <returns></returns>
	IChatCommand RequiresPlayer();

	/// <summary>
	/// Define/Modify a subcommnad. Returns a new subcommand instance.
	/// </summary>
	/// <param name="name"></param>
	/// <returns></returns>
	IChatCommand BeginSubCommand(string name);

	/// <summary>
	/// Define/Modify multiple subcommands. Returns a new subcommand instance.
	/// </summary>
	/// <param name="name"></param>
	/// <returns></returns>
	IChatCommand BeginSubCommands(params string[] name);

	/// <summary>
	/// Leave current subcommand. Returns parent command instance.
	/// </summary>
	/// <returns></returns>
	IChatCommand EndSubCommand();

	/// <summary>
	/// Define method to be called when the command is executed
	/// </summary>
	/// <param name="handler"></param>
	/// <returns></returns>
	IChatCommand HandleWith(OnCommandDelegate handler);

	/// <summary>
	/// Manually execute this command
	/// </summary>
	/// <param name="callargs"></param>
	/// <param name="onCommandComplete"></param>
	void Execute(TextCommandCallingArgs callargs, Action<TextCommandResult> onCommandComplete = null);

// Extracted from PlayerInventoryManager.cs (VS 1.22.7, ilspycmd), starting at line 184. Read-only reference.
	public bool TryGiveItemstack(ItemStack itemstack, bool slotNotifyEffect = false)
	{
		if (itemstack == null || itemstack.StackSize == 0)
		{
			return false;
		}
		ItemSlot itemSlot = new DummySlot(null);
		itemSlot.Itemstack = itemstack;
		ItemStackMoveOperation op = new ItemStackMoveOperation(player.Entity.World, EnumMouseButton.Left, (EnumModifierKey)0, EnumMergePriority.AutoMerge, itemstack.StackSize);
		object[] array = TryTransferAway(itemSlot, ref op, onlyPlayerInventory: true, null, slotNotifyEffect);
		if (itemSlot.Itemstack == null)
		{
			itemstack.StackSize = 0;
		}
		return array != null;
	}


