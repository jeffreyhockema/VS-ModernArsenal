// Extracted from ModelTransformNoDefaults.cs (VS 1.22.7, ilspycmd), starting at line 92. Read-only reference.
	public float[] AsMatrix
	{
		get
		{
			float[] array = Mat4f.Create();
			Mat4f.Translate(array, array, Translation.X, Translation.Y, Translation.Z);
			Mat4f.Translate(array, array, Origin.X, Origin.Y, Origin.Z);
			if (Rotation.X != 0f || Rotation.Y != 0f || Rotation.Z != 0f)
			{
				Mat4f.RotateX(array, array, Rotation.X * ((float)Math.PI / 180f));
				Mat4f.RotateY(array, array, Rotation.Y * ((float)Math.PI / 180f));
				Mat4f.RotateZ(array, array, Rotation.Z * ((float)Math.PI / 180f));
			}
			Mat4f.Scale(array, array, ScaleXYZ.X, ScaleXYZ.Y, ScaleXYZ.Z);
			Mat4f.Translate(array, array, 0f - Origin.X, 0f - Origin.Y, 0f - Origin.Z);
			return array;
		}
	}

	/// <summary>
	/// Clears the transformation values.

// Extracted from Mat4f.cs (VS 1.22.7, ilspycmd), starting at line 1018. Read-only reference.
	public static void RotateByXYZ(Span<float> matrix, float radX, float radY, float radZ)
	{
		if (radX != 0f || radY != 0f || radZ != 0f)
		{
			float num = GameMath.Sin(radX);
			float num2 = GameMath.Cos(radX);
			float num3 = GameMath.Sin(radY);
			float num4 = GameMath.Cos(radY);
			float num5 = GameMath.Sin(radZ);
			float num6 = GameMath.Cos(radZ);
			float num7 = num * num3;
			float num8 = (0f - num2) * num3;
			float num9 = num4 * num6;
			float num10 = num7 * num6 + num2 * num5;
			float num11 = num8 * num6 + num * num5;
			float num12 = (0f - num4) * num5;
			float num13 = num2 * num6 - num7 * num5;
			float num14 = num * num6 - num8 * num5;
			float num15 = (0f - num) * num4;
			float num16 = num2 * num4;
			float num17 = matrix[0];
			float num18 = matrix[1];
			float num19 = matrix[2];
			float num20 = matrix[3];
			float num21 = matrix[4];
			float num22 = matrix[5];
			float num23 = matrix[6];
			float num24 = matrix[7];
			float num25 = matrix[8];
			float num26 = matrix[9];
			float num27 = matrix[10];
			float num28 = matrix[11];
			matrix[0] = num9 * num17 + num10 * num21 + num11 * num25;
			matrix[1] = num9 * num18 + num10 * num22 + num11 * num26;
			matrix[2] = num9 * num19 + num10 * num23 + num11 * num27;
			matrix[3] = num9 * num20 + num10 * num24 + num11 * num28;
			matrix[4] = num12 * num17 + num13 * num21 + num14 * num25;
			matrix[5] = num12 * num18 + num13 * num22 + num14 * num26;
			matrix[6] = num12 * num19 + num13 * num23 + num14 * num27;
			matrix[7] = num12 * num20 + num13 * num24 + num14 * num28;
			matrix[8] = num3 * num17 + num15 * num21 + num16 * num25;
			matrix[9] = num3 * num18 + num15 * num22 + num16 * num26;
			matrix[10] = num3 * num19 + num15 * num23 + num16 * num27;
			matrix[11] = num3 * num20 + num15 * num24 + num16 * num28;
		}
	}

	/// <summary>
	/// Creates a matrix from a quaternion rotation and vector translation
	/// This is equivalent to (but much faster than):
	///     mat4.identity(dest);

