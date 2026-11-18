using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Util;

namespace Vintagestory.GameContent;

public class AiTaskSeekEntity : AiTaskBaseTargetable
{
	protected Vec3d targetPos;

	private readonly Vec3d ownPos = new Vec3d();

	protected float moveSpeed = 0.02f;

	protected float seekingRange = 25f;

	protected float belowTempSeekingRange = 25f;

	protected float belowTempThreshold = -999f;

	protected float maxFollowTime = 60f;

	protected bool stopNow;

	protected bool active;

	protected float currentFollowTime;

	protected bool alarmHerd;

	protected bool leapAtTarget;

	protected float leapHeightMul = 1f;

	protected string leapAnimationCode = "jump";

	protected float leapChance = 1f;

	protected EnumAttackPattern attackPattern;

	protected EnumAICreatureType? creatureType;

	protected long finishedMs;

	protected bool jumpAnimOn;

	protected long lastSearchTotalMs;

	protected long attackModeBeginTotalMs;

	protected long lastHurtByTargetTotalMs;

	protected float extraTargetDistance;

	protected bool lowTempRangeMode;

	protected bool revengeRangeMode;

	protected int searchWaitMs = 4000;

	protected Vec3d lastGoalReachedPos;

	protected Dictionary<long, int> futilityCounters;

	public ActionBoolReturn<Entity> OnIsSuitableTarget;

	private EnumEntitySearchType searchType;

	private long jumpedMS;

	private float lastPathUpdateSeconds;

	public float NowSeekRange { get; set; }

	protected bool RecentlyHurt => entity.World.ElapsedMilliseconds - lastHurtByTargetTotalMs < 10000;

	protected bool RemainInOffensiveMode => entity.World.ElapsedMilliseconds - attackModeBeginTotalMs < 20000;

	public AiTaskSeekEntity(EntityAgent entity, JsonObject taskConfig, JsonObject aiConfig)
		: base(entity, taskConfig, aiConfig)
	{
		if (Id == null)
		{
			Id = "seekentity";
		}
		tamingGenerations = taskConfig["tamingGenerations"].AsFloat(10f);
		JsonObject jsonObject = taskConfig["leapAnimation"];
		leapAnimationCode = ((jsonObject.Token == null) ? "jump" : jsonObject.AsString());
		leapChance = taskConfig["leapChance"].AsFloat(1f);
		leapHeightMul = taskConfig["leapHeightMul"].AsFloat(1f);
		moveSpeed = taskConfig["movespeed"].AsFloat(0.02f);
		extraTargetDistance = taskConfig["extraTargetDistance"].AsFloat();
		seekingRange = taskConfig["seekingRange"].AsFloat(25f);
		belowTempSeekingRange = taskConfig["belowTempSeekingRange"].AsFloat(25f);
		belowTempThreshold = taskConfig["belowTempThreshold"].AsFloat(-999f);
		maxFollowTime = taskConfig["maxFollowTime"].AsFloat(60f);
		alarmHerd = taskConfig["alarmHerd"].AsBool();
		leapAtTarget = taskConfig["leapAtTarget"].AsBool();
		searchWaitMs = taskConfig["searchWaitMs"].AsInt(4000);
		if (!Enum.TryParse<EnumEntitySearchType>(taskConfig["searchType"].AsString(), out searchType))
		{
			searchType = EnumEntitySearchType.Creatures;
		}
		if (taskConfig["aiCreatureType"].Exists)
		{
			creatureType = (EnumAICreatureType)taskConfig["aiCreatureType"].AsInt();
		}
	}

	protected override void SetDefaultValues()
	{
		base.SetDefaultValues();
		ExecutionChance = 0.1;
	}

