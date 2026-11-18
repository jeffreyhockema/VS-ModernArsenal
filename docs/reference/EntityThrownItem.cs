using System;
using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace Vintagestory.GameContent;

public class EntityThrownItem : EntityProjectileBase
{
	public float collidedAccum;

	public float VerticalImpactBreakChance;

	public float ImpactParticleSize = 1f;

	public int ImpactParticleCount = 20;

	private float xdir;

	private float zdir;

	public override bool IsInteractable => false;

	public override void Initialize(EntityProperties properties, ICoreAPI api, long InChunkIndex3d)
	{
		base.Initialize(properties, api, InChunkIndex3d);
	}

	public override void OnTesselation(ref Shape entityShape, string shapePathForLogging)
	{
		base.OnTesselation(ref entityShape, shapePathForLogging);
		ProjectileStack.ResolveBlockOrItem(Api.World);
		CompositeShape compositeShape = ((ProjectileStack.Class == EnumItemClass.Item) ? ProjectileStack.Item.Shape : ProjectileStack.Block.Shape);
		IDictionary<string, CompositeTexture> dictionary;
		if (ProjectileStack.Class != EnumItemClass.Item)
		{
			dictionary = ProjectileStack.Block.Textures;
		}
		else
		{
			IDictionary<string, CompositeTexture> textures = ProjectileStack.Item.Textures;
			dictionary = textures;
		}
		IDictionary<string, CompositeTexture> dictionary2 = dictionary;
		if (compositeShape == null)
		{
			return;
		}
		ICoreClientAPI coreClientAPI = Api as ICoreClientAPI;
		entityShape = coreClientAPI.TesselatorManager.GetCachedShape(compositeShape.Base);
		IDictionary<string, CompositeTexture> textures2 = Properties.Client.Textures;
		foreach (KeyValuePair<string, CompositeTexture> item in dictionary2)
		{
			CompositeTexture compositeTexture = item.Value.Clone();
			textures2[item.Key] = compositeTexture;
			compositeTexture.Bake(Api.Assets);
			coreClientAPI.EntityTextureAtlas.GetOrInsertTexture(compositeTexture.Baked.TextureFilenames[0], out var textureSubId, out var _);
			compositeTexture.Baked.TextureSubId = textureSubId;
		}
	}

	public override void OnGameTick(float dt)
	{
		base.OnGameTick(dt);
		if (ShouldDespawn)
		{
			return;
		}
		EntityPos pos = Pos;
		Stuck = Api.Side == EnumAppSide.Server && pos.Motion.LengthSq() < 0.0001 && World.CollisionTester.IsColliding(World.BlockAccessor, CollisionBox, Pos.XYZ);
		if (Stuck)
		{
			pos.Pitch = 0f;
			pos.Roll = 0f;
			pos.Motion.X = 0.0;
			pos.Motion.Z = 0.0;
			collidedAccum += dt;
			if (!Collectible && collidedAccum > 1f)
			{
				Die();
			}
		}
		else
		{
			pos.Pitch = (float)World.ElapsedMilliseconds / 300f % ((float)Math.PI * 2f);
			pos.Roll = 0f;
			pos.Yaw = (float)World.ElapsedMilliseconds / 400f % ((float)Math.PI * 2f);
		}
		if (World is IServerWorldAccessor && (!Stuck || pos.Motion.Length() * 4.0 > 0.10000000149011612))
		{
			Entity nearestEntity = World.GetNearestEntity(Pos.XYZ, 5f, 5f, (Entity e) => e.EntityId != EntityId && (FiredBy == null || e.EntityId != FiredBy.EntityId || World.ElapsedMilliseconds - msLaunch >= 500) && e.IsInteractable && e.SelectionBox.ToDouble().Translate(e.Pos.X, e.Pos.Y, e.Pos.Z).ShortestDistanceFrom(Pos.X, Pos.Y, Pos.Z) < 0.4000000059604645);
			if (nearestEntity != null)
			{
				DamageSource damageSource = new DamageSource
				{
					Source = ((FiredBy is EntityPlayer) ? EnumDamageSource.Player : EnumDamageSource.Entity),
					SourceEntity = this,
					CauseEntity = FiredBy,
					Type = DamageType,
					DamageTier = DamageTier,
					IgnoreInvFrames = IgnoreInvFrames,
					YDirKnockbackDiv = 3f
				};
				bool flag = false;
				if (nearestEntity.ShouldReceiveDamage(damageSource, Damage))
				{
					flag = nearestEntity.ReceiveDamage(damageSource, Damage);
				}
				World.PlaySoundAt(new AssetLocation("sounds/thud"), this, null, randomizePitch: false);
				World.SpawnCubeParticles(nearestEntity.Pos.XYZ.OffsetCopy(0.0, 0.2, 0.0), ProjectileStack, 0.2f, ImpactParticleCount, ImpactParticleSize);
				if ((FiredBy is EntityPlayer) & flag)
				{
					World.PlaySoundFor(new AssetLocation("sounds/player/projectilehit"), (FiredBy as EntityPlayer).Player, randomizePitch: false, 24f);
				}
				if (World.Rand.NextDouble() > (double)DropOnImpactChance)
				{
					Die();
				}
				return;
			}
		}
		beforeCollided = false;
		motionBeforeCollide.Set(pos.Motion.X, pos.Motion.Y, pos.Motion.Z);
	}

