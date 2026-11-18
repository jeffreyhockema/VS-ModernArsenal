// Extracted from CollectibleType.cs (VS 1.22.7, ilspycmd), starting at line 154. Read-only reference.
	public string HeldTpHitAnimation = "breakhand";

	[JsonProperty]
	[DocumentAsJson("Optional", "None", false)]
	public string HeldRightTpIdleAnimation;

	[JsonProperty]
	[DocumentAsJson("Optional", "None", false)]
	public string HeldLeftTpIdleAnimation;

	[JsonProperty]
	[DocumentAsJson("Optional", "helditemready", false)]
	public string HeldLeftReadyAnimation = "helditemready";

	[JsonProperty]
	[DocumentAsJson("Optional", "helditemready", false)]
	public string HeldRightReadyAnimation = "helditemready";

	[JsonProperty("heldTpIdleAnimation")]
	[DocumentAsJson("Obsolete", "", false)]
	private string HeldOldTpIdleAnimation;

	[JsonProperty]
	[DocumentAsJson("Optional", "interactstatic", false)]
	public string HeldTpUseAnimation = "interactstatic";

	[JsonProperty]
	[DocumentAsJson("Optional", "None", false)]
	public AdvancedParticleProperties[] ParticleProperties;

	[JsonProperty]

// Extracted from EntityPlayer.cs (VS 1.22.7, ilspycmd), starting at line 792. Read-only reference.
		string text = itemStack?.Collectible.GetHeldTpUseAnimation(RightHandItemSlot, this);
		string text2 = itemStack?.Collectible.GetHeldTpHitAnimation(RightHandItemSlot, this);
		string text3 = itemStack?.Collectible.GetHeldTpIdleAnimation(RightHandItemSlot, this, EnumHand.Right);
		string text4 = LeftHandItemSlot?.Itemstack?.Collectible.GetHeldTpIdleAnimation(LeftHandItemSlot, this, EnumHand.Left);
		string heldReadyAnim = itemStack?.Collectible.GetHeldReadyAnimation(RightHandItemSlot, this, EnumHand.Right);
		if (LeftHandItemSlot != null)
		{
			if (!LeftHandItemSlot.Empty && LeftHandItemSlot.Itemstack.Collectible is IHeldHandAnimOverrider heldHandAnimOverrider && !heldHandAnimOverrider.AllowHeldIdleHandAnim(this, RightHandItemSlot, EnumHand.Right))
			{
				text3 = null;
			}
			if (!RightHandItemSlot.Empty && RightHandItemSlot.Itemstack.Collectible is IHeldHandAnimOverrider heldHandAnimOverrider2 && !heldHandAnimOverrider2.AllowHeldIdleHandAnim(this, LeftHandItemSlot, EnumHand.Right))
			{
				text4 = null;
			}
		}
		bool flag5 = haveHandUseOrHit && !servercontrols.LeftMouseDown && !servercontrols.RightMouseDown && !playerAnimationManager.IsAnimationActiveOrRunning(playerAnimationManager.lastRunningHeldHitAnimation) && !playerAnimationManager.IsAnimationActiveOrRunning(playerAnimationManager.lastRunningHeldUseAnimation);
		bool flag6 = playerAnimationManager.IsRightHeldReadyActive();
		bool flag7 = text3 != null && !flag && !flag3 && !flag5 && !playerAnimationManager.IsAnimationActiveOrRunning(playerAnimationManager.lastRunningHeldHitAnimation) && !playerAnimationManager.IsAnimationActiveOrRunning(playerAnimationManager.lastRunningHeldUseAnimation);
		bool flag8 = playerAnimationManager.IsRightHeldActive();
		bool flag9 = text4 != null;
		bool flag10 = playerAnimationManager.IsLeftHeldActive();
		if (itemStack == null)
		{
			text2 = "breakhand";
			text = "interactstatic";
			if (EntitySelection != null && EntitySelection.Entity.Pos.DistanceTo(Pos) <= 1.15)
			{
				IPettable? pettable = EntitySelection.Entity.GetInterface<IPettable>();
				if (pettable == null || pettable.CanPet(this))
				{
					if ((double)EntitySelection.Entity.SelectionBox.Y2 > 0.8)
					{
						text = "petlarge";
					}
					if ((double)EntitySelection.Entity.SelectionBox.Y2 <= 0.8 && controls.Sneak)
					{
						text = "petsmall";
					}
					if (EntitySelection.Entity is EntityPlayer entityPlayer && !entityPlayer.controls.FloorSitting)
					{
						text = "petseraph";
					}
				}
			}
		}
		if (flag5 && !flag6)
		{
			playerAnimationManager.StopRightHeldIdleAnim();
			playerAnimationManager.StartHeldReadyAnim(heldReadyAnim);
			haveHandUseOrHit = false;
		}
		if ((flag != flag2 || playerAnimationManager.HeldUseAnimChanged(text)) && !flag3)
		{
			playerAnimationManager.StopHeldUseAnim();
			if (flag)
			{
				playerAnimationManager.StartHeldUseAnim(text);
				haveHandUseOrHit = true;
			}
		}
		if (flag3 != flag4 || playerAnimationManager.HeldHitAnimChanged(text2))
		{
			bool flag11 = playerAnimationManager.IsAuthoritative(text2);
			bool flag12 = playerAnimationManager.IsHeldHitAuthoritative();
			if (!flag12)
			{
				playerAnimationManager.StopHeldAttackAnim();
				playerAnimationManager.StopAnimation(playerAnimationManager.lastRunningHeldHitAnimation);
			}
			if ((playerAnimationManager.lastRunningHeldHitAnimation != null) & flag12)
			{
				if (servercontrols.LeftMouseDown)
				{
					playerAnimationManager.ResetAnimation(text2);
					controls.HandUse = EnumHandInteract.None;
					playerAnimationManager.StartHeldHitAnim(text2);
					haveHandUseOrHit = true;
					RightHandItemSlot.Itemstack?.Collectible.OnHeldActionAnimStart(RightHandItemSlot, this, EnumHandInteract.HeldItemAttack);
				}
			}
			else
			{
				if (flag11)
				{
					flag3 = servercontrols.LeftMouseDown;
				}
				if (!flag12 & flag3)
				{
					playerAnimationManager.StartHeldHitAnim(text2);
					haveHandUseOrHit = true;
					RightHandItemSlot.Itemstack?.Collectible.OnHeldActionAnimStart(RightHandItemSlot, this, EnumHandInteract.HeldItemAttack);
				}
			}
		}
		if (flag7 != flag8 || playerAnimationManager.RightHeldIdleChanged(text3))
		{
			playerAnimationManager.StopRightHeldIdleAnim();
			if (flag7)
			{
				playerAnimationManager.StartRightHeldIdleAnim(text3);
			}
		}
		if (flag9 != flag10 || playerAnimationManager.LeftHeldIdleChanged(text4))
		{
			playerAnimationManager.StopLeftHeldIdleAnim();
			if (flag9)
			{
				playerAnimationManager.StartLeftHeldIdleAnim(text4);
			}
		}

