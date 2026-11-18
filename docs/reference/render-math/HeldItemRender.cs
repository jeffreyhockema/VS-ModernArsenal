// Extracted from EntityShapeRenderer.cs (VS 1.22.7, ilspycmd), starting at line 439. Read-only reference.
	protected virtual void RenderHeldItem(float dt, bool isShadowPass, bool right)
	{
		ItemSlot itemSlot = ((!right) ? eagent?.LeftHandItemSlot : eagent?.RightHandItemSlot);
		ItemStack itemStack = itemSlot?.Itemstack;
		if (itemStack != null && !(itemSlot is ItemSlotSkill))
		{
			AttachmentPointAndPose attachmentPointAndPose = entity.AnimManager?.Animator?.GetAttachmentPointPose(right ? "RightHand" : "LeftHand");
			if (attachmentPointAndPose != null)
			{
				ItemRenderInfo itemStackRenderInfo = capi.Render.GetItemStackRenderInfo(itemSlot, right ? EnumItemRenderTarget.HandTp : EnumItemRenderTarget.HandTpOff, dt);
				RenderItem(dt, isShadowPass, itemStack, attachmentPointAndPose, itemStackRenderInfo);
			}
		}
	}

	protected virtual void RenderItem(float dt, bool isShadowPass, ItemStack stack, AttachmentPointAndPose apap, ItemRenderInfo renderInfo)
	{
		IRenderAPI render = capi.Render;
		AttachmentPoint attachmentPoint = apap?.AttachPoint;
		IShaderProgram shaderProgram = null;
		if (renderInfo?.Transform == null || renderInfo.ModelRef == null || attachmentPoint == null)
		{
			return;
		}
		ModelTransform modelTransform = renderInfo.Transform.EnsureDefaultValues();
		FastVec3f origin = modelTransform.Origin;
		FastVec3f translation = modelTransform.Translation;
		FastVec3f rotation = modelTransform.Rotation;
		FastVec3f scaleXYZ = modelTransform.ScaleXYZ;
		if (ItemModelMat == null)
		{
			ItemModelMat = new Matrixf();
		}
		ItemModelMat.Set(ModelMat).Mul(apap.AnimModelMatrix).Translate(origin.X, origin.Y, origin.Z)
			.Scale(scaleXYZ.X, scaleXYZ.Y, scaleXYZ.Z)
			.Translate(attachmentPoint.PosX / 16.0 + (double)translation.X, attachmentPoint.PosY / 16.0 + (double)translation.Y, attachmentPoint.PosZ / 16.0 + (double)translation.Z)
			.Rotate((float)(attachmentPoint.RotationX + (double)rotation.X) * ((float)Math.PI / 180f), (float)(attachmentPoint.RotationY + (double)rotation.Y) * ((float)Math.PI / 180f), (float)(attachmentPoint.RotationZ + (double)rotation.Z) * ((float)Math.PI / 180f))
			.Translate(0f - origin.X, 0f - origin.Y, 0f - origin.Z);
		string textureSampleName = "tex";
		if (isShadowPass)
		{

// Extracted from EntityPlayerShapeRenderer.cs (VS 1.22.7, ilspycmd), starting at line 247. Read-only reference.
	public override void DoRender3DOpaque(float dt, bool isShadowPass)
	{
		if (IsSelf)
		{
			entityPlayer.selfNowShadowPass = isShadowPass;
		}
		bool flag = renderMode == RenderMode.FirstPerson && !isShadowPass;
		loadModelMatrixForPlayer(entity, IsSelf, dt, isShadowPass);
		if (IsSelf && ((renderMode == RenderMode.ImmersiveFirstPerson) | isShadowPass))
		{
			OriginPos.Set(0f, 0f, 0f);
		}
		if (flag && capi.HideGuis)
		{
			return;
		}
		if (flag)
		{
			pMatrixNormalFov = (float[])capi.Render.CurrentProjectionMatrix.Clone();
			capi.Render.Set3DProjection(capi.Render.ShaderUniforms.ZFar, HandRenderFov);
			pMatrixHandFov = (float[])capi.Render.CurrentProjectionMatrix.Clone();
		}
		else
		{
			pMatrixHandFov = null;
			pMatrixNormalFov = null;
		}
		if (isShadowPass)
		{
			DoRender3DAfterOIT(dt, isShadowPass: true);
		}
		if (DoRenderHeldItem && !entity.AnimManager.ActiveAnimationsByAnimCode.ContainsKey("lie") && !isSpectator)
		{
			RenderHeldItem(dt, isShadowPass, right: false);
			RenderHeldItem(dt, isShadowPass, right: true);
		}
		if (flag)
		{
			if (!capi.Settings.Bool["hideFpHands"] && !entityPlayer.GetBehavior<EntityBehaviorTiredness>().IsSleeping)
			{
				IShaderProgram fpModeHandShader = modSys.fpModeHandShader;
				meshRefOpaque = firstPersonMeshRef;
				fpModeHandShader.Use();
				fpModeHandShader.Uniform("rgbaAmbientIn", capi.Render.AmbientColor);
				fpModeHandShader.Uniform("rgbaFogIn", capi.Render.FogColor);
				fpModeHandShader.Uniform("fogMinIn", capi.Render.FogMin);
				fpModeHandShader.Uniform("fogDensityIn", capi.Render.FogDensity);
				fpModeHandShader.UniformMatrix("projectionMatrix", capi.Render.CurrentProjectionMatrix);
				fpModeHandShader.Uniform("alphaTest", 0.05f);
				fpModeHandShader.Uniform("lightPosition", capi.Render.ShaderUniforms.LightPosition3D);
				fpModeHandShader.Uniform("depthOffset", -0.3f - GameMath.Max(0f, (float)capi.Settings.Int["fieldOfView"] / 90f - 1f) / 2f);

// Extracted from EntityPlayerShapeRenderer.cs (VS 1.22.7, ilspycmd), starting at line 382. Read-only reference.
	public void loadModelMatrixForPlayer(Entity entity, bool isSelf, float dt, bool isShadowPass)
	{
		EntityPlayer entityPlayer = capi.World.Player.Entity;
		Mat4f.Identity(ModelMat);
		if (isSelf)
		{
			Matrixf matrixf = entityPlayer.MountedOn?.RenderTransform;
			if (matrixf != null)
			{
				ModelMat = Mat4f.Mul(ModelMat, ModelMat, matrixf.Values);
			}
		}
		else
		{
			Vec3f otherPlayerRenderOffset = GetOtherPlayerRenderOffset();
			Mat4f.Translate(ModelMat, ModelMat, otherPlayerRenderOffset.X, otherPlayerRenderOffset.Y, otherPlayerRenderOffset.Z);
			Matrixf matrixf2 = this.entityPlayer.MountedOn?.RenderTransform;
			if (matrixf2 != null)
			{
				ModelMat = Mat4f.Mul(ModelMat, ModelMat, matrixf2.Values);
			}
		}
		float num = ((entity.Properties.Client.Shape != null) ? entity.Properties.Client.Shape.rotateX : 0f);
		float num2 = ((entity.Properties.Client.Shape != null) ? entity.Properties.Client.Shape.rotateY : 0f);
		float num3 = ((entity.Properties.Client.Shape != null) ? entity.Properties.Client.Shape.rotateZ : 0f);
		float num4 = Math.Min(0.05f, dt);
		if (!isSelf && this.entityPlayer.MountedOn?.Entity != null)
		{
			smoothedBodyYaw = (bodyYawLerped = this.entityPlayer.MountedOn.Entity.Pos.Yaw);
		}
		else
		{
			IClientPlayer clientPlayer = player;
			if (clientPlayer == null || clientPlayer.CameraMode != EnumCameraMode.FirstPerson)
			{
				float val = GameMath.AngleRadDistance(bodyYawLerped, eagent.BodyYaw);
				bodyYawLerped += GameMath.Clamp(val, (0f - num4) * 8f, num4 * 8f);
				float num5 = bodyYawLerped;
				smoothedBodyYaw = num5;
			}
			else
			{
				float num5 = ((renderMode != RenderMode.ThirdPerson) ? eagent.BodyYaw : eagent.Pos.Yaw);
				if (!isShadowPass)
				{
					smoothCameraTurning(num5, num4);
				}
			}
		}
		float num6 = ((this.entityPlayer == null) ? 0f : this.entityPlayer.WalkPitch);
		float valueOrDefault = (this.entityPlayer.MountedOn?.SeatPosition?.Pitch).GetValueOrDefault();
		Mat4f.RotateX(ModelMat, ModelMat, entity.Pos.Roll + num * ((float)Math.PI / 180f));
		Mat4f.RotateY(ModelMat, ModelMat, smoothedBodyYaw + (90f + num2) * ((float)Math.PI / 180f));
		if ((!isSelf || !eagent.Swimming || renderMode != RenderMode.FirstPerson) && (((entityPlayer == null || !entityPlayer.Controls.Gliding) && entityPlayer.MountedOn == null) || renderMode != RenderMode.FirstPerson))
		{
			Mat4f.RotateZ(ModelMat, ModelMat, num6 + num3 * ((float)Math.PI / 180f));
			if (valueOrDefault != 0f)
			{
				Mat4f.Translate(ModelMat, ModelMat, 0f, -0.5f, 0f);
				Mat4f.RotateZ(ModelMat, ModelMat, valueOrDefault);
				Mat4f.Translate(ModelMat, ModelMat, 0f, 0.5f, 0f);
			}
		}
		Mat4f.RotateX(ModelMat, ModelMat, nowSwivelRad);
		if (entityPlayer != null && renderMode == RenderMode.FirstPerson && !isShadowPass)
		{
			float num7 = eagent.RightHandItemSlot?.Itemstack?.ItemAttributes?["heldItemPitchFollow"].AsFloat(0.75f) ?? 0.75f;
			float num8 = eagent.MountedOn?.FpHandPitchFollow ?? 1f;
			float num9 = ((entityPlayer != null && entityPlayer.Controls.IsFlying) ? 1f : (HeldItemPitchFollowOverride ?? (num7 * num8)));
			Mat4f.Translate(ModelMat, ModelMat, 0f, (float)entity.LocalEyePos.Y, 0f);
			Mat4f.RotateZ(ModelMat, ModelMat, (entity.Pos.Pitch - (float)Math.PI) * num9);

// Extracted from Camera.cs (VS 1.22.7, ilspycmd), starting at line 127. Read-only reference.
	public double[] GetCameraMatrix(Vec3d camEyePosIn, Vec3d worldPos, double yaw, double pitch, AABBIntersectionTest intersectionTester)
	{
		VectorTool.ToVectorInFixedSystem(CameraOffset.Translation.X, CameraOffset.Translation.Y, CameraOffset.Translation.Z + 1f, (double)CameraOffset.Rotation.X + pitch, (double)CameraOffset.Rotation.Y - yaw + 3.1415927410125732, forwardVec);
		IClientWorldAccessor clientWorldAccessor = intersectionTester.bsTester as IClientWorldAccessor;
		EntityPlayer entity = clientWorldAccessor.Player.Entity;
		(clientWorldAccessor.Player as ClientPlayer).OverrideCameraMode = null;
		EnumCameraMode cameraMode = CameraMode;
		if ((uint)(cameraMode - 1) <= 1u)
		{
			float num = ((CameraMode == EnumCameraMode.FirstPerson) ? 0f : Tppcameradistance);
			camTargetTmp.X = worldPos.X + entity.LocalEyePos.X;
			camTargetTmp.Y = worldPos.Y + entity.LocalEyePos.Y;
			camTargetTmp.Z = worldPos.Z + entity.LocalEyePos.Z;
			camEyePosOutTmp.X = camTargetTmp.X + forwardVec.X * (double)(0f - num);
			camEyePosOutTmp.Y = camTargetTmp.Y + forwardVec.Y * (double)(0f - num);
			camEyePosOutTmp.Z = camTargetTmp.Z + forwardVec.Z * (double)(0f - num);
			FloatRef floatRef = FloatRef.Create(num);
			if (num > 0f && !LimitThirdPersonCameraToWalls(intersectionTester, yaw, camEyePosOutTmp, camTargetTmp, floatRef))
			{
				(clientWorldAccessor.Player as ClientPlayer).OverrideCameraMode = EnumCameraMode.FirstPerson;
				return lookatFp(entity, camEyePosIn);
			}
			if ((double)floatRef.value > 0.5)
			{
				camTargetTmp.X = camEyePosIn.X + entity.LocalEyePos.X;
				camTargetTmp.Y = camEyePosIn.Y + entity.LocalEyePos.Y;
				camTargetTmp.Z = camEyePosIn.Z + entity.LocalEyePos.Z;
				camEyePosOutTmp.X = camTargetTmp.X + forwardVec.X * (double)(0f - floatRef.value);
				camEyePosOutTmp.Y = camTargetTmp.Y + forwardVec.Y * (double)(0f - floatRef.value);
				camEyePosOutTmp.Z = camTargetTmp.Z + forwardVec.Z * (double)(0f - floatRef.value);
				return lookAt(camEyePosOutTmp, camTargetTmp);

// Extracted from Camera.cs (VS 1.22.7, ilspycmd), starting at line 210. Read-only reference.
	private double[] lookatFp(EntityPlayer plr, Vec3d camEyePosIn)
	{
		camEyePosOutTmp.X = camEyePosIn.X + plr.LocalEyePos.X;
		camEyePosOutTmp.Y = camEyePosIn.Y + plr.LocalEyePos.Y;
		camEyePosOutTmp.Z = camEyePosIn.Z + plr.LocalEyePos.Z;
		camTargetTmp.X = camEyePosOutTmp.X + forwardVec.X;
		camTargetTmp.Y = camEyePosOutTmp.Y + forwardVec.Y;
		camTargetTmp.Z = camEyePosOutTmp.Z + forwardVec.Z;
		return lookAt(camEyePosOutTmp, camTargetTmp);
	}


// Extracted from VectorTool.cs (VS 1.22.7, ilspycmd), starting at line 6. Read-only reference.
	public static void ToVectorInFixedSystem(double dx, double dy, double dz, double orientationx, double orientationy, Vec3d output)
	{
		if (dx == 0.0 && dy == 0.0 && dz == 0.0)
		{
			output.X = 0.0;
			output.Y = 0.0;
			output.Z = 0.0;
			return;
		}
		double x = dx * Math.Cos(orientationy) + dy * Math.Sin(orientationx) * Math.Sin(orientationy) - dz * Math.Cos(orientationx) * Math.Sin(orientationy);
		double y = dy * Math.Cos(orientationx) + dz * Math.Sin(orientationx);
		double z = dx * Math.Sin(orientationy) - dy * Math.Sin(orientationx) * Math.Cos(orientationy) + dz * Math.Cos(orientationx) * Math.Cos(orientationy);
		output.X = x;
		output.Y = y;
		output.Z = z;
	}
}

// Extracted from ClientSettings.cs (VS 1.22.7, ilspycmd), starting at line 1911. Read-only reference.
		floatSettings["fpHandsYOffset"] = 0f;
		floatSettings["swimmingMouseSmoothing"] = 0.9f;
		intSettings["fpHandsFoV"] = 75;
		intSettings["cloudRenderMode"] = 1;

// Extracted from ClientMain.cs (VS 1.22.7, ilspycmd), starting at line 865. Read-only reference.
		MainCamera.ZNear = GameMath.Clamp(0.1f - (float)ClientSettings.FieldOfView / 90f / 25f, 0.025f, 0.1f);
		Reset3DProjection();

