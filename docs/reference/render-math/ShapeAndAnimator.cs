// Extracted from ShapeElement.cs (VS 1.22.7, ilspycmd), starting at line 287. Read-only reference.
	public float[] GetLocalTransformMatrix(int animVersion, float[] output = null, ElementPose tf = null)
	{
		if (tf == null)
		{
			tf = noTransform;
		}
		if (output == null)
		{
			output = Mat4f.Create();
		}
		Span<float> span = output;
		float num = 0f;
		float num2 = 0f;
		float num3 = 0f;
		if (RotationOrigin != null)
		{
			num = (float)RotationOrigin[0] / 16f;
			num2 = (float)RotationOrigin[1] / 16f;
			num3 = (float)RotationOrigin[2] / 16f;
		}
		if (animVersion == 1)
		{
			Mat4f.Translate(span, num, num2, num3);
			Mat4f.Scale(span, (float)ScaleX, (float)ScaleY, (float)ScaleZ);
			Mat4f.RotateByXYZ(span, (float)(RotationX * 0.01745329238474369), (float)(RotationY * 0.01745329238474369), (float)(RotationZ * 0.01745329238474369));
			Mat4f.Translate(span, 0f - num + (float)From[0] / 16f + tf.translateX, 0f - num2 + (float)From[1] / 16f + tf.translateY, 0f - num3 + (float)From[2] / 16f + tf.translateZ);
			Mat4f.Scale(span, tf.scaleX, tf.scaleY, tf.scaleZ);
			Mat4f.RotateByXYZ(span, (tf.degX + tf.degOffX) * ((float)Math.PI / 180f), (tf.degY + tf.degOffY) * ((float)Math.PI / 180f), (tf.degZ + tf.degOffZ) * ((float)Math.PI / 180f));
		}
		else
		{
			Mat4f.Translate(span, num, num2, num3);
			Mat4f.RotateByXYZ(span, (float)(RotationX + (double)tf.degX + (double)tf.degOffX) * ((float)Math.PI / 180f), (float)(RotationY + (double)tf.degY + (double)tf.degOffY) * ((float)Math.PI / 180f), (float)(RotationZ + (double)tf.degZ + (double)tf.degOffZ) * ((float)Math.PI / 180f));
			Mat4f.Scale(span, (float)ScaleX * tf.scaleX, (float)ScaleY * tf.scaleY, (float)ScaleZ * tf.scaleZ);
			Mat4f.Translate(span, (float)From[0] / 16f + tf.translateX - num, (float)From[1] / 16f + tf.translateY - num2, (float)From[2] / 16f + tf.translateZ - num3);
		}
		return output;
	}


