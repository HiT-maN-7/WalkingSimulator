using System.Collections.Generic;
using Godot;

namespace SmolProject.World.Gen;

/// <summary>
/// Procedural sakura. Grows a recursive branch skeleton, sweeps it into a tube
/// mesh, then scatters blossom cards along the outer twigs as a MultiMesh —
/// which is what actually makes a cherry tree read as a cherry tree instead of a
/// pink ball on a stick.
///
/// Per-instance data carried to the blossom shader:
///   colour  rgb = cluster tint, a = "how close to the canopy surface" (occlusion)
///   custom  xyz = canopy volume normal (encoded), w = wind phase
/// </summary>
public static class TreeBuilder
{
	public sealed class Profile
	{
		public float Height = 6.2f;
		public float TrunkRadius = 0.20f;
		public float TrunkLean = 0.12f;
		public int MainBranches = 5;
		public int Depth = 4;
		public float BranchAngle = 42f;
		public float LengthFalloff = 0.68f;
		public float RadiusFalloff = 0.60f;
		public float CanopyRadius = 2.9f;
		public float CanopyFlatten = 0.62f;
		public int BlossomCards = 620;
		public float CardSize = 0.52f;
		public float BlossomDensityFalloff = 0.55f;
		public Color TintA = new(1.0f, 0.93f, 0.95f);
		public Color TintB = new(0.98f, 0.78f, 0.86f);
		public bool Weeping;

		public static Profile Street() => new();

		public static Profile Old() => new()
		{
			Height = 7.6f,
			TrunkRadius = 0.30f,
			TrunkLean = 0.20f,
			MainBranches = 6,
			Depth = 4,
			BranchAngle = 52f,
			CanopyRadius = 4.0f,
			CanopyFlatten = 0.54f,
			BlossomCards = 980,
			CardSize = 0.60f
		};

		public static Profile Young() => new()
		{
			Height = 4.4f,
			TrunkRadius = 0.13f,
			MainBranches = 4,
			Depth = 3,
			CanopyRadius = 1.9f,
			BlossomCards = 320,
			CardSize = 0.42f
		};

		public static Profile Weeping3() => new()
		{
			Height = 5.4f,
			TrunkRadius = 0.22f,
			MainBranches = 6,
			Depth = 4,
			BranchAngle = 30f,
			CanopyRadius = 3.2f,
			CanopyFlatten = 0.9f,
			BlossomCards = 760,
			CardSize = 0.46f,
			Weeping = true
		};
	}

	private readonly struct Twig
	{
		public readonly Vector3 Position;
		public readonly Vector3 Direction;
		public readonly float Weight;

		public Twig(Vector3 position, Vector3 direction, float weight)
		{
			Position = position;
			Direction = direction;
			Weight = weight;
		}
	}

	/// <summary>
	/// Builds a tree under a new Node3D. The caller positions/rotates the result.
	/// </summary>
	public static Node3D Build(Profile profile, ulong seed, Material barkMaterial, Material blossomMaterial, bool sparseEdge = false)
	{
		var rng = new Rng(seed);
		var root = new Node3D { Name = "SakuraTree" };

		var wood = new MeshKit();
		var twigs = new List<Twig>(256);

		// ---- trunk ---------------------------------------------------------
		var leanDir = new Vector3(rng.Range(-1f, 1f), 0f, rng.Range(-1f, 1f)).Normalized();
		var trunkTop = profile.Height * rng.Range(0.34f, 0.44f);
		var trunkPts = new List<Vector3>();
		var trunkRad = new List<float>();
		const int trunkSteps = 7;
		for (var i = 0; i <= trunkSteps; i++)
		{
			var t = i / (float)trunkSteps;
			var y = t * trunkTop;
			// Sway + a flare at the base (root buttress).
			var bend = leanDir * profile.TrunkLean * t * t * profile.Height * 0.30f;
			var wobble = new Vector3(Mathf.Sin(t * 5.1f + rng.Float()), 0f, Mathf.Cos(t * 4.3f)) * 0.04f;
			trunkPts.Add(new Vector3(0f, y, 0f) + bend + wobble);
			var flare = 1f + Mathf.Pow(1f - t, 3f) * 0.85f;
			trunkRad.Add(profile.TrunkRadius * flare * Mathf.Lerp(1f, 0.72f, t));
		}

		wood.Tube(trunkPts, trunkRad, 11);

		// A couple of surface roots so the trunk does not just intersect the ground.
		var rootCount = rng.RangeInt(3, 6);
		for (var i = 0; i < rootCount; i++)
		{
			var a = i / (float)rootCount * Mathf.Tau + rng.Jitter(0.5f);
			var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
			var len = profile.TrunkRadius * rng.Range(2.2f, 4.0f);
			wood.Tube(
				new List<Vector3>
				{
					new(0f, profile.TrunkRadius * 0.9f, 0f),
					dir * len * 0.5f + new Vector3(0f, profile.TrunkRadius * 0.35f, 0f),
					dir * len + new Vector3(0f, -0.03f, 0f)
				},
				new List<float> { profile.TrunkRadius * 0.55f, profile.TrunkRadius * 0.32f, profile.TrunkRadius * 0.10f },
				6);
		}

		// ---- branches ------------------------------------------------------
		var trunkEnd = trunkPts[^1];
		var trunkDir = (trunkPts[^1] - trunkPts[^3]).Normalized();
		var mainLen = (profile.Height - trunkTop) * rng.Range(0.72f, 0.92f);

		for (var i = 0; i < profile.MainBranches; i++)
		{
			var a = i / (float)profile.MainBranches * Mathf.Tau + rng.Jitter(0.55f);
			var outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
			var tilt = Mathf.DegToRad(profile.BranchAngle + rng.Jitter(14f));
			var dir = (trunkDir * Mathf.Cos(tilt) + outward * Mathf.Sin(tilt)).Normalized();
			// Branches leave the trunk a little below the tip, spread over its top third.
			var origin = trunkPts[Mathf.Clamp(trunkSteps - rng.RangeInt(0, 3), 0, trunkSteps)];
			GrowBranch(wood, twigs, rng, profile, origin, dir,
				mainLen * rng.Range(0.85f, 1.15f), profile.TrunkRadius * 0.62f, profile.Depth);
		}

		var barkMesh = new MeshInstance3D
		{
			Name = "Wood",
			Mesh = wood.Build(),
			MaterialOverride = barkMaterial,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.On
		};
		root.AddChild(barkMesh);

		// ---- blossoms ------------------------------------------------------
		if (twigs.Count > 0 && profile.BlossomCards > 0)
		{
			root.AddChild(BuildBlossoms(profile, rng, twigs, blossomMaterial, sparseEdge));
		}

		return root;
	}