	public override void OnCollided()
	{
		EntityPos pos = Pos;
		double num = pos.Motion.Length();
		if (num == 0.0)
		{
			return;
		}
		if (!beforeCollided && World is IServerWorldAccessor)
		{
			double num2 = motionBeforeCollide.Length();
			if (num2 == 0.0)
			{
				num2 = num;
			}
			float num3 = GameMath.Clamp((float)num2 * 4f, 0f, 1f);
			xdir = 0f;
			zdir = 0f;
			if (CollidedHorizontally)
			{
				xdir = ((pos.Motion.X != 0.0) ? 1 : (-1));
				zdir = ((pos.Motion.Z != 0.0) ? 1 : (-1));
				pos.Motion.X = (double)xdir * motionBeforeCollide.X * 0.4000000059604645;
				pos.Motion.Z = (double)zdir * motionBeforeCollide.Z * 0.4000000059604645;
				if (num3 > 0.1f && World.Rand.NextDouble() > (double)DropOnImpactChance)
				{
					Die();
				}
			}
			if (CollidedVertically)
			{
				bool flag = false;
				if (motionBeforeCollide.Y <= -0.01)
				{
					pos.Motion.Y = GameMath.Clamp(motionBeforeCollide.Y * -0.30000001192092896, -0.10000000149011612, 0.10000000149011612);
					flag = true;
				}
				if (!flag && pos.Motion.Y >= 0.0 && pos.Motion.Y <= 1E-07)
				{
					pos.Motion.X = 0.0;
					pos.Motion.Z = 0.0;
					flag = true;
				}
				if (flag && num3 > 0.1f && World.Rand.NextDouble() > (double)(1f - VerticalImpactBreakChance))
				{
					Die();
				}
			}
			if (num3 > 0f)
			{
				World.PlaySoundAt(new AssetLocation("sounds/thud"), this, null, randomizePitch: false, 32f, num3);
			}
			WatchedAttributes.MarkAllDirty();
		}
		beforeCollided = true;
	}

	public override void Die(EnumDespawnReason reason = EnumDespawnReason.Death, DamageSource damageSourceForDeath = null)
	{
		if (reason == EnumDespawnReason.Death && World.Side == EnumAppSide.Server)
		{
			ProjectileStack.ResolveBlockOrItem(World);
			World.SpawnCubeParticles(Pos.XYZ.OffsetCopy(0.0, 0.2, 0.0), ProjectileStack, 0.5f, ImpactParticleCount, ImpactParticleSize, null, new Vec3f(xdir * (float)motionBeforeCollide.X * 8f, 0f, zdir * (float)motionBeforeCollide.Z * 8f));
		}
		base.Die(reason, damageSourceForDeath);
	}

	public override void OnCollideWithLiquid()
	{
		if (motionBeforeCollide.Y < 0.0 && motionBeforeCollide.Y > -0.30000001192092896)
		{
			Pos.Motion.Y = GameMath.Clamp(motionBeforeCollide.Y * -0.5, -0.10000000149011612, 0.10000000149011612);
			PositionBeforeFalling.Y = Pos.Y + 1.0;
			doSplashEffects(0.5, 3.0);
		}
		else
		{
			base.OnCollideWithLiquid();
		}
	}
}
