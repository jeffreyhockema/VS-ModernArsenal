// Extracted from EntityItemRenderer.cs (VS 1.22.7, ilspycmd), starting at line 190. Read-only reference.
	private void LoadModelMatrix(ItemRenderInfo renderInfo, bool isShadowPass, float dt)
	{
		EntityPlayer entityPlayer = capi.World.Player.Entity;
		Mat4f.Identity(ModelMat);
		Mat4f.Translate(ModelMat, ModelMat, (float)(lerpedPos.X - entityPlayer.CameraPos.X), (float)(lerpedPos.Y - entityPlayer.CameraPos.Y), (float)(lerpedPos.Z - entityPlayer.CameraPos.Z));
		float num = 0.2f * renderInfo.Transform.ScaleXYZ.X;
		float num2 = 0.2f * renderInfo.Transform.ScaleXYZ.Y;
		float num3 = 0.2f * renderInfo.Transform.ScaleXYZ.Z;
		float num4 = 0f;
		float num5 = 0f;
		if (!isShadowPass)
		{
			long elapsedMilliseconds = capi.World.ElapsedMilliseconds;
			bool flag = !entity.Collided && !entity.Swimming && !capi.IsGamePaused;
			if (!flag)
			{
				touchGroundMS = elapsedMilliseconds;
			}
			if (entity.Collided || capi.World.CollisionTester.IsColliding(capi.World.BlockAccessor, entity.CollisionBox, entity.Pos.XYZ))
			{
				xangle *= 0.55f;
				yangle *= 0.55f;
				zangle *= 0.55f;
			}
			else if (rotateWhenFalling)
			{
				float num6 = Math.Min(1L, (elapsedMilliseconds - touchGroundMS) / 200);
				float num7 = (flag ? (1000f * dt / 7f * num6) : 0f);
				yangle += num7;
				xangle += num7;
				zangle += num7;
			}
			if (entity.Swimming)
			{
				float num8 = 1f;
				if (entityitem.Itemstack.Collectible.MaterialDensity > 1000)
				{
					num4 = GameMath.Sin((float)((double)elapsedMilliseconds / 1000.0)) / 50f;
					num5 = (0f - GameMath.Sin((float)((double)elapsedMilliseconds / 3000.0))) / 50f;
					num8 = 0.1f;
				}
				xangle = GameMath.Sin((float)((double)elapsedMilliseconds / 1000.0)) * 8f * num8;
				yangle = GameMath.Cos((float)((double)elapsedMilliseconds / 2000.0)) * 3f * num8;
				zangle = (0f - GameMath.Sin((float)((double)elapsedMilliseconds / 3000.0))) * 8f * num8;
			}
		}
		ModelTransform transform = renderInfo.Transform;
		FastVec3f translation = transform.Translation;
		FastVec3f rotation = transform.Rotation;
		Mat4f.Translate(ModelMat, ModelMat, num4 + translation.X, translation.Y, num5 + translation.Z);
		Mat4f.Scale(ModelMat, ModelMat, new float[3]
		{
			num + scaleRand,
			num2 + scaleRand,
			num3 + scaleRand
		});
		Mat4f.RotateY(ModelMat, ModelMat, (float)Math.PI / 180f * (rotation.Y + yangle) + (transform.Rotate ? yRotRand : 0f));
		Mat4f.RotateZ(ModelMat, ModelMat, (float)Math.PI / 180f * (rotation.Z + zangle));
		Mat4f.RotateX(ModelMat, ModelMat, (float)Math.PI / 180f * (rotation.X + xangle));
		Mat4f.Translate(ModelMat, ModelMat, 0f - transform.Origin.X, 0f - transform.Origin.Y, 0f - transform.Origin.Z);
	}

