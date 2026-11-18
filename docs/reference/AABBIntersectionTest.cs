using System;
using Vintagestory.API.Common;

namespace Vintagestory.API.MathTools;

public class AABBIntersectionTest
{
	private BlockFacing hitOnBlockFaceTmp = BlockFacing.DOWN;

	private Vec3d hitPositionTmp = new Vec3d();

	private Vec3d lastExitedBlockFacePos = new Vec3d();

	public IWorldIntersectionSupplier bsTester;

	private Cuboidd tmpCuboidd = new Cuboidd();

	public Vec3d hitPosition = new Vec3d();

	public Ray ray = new Ray();

	public BlockPos pos = new BlockPos(0);

	public BlockFacing hitOnBlockFace = BlockFacing.DOWN;

	public int hitOnSelectionBox;

	public string hitOnSelectionBoxId;

	private Block blockIntersected;

	public AABBIntersectionTest(IWorldIntersectionSupplier blockSelectionTester)
	{
		bsTester = blockSelectionTester;
	}

	public void LoadRayAndPos(Line3D line3d)
	{
		ray.origin.Set(line3d.Start[0], line3d.Start[1], line3d.Start[2]);
		ray.dir.Set(line3d.End[0] - line3d.Start[0], line3d.End[1] - line3d.Start[1], line3d.End[2] - line3d.Start[2]);
		pos.SetAndCorrectDimension((int)line3d.Start[0], (int)line3d.Start[1], (int)line3d.Start[2]);
	}

	public void LoadRayAndPos(Ray ray)
	{
		this.ray = ray;
		pos.SetAndCorrectDimension(ray.origin);
	}

	public BlockSelection GetSelectedBlock(Vec3d from, Vec3d to, BlockFilter filter = null)
	{
		LoadRayAndPos(new Line3D
		{
			Start = new double[3] { from.X, from.Y, from.Z },
			End = new double[3] { to.X, to.Y, to.Z }
		});
		float maxDistance = from.DistanceTo(to);
		return GetSelectedBlock(maxDistance, filter);
	}

	public BlockSelection GetSelectedBlock(float maxDistance, BlockFilter filter = null, bool testCollide = false)
	{
		float num = 0f;
		BlockFacing exitingFullBlockFace = GetExitingFullBlockFace(pos, ref lastExitedBlockFacePos);
		if (exitingFullBlockFace == null)
		{
			return null;
		}
		float num2 = (maxDistance + 1f) * (maxDistance + 1f);
		while (!RayIntersectsBlockSelectionBox(pos, filter, testCollide))
		{
			if (num >= num2)
			{
				return null;
			}
			pos.Offset(exitingFullBlockFace);
			exitingFullBlockFace = GetExitingFullBlockFace(pos, ref lastExitedBlockFacePos);
			if (exitingFullBlockFace == null)
			{
				return null;
			}
			num = pos.DistanceSqTo(ray.origin.X - 0.5, ray.origin.Y - 0.5, ray.origin.Z - 0.5);
		}
		if (hitPosition.SquareDistanceTo(ray.origin) > maxDistance * maxDistance)
		{
			return null;
		}
		return new BlockSelection
		{
			Face = hitOnBlockFace,
			Position = pos.CopyAndCorrectDimension(),
			HitPosition = hitPosition.SubCopy(pos.X, pos.InternalY, pos.Z),
			SelectionBoxIndex = hitOnSelectionBox,
			SelectionBoxId = hitOnSelectionBoxId,
			Block = blockIntersected
		};
	}

	public bool RayIntersectsBlockSelectionBox(BlockPos pos, BlockFilter filter, bool testCollide = false)
	{
		Block block = bsTester.blockAccessor.GetBlock(pos, 2);
		Cuboidf[] array;
		if (block.SideSolid.Any)
		{
			array = (testCollide ? block.GetCollisionBoxes(bsTester.blockAccessor, pos) : block.GetSelectionBoxes(bsTester.blockAccessor, pos));
		}
		else
		{
			block = bsTester.GetBlock(pos);
			array = (testCollide ? block.GetCollisionBoxes(bsTester.blockAccessor, pos) : bsTester.GetBlockIntersectionBoxes(pos));
		}
		if (array == null)
		{
			return false;
		}
		if (filter != null && !filter(pos, block))
		{
			return false;
		}
		bool flag = false;
		bool flag2 = false;
		for (int i = 0; i < array.Length; i++)
		{
			tmpCuboidd.Set(array[i]).Translate(pos.X, pos.InternalY, pos.Z);
			if (RayIntersectsWithCuboid(tmpCuboidd, ref hitOnBlockFaceTmp, ref hitPositionTmp))
			{
				bool flag3 = array[i] is DecorSelectionBox;
				if (!flag || !(!flag2 | flag3) || !(hitPosition.SquareDistanceTo(ray.origin) <= hitPositionTmp.SquareDistanceTo(ray.origin)))
				{
					hitOnSelectionBox = i;
					hitOnSelectionBoxId = (array[i] as CuboidfWithId)?.Id;
					flag = true;
					flag2 = flag3;
					hitOnBlockFace = hitOnBlockFaceTmp;
					hitPosition.Set(hitPositionTmp);
				}
			}
		}
		if (flag && array[hitOnSelectionBox] is DecorSelectionBox { PosAdjust: var posAdjust } && posAdjust != null)
		{
			pos.Add(posAdjust);
			block = bsTester.GetBlock(pos);
		}
		if (flag)
		{
			blockIntersected = block;
		}
		return flag;
	}

