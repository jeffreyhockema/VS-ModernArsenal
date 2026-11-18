// EXCERPT of Vintagestory.Server.ServerMain.CreateExplosion (VintagestoryLib) -- decompiled, read-only
	public void CreateExplosion(BlockPos pos, EnumBlastType blastType, double destructionRadius, double injureRadius, float blockDropChanceMultiplier = 1f, string ignitedByPlayerUid = null)
	{
		destructionRadius = GameMath.Clamp(destructionRadius, 1.0, 16.0);
		double num = Math.Max(1.2000000476837158 * destructionRadius, injureRadius);
		if (num > (double)ShapeUtil.MaxShells)
		{
			throw new ArgumentOutOfRangeException("Radius cannot be greater than " + (int)((float)ShapeUtil.MaxShells / 1.2f));
		}
		FastVec3f[] cubicShellNormalizedVectors = ShapeUtil.GetCubicShellNormalizedVectors((int)num);
		double num2 = 0.800000011920929 * destructionRadius;
		double num3 = 0.4000000059604645 * destructionRadius;
		BlockPos blockPos = new BlockPos(pos.dimension);
		int num4 = (int)Math.Ceiling(num);
		BlockPos minPos = pos.AddCopy(-num4);
		BlockPos maxPos = pos.AddCopy(num4);
		WorldMap.PrefetchBlockAccess.PrefetchBlocks(minPos, maxPos);
		DamageSource testSrc = new DamageSource
		{
			Source = EnumDamageSource.Explosion,
			SourcePos = pos.ToVec3d(),
			Type = EnumDamageType.BluntAttack
		};
		Entity[] entitiesAround = GetEntitiesAround(pos.ToVec3d(), (float)injureRadius + 2f, (float)injureRadius + 2f, (Entity e) => e.ShouldReceiveDamage(testSrc, (float)injureRadius));
		Dictionary<long, double> dictionary = new Dictionary<long, double>();
		for (int num5 = 0; num5 < entitiesAround.Length; num5++)
		{
			dictionary[entitiesAround[num5].EntityId] = 0.0;
		}
		ExplosionSmokeParticles explosionSmokeParticles = new ExplosionSmokeParticles();
		explosionSmokeParticles.basePos = new Vec3d((double)pos.X + 0.5, (double)pos.Y + 0.5, (double)pos.Z + 0.5);
		Dictionary<BlockPos, Block> dictionary2 = new Dictionary<BlockPos, Block>();
		Cuboidd cuboidd = Block.DefaultCollisionBox.ToDouble();
		Vec3f vec3f = new Vec3f();
		for (int num6 = 0; num6 < cubicShellNormalizedVectors.Length; num6++)
		{
			double num7;
			double val = (num7 = num2 + rand.Value.NextDouble() * num3);
			double num8 = injureRadius;
			double num9 = Math.Max(val, injureRadius);
			FastVec3f vec = cubicShellNormalizedVectors[num6];
			for (double num10 = 0.0; num10 < num9; num10 += 0.25)
			{
				blockPos.Set(pos.X + (int)((double)vec.X * num10 + 0.5), pos.Y + (int)((double)vec.Y * num10 + 0.5), pos.Z + (int)((double)vec.Z * num10 + 0.5));
				if (!worldmap.IsValidPos(blockPos))
				{
					break;
				}
				num7 -= 0.25;
				num8 -= 0.25;
				if (!dictionary2.ContainsKey(blockPos))
				{
					Block block = WorldMap.PrefetchBlockAccess.GetBlock(blockPos);
					double blastResistance = block.GetBlastResistance(this, blockPos, vec3f.Set(vec), blastType);
					num7 -= blastResistance;
					if (num7 > 0.0)
					{
						dictionary2[blockPos.Copy()] = block;
						num8 -= blastResistance;
					}
					if (num7 <= 0.0 && blastResistance > 0.0)
					{
						num8 = 0.0;
					}
				}
				if (num7 <= 0.0 && num8 <= 0.0)
				{
					break;
				}
				if (!(num8 > 0.0))
				{
					continue;
				}
				foreach (Entity entity in entitiesAround)
				{
					cuboidd.Set(blockPos.X, blockPos.Y, blockPos.Z, blockPos.X + 1, blockPos.Y + 1, blockPos.Z + 1);
					if (cuboidd.IntersectsOrTouches(entity.SelectionBox, entity.Pos.X, entity.Pos.Y, entity.Pos.Z))
					{
						dictionary[entity.EntityId] = Math.Max(dictionary[entity.EntityId], num8);
					}
				}
			}
		}
		foreach (Entity entity2 in entitiesAround)
		{
			double num13 = dictionary[entity2.EntityId];
			if (num13 != 0.0)
			{
				double num14 = Math.Max(injureRadius / Math.Max(0.5, injureRadius - num13), num13);
				if (!(num14 < 0.25))
				{
					DamageSource damageSource = new DamageSource
					{
						Source = EnumDamageSource.Explosion,
						Type = EnumDamageType.BluntAttack,
						SourcePos = new Vec3d((double)pos.X + 0.5, pos.Y, (double)pos.Z + 0.5)
					};
					entity2.ReceiveDamage(damageSource, (float)num14);
				}
			}
		}
		explosionSmokeParticles.AddBlocks(dictionary2);
		foreach (KeyValuePair<BlockPos, Block> item in dictionary2)
		{
			if (item.Value.BlockMaterial != EnumBlockMaterial.Air)
			{
				item.Value.OnBlockExploded(this, item.Key, pos, blastType, ignitedByPlayerUid);
			}
		}
		WorldMap.BulkBlockAccess.Commit();
		foreach (KeyValuePair<BlockPos, Block> item2 in dictionary2)
		{
			TriggerNeighbourBlocksUpdate(item2.Key);
		}
		string text = "effect/smallexplosion";
		if (destructionRadius > 12.0)
		{
			text = "effect/largeexplosion";
		}
		else if (destructionRadius > 6.0)
		{
			text = "effect/mediumexplosion";
		}
		PlaySoundAt("sounds/" + text, (double)pos.X + 0.5, (double)pos.InternalY + 0.5, (double)pos.Z + 0.5, null, randomizePitch: false, (float)(24.0 * Math.Pow(destructionRadius, 0.5)));
		SimpleParticleProperties explosionFireParticles = ExplosionParticles.ExplosionFireParticles;
		float num15 = (float)destructionRadius / 3f;
		explosionFireParticles.MinPos.Set(pos.X, pos.Y, pos.Z);
		explosionFireParticles.MinQuantity = 100f * num15;
		explosionFireParticles.AddQuantity = (int)(20.0 * Math.Pow(destructionRadius, 0.75));
		SpawnParticles(explosionFireParticles);
		AdvancedParticleProperties explosionFireTrailCubicles = ExplosionParticles.ExplosionFireTrailCubicles;
		explosionFireTrailCubicles.Velocity = new NatFloat[3]
		{
			NatFloat.createUniform(0f, 8f + num15),
			NatFloat.createUniform(3f + num15, 3f + num15),
			NatFloat.createUniform(0f, 8f + num15)
		};
		explosionFireTrailCubicles.basePos.Set((double)pos.X + 0.5, (double)pos.InternalY + 0.5, (double)pos.Z + 0.5);
		explosionFireTrailCubicles.GravityEffect = NatFloat.createUniform(0.5f, 0f);
		explosionFireTrailCubicles.LifeLength = NatFloat.createUniform(1.5f * num15, 0.5f);
		explosionFireTrailCubicles.Quantity = NatFloat.createUniform(30f * num15, 10f);