	public override bool ShouldExecute()
	{
		if (noEntityCodes && (attackedByEntity == null || !retaliateAttacks))
		{
			return false;
		}
		if (rand.NextDouble() > ExecutionChance && (WhenInEmotionStates == null || !IsInEmotionState(WhenInEmotionStates)) && !RecentlyAttacked)
		{
			return false;
		}
		if (!PreconditionsSatisfied())
		{
			return false;
		}
		if (WhenInEmotionStates == null && rand.NextDouble() > 0.5)
		{
			return false;
		}
		if (lastSearchTotalMs + searchWaitMs > entity.World.ElapsedMilliseconds)
		{
			return false;
		}
		if (jumpAnimOn && entity.World.ElapsedMilliseconds - finishedMs > 2000)
		{
			entity.AnimManager.StopAnimation("jump");
		}
		if (cooldownUntilMs > entity.World.ElapsedMilliseconds && !RecentlyAttacked)
		{
			return false;
		}
		lastSearchTotalMs = entity.World.ElapsedMilliseconds;
		if (!RecentlyAttacked)
		{
			attackedByEntity = null;
			revengeRangeMode = false;
		}
		NowSeekRange = getSeekRange();
		if (ShouldRetaliateForRange(NowSeekRange))
		{
			targetEntity = attackedByEntity;
			targetPos = targetEntity.Pos.XYZ;
			revengeRangeMode = true;
			return true;
		}
		bool isTamed = GetIsTamed();
		ownPos.SetWithDimension(entity.Pos);
		ref Entity? reference = ref targetEntity;
		EntityPartitioning entityPartitioning = partitionUtil;
		Vec3d position = ownPos;
		double radius = NowSeekRange;
		ActionConsumable<Entity> matches;
		if (EntityTags.IsEmpty)
		{
			matches = ((targetEntityFirstLetters.Length == 0) ? ((ActionConsumable<Entity>)((Entity e) => noTagMatchAll(e, isTamed))) : ((ActionConsumable<Entity>)((Entity e) => noTagMatchNoAll(e, isTamed))));
		}
		else
		{
			matches = (Entity e) => tagMatch(e, isTamed);
		}
		reference = entityPartitioning.GetNearestEntity(position, radius, matches, searchType);
		if (targetEntity == null)
		{
			return false;
		}
		ActionBoolReturn<Entity> onIsSuitableTarget = OnIsSuitableTarget;
		if (onIsSuitableTarget != null && !onIsSuitableTarget(targetEntity))
		{
			return false;
		}
		if (alarmHerd && entity.HerdId > 0)
		{
			entity.World.GetNearestEntity(ownPos, NowSeekRange, NowSeekRange, (Entity e) =>
			{
				EntityAgent entityAgent = e as EntityAgent;
				if (e.EntityId != entity.EntityId && entityAgent != null && entityAgent.Alive && entityAgent.HerdId == entity.HerdId)
				{
					entityAgent.Notify("seekEntity", targetEntity);
				}
				return false;
			});
		}
		targetPos = targetEntity.Pos.XYZ;
		return entity.Pos.SquareDistanceTo(targetPos) > (double)MinDistanceToTarget();
	}

	protected virtual bool GetIsTamed()
	{
		return (float)GetOwnGeneration() >= tamingGenerations;
	}

	private bool tagMatch(Entity e, bool fullyTamed)
	{
		if (fullyTamed && (isNonAttackingPlayer(e) || entity.ToleratesDamageFrom(attackedByEntity)))
		{
			return false;
		}
		return IsTargetableEntity(e, NowSeekRange);
	}

	private bool noTagMatchNoAll(Entity e, bool fullyTamed)
	{
		if (fullyTamed && (isNonAttackingPlayer(e) || entity.ToleratesDamageFrom(attackedByEntity)))
		{
			return false;
		}
		return IsTargetableEntityNoTagsNoAll(e, NowSeekRange);
	}

	private bool noTagMatchAll(Entity e, bool fullyTamed)
	{
		if (fullyTamed && (isNonAttackingPlayer(e) || entity.ToleratesDamageFrom(attackedByEntity)))
		{
			return false;
		}
		return IsTargetableEntityNoTagsAll(e, NowSeekRange);
	}

