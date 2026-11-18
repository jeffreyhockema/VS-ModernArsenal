using System;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;

namespace Vintagestory.API.Common;

public class DamageSource
{
	/// <summary>
	/// The type of source the damage came from.
	/// </summary>
	public EnumDamageSource Source;

	/// <summary>
	/// The type of damage that was taken.
	/// </summary>
	public EnumDamageType Type;

	/// <summary>
	/// The relative hit position of where the damage occured.
	/// </summary>
	public Vec3d HitPosition;

	/// <summary>
	/// The source entity the damage came from, if any
	/// </summary>
	public Entity SourceEntity;

	/// <summary>
	/// The entity that caused this damage, e.g. the entity that threw the SourceEntity projectile, if any
	/// <br />NOTE: will be null for non-projectile damage e.g. melee attacks: to get the attacking entity properly for both melee and projectile damage, use GetCauseEntity()
	/// </summary>
	public Entity CauseEntity;

	/// <summary>
	/// The source block the damage came from, if any
	/// </summary>
	public Block SourceBlock;

	/// <summary>
	/// the location of the damage source.
	/// </summary>
	public Vec3d SourcePos;

	/// <summary>
	/// Tier of the weapon used to damage the entity, if any
	/// </summary>
	public int DamageTier;

	/// <summary>
	/// The amount of knockback this damage will incur
	/// </summary>
	public float KnockbackStrength = 1f;

	/// <summary>
	/// If is greater than zero, damage will be turned into damage over time and will be fully applied over this time.<br />
	/// If <see cref="F:Vintagestory.API.Common.DamageSource.TicksPerDuration" /> is set to 1, it will mean that damage will just be delayed by <see cref="F:Vintagestory.API.Common.DamageSource.Duration" />.
	/// </summary>
	public TimeSpan Duration = TimeSpan.Zero;

	/// <summary>
	/// If <see cref="F:Vintagestory.API.Common.DamageSource.Duration" /> greater than zero, total damage will be split into this many portions, each applied in <see cref="F:Vintagestory.API.Common.DamageSource.Duration" />/<see cref="F:Vintagestory.API.Common.DamageSource.TicksPerDuration" /> time after another.
	/// </summary>
	public int TicksPerDuration = 1;

	/// <summary>
	/// If <see cref="F:Vintagestory.API.Common.DamageSource.Duration" /> greater than zero, this damage will be turned into damage overt time effect with this type.<br />
	/// This is used to look for specific types of DoT effects. For example it can be used to stop bleeding with bandages.
	/// </summary>
	public int DamageOverTimeType;

	public float YDirKnockbackDiv = 1f;

	public bool IgnoreInvFrames;

	public EnumDamageOverTimeEffectType DamageOverTimeTypeEnum
	{
		get
		{
			return (EnumDamageOverTimeEffectType)DamageOverTimeType;
		}
		set
		{
			DamageOverTimeType = (int)value;
		}
	}

	/// <summary>
	/// Fetches the location of the damage source from either SourcePos or SourceEntity
	/// </summary>
	/// <returns></returns>
	public Vec3d GetSourcePosition()
	{
		if (SourceEntity != null)
		{
			return SourceEntity.Pos.XYZ;
		}
		return SourcePos;
	}

	/// <summary>
	/// Get the entity that caused the damage.
	/// If a projectile like a stone was thrown this will return the entity that threw the stone instead of the stone.
	/// </summary>
	/// <returns>The entity that caused the damage</returns>
	public Entity GetCauseEntity()
	{
		return CauseEntity ?? SourceEntity;
	}

	/// <summary>
	/// If we have a hitposition this returns the pitch between the attacker and the attacked position
	/// </summary>
	/// <param name="attackedPos"></param>
	/// <param name="attackYaw"></param>
	/// <param name="attackPitch"></param>
	/// <returns></returns>
	public bool GetAttackAngle(Vec3d attackedPos, out double attackYaw, out double attackPitch)
	{
		double num;
		double num2;
		double num3;
		if (HitPosition != null)
		{
			num = HitPosition.X;
			num2 = HitPosition.Y;
			num3 = HitPosition.Z;
		}
		else if (SourceEntity != null)
		{
			num = SourceEntity.Pos.X - attackedPos.X;
			num2 = SourceEntity.Pos.Y - attackedPos.Y;
			num3 = SourceEntity.Pos.Z - attackedPos.Z;
		}
		else
		{
			if (!(SourcePos != null))
			{
				attackYaw = 0.0;
				attackPitch = 0.0;
				return false;
			}
			num = SourcePos.X - attackedPos.X;
			num2 = SourcePos.Y - attackedPos.Y;
			num3 = SourcePos.Z - attackedPos.Z;
		}
		attackYaw = Math.Atan2(num, num3);
		double y = num2;
		float num4 = (float)Math.Sqrt(num * num + num3 * num3);
		attackPitch = (float)Math.Atan2(y, num4);
		return true;
	}
}