// Extracted from PlayerAnimationManager.cs (VS 1.22.7, ilspycmd), starting at line 86. Read-only reference.
	public override bool StartAnimation(string configCode)
	{
		if (configCode == null)
		{
			return false;
		}
		AnimationMetaData value2;
		if (useFpAnimSet)
		{
			plrEntity.TpAnimManager.StartAnimationBase(configCode);
			if (entity.Properties.Client.AnimationsByMetaCode.TryGetValue(configCode + fpEnding, out var value))
			{
				StartAnimation(value);
				return true;
			}
		}
		else if (entity.Properties.Client.AnimationsByMetaCode.TryGetValue(configCode + fpEnding, out value2))
		{
			plrEntity.SelfFpAnimManager.StartAnimationBase(value2);
		}
		return base.StartAnimation(configCode);
	}

	public override bool StartAnimation(AnimationMetaData animdata)
	{
		if (useFpAnimSet && !animdata.Code.EndsWithOrdinal(fpEnding))
		{
			plrEntity.TpAnimManager.StartAnimation(animdata);
			if (animdata.WithFpVariant)
			{
				if (ActiveAnimationsByAnimCode.TryGetValue(animdata.FpVariant.Animation, out var value) && value == animdata.FpVariant)
				{
					return false;
				}
				return base.StartAnimation(animdata.FpVariant);
			}
			if (entity.Properties.Client.AnimationsByMetaCode.TryGetValue(animdata.Code + fpEnding, out var value2))
			{
				if (ActiveAnimationsByAnimCode.TryGetValue(value2.Animation, out var value3) && value3 == value2)
				{
					return false;
				}
				return base.StartAnimation(value2);
			}
		}
		return base.StartAnimation(animdata);
	}

	public bool StartAnimationBase(string configCode)
	{
		if (entity.Properties.Client.AnimationsByMetaCode.TryGetValue(configCode + fpEnding, out var value))
		{
			StartAnimation(value);
			return true;
		}
		return base.StartAnimation(configCode);
	}

	public bool StartAnimationBase(AnimationMetaData animdata)
	{
		return base.StartAnimation(animdata);

// Extracted from PlayerAnimationManager.cs (VS 1.22.7, ilspycmd), starting at line 277. Read-only reference.
	public void StartHeldUseAnim(string animCode)
	{
		StopHeldReadyAnim();
		StopAnimation(lastActiveRightHeldIdleAnimation);
		StopAnimation(lastActiveHeldHitAnimation);
		StartAnimation(animCode);
		lastActiveHeldUseAnimation = animCode;
		lastRunningHeldUseAnimation = animCode;
	}

	public void StartHeldHitAnim(string animCode)
	{
		StopHeldReadyAnim();
		StopAnimation(lastActiveRightHeldIdleAnimation);
		StopAnimation(lastActiveHeldUseAnimation);
		StartAnimation(animCode);
		lastActiveHeldHitAnimation = animCode;
		lastRunningHeldHitAnimation = animCode;
	}

	public void StartRightHeldIdleAnim(string animCode)
	{
		StopAnimation(lastActiveRightHeldIdleAnimation);
		StopAnimation(lastActiveHeldUseAnimation);
		StartAnimation(animCode);
		lastActiveRightHeldIdleAnimation = animCode;