	protected float getSeekRange()
	{
		float num = seekingRange;
		if (belowTempThreshold > -99f && entity.World.BlockAccessor.GetClimateAt(entity.Pos.AsBlockPos, EnumGetClimateMode.ForSuppliedDate_TemperatureOnly, entity.World.Calendar.TotalDays).Temperature <= belowTempThreshold)
		{
			num = belowTempSeekingRange;
		}
		if (ShouldRetaliateForRange(NowSeekRange * 1.5f))
		{
			num *= 1.5f;
		}
		return num;
	}

	public float MinDistanceToTarget()
	{
		return extraTargetDistance + Math.Max(0.1f, targetEntity.SelectionBox.XSize / 2f + entity.SelectionBox.XSize / 2f);
	}

	public override void StartExecute()
	{
		stopNow = false;
		active = true;
		currentFollowTime = 0f;
		attackPattern = EnumAttackPattern.DirectAttack;
		int searchDepth = 3500;
		if (world.Rand.NextDouble() < 0.05)
		{
			searchDepth = 10000;
		}
		pathTraverser.NavigateTo_Async(targetPos.Clone(), moveSpeed, MinDistanceToTarget(), OnGoalReached, OnStuck, OnSeekUnable, searchDepth, 1, creatureType);
	}

	private void OnSeekUnable()
	{
		OnSiegeUnable();
	}

	private void OnSiegeUnable()
	{
		if (targetPos.DistanceTo(entity.Pos.XYZ) < NowSeekRange && !TryCircleTarget())
		{
			OnCircleTargetUnable();
		}
	}

	public void OnCircleTargetUnable()
	{
		entity.GetBehavior<EntityBehaviorTaskAI>().TaskManager.AllTasks.ForEach((IAiTask t) =>
		{
			(t as AiTaskFleeEntity)?.InstaFleeFrom(targetEntity);
		});
	}

	private bool TryCircleTarget()
	{
		targetPos.SquareDistanceTo(entity.Pos);
		int searchDepth = 3500;
		attackPattern = EnumAttackPattern.CircleTarget;
		float num = (float)Math.Atan2(entity.Pos.X - targetPos.X, entity.Pos.Z - targetPos.Z);
		for (int i = 0; i < 3; i++)
		{
			double value = (double)num + 0.5 + world.Rand.NextDouble() / 2.0;
			double num2 = 4.0 + world.Rand.NextDouble() * 6.0;
			double x = GameMath.Sin(value) * num2;
			double z = GameMath.Cos(value) * num2;
			targetPos.Add(x, 0.0, z);
			int num3 = 0;
			bool flag = false;
			BlockPos blockPos = new BlockPos((int)targetPos.X, (int)targetPos.Y, (int)targetPos.Z);
			int num4 = 0;
			while (num3 < 5)
			{
				if (world.BlockAccessor.GetBlockBelow(blockPos, num4).SideSolid[BlockFacing.UP.Index] && !world.CollisionTester.IsColliding(world.BlockAccessor, entity.SelectionBox, new Vec3d((double)blockPos.X + 0.5, blockPos.Y - num4 + 1, (double)blockPos.Z + 0.5), alsoCheckTouch: false))
				{
					flag = true;
					targetPos.Y -= num4;
					targetPos.Y++;
					break;
				}
				if (world.BlockAccessor.GetBlockAbove(blockPos, num4).SideSolid[BlockFacing.UP.Index] && !world.CollisionTester.IsColliding(world.BlockAccessor, entity.SelectionBox, new Vec3d((double)blockPos.X + 0.5, blockPos.Y + num4 + 1, (double)blockPos.Z + 0.5), alsoCheckTouch: false))
				{
					flag = true;
					targetPos.Y += num4;
					targetPos.Y++;
					break;
				}
				num3++;
				num4++;
			}
			if (flag)
			{
				pathTraverser.NavigateTo_Async(targetPos.Clone(), moveSpeed, MinDistanceToTarget(), OnGoalReached, OnStuck, OnCircleTargetUnable, searchDepth, 1);
				return true;
			}
		}
		return false;
	}