	private static void GrowBranch(MeshKit wood, List<Twig> twigs, Rng rng, Profile profile,
		Vector3 origin, Vector3 dir, float length, float radius, int depth)
	{
		if (depth <= 0 || length < 0.12f || radius < 0.008f)
		{
			return;
		}

		// Sweep the branch as a slightly curved tube — straight sticks are the
		// single biggest tell of procedural foliage.
		var segments = Mathf.Clamp(depth + 2, 3, 6);
		var pts = new List<Vector3>(segments + 1);
		var rads = new List<float>(segments + 1);
		var d = dir;
		var p = origin;
		// Gravity pull: heavier on thin twigs, dramatic on weeping varieties.
		var droop = profile.Weeping ? 0.55f : 0.16f;
		var curl = new Vector3(rng.Range(-1f, 1f), 0f, rng.Range(-1f, 1f)).Normalized() * rng.Range(0.05f, 0.20f);

		pts.Add(p);
		rads.Add(radius);
		for (var i = 1; i <= segments; i++)
		{
			var t = i / (float)segments;
			d = (d + Vector3.Down * droop * t * 0.45f + curl * 0.35f).Normalized();
			p += d * (length / segments);
			pts.Add(p);
			rads.Add(Mathf.Lerp(radius, radius * 0.35f, t));
		}

		wood.Tube(pts, rads, depth > 2 ? 8 : 5, capEnds: false);

		var tipDir = (pts[^1] - pts[^2]).Normalized();

		if (depth == 1)
		{
			// Terminal twig: this is where blossoms hang.
			twigs.Add(new Twig(pts[^1], tipDir, 1f));
			twigs.Add(new Twig(pts[^1].Lerp(pts[^2], 0.45f), tipDir, 0.75f));
			return;
		}

		// Children: a dominant continuation plus 1-3 laterals.
		var childCount = rng.RangeInt(2, 4);
		for (var i = 0; i < childCount; i++)
		{
			var along = rng.Range(0.45f, 1.0f);
			var idx = Mathf.Clamp(Mathf.RoundToInt(along * segments), 1, segments);
			var childOrigin = pts[idx];
			var dominant = i == 0;

			var axis = tipDir.Cross(new Vector3(rng.Range(-1f, 1f), rng.Range(-0.3f, 1f), rng.Range(-1f, 1f)));
			if (axis.LengthSquared() < 1e-6f)
			{
				axis = Vector3.Up;
			}

			axis = axis.Normalized();
			var angle = Mathf.DegToRad(dominant ? rng.Range(6f, 18f) : profile.BranchAngle * rng.Range(0.7f, 1.3f));
			var childDir = tipDir.Rotated(axis, angle).Normalized();

			var childLen = length * profile.LengthFalloff * (dominant ? rng.Range(1.0f, 1.15f) : rng.Range(0.6f, 0.95f));
			var childRad = radius * profile.RadiusFalloff * (dominant ? 1.05f : rng.Range(0.65f, 0.9f));

			GrowBranch(wood, twigs, rng, profile, childOrigin, childDir, childLen, childRad, depth - 1);
		}

		// Mid-branch blossom spurs — real cherries flower on old wood too.
		if (depth <= 2)
		{
			twigs.Add(new Twig(pts[Mathf.Max(1, segments / 2)], tipDir, 0.5f));
		}
	}

