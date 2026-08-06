using Godot;

namespace SmolProject.World.Gen;

/// <summary>
/// Procedural people. No skinning and no imported rigs: each figure is a small
/// hierarchy of joint nodes, and every joint carries one vertex-coloured mesh, so
/// a single material draws skin, cloth, hair and shoes together and the whole
/// person animates by rotating nodes.
///
/// The figure is built facing −Z (Godot forward) standing on y = 0.
/// </summary>
public static class PedestrianKit
{
	public sealed class Rig
	{
		public required Node3D Root;
		public required Node3D Hips;
		public required Node3D Chest;
		public required Node3D Head;
		public required Node3D ShoulderL;
		public required Node3D ShoulderR;
		public required Node3D ElbowL;
		public required Node3D ElbowR;
		public required Node3D HipL;
		public required Node3D HipR;
		public required Node3D KneeL;
		public required Node3D KneeR;
		public required Node3D AnkleL;
		public required Node3D AnkleR;

		public float Height;
		public float HipY;
		public float StrideScale = 1f;
	}

	// Muted, believable street palette — a Japanese pavement is mostly navy,
	// charcoal, beige and white, with one or two brighter people in the crowd.
	private static readonly Color[] TopColors =
	{
		new(0.15f, 0.17f, 0.24f), new(0.22f, 0.23f, 0.25f), new(0.86f, 0.86f, 0.84f),
		new(0.35f, 0.30f, 0.27f), new(0.20f, 0.28f, 0.34f), new(0.55f, 0.20f, 0.20f),
		new(0.62f, 0.58f, 0.50f), new(0.28f, 0.34f, 0.28f), new(0.75f, 0.66f, 0.62f),
		new(0.13f, 0.14f, 0.18f), new(0.42f, 0.46f, 0.55f), new(0.70f, 0.44f, 0.46f)
	};

	private static readonly Color[] BottomColors =
	{
		new(0.13f, 0.14f, 0.18f), new(0.20f, 0.21f, 0.23f), new(0.28f, 0.26f, 0.24f),
		new(0.35f, 0.36f, 0.40f), new(0.16f, 0.20f, 0.28f), new(0.45f, 0.42f, 0.36f)
	};

	// Mostly black-to-brown, with grey weighted down to roughly one person in ten.
	private static readonly Color[] HairColors =
	{
		new(0.055f, 0.045f, 0.045f), new(0.09f, 0.07f, 0.06f), new(0.055f, 0.045f, 0.045f),
		new(0.14f, 0.10f, 0.08f), new(0.09f, 0.07f, 0.06f), new(0.20f, 0.14f, 0.10f),
		new(0.11f, 0.08f, 0.07f), new(0.16f, 0.12f, 0.09f), new(0.42f, 0.40f, 0.38f),
		new(0.58f, 0.56f, 0.54f)
	};

	private static readonly Color[] SkinColors =
	{
		new(0.86f, 0.72f, 0.62f), new(0.80f, 0.65f, 0.55f), new(0.90f, 0.78f, 0.68f),
		new(0.72f, 0.57f, 0.46f)
	};

	private static StandardMaterial3D? _material;

	/// <summary>
	/// One shared material for every person in town. Colour lives in the vertex
	/// stream, so clothing variety costs nothing extra at draw time.
	/// </summary>
	public static StandardMaterial3D SharedMaterial()
	{
		return _material ??= new StandardMaterial3D
		{
			VertexColorUseAsAlbedo = true,
			AlbedoColor = Colors.White,
			Roughness = 0.82f,
			Metallic = 0f,
			MetallicSpecular = 0.35f,
			BacklightEnabled = true,
			Backlight = new Color(0.10f, 0.07f, 0.06f)
		};
	}

	public static void ResetCache()
	{
		_material = null;
	}