	public override bool CanContinueExecute()
	{
		if (pathTraverser.Ready)
		{
			attackModeBeginTotalMs = entity.World.ElapsedMilliseconds;
		}
		return pathTraverser.Ready;
	}

	public double GetDistanceToTarget()
	{
		if (targetEntity == null)
		{
			return double.MaxValue;
		}
		Cuboidd cuboidd = targetEntity.SelectionBox.ToDouble().Translate(targetEntity.Pos.X, targetEntity.Pos.InternalY, targetEntity.Pos.Z);
		Vec3d vec = entity.Pos.XYZ.Add(0.0, entity.SelectionBox.Y2 / 2f, 0.0).Ahead(entity.SelectionBox.XSize / 2f, 0f, entity.Pos.Yaw);
		return cuboidd.ShortestDistanceFrom(vec);
	}

	public override bool ContinueExecute(float dt)
	{
		if (!IsInValidDayTimeHours(initialRandomness: false))
		{
			return false;
		}
		if (currentFollowTime == 0f && (!stopNow || world.Rand.NextDouble() < 0.25))
		{
			base.StartExecute();
		}
		currentFollowTime += dt;
		lastPathUpdateSeconds += dt;
		double distanceToTarget = GetDistanceToTarget();
		if (attackPattern == EnumAttackPattern.DirectAttack && lastPathUpdateSeconds >= 0.75f && targetPos.SquareDistanceTo(targetEntity.Pos.X, targetEntity.Pos.InternalY, targetEntity.Pos.Z) >= 9f)
		{
			targetPos.Set(targetEntity.Pos.X + targetEntity.Pos.Motion.X * 10.0, targetEntity.Pos.InternalY, targetEntity.Pos.Z + targetEntity.Pos.Motion.Z * 10.0);
			pathTraverser.NavigateTo(targetPos, moveSpeed, MinDistanceToTarget(), OnGoalReached, OnStuck, null, giveUpWhenNoPath: false, 2000, 1);
			lastPathUpdateSeconds = 0f;
		}
		if (leapAtTarget && !entity.AnimManager.IsAnimationActive(animMeta.Code))
		{
			RunningAnimation animationState = entity.AnimManager.Animator.GetAnimationState(leapAnimationCode);
			if (animationState == null || !animationState.Active)
			{
				animMeta.EaseInSpeed = 1f;
				animMeta.EaseOutSpeed = 1f;
				entity.AnimManager.StartAnimation(animMeta);
			}
		}
		if (jumpAnimOn && entity.World.ElapsedMilliseconds - finishedMs > 2000)
		{
			entity.AnimManager.StopAnimation(leapAnimationCode);
			animMeta.EaseInSpeed = 1f;
			animMeta.EaseOutSpeed = 1f;
			entity.AnimManager.StartAnimation(animMeta);
		}
		if (attackPattern == EnumAttackPattern.DirectAttack)
		{
			pathTraverser.CurrentTarget.X = targetEntity.Pos.X;
			pathTraverser.CurrentTarget.Y = targetEntity.Pos.InternalY;
			pathTraverser.CurrentTarget.Z = targetEntity.Pos.Z;
		}
		EntityPlayer obj = targetEntity as EntityPlayer;
		bool flag = obj != null && obj.Player?.WorldData.CurrentGameMode == EnumGameMode.Creative;
		if (!flag && leapAtTarget && rand.NextDouble() < (double)leapChance)
		{
			bool flag2 = entity.World.ElapsedMilliseconds - jumpedMS < 3000;
			if (distanceToTarget > 0.5 && distanceToTarget < 4.0 && !flag2 && targetEntity.Pos.Y + 0.1 >= entity.Pos.Y)
			{
				double num = (targetEntity.Pos.X + targetEntity.Pos.Motion.X * 80.0 - entity.Pos.X) / 30.0;
				double num2 = (targetEntity.Pos.Z + targetEntity.Pos.Motion.Z * 80.0 - entity.Pos.Z) / 30.0;
				entity.Pos.Motion.Add(num, (double)leapHeightMul * GameMath.Max(0.13, (targetEntity.Pos.Y - entity.Pos.Y) / 30.0), num2);
				float yaw = (float)Math.Atan2(num, num2);
				entity.Pos.Yaw = yaw;
				jumpedMS = entity.World.ElapsedMilliseconds;
				finishedMs = entity.World.ElapsedMilliseconds;
				if (leapAnimationCode != null)
				{
					entity.AnimManager.StopAnimation("walk");
					entity.AnimManager.StopAnimation("run");
					entity.AnimManager.StartAnimation(new AnimationMetaData
					{
						Animation = leapAnimationCode,
						Code = leapAnimationCode
					}.Init());
					jumpAnimOn = true;
				}
			}
			if (flag2 && !entity.Collided && distanceToTarget < 0.5)
			{
				entity.Pos.Motion /= 2f;
			}
		}
		float num3 = MinDistanceToTarget();
		if (targetEntity.Alive && !stopNow && !flag && pathTraverser.Active && currentFollowTime < maxFollowTime && distanceToTarget < (double)NowSeekRange)
		{
			if (!(distanceToTarget > (double)num3))
			{
				if (targetEntity is EntityAgent entityAgent)
				{
					return entityAgent.ServerControls.TriesToMove;
				}
				return false;
			}
			return true;
		}
		return false;
	}