	private static MultiMeshInstance3D BuildBlossoms(Profile profile, Rng rng, List<Twig> twigs,
		Material blossomMaterial, bool sparseEdge)
	{
		// Canopy centroid, used for the volume normal that drives the soft shading.
		var centre = Vector3.Zero;
		foreach (var t in twigs)
		{
			centre += t.Position;
		}

		centre /= twigs.Count;

		var maxDist = 0.001f;
		foreach (var t in twigs)
		{
			maxDist = Mathf.Max(maxDist, (t.Position - centre).Length());
		}

		var count = Mathf.Min(profile.BlossomCards, twigs.Count * 14);
		var mm = new MultiMesh
		{
			TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
			UseColors = true,
			UseCustomData = true,
			Mesh = CrossCardMesh(profile.CardSize),
			InstanceCount = count
		};

		for (var i = 0; i < count; i++)
		{
			var twig = twigs[rng.RangeInt(0, twigs.Count)];
			// Scatter around the twig tip, biased outward along its direction.
			var jitter = rng.InsideUnitSphere() * profile.CardSize * 1.35f;
			var pos = twig.Position + twig.Direction * rng.Range(-0.15f, 0.35f) + jitter;

			// Flatten the canopy vertically — cherry canopies are wide, not spherical.
			var rel = pos - centre;
			rel.Y *= 1f / Mathf.Max(profile.CanopyFlatten, 0.1f);
			var norm = rel.LengthSquared() > 1e-6f ? rel.Normalized() : Vector3.Up;

			var surfaceness = Mathf.Clamp((pos - centre).Length() / maxDist, 0f, 1f);
			// Occlusion: interior clusters are darker and deeper pink.
			var occlusion = Mathf.Lerp(0.25f, 1f, Mathf.Pow(surfaceness, profile.BlossomDensityFalloff));

			var scale = profile.CardSize * rng.Range(0.62f, 1.18f) * twig.Weight;
			var basis = Basis.Identity
				.Rotated(Vector3.Up, rng.Range(0f, Mathf.Tau))
				.Rotated(Vector3.Right, rng.Range(-0.5f, 0.5f))
				.Rotated(Vector3.Forward, rng.Range(-0.4f, 0.4f))
				.Scaled(Vector3.One * scale);

			mm.SetInstanceTransform(i, new Transform3D(basis, pos));

			var tint = profile.TintA.Lerp(profile.TintB, rng.Float() * 0.85f);
			tint = tint.Lerp(new Color(1f, 1f, 1f), surfaceness * 0.25f);
			mm.SetInstanceColor(i, new Color(tint.R, tint.G, tint.B, occlusion));

			var encoded = norm * 0.5f + new Vector3(0.5f, 0.5f, 0.5f);
			mm.SetInstanceCustomData(i, new Color(encoded.X, encoded.Y, encoded.Z, rng.Float()));
		}

		var mat = blossomMaterial;
		if (sparseEdge && blossomMaterial is ShaderMaterial sm)
		{
			var dup = (ShaderMaterial)sm.Duplicate();
			dup.SetShaderParameter("cluster_tex", TextureFactory.BlossomSparse());
			mat = dup;
		}

		return new MultiMeshInstance3D
		{
			Name = "Blossoms",
			Multimesh = mm,
			MaterialOverride = mat,
			// Casting shadows from the canopy is what puts dappled light on the road.
			CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
			ExtraCullMargin = profile.CanopyRadius
		};
	}

	/// <summary>Three intersecting quads — gives each blossom cluster real volume.</summary>
	private static ArrayMesh CrossCardMesh(float size)
	{
		var k = new MeshKit();
		var h = 0.5f;
		// Card A: XY plane
		k.QuadUnit(new Vector3(-h, -h, 0f), new Vector3(h, -h, 0f), new Vector3(h, h, 0f), new Vector3(-h, h, 0f));
		// Card B: ZY plane
		k.QuadUnit(new Vector3(0f, -h, -h), new Vector3(0f, -h, h), new Vector3(0f, h, h), new Vector3(0f, h, -h));
		// Card C: tilted, breaks the cross read from above
		var tilt = new Transform3D(Basis.Identity.Rotated(Vector3.Right, Mathf.Pi * 0.5f).Rotated(Vector3.Up, 0.7f), Vector3.Zero);
		var c = new MeshKit();
		c.QuadUnit(new Vector3(-h, -h, 0f), new Vector3(h, -h, 0f), new Vector3(h, h, 0f), new Vector3(-h, h, 0f));
		k.Append(c, tilt);
		return k.Build();
	}
}