// Extracted from ShapeTesselator.cs (VS 1.22.7, ilspycmd), starting at line 286. Read-only reference.
	private void TesselateShapeElements(MeshData meshdata, ShapeElement[] elements, TesselationMetaData meta)
	{
		int num = 0;
		string[] childHaystackElements = null;
		foreach (ShapeElement shapeElement in elements)
		{
			if (meta.QuantityElements.HasValue && meta.QuantityElements-- <= 0)
			{
				break;
			}
			if (!SelectiveMatch(shapeElement.Name, meta.SelectiveElements, out var childHaystackElements2) || (meta.IgnoreElements != null && SelectiveMatch(shapeElement.Name, meta.IgnoreElements, out childHaystackElements)))
			{
				continue;
			}
			if (shapeElement.From == null || shapeElement.From.Length != 3)
			{
				ScreenManager.Platform.Logger.Warning(meta.TypeForLogging + ": shape element " + num + " has illegal from coordinates (not set or not length 3). Ignoring element.");
				break;
			}
			if (shapeElement.To == null || shapeElement.To.Length != 3)
			{
				ScreenManager.Platform.Logger.Warning(meta.TypeForLogging + ": shape element " + num + " has illegal to coordinates (not set or not length 3). Ignoring element.");
				break;
			}
			stackMatrix.Push();
			double num2;
			double num3;
			double num4;
			if (shapeElement.RotationOrigin == null)
			{
				num2 = 0.0;
				num3 = 0.0;
				num4 = 0.0;
			}
			else
			{
				num2 = shapeElement.RotationOrigin[0];
				num3 = shapeElement.RotationOrigin[1] * (double)meta.drawnHeight;
				num4 = shapeElement.RotationOrigin[2];
				stackMatrix.Translate(num2 / 16.0, num3 / 16.0, num4 / 16.0);
			}
			if (shapeElement.RotationX != 0.0)
			{
				stackMatrix.Rotate(shapeElement.RotationX * (Math.PI / 180.0), 1.0, 0.0, 0.0);
			}
			if (shapeElement.RotationY != 0.0)
			{
				stackMatrix.Rotate(shapeElement.RotationY * (Math.PI / 180.0), 0.0, 1.0, 0.0);
			}
			if (shapeElement.RotationZ != 0.0)
			{
				stackMatrix.Rotate(shapeElement.RotationZ * (Math.PI / 180.0), 0.0, 0.0, 1.0);
			}
			if (shapeElement.ScaleX != 1.0 || shapeElement.ScaleY != 1.0 || shapeElement.ScaleZ != 1.0)
			{
				stackMatrix.Scale(shapeElement.ScaleX, shapeElement.ScaleY, shapeElement.ScaleZ);
			}
			stackMatrix.Translate((shapeElement.From[0] - num2) / 16.0, (shapeElement.From[1] - num3) / 16.0, (shapeElement.From[2] - num4) / 16.0);
			if (shapeElement.HasFaces())
			{
				elementMeshData.Clear();
				TesselateShapeElement(num, elementMeshData, shapeElement, meta);
				elementMeshData.MatrixTransform(stackMatrix.Top);
				meshdata.AddMeshData(elementMeshData);
			}
			num++;
			if (shapeElement.Children != null)
			{
				TesselationMetaData tesselationMetaData = meta;
				if (childHaystackElements2 != null || childHaystackElements != null)
				{

// Extracted from ClientAnimator.cs (VS 1.22.7, ilspycmd), starting at line 263. Read-only reference.
	protected override void calculateMatrices(float dt)
	{
		if (!CalculateMatrices)
		{
			return;
		}
		jointsDone.Clear();
		int num = 0;
		for (int i = 0; i < activeAnimCount; i++)
		{
			RunningAnimation runningAnimation = CurAnims[i];
			weightsByAnimationAndElement[0][i] = runningAnimation.ElementWeights;
			num = Math.Max(num, runningAnimation.Animation.Version);
			AnimationFrame[] array = runningAnimation.Animation.PrevNextKeyFrameByFrame[(int)runningAnimation.CurrentFrame % runningAnimation.Animation.QuantityFrames];
			frameByDepthByAnimation[0][i] = array[0].RootElementTransforms;
			prevFrame[i] = array[0].FrameNumber;
			if (runningAnimation.Animation.OnAnimationEnd == EnumEntityAnimationEndHandling.Hold && (int)runningAnimation.CurrentFrame + 1 == runningAnimation.Animation.QuantityFrames)
			{
				nextFrameTransformsByAnimation[0][i] = array[0].RootElementTransforms;
				nextFrame[i] = array[0].FrameNumber;
			}
			else
			{
				nextFrameTransformsByAnimation[0][i] = array[1].RootElementTransforms;
				nextFrame[i] = array[1].FrameNumber;
			}
		}
		calculateMatrices(num, dt, RootPoses, weightsByAnimationAndElement[0], ReusableIdentityMatrix ?? (ReusableIdentityMatrix = Mat4f.Create()), frameByDepthByAnimation[0], nextFrameTransformsByAnimation[0], 0);
		float[] transformationMatrices = TransformationMatrices;
		if (transformationMatrices != null)
		{
			for (int j = 0; j < transformationMatrices.Length; j += 16)
			{
				if (!jointsById.ContainsKey(j / 16))
				{
					for (int k = 0; k < 16; k++)
					{
						transformationMatrices[j + k] = AnimatorBase.identMat[k];
					}
				}
			}
		}
		foreach (KeyValuePair<string, AttachmentPointAndPose> item in AttachmentPointByCode)
		{
			float[] animModelMatrix = item.Value.CachedPose.AnimModelMatrix;
			float[] animModelMatrix2 = item.Value.AnimModelMatrix;
			for (int l = 0; l < 16; l++)
			{
				animModelMatrix2[l] = animModelMatrix[l];
			}
		}
	}

	private void calculateMatrices(int animVersion, float dt, List<ElementPose> outFrame, ShapeElementWeights[][] weightsByAnimationAndElement, float[] modelMatrix, List<ElementPose>[] nowKeyFrameByAnimation, List<ElementPose>[] nextInKeyFrameByAnimation, int depth)
	{
		depth++;
		List<ElementPose>[] array = frameByDepthByAnimation[depth];
		List<ElementPose>[] array2 = nextFrameTransformsByAnimation[depth];
		ShapeElementWeights[][] array3 = this.weightsByAnimationAndElement[depth];
		if (localTransformMatrix == null)
		{
			localTransformMatrix = Mat4f.Create();
		}
		for (int i = 0; i < outFrame.Count; i++)
		{
			ElementPose elementPose = outFrame[i];
			ShapeElement forElement = elementPose.ForElement;
			elementPose.SetMat(modelMatrix);
			Mat4f.Identity(localTransformMatrix);
			elementPose.Clear();
			float num = 0f;
			for (int j = 0; j < activeAnimCount; j++)
			{
				RunningAnimation runningAnimation = CurAnims[j];
				ShapeElementWeights shapeElementWeights = weightsByAnimationAndElement[j][i];
				if (shapeElementWeights.BlendMode != EnumAnimationBlendMode.Add)
				{
					num += shapeElementWeights.Weight * runningAnimation.EasingFactor;
				}
			}
			for (int k = 0; k < activeAnimCount; k++)
			{
				RunningAnimation runningAnimation2 = CurAnims[k];
				ShapeElementWeights shapeElementWeights2 = weightsByAnimationAndElement[k][i];
				runningAnimation2.CalcBlendedWeight(num / shapeElementWeights2.Weight, shapeElementWeights2.BlendMode);
				ElementPose elementPose2 = nowKeyFrameByAnimation[k][i];
				ElementPose elementPose3 = nextInKeyFrameByAnimation[k][i];
				int num2 = prevFrame[k];
				int num3 = nextFrame[k];
				float num4 = ((num3 > num2) ? (num3 - num2) : (runningAnimation2.Animation.QuantityFrames - num2 + num3));
				float l = ((runningAnimation2.CurrentFrame >= (float)num2) ? (runningAnimation2.CurrentFrame - (float)num2) : ((float)(runningAnimation2.Animation.QuantityFrames - num2) + runningAnimation2.CurrentFrame)) / num4;
				elementPose.Add(elementPose2, elementPose3, l, runningAnimation2.BlendedWeight);
				array[k] = elementPose2.ChildElementPoses;
				array3[k] = shapeElementWeights2.ChildElements;
				array2[k] = elementPose3.ChildElementPoses;
			}
			forElement.GetLocalTransformMatrix(animVersion, localTransformMatrix, elementPose);
			Mat4f.Mul(elementPose.AnimModelMatrix, elementPose.AnimModelMatrix, localTransformMatrix);
			if (TransformationMatrices != null && forElement.JointId > 0 && !jointsDone.Contains(forElement.JointId))
			{
				float[] array4 = tmpMatrix ?? (tmpMatrix = Mat4f.Create());
				Mat4f.Mul(array4, elementPose.AnimModelMatrix, forElement.inverseModelTransform);
				int num5 = 16 * forElement.JointId;
				float[] transformationMatrices = TransformationMatrices;
				if (num5 + 16 > transformationMatrices.Length)
				{
					float[] transformationMatricesDefaultPose = TransformationMatricesDefaultPose;
					initMatrices(forElement.JointId + 1);
					Array.Copy(transformationMatrices, TransformationMatrices, transformationMatrices.Length);
					Array.Copy(transformationMatricesDefaultPose, TransformationMatricesDefaultPose, transformationMatricesDefaultPose.Length);
					transformationMatrices = TransformationMatrices;
				}
				for (int m = 0; m < 16; m++)
				{
					transformationMatrices[num5 + m] = array4[m];
				}
				jointsDone.Add(forElement.JointId);
			}
			if (elementPose.ChildElementPoses != null)
			{
				calculateMatrices(animVersion, dt, elementPose.ChildElementPoses, array3, elementPose.AnimModelMatrix, array, array2, depth);
			}
		}
	}

	public override string DumpCurrentState()

// Extracted from ElementPose.cs (VS 1.22.7, ilspycmd), starting at line 67. Read-only reference.
	public void Add(ElementPose tf, ElementPose tfNext, float l, float weight)
	{
		if (tf.RotShortestDistanceX)
		{
			float num = GameMath.AngleDegDistance(tf.degX, tfNext.degX);
			degX += tf.degX + num * l;
		}
		else
		{
			degX += (tf.degX * (1f - l) + tfNext.degX * l) * weight;
		}
		if (tf.RotShortestDistanceY)
		{
			float num2 = GameMath.AngleDegDistance(tf.degY, tfNext.degY);
			degY += tf.degY + num2 * l;
		}
		else
		{
			degY += (tf.degY * (1f - l) + tfNext.degY * l) * weight;
		}
		if (tf.RotShortestDistanceZ)
		{
			float num3 = GameMath.AngleDegDistance(tf.degZ, tfNext.degZ);
			degZ += tf.degZ + num3 * l;
		}
		else
		{
			degZ += (tf.degZ * (1f - l) + tfNext.degZ * l) * weight;
		}
		scaleX += ((tf.scaleX - 1f) * (1f - l) + (tfNext.scaleX - 1f) * l) * weight;
		scaleY += ((tf.scaleY - 1f) * (1f - l) + (tfNext.scaleY - 1f) * l) * weight;
		scaleZ += ((tf.scaleZ - 1f) * (1f - l) + (tfNext.scaleZ - 1f) * l) * weight;
		translateX += (tf.translateX * (1f - l) + tfNext.translateX * l) * weight;
		translateY += (tf.translateY * (1f - l) + tfNext.translateY * l) * weight;
		translateZ += (tf.translateZ * (1f - l) + tfNext.translateZ * l) * weight;
	}


// Extracted from RunningAnimation.cs (VS 1.22.7, ilspycmd), starting at line 82. Read-only reference.
	internal void CalcBlendedWeight(float weightSum, EnumAnimationBlendMode blendMode)
	{
		if (meta.AnimationSpeed != 0f)
		{
			if (weightSum == 0f)
			{
				BlendedWeight = EasingFactor;
			}
			else
			{
				BlendedWeight = GameMath.Clamp((blendMode == EnumAnimationBlendMode.Add) ? EasingFactor : (EasingFactor / Math.Max(meta.WeightCapFactor, weightSum)), 0f, 1f);
			}
		}
	}