	public override void FinishExecute(bool cancelled)
	{
		base.FinishExecute(cancelled);
		finishedMs = entity.World.ElapsedMilliseconds;
		pathTraverser.Stop();
		active = false;
	}

	public override bool Notify(string key, object data)
	{
		if (key == "seekEntity")
		{
			targetEntity = (Entity)data;
			targetPos = targetEntity.Pos.XYZ;
			return true;
		}
		return false;
	}

	public override void OnEntityHurt(DamageSource source, float damage)
	{
		base.OnEntityHurt(source, damage);
		if (targetEntity != source.GetCauseEntity() && active)
		{
			return;
		}
		lastHurtByTargetTotalMs = entity.World.ElapsedMilliseconds;
		float num = ((source.GetCauseEntity() == null) ? 0f : ((float)source.GetCauseEntity().Pos.DistanceTo(entity.Pos)));
		float seekRange = getSeekRange();
		if (num > seekRange)
		{
			entity.GetBehavior<EntityBehaviorTaskAI>().TaskManager.AllTasks.ForEach((IAiTask t) =>
			{
				(t as AiTaskFleeEntity)?.InstaFleeFrom(targetEntity);
			});
		}
	}

	private void OnStuck()
	{
		stopNow = true;
	}

	private void OnGoalReached()
	{
		if (attackPattern != EnumAttackPattern.DirectAttack)
		{
			return;
		}
		if (lastGoalReachedPos != null && (double)lastGoalReachedPos.SquareDistanceTo(entity.Pos) < 0.001)
		{
			if (futilityCounters == null)
			{
				futilityCounters = new Dictionary<long, int>();
			}
			else
			{
				futilityCounters.TryGetValue(targetEntity.EntityId, out var value);
				value++;
				futilityCounters[targetEntity.EntityId] = value;
				if (value > 19)
				{
					return;
				}
			}
		}
		lastGoalReachedPos = new Vec3d(entity.Pos);
		pathTraverser.Retarget();
	}

	public override bool CanSense(Entity e, double range)
	{
		bool flag = base.CanSense(e, range);
		if (flag && futilityCounters != null && futilityCounters.TryGetValue(e.EntityId, out var value) && value > 0)
		{
			value -= 2;
			futilityCounters[e.EntityId] = value;
			return false;
		}
		return flag;
	}
}