	public bool RayIntersectsWithCuboid(Cuboidd selectionBox)
	{
		if (selectionBox == null)
		{
			return false;
		}
		return RayIntersectsWithCuboid(tmpCuboidd, ref hitOnBlockFace, ref hitPosition);
	}

	public bool RayIntersectsWithCuboid(Cuboidf selectionBox, double posX, double posY, double posZ)
	{
		if (selectionBox == null)
		{
			return false;
		}
		tmpCuboidd.Set(selectionBox).Translate(posX, posY, posZ);
		return RayIntersectsWithCuboid(tmpCuboidd, ref hitOnBlockFace, ref hitPosition);
	}

	public bool RayIntersectsWithCuboid(Cuboidd selectionBox, ref BlockFacing hitOnBlockFace, ref Vec3d hitPosition)
	{
		if (selectionBox == null)
		{
			return false;
		}
		double num = selectionBox.X2 - selectionBox.X1;
		double num2 = selectionBox.Y2 - selectionBox.Y1;
		double num3 = selectionBox.Z2 - selectionBox.Z1;
		for (int i = 0; i < 6; i++)
		{
			BlockFacing blockFacing = BlockFacing.ALLFACES[i];
			Vec3i normali = blockFacing.Normali;
			double num4 = (double)normali.X * ray.dir.X + (double)normali.Y * ray.dir.Y + (double)normali.Z * ray.dir.Z;
			if (!(num4 < -1E-05))
			{
				continue;
			}
			FastVec3d vec = new FastVec3d(blockFacing.PlaneCenter).Mul(num, num2, num3).Add(selectionBox.X1, selectionBox.Y1, selectionBox.Z1);
			FastVec3d fastVec3d = new FastVec3d(vec).Sub(ray.origin);
			double num5 = (fastVec3d.X * (double)normali.X + fastVec3d.Y * (double)normali.Y + fastVec3d.Z * (double)normali.Z) / num4;
			if (num5 >= 0.0)
			{
				hitPosition.Set(ray.origin.X + ray.dir.X * num5, ray.origin.Y + ray.dir.Y * num5, ray.origin.Z + ray.dir.Z * num5);
				lastExitedBlockFacePos.Set(vec.ReverseSub(hitPosition));
				if (Math.Abs(lastExitedBlockFacePos.X) <= num / 2.0 && Math.Abs(lastExitedBlockFacePos.Y) <= num2 / 2.0 && Math.Abs(lastExitedBlockFacePos.Z) <= num3 / 2.0)
				{
					hitOnBlockFace = blockFacing;
					return true;
				}
			}
		}
		return false;
	}

	private BlockFacing GetExitingFullBlockFace(BlockPos pos, ref Vec3d exitPos)
	{
		for (int i = 0; i < 6; i++)
		{
			BlockFacing blockFacing = BlockFacing.ALLFACES[i];
			Vec3i normali = blockFacing.Normali;
			double num = (double)normali.X * ray.dir.X + (double)normali.Y * ray.dir.Y + (double)normali.Z * ray.dir.Z;
			if (!(num > 1E-05))
			{
				continue;
			}
			FastVec3d vec = new FastVec3d(pos.X, pos.InternalY, pos.Z).Add(blockFacing.PlaneCenter);
			FastVec3d fastVec3d = new FastVec3d(vec).Sub(ray.origin);
			double num2 = (fastVec3d.X * (double)normali.X + fastVec3d.Y * (double)normali.Y + fastVec3d.Z * (double)normali.Z) / num;
			if (num2 >= 0.0)
			{
				FastVec3d fastVec3d2 = new FastVec3d(ray.origin.X + ray.dir.X * num2, ray.origin.Y + ray.dir.Y * num2, ray.origin.Z + ray.dir.Z * num2);
				exitPos.Set(fastVec3d2.Sub(vec));
				if (Math.Abs(exitPos.X) <= 0.5 && Math.Abs(exitPos.Y) <= 0.5 && Math.Abs(exitPos.Z) <= 0.5)
				{
					return blockFacing;
				}
			}
		}
		return null;
	}
}