	public static Rig Build(ulong seed)
	{
		var rng = new Rng(seed);
		var mat = SharedMaterial();

		// ---- proportions ---------------------------------------------------
		var adult = rng.Chance(0.88f);
		var h = adult ? rng.Range(1.54f, 1.83f) : rng.Range(1.15f, 1.40f);
		var stout = rng.Range(0.88f, 1.16f);
		var female = rng.Chance(0.5f);

		var hipY = h * 0.525f;
		var shoulderY = h * 0.815f;
		var neckY = h * 0.865f;
		var headY = h * 0.925f;
		var kneeY = h * 0.285f;
		var ankleY = h * 0.045f;

		// Real shoulders are about a quarter of standing height across; anything
		// narrower reads as a scarecrow no matter how good the walk is.
		var shoulderHalf = h * (female ? 0.115f : 0.130f) * stout;
		var hipHalf = h * (female ? 0.078f : 0.070f) * stout;

		var skin = rng.Pick(SkinColors);
		var top = rng.Pick(TopColors);
		var bottom = rng.Pick(BottomColors);
		var hair = rng.Pick(HairColors);
		var shoe = rng.Chance(0.6f) ? new Color(0.10f, 0.09f, 0.09f) : new Color(0.72f, 0.70f, 0.66f);
		var shortSleeve = rng.Chance(0.45f);
		var skirt = female && rng.Chance(0.45f);
		var uniform = rng.Chance(0.18f);
		if (uniform)
		{
			// School or office: dark top, white shirt showing at the collar.
			top = new Color(0.13f, 0.15f, 0.22f);
			bottom = rng.Chance(0.5f) ? new Color(0.12f, 0.13f, 0.18f) : new Color(0.20f, 0.20f, 0.24f);
			shortSleeve = false;
		}

		// ---- hierarchy -------------------------------------------------------
		var root = new Node3D { Name = "Pedestrian" };
		var hips = new Node3D { Name = "Hips", Position = new Vector3(0f, hipY, 0f) };
		root.AddChild(hips);

		var chest = new Node3D { Name = "Chest" };
		hips.AddChild(chest);

		var head = new Node3D { Name = "Head", Position = new Vector3(0f, neckY - hipY, 0f) };
		chest.AddChild(head);

		var shoulderL = new Node3D { Name = "ShoulderL", Position = new Vector3(-shoulderHalf, shoulderY - hipY, 0f) };
		var shoulderR = new Node3D { Name = "ShoulderR", Position = new Vector3(shoulderHalf, shoulderY - hipY, 0f) };
		chest.AddChild(shoulderL);
		chest.AddChild(shoulderR);

		var upperArm = (shoulderY - hipY) * 0.62f;
		var foreArm = upperArm * 0.92f;
		var elbowL = new Node3D { Name = "ElbowL", Position = new Vector3(0f, -upperArm, 0f) };
		var elbowR = new Node3D { Name = "ElbowR", Position = new Vector3(0f, -upperArm, 0f) };
		shoulderL.AddChild(elbowL);
		shoulderR.AddChild(elbowR);

		var hipL = new Node3D { Name = "HipL", Position = new Vector3(-hipHalf, 0f, 0f) };
		var hipR = new Node3D { Name = "HipR", Position = new Vector3(hipHalf, 0f, 0f) };
		hips.AddChild(hipL);
		hips.AddChild(hipR);

		var thigh = hipY - kneeY;
		var shin = kneeY - ankleY;
		var kneeL = new Node3D { Name = "KneeL", Position = new Vector3(0f, -thigh, 0f) };
		var kneeR = new Node3D { Name = "KneeR", Position = new Vector3(0f, -thigh, 0f) };
		hipL.AddChild(kneeL);
		hipR.AddChild(kneeR);

		var ankleL = new Node3D { Name = "AnkleL", Position = new Vector3(0f, -shin, 0f) };
		var ankleR = new Node3D { Name = "AnkleR", Position = new Vector3(0f, -shin, 0f) };
		kneeL.AddChild(ankleL);
		kneeR.AddChild(ankleR);

		// ---- meshes ----------------------------------------------------------
		// Pelvis + torso, built in hip space.
		var torso = new MeshKit();
		var waistR = new Vector2(h * 0.100f, h * 0.072f) * stout;
		var chestR = new Vector2(h * 0.125f, h * 0.086f) * stout;
		var shoulderR2 = new Vector2(shoulderHalf * 1.02f, h * 0.088f);
		torso.SetColor(bottom);
		torso.LoftEllipse(
			new[] { new Vector3(0f, -h * 0.075f, 0f), new Vector3(0f, -h * 0.02f, 0f), new Vector3(0f, h * 0.02f, 0f) },
			new[] { new Vector2(hipHalf * 1.22f, h * 0.070f) * stout, new Vector2(hipHalf * 1.36f, h * 0.076f) * stout, waistR });
		torso.SetColor(top);
		torso.LoftEllipse(
			new[]
			{
				new Vector3(0f, h * 0.015f, 0f),
				new Vector3(0f, (shoulderY - hipY) * 0.55f, 0f),
				new Vector3(0f, shoulderY - hipY, 0f),
				new Vector3(0f, shoulderY - hipY + h * 0.022f, 0f)
			},
			new[] { waistR, chestR, shoulderR2, shoulderR2 * 0.86f });

		// Trapezius: fills the step between the neck and the shoulder line, which
		// is otherwise the most obviously wrong part of a stacked-solids body.
		torso.SetColor(top);
		torso.Ellipsoid(new Vector3(0f, shoulderY - hipY - h * 0.005f, 0f),
			new Vector3(shoulderHalf * 1.04f, h * 0.048f, h * 0.082f), 14, 8);
		foreach (var s in new[] { -1f, 1f })
		{
			torso.Ellipsoid(new Vector3(s * shoulderHalf, shoulderY - hipY - h * 0.012f, 0f),
				Vector3.One * h * 0.046f * stout, 12, 8);
		}

		if (uniform)
		{
			// A wedge of white shirt at the neck.
			torso.SetColor(new Color(0.92f, 0.92f, 0.90f));
			torso.LoftEllipse(
				new[] { new Vector3(0f, shoulderY - hipY - h * 0.02f, 0f), new Vector3(0f, neckY - hipY - h * 0.012f, 0f) },
				new[] { new Vector2(h * 0.045f, h * 0.040f), new Vector2(h * 0.040f, h * 0.036f) });
		}

		if (skirt)
		{
			torso.SetColor(bottom);
			torso.LoftEllipse(
				new[] { new Vector3(0f, -h * 0.02f, 0f), new Vector3(0f, -(hipY - kneeY) * 0.72f, 0f) },
				new[] { new Vector2(hipHalf * 1.55f, h * 0.062f) * stout, new Vector2(hipHalf * 2.35f, h * 0.085f) * stout },
				12, capEnds: true);
		}

		torso.SetColor(Colors.White);
		AddMesh(hips, torso, mat, "Torso");

		// Neck + head, built in head space (origin at the base of the neck).
		var headKit = new MeshKit();
		var headTop = headY - neckY;
		headKit.SetColor(skin);
		headKit.Cylinder(Vector3.Zero, new Vector3(0f, h * 0.035f, 0f), h * 0.030f, h * 0.028f, 9);
		headKit.Ellipsoid(new Vector3(0f, headTop, 0f), new Vector3(h * 0.049f, h * 0.062f, h * 0.055f), 16, 11);
		// Jaw, so the head is not a plain egg in profile.
		headKit.Ellipsoid(new Vector3(0f, headTop - h * 0.030f, -h * 0.010f), new Vector3(h * 0.040f, h * 0.032f, h * 0.046f), 12, 8);
		// Ears, tucked in tight against the skull.
		foreach (var s in new[] { -1f, 1f })
		{
			headKit.Ellipsoid(new Vector3(s * h * 0.046f, headTop - h * 0.004f, h * 0.002f),
				new Vector3(h * 0.008f, h * 0.015f, h * 0.010f), 8, 5);
		}

		// Eyes — small, dark, and the single thing that stops a head reading as an egg.
		headKit.SetColor(new Color(0.10f, 0.08f, 0.08f));
		foreach (var s in new[] { -1f, 1f })
		{
			// Set into the skull rather than stuck on it: proud eyes caught the
			// light as a bright bar straight across the face.
			headKit.Ellipsoid(new Vector3(s * h * 0.020f, headTop + h * 0.006f, -h * 0.046f),
				new Vector3(h * 0.0065f, h * 0.0045f, h * 0.0035f), 7, 5);
		}

		// Hair: a cap that clearly sits proud of the skull (a hair shell the same
		// size as the head just z-fights with it), plus one of a few silhouettes.
		headKit.SetColor(hair);
		headKit.Ellipsoid(new Vector3(0f, headTop + h * 0.010f, h * 0.006f),
			new Vector3(h * 0.056f, h * 0.066f, h * 0.062f), 16, 11);
		// Cut the fringe: a slab across the forehead rather than hair over the face.
		headKit.Ellipsoid(new Vector3(0f, headTop + h * 0.038f, -h * 0.028f),
			new Vector3(h * 0.048f, h * 0.022f, h * 0.032f), 12, 7);
		var style = rng.RangeInt(0, 5);
		switch (style)
		{
			case 0: // bob
				headKit.Ellipsoid(new Vector3(0f, headTop - h * 0.020f, h * 0.014f),
					new Vector3(h * 0.058f, h * 0.052f, h * 0.060f), 14, 9);
				break;
			case 1: // ponytail
				headKit.Ellipsoid(new Vector3(0f, headTop - h * 0.006f, h * 0.056f),
					new Vector3(h * 0.024f, h * 0.026f, h * 0.028f), 10, 7);
				headKit.Limb(new Vector3(0f, headTop - h * 0.016f, h * 0.062f), new Vector3(0f, headTop - h * 0.10f, h * 0.068f),
					h * 0.019f, h * 0.011f, 8);
				break;
			case 2: // bun
				headKit.Ellipsoid(new Vector3(0f, headTop + h * 0.056f, h * 0.028f),
					new Vector3(h * 0.028f, h * 0.026f, h * 0.028f), 10, 7);
				break;
			case 3: // long, over the shoulders
				headKit.LoftEllipse(
					new[] { new Vector3(0f, headTop + h * 0.02f, h * 0.014f), new Vector3(0f, headTop - h * 0.085f, h * 0.022f) },
					new[] { new Vector2(h * 0.055f, h * 0.060f), new Vector2(h * 0.050f, h * 0.044f) }, 12, capEnds: true);
				break;
			default: // cropped — nothing more to add
				break;
		}

		if (rng.Chance(0.12f))
		{
			// A cap, worn by the older men and the delivery riders.
			headKit.SetColor(rng.Pick(TopColors));
			headKit.Ellipsoid(new Vector3(0f, headTop + h * 0.016f, 0f), new Vector3(h * 0.056f, h * 0.045f, h * 0.060f), 12, 7);
			headKit.Box(new Vector3(0f, headTop + h * 0.012f, -h * 0.070f), new Vector3(h * 0.09f, h * 0.008f, h * 0.055f), new Vector2(4f, 4f));
		}

		headKit.SetColor(Colors.White);
		AddMesh(head, headKit, mat, "Head");

		// Arms.
		foreach (var (shoulder, elbow, s) in new[] { (shoulderL, elbowL, -1f), (shoulderR, elbowR, 1f) })
		{
			var upper = new MeshKit();
			upper.SetColor(top);
			upper.Ellipsoid(Vector3.Zero, Vector3.One * h * 0.038f * stout, 10, 7);
			if (shortSleeve)
			{
				upper.Limb(Vector3.Zero, new Vector3(0f, -upperArm * 0.45f, 0f), h * 0.034f * stout, h * 0.030f * stout, 9, ballStart: false, ballEnd: false);
				upper.SetColor(skin);
				upper.Limb(new Vector3(0f, -upperArm * 0.45f, 0f), new Vector3(0f, -upperArm, 0f), h * 0.026f, h * 0.024f, 9, ballStart: false);
			}
			else
			{
				upper.Limb(Vector3.Zero, new Vector3(0f, -upperArm, 0f), h * 0.034f * stout, h * 0.028f * stout, 9, ballStart: false);
			}

			upper.SetColor(Colors.White);
			AddMesh(shoulder, upper, mat, "UpperArm");

			var fore = new MeshKit();
			fore.SetColor(shortSleeve ? skin : top);
			fore.Limb(Vector3.Zero, new Vector3(0f, -foreArm * 0.80f, 0f), h * 0.026f, h * 0.021f, 9);
			fore.SetColor(skin);
			fore.Limb(new Vector3(0f, -foreArm * 0.80f, 0f), new Vector3(0f, -foreArm, 0f), h * 0.021f, h * 0.019f, 8, ballStart: false, ballEnd: false);
			// Hand.
			fore.Ellipsoid(new Vector3(0f, -foreArm - h * 0.014f, 0f), new Vector3(h * 0.019f, h * 0.026f, h * 0.011f), 9, 6);
			fore.SetColor(Colors.White);
			AddMesh(elbow, fore, mat, "Forearm");

			// A carried bag on one side — the strongest silhouette cue there is.
			if (s > 0f && rng.Chance(0.45f))
			{
				var bag = new MeshKit();
				var bagColor = rng.Pick(TopColors).Darkened(0.25f);
				bag.SetColor(bagColor);
				bag.Box(new Vector3(0f, -foreArm - h * 0.10f, 0f), new Vector3(h * 0.11f, h * 0.13f, h * 0.055f), new Vector2(3f, 3f));
				bag.Cylinder(new Vector3(0f, -foreArm - h * 0.035f, 0f), new Vector3(0f, -foreArm - h * 0.005f, 0f), h * 0.006f, h * 0.006f, 6);
				bag.SetColor(Colors.White);
				AddMesh(elbow, bag, mat, "Bag");
			}
		}

		// Legs.
		foreach (var (hipJoint, knee, ankle) in new[] { (hipL, kneeL, ankleL), (hipR, kneeR, ankleR) })
		{
			var upperLeg = new MeshKit();
			var bare = skirt;
			upperLeg.SetColor(bare ? skin : bottom);
			upperLeg.Ellipsoid(Vector3.Zero, Vector3.One * h * 0.052f * stout, 10, 7);
			upperLeg.Limb(Vector3.Zero, new Vector3(0f, -thigh, 0f), h * 0.050f * stout, h * 0.040f * stout, 10, ballStart: false);
			upperLeg.SetColor(Colors.White);
			AddMesh(hipJoint, upperLeg, mat, "Thigh");

			var lowerLeg = new MeshKit();
			lowerLeg.SetColor(bare ? skin : bottom);
			lowerLeg.Limb(Vector3.Zero, new Vector3(0f, -shin * 0.92f, 0f), h * 0.040f * stout, h * 0.026f, 10, ballStart: false, ballEnd: false);
			lowerLeg.SetColor(Colors.White);
			AddMesh(knee, lowerLeg, mat, "Shin");

			var foot = new MeshKit();
			foot.SetColor(shoe);
			// Sole plus a rounded toe box, sitting just above the ground.
			foot.Box(new Vector3(0f, h * 0.014f, -h * 0.030f), new Vector3(h * 0.048f, h * 0.028f, h * 0.115f), new Vector2(4f, 4f));
			foot.Ellipsoid(new Vector3(0f, h * 0.024f, -h * 0.070f), new Vector3(h * 0.024f, h * 0.020f, h * 0.030f), 9, 6);
			foot.Ellipsoid(new Vector3(0f, h * 0.030f, 0f), new Vector3(h * 0.026f, h * 0.026f, h * 0.030f), 9, 6);
			foot.SetColor(Colors.White);
			AddMesh(ankle, foot, mat, "Foot");
		}

		return new Rig
		{
			Root = root,
			Hips = hips,
			Chest = chest,
			Head = head,
			ShoulderL = shoulderL,
			ShoulderR = shoulderR,
			ElbowL = elbowL,
			ElbowR = elbowR,
			HipL = hipL,
			HipR = hipR,
			KneeL = kneeL,
			KneeR = kneeR,
			AnkleL = ankleL,
			AnkleR = ankleR,
			Height = h,
			HipY = hipY,
			StrideScale = h / 1.68f
		};
	}

	private static void AddMesh(Node3D parent, MeshKit kit, Material material, string name)
	{
		var mesh = kit.Build();
		if (mesh.GetSurfaceCount() == 0)
		{
			return;
		}

		parent.AddChild(new MeshInstance3D
		{
			Name = name,
			Mesh = mesh,
			MaterialOverride = material,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
			// People are not worth drawing from the far side of town.
			VisibilityRangeEnd = 72f,
			VisibilityRangeEndMargin = 10f,
			VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self
		});
	}
}
