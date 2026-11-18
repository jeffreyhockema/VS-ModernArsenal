// EXCERPT of Vintagestory.Client.NoObf.ClientMain.UpdateCameraYawPitch + OnFowChanged -- decompiled, read-only
	private void OnFowChanged(int newValue)
	{
		MainCamera.Fov = (float)ClientSettings.FieldOfView * ((float)Math.PI / 180f);
		MainCamera.ZNear = GameMath.Clamp(0.1f - (float)ClientSettings.FieldOfView / 90f / 25f, 0.025f, 0.1f);
		Reset3DProjection();
	}
		api.eventapi.TriggerMouseMove(args);
		if (args.Handled)
		{
			return;
		}
		MouseCurrentX = (MouseGrabbed ? (Width / 2) : args.X);
		MouseCurrentY = (MouseGrabbed ? (Height / 2) : args.Y);
		MouseDeltaX += (double)(args.DeltaX * ClientSettings.MouseSensivity) / 100.0;
		MouseDeltaY += (double)(args.DeltaY * ClientSettings.MouseSensivity) / 100.0;
		ClientSystem[] array = clientSystems;
		foreach (ClientSystem clientSystem in array)
		{
			if (clientSystem.CaptureAllInputs())
			{
				clientSystem.OnMouseMove(args);
				return;
			}
		}
		array = clientSystems;
		for (int i = 0; i < array.Length; i++)
		{
			array[i].OnMouseMove(args);
			if (args.Handled)
			{
				break;
			}
		}
	}

	public void UpdateFreeMouse()
	{
		int keyCode = ScreenManager.hotkeyManager.HotKeys["togglemousecontrol"].CurrentMapping.KeyCode;
		bool flag = KeyboardState[keyCode];
		bool flag2 = OpenedGuis.Where((GuiDialog gui) => gui.DialogType == EnumDialogType.Dialog).Any((GuiDialog dlg) => dlg.PrefersUngrabbedMouse);
		bool flag3 = OpenedGuis.Any((GuiDialog gui) => gui.DisableMouseGrab);
		bool mouseGrabbed = MouseGrabbed;
		MouseGrabbed = ScreenManager.Platform.IsFocused && !exitToDisconnectScreen && !exitToMainMenu && BlocksReceivedAndLoaded && !flag3 && ((DialogsOpened == 0 || (ClientSettings.ImmersiveMouseMode && !flag2)) ^ flag);
		mouseWorldInteractAnyway = !MouseGrabbed && !flag2;
		if (!mouseGrabbed && MouseGrabbed)
		{
			float num = GameMath.AngleRadDistance(EntityPlayer.Pos.Yaw, EntityPlayer.WalkYaw);
			EntityPlayer.Pos.Yaw += num;
		}
	}

	public void UpdateCameraYawPitch(float dt)
	{
		double num = GameMath.Clamp(dt / (1f / 75f), 0f, 3f);
		double num2 = GameMath.Clamp((double)((float)ClientSettings.MouseSmoothing / 100f) * num, 0.009999999776482582, 1.0);
		float num3 = 0.5f * (float)num;
		if (player.Entity.Swimming && player.CameraMode == EnumCameraMode.FirstPerson && swimmingMouseSmoothing > 0f)
		{
			num2 = GameMath.Clamp(1f - swimmingMouseSmoothing, 0f, 1f);
		}
		double num4 = num2 * (MouseDeltaX - DelayedMouseDeltaX);
		double num5 = num2 * (MouseDeltaY - DelayedMouseDeltaY);
		DelayedMouseDeltaX += num4;
		DelayedMouseDeltaY += num5;
		EntityPlayer entityPlayer = EntityPlayer;
		if (entityPlayer != null && entityPlayer.MountedOn?.AngleMode == EnumMountAngleMode.FixateYaw && player.CameraMode != EnumCameraMode.FirstPerson)
		{
			float yaw = EntityPlayer.MountedOn.SeatPosition.Yaw;
			EntityPlayer.Pos.Yaw = yaw;
			EntityPlayer.BodyYaw = yaw;
			if (MainCamera.CameraMode == EnumCameraMode.FirstPerson)
			{
				mouseYaw = yaw;
			}
		}
		if (!AllowCameraControl || !Platform.IsFocused || !MouseGrabbed)
		{
			return;
		}
		EnumMountAngleMode enumMountAngleMode = EnumMountAngleMode.Unaffected;
		float? num6 = null;
		IMountableSeat mountedOn = EntityPlayer.MountedOn;
		if (EntityPlayer.MountedOn != null)
		{
			enumMountAngleMode = mountedOn.AngleMode;
			num6 = mountedOn.SeatPosition.Yaw;
		}
		if (player.CameraMode == EnumCameraMode.Overhead)
		{
			float num7 = GameMath.AngleRadDistance(EntityPlayer.Pos.Yaw, EntityPlayer.WalkYaw) * 0.4f;
			EntityPlayer.Pos.Yaw += num7;
			mouseYaw -= (float)(num4 * (double)rotationspeed * 1.0 / 75.0);
			mouseYaw = GameMath.Mod(mouseYaw, (float)Math.PI * 2f);
		}
		else
		{
			mouseYaw -= (float)(num4 * (double)rotationspeed * 1.0 / 75.0);
			if (EntityPlayer.HeadYawLimits != null)
			{
				AngleConstraint headYawLimits = EntityPlayer.HeadYawLimits;
				float val = GameMath.AngleRadDistance(headYawLimits.CenterRad, mouseYaw);
				mouseYaw = headYawLimits.CenterRad + GameMath.Clamp(val, 0f - headYawLimits.RangeRad, headYawLimits.RangeRad);
			}
			EntityPlayer.Pos.Yaw = mouseYaw;
		}
		bool flag = MainCamera.CameraMode == EnumCameraMode.FirstPerson && mountedOn != null;
		if ((enumMountAngleMode == EnumMountAngleMode.PushYaw || enumMountAngleMode == EnumMountAngleMode.Push) | flag)
		{
			float num8 = (0f - num3) * GameMath.AngleRadDistance(mountedOn.SeatPosition.Yaw, prevMountAngles.Y);
			prevMountAngles.Y += num8;
			if (enumMountAngleMode == EnumMountAngleMode.Push)
			{
				EntityPlayer.Pos.Roll -= GameMath.AngleRadDistance(mountedOn.SeatPosition.Roll, prevMountAngles.X);
				EntityPlayer.Pos.Pitch -= GameMath.AngleRadDistance(mountedOn.SeatPosition.Pitch, prevMountAngles.Z);
			}
			if (player.CameraMode == EnumCameraMode.Overhead)
			{
				EntityPlayer.WalkYaw += num8;
			}
			else
			{
				mouseYaw += num8;
				EntityPlayer.Pos.Yaw += num8;
				EntityPlayer.BodyYaw += num8;
			}
		}
		if ((enumMountAngleMode == EnumMountAngleMode.Fixate || enumMountAngleMode == EnumMountAngleMode.FixateYaw) && !flag)
		{
			EntityPlayer.Pos.Yaw = num6.Value;
		}
		if (enumMountAngleMode == EnumMountAngleMode.Fixate)
		{
			EntityPlayer.Pos.Pitch = EntityPlayer.MountedOn.SeatPosition.Pitch;
		}
		else
		{
			EntityPlayer.Pos.Pitch += (float)(num5 * (double)rotationspeed * 1.0 / 75.0 * (double)((!ClientSettings.InvertMouseYAxis) ? 1 : (-1)));
		}
		if (mountedOn != null)
		{
			prevMountAngles.Set(mountedOn.SeatPosition.Roll, prevMountAngles.Y, mountedOn.SeatPosition.Pitch);
		}
		EntityPlayer.Pos.Pitch = GameMath.Clamp(EntityPlayer.Pos.Pitch, 1.5857964f, 4.697389f);
		EntityPlayer.Pos.Yaw = GameMath.Mod(EntityPlayer.Pos.Yaw, (float)Math.PI * 2f);
		mousePitch = EntityPlayer.Pos.Pitch;
	}

	public void OnFocusChanged(bool focus)
	{
		if (!disposed)
		{
			eventManager?.TriggerGameWindowFocus(focus);
			if (!focus)
			{
				MouseStateRaw.Clear();
				InWorldMouseState.Clear();
			}
		}
	}

	public bool OnFileDrop(string filename)
	{
		return api.eventapi.TriggerFileDrop(filename);
	}

	public Item GetItem(int itemId)
	{
		if (itemId >= Items.Count)
		{
			throw new ArgumentOutOfRangeException($"Cannot get item of id {itemId}, item list count is only until {Items.Count}!");
		}
		return Items[itemId];
