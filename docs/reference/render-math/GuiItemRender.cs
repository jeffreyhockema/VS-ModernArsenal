// Extracted from InventoryItemRenderer.cs (VS 1.22.7, ilspycmd), starting at line 236. Read-only reference.
	public void RenderItemstackToGui(ItemSlot inSlot, double posX, double posY, double posZ, float size, int color, float dt, bool shading = true, bool origRotate = false, bool showStackSize = true)
	{
		try
		{
			ItemStack itemstack = inSlot.Itemstack;
			ItemRenderInfo itemStackRenderInfo = GetItemStackRenderInfo(game, inSlot, EnumItemRenderTarget.Gui, dt);
			if (itemStackRenderInfo.ModelRef == null)
			{
				return;
			}
			bool flag = dt == -1.0125f;
			itemstack.Collectible.InGuiIdle(game, itemstack);
			ModelTransform transform = itemStackRenderInfo.Transform;
			if (transform == null)
			{
				return;
			}
			bool flag2 = itemstack.Class == EnumItemClass.Block;
			bool flag3 = origRotate && itemStackRenderInfo.Transform.Rotate;
			Matrixf matrixf = modelMat;
			matrixf.Identity();
			matrixf.Translate((int)posX - ((itemstack.Class == EnumItemClass.Item) ? 3 : 0), (int)posY - ((itemstack.Class == EnumItemClass.Item) ? 1 : 0), (float)posZ);
			if (flag)
			{
				matrixf.Scale(size * transform.ScaleXYZ.X, size * transform.ScaleXYZ.Y, size * transform.ScaleXYZ.Z);
				if (flag2)
				{
					matrixf.Scale(1f, -1f, 1f);
				}
			}
			else
			{
				matrixf.Translate((double)transform.Origin.X + GuiElement.scaled(transform.Translation.X), (double)transform.Origin.Y + GuiElement.scaled(transform.Translation.Y), (double)(transform.Origin.Z * size) + GuiElement.scaled(transform.Translation.Z));
				matrixf.Scale(size * transform.ScaleXYZ.X, size * transform.ScaleXYZ.Y, size * transform.ScaleXYZ.Z);
				matrixf.RotateXDeg(transform.Rotation.X + (flag2 ? 180f : 0f));
				matrixf.RotateYDeg(transform.Rotation.Y - (float)((!flag2) ? 1 : (-1)) * (flag3 ? ((float)game.Platform.EllapsedMs / 50f) : 0f));
				matrixf.RotateZDeg(transform.Rotation.Z);
				matrixf.Translate(0f - transform.Origin.X, 0f - transform.Origin.Y, 0f - transform.Origin.Z);
			}
			int num = (int)itemstack.Collectible.GetTemperature(game, itemstack);
			float[] incandescenceColorAsColor4f = ColorUtil.GetIncandescenceColorAsColor4f(num);
			float[] array = ColorUtil.ToRGBAFloats(color);
			int num2 = GameMath.Clamp((num - 550) / 2, 0, 255);
			bool flag4 = itemstack.Attributes.HasAttribute("temperature");
			ShaderProgramGui guiShaderProg = game.guiShaderProg;
			guiShaderProg.NormalShaded = ((itemStackRenderInfo.NormalShaded & shading) ? 1 : 0);
			guiShaderProg.RgbaIn = new Vec4f(array[0], array[1], array[2], array[3]);
			guiShaderProg.ExtraGlow = num2;
			guiShaderProg.TempGlowMode = (flag4 ? 1 : 0);
			guiShaderProg.RgbaGlowIn = (flag4 ? new Vec4f(incandescenceColorAsColor4f[0], incandescenceColorAsColor4f[1], incandescenceColorAsColor4f[2], (float)num2 / 255f) : new Vec4f(1f, 1f, 1f, (float)num2 / 255f));
			guiShaderProg.ApplyColor = (itemStackRenderInfo.ApplyColor ? 1 : 0);
			guiShaderProg.AlphaTest = itemStackRenderInfo.AlphaTest;
			guiShaderProg.OverlayOpacity = itemStackRenderInfo.OverlayOpacity;
			if (itemStackRenderInfo.OverlayTexture != null && itemStackRenderInfo.OverlayOpacity > 0f)
			{
				guiShaderProg.Tex2dOverlay2D = itemStackRenderInfo.OverlayTexture.TextureId;
				guiShaderProg.Uniform("overlayTextureSize", itemStackRenderInfo.OverlayTexture.Width, itemStackRenderInfo.OverlayTexture.Height);
				guiShaderProg.Uniform("baseTextureSize", itemStackRenderInfo.TextureSize.Width, itemStackRenderInfo.TextureSize.Height);
				TextureAtlasPosition textureAtlasPosition = GetTextureAtlasPosition(game, itemstack);
				guiShaderProg.Uniform("baseUvOrigin", textureAtlasPosition.x1, textureAtlasPosition.y1);
			}
			guiShaderProg.ModelMatrix = matrixf.Values;
			guiShaderProg.ProjectionMatrix = game.CurrentProjectionMatrix;
			guiShaderProg.ModelViewMatrix = matrixf.ReverseMul(game.CurrentModelViewMatrix).Values;
			guiShaderProg.ApplyModelMat = 1;
			if (game.api.eventapi.itemStackRenderersByTarget[(int)itemstack.Collectible.ItemClass][0].TryGetValue(itemstack.Collectible.Id, out var value))
			{
				value(inSlot, itemStackRenderInfo, matrixf, posX, posY, posZ, size, color, origRotate, showStackSize);
				guiShaderProg.ApplyModelMat = 0;
				guiShaderProg.NormalShaded = 0;
				guiShaderProg.RgbaGlowIn = new Vec4f(0f, 0f, 0f, 0f);
				guiShaderProg.AlphaTest = 0f;
				return;
			}
			guiShaderProg.DamageEffect = itemStackRenderInfo.DamageEffect;
			game.api.renderapi.RenderMultiTextureMesh(itemStackRenderInfo.ModelRef, "tex2d");
			guiShaderProg.ApplyModelMat = 0;
			guiShaderProg.NormalShaded = 0;
			guiShaderProg.TempGlowMode = 0;
			guiShaderProg.DamageEffect = 0f;
			LoadedTexture value2 = null;

// Extracted from InventoryItemRenderer.cs (VS 1.22.7, ilspycmd), starting at line 349. Read-only reference.
	public static ItemRenderInfo GetItemStackRenderInfo(ClientMain game, ItemSlot inSlot, EnumItemRenderTarget target, float dt)
	{
		ItemStack itemstack = inSlot.Itemstack;
		if (itemstack == null || itemstack.Collectible.Code == null)
		{
			return new ItemRenderInfo();
		}
		ItemRenderInfo renderinfo = new ItemRenderInfo();
		renderinfo.dt = dt;
		switch (target)
		{
		case EnumItemRenderTarget.Ground:
			renderinfo.Transform = itemstack.Collectible.GroundTransform;
			break;
		case EnumItemRenderTarget.Gui:
			renderinfo.Transform = itemstack.Collectible.GuiTransform;
			break;
		case EnumItemRenderTarget.HandTp:
			renderinfo.Transform = itemstack.Collectible.TpHandTransform;
			break;
		case EnumItemRenderTarget.HandTpOff:
			renderinfo.Transform = itemstack.Collectible.TpOffHandTransform ?? itemstack.Collectible.TpHandTransform;
			break;
		}
		if (itemstack.Collectible?.Code == null)
		{
			renderinfo.ModelRef = ((itemstack.Block == null) ? game.TesselatorManager.unknownItemModelRef : game.TesselatorManager.unknownBlockModelRef);
		}
		else if (itemstack.Class == EnumItemClass.Block)
		{
			renderinfo.ModelRef = game.TesselatorManager.blockModelRefsInventory[itemstack.Id];
		}
		else
		{
			int num = (itemstack.TempAttributes.HasAttribute("renderVariant") ? itemstack.TempAttributes.GetInt("renderVariant") : itemstack.Attributes.GetInt("renderVariant"));
			if (num != 0 && (num < 0 || game.TesselatorManager.altItemModelRefsInventory[itemstack.Id] == null || game.TesselatorManager.altItemModelRefsInventory[itemstack.Id].Length < num - 1))
			{
				game.Logger.Warning("Itemstack {0} has an invalid renderVariant {1}. No such model variant exists. Will reset to 0", itemstack.GetName(), num);
				itemstack.TempAttributes.SetInt("renderVariant", 0);
				num = 0;
			}
			if (num == 0)
			{
				renderinfo.ModelRef = game.TesselatorManager.itemModelRefsInventory[itemstack.Id];
			}
			else
			{
				renderinfo.ModelRef = game.TesselatorManager.altItemModelRefsInventory[itemstack.Id][num - 1];
			}
		}
		ItemRenderInfo itemRenderInfo = renderinfo;
		bool normalShaded;
		if (itemstack.Class != EnumItemClass.Block)
		{
			CompositeShape shape = itemstack.Item.Shape;
			normalShaded = shape != null && !shape.VoxelizeTexture;
		}
		else
		{
			CompositeShape shape2 = itemstack.Block.Shape;
			normalShaded = shape2 != null && !shape2.VoxelizeTexture;
		}
		itemRenderInfo.NormalShaded = normalShaded;
		renderinfo.TextureSize.Width = ((itemstack.Class == EnumItemClass.Block) ? game.BlockAtlasManager.Size.Width : game.ItemAtlasManager.Size.Width);
		renderinfo.TextureSize.Height = ((itemstack.Class == EnumItemClass.Block) ? game.BlockAtlasManager.Size.Height : game.ItemAtlasManager.Size.Height);
		renderinfo.HalfTransparent = itemstack.Block != null && (itemstack.Block.RenderPass == EnumChunkRenderPass.Meta || itemstack.Block.RenderPass == EnumChunkRenderPass.Transparent);
		renderinfo.AlphaTest = itemstack.Collectible.RenderAlphaTest;
		renderinfo.CullFaces = itemstack.Block != null && (itemstack.Block.RenderPass == EnumChunkRenderPass.Opaque || itemstack.Block.RenderPass == EnumChunkRenderPass.TopSoil);
		renderinfo.ApplyColor = renderinfo.NormalShaded;
		TransitionState transitionState = itemstack.Collectible.UpdateAndGetTransitionState(game, inSlot, EnumTransitionType.Perish);
		if (transitionState != null && transitionState.TransitionLevel > 0f)

// Extracted from ClientMain.cs (VS 1.22.7, ilspycmd), starting at line 1554. Read-only reference.
	public void OrthoMode(int width, int height, bool inverseY = false)
	{
		GlMatrixModeProjection();
		GlPushMatrix();
		GlLoadIdentity();
		if (inverseY)
		{
			GlOrtho(0.0, width, 0.0, height, 0.4000000059604645, 20001.0);
		}
		else
		{
			GlOrtho(0.0, width, height, 0.0, 0.4000000059604645, 20001.0);
		}
		GlMatrixModeModelView();
		GlPushMatrix();
		GlLoadIdentity();
		GL.DepthRange(0f, 20000f);
		GlTranslate(0.0, 0.0, -19849.0);
	}

	public void PerspectiveMode()

// Extracted from GuiElementPassiveItemSlot.cs (VS 1.22.7, ilspycmd), starting at line 13. Read-only reference.
	public static double unscaledSlotSize = 48.0;

	private ItemSlot slot;

