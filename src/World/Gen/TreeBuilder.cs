using System.Collections.Generic;
using Godot;

namespace SmolProject.World.Gen;

/// <summary>
/// Procedural sakura. Tall clear bole, lofted limbs, soft umbrella canopy —
/// neat and cute rather than sticks stabbing through pink blobs.
/// </summary>
public static class TreeBuilder
{
	public sealed class Profile
	{
		public float Height = 7.4f;
		public float TrunkRadius = 0.18f;
		public float TrunkLean = 0.08f;
		/// <summary>Fraction of Height where the trunk ends and limbs begin.</summary>
		public float TrunkTopMin = 0.55f;
		public float TrunkTopMax = 0.64f;
		public int MainBranches = 5;
		public int Depth = 4;
		public float BranchAngle = 30f;
		public float LengthFalloff = 0.68f;
		public float RadiusFalloff = 0.58f;
		public float CanopyRadius = 2.6f;
		public float CanopyFlatten = 0.58f;
		public int BlossomCards = 820;
		public float CardSize = 0.40f;
		public float BlossomDensityFalloff = 0.55f;
		public Color TintA = new(1.0f, 0.94f, 0.96f);
		public Color TintB = new(0.98f, 0.78f, 0.86f);
		public bool Weeping;

		public static Profile Street() => new();

		public static Profile Old() => new()
		{
			Height = 9.0f,
			TrunkRadius = 0.26f,
			TrunkLean = 0.12f,
			TrunkTopMin = 0.52f,
			TrunkTopMax = 0.60f,
			MainBranches = 6,
			Depth = 4,
			BranchAngle = 34f,
			CanopyRadius = 3.6f,
			CanopyFlatten = 0.52f,
			BlossomCards = 1100,
			CardSize = 0.44f
		};

		public static Profile Young() => new()
		{
			Height = 5.2f,
			TrunkRadius = 0.11f,
			TrunkTopMin = 0.58f,
			TrunkTopMax = 0.68f,
			MainBranches = 4,
			Depth = 3,
			BranchAngle = 26f,
			CanopyRadius = 1.7f,
			BlossomCards = 420,
			CardSize = 0.34f
		};

		public static Profile Weeping3() => new()
		{
			Height = 6.6f,
			TrunkRadius = 0.20f,
			TrunkTopMin = 0.50f,
			TrunkTopMax = 0.58f,
			MainBranches = 6,
			Depth = 4,
			BranchAngle = 24f,
			CanopyRadius = 2.9f,
			CanopyFlatten = 0.85f,
			BlossomCards = 900,
			CardSize = 0.38f,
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

	public static Node3D Build(Profile profile, ulong seed, Material barkMaterial, Material blossomMaterial, bool sparseEdge = false)
	{
		var rng = new Rng(seed);
		var root = new Node3D { Name = "SakuraTree" };

		var wood = new MeshKit();
		var twigs = new List<Twig>(256);

		var leanDir = new Vector3(rng.Range(-1f, 1f), 0f, rng.Range(-1f, 1f)).Normalized();
		var trunkTop = profile.Height * rng.Range(profile.TrunkTopMin, profile.TrunkTopMax);
		var trunkPts = new List<Vector3>();
		var trunkRad = new List<float>();
		const int trunkSteps = 8;
		for (var i = 0; i <= trunkSteps; i++)
		{
			var t = i / (float)trunkSteps;
			var y = t * trunkTop;
			var bend = leanDir * profile.TrunkLean * t * t * profile.Height * 0.22f;
			var wobble = new Vector3(Mathf.Sin(t * 5.1f + rng.Float()), 0f, Mathf.Cos(t * 4.3f)) * 0.03f;
			trunkPts.Add(new Vector3(0f, y, 0f) + bend + wobble);
			var flare = 1f + Mathf.Pow(1f - t, 3f) * 0.85f;
			trunkRad.Add(profile.TrunkRadius * flare * Mathf.Lerp(1f, 0.72f, t));
		}

		wood.Tube(trunkPts, trunkRad, 11);

		var rootCount = rng.RangeInt(3, 5);
		for (var i = 0; i < rootCount; i++)
		{
			var a = i / (float)rootCount * Mathf.Tau + rng.Jitter(0.5f);
			var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
			var len = profile.TrunkRadius * rng.Range(2.0f, 3.4f);
			wood.Tube(
				new List<Vector3>
				{
					new(0f, profile.TrunkRadius * 0.9f, 0f),
					dir * len * 0.5f + new Vector3(0f, profile.TrunkRadius * 0.35f, 0f),
					dir * len + new Vector3(0f, -0.03f, 0f)
				},
				new List<float> { profile.TrunkRadius * 0.50f, profile.TrunkRadius * 0.28f, profile.TrunkRadius * 0.09f },
				6);
		}

		var trunkEnd = trunkPts[^1];
		var trunkDir = (trunkPts[^1] - trunkPts[^3]).Normalized();
		var mainLen = (profile.Height - trunkTop) * rng.Range(0.78f, 0.95f);

		for (var i = 0; i < profile.MainBranches; i++)
		{
			var a = i / (float)profile.MainBranches * Mathf.Tau + rng.Jitter(0.4f);
			var outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
			var tilt = Mathf.DegToRad(profile.BranchAngle + rng.Jitter(10f));
			// Loft first: more up than out so limbs clear head height.
			var loft = Vector3.Up * rng.Range(0.35f, 0.55f);
			var dir = (trunkDir * Mathf.Cos(tilt) + outward * Mathf.Sin(tilt) + loft).Normalized();
			var origin = trunkPts[Mathf.Clamp(trunkSteps - rng.RangeInt(0, 1), 0, trunkSteps)];
			GrowBranch(wood, twigs, rng, profile, origin, dir,
				mainLen * rng.Range(0.85f, 1.10f), profile.TrunkRadius * 0.55f, profile.Depth, trunkTop);
		}

		root.AddChild(new MeshInstance3D
		{
			Name = "Wood",
			Mesh = wood.Build(),
			MaterialOverride = barkMaterial,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.On
		});

		if (twigs.Count > 0 && profile.BlossomCards > 0)
		{
			root.AddChild(BuildBlossoms(profile, rng, twigs, blossomMaterial, sparseEdge, trunkTop));
		}

		return root;
	}

	private static void GrowBranch(MeshKit wood, List<Twig> twigs, Rng rng, Profile profile,
		Vector3 origin, Vector3 dir, float length, float radius, int depth, float canopyFloor)
	{
		if (depth <= 0 || length < 0.12f || radius < 0.008f)
		{
			return;
		}

		var segments = Mathf.Clamp(depth + 2, 3, 6);
		var pts = new List<Vector3>(segments + 1);
		var rads = new List<float>(segments + 1);
		var d = dir;
		var p = origin;
		// Droop only on outer twigs so structural limbs stay lofted.
		var droop = depth <= 2
			? (profile.Weeping ? 0.55f : 0.18f)
			: (profile.Weeping ? 0.12f : 0.04f);
		var curl = new Vector3(rng.Range(-1f, 1f), 0f, rng.Range(-1f, 1f)).Normalized() * rng.Range(0.04f, 0.14f);

		pts.Add(p);
		rads.Add(radius);
		for (var i = 1; i <= segments; i++)
		{
			var t = i / (float)segments;
			d = (d + Vector3.Down * droop * t * 0.4f + curl * 0.3f).Normalized();
			p += d * (length / segments);
			pts.Add(p);
			rads.Add(Mathf.Lerp(radius, radius * 0.32f, t));
		}

		wood.Tube(pts, rads, depth > 2 ? 7 : 5, capEnds: false);

		var tipDir = (pts[^1] - pts[^2]).Normalized();

		if (depth == 1)
		{
			foreach (var tw in new[]
			{
				new Twig(pts[^1], tipDir, 1f),
				new Twig(pts[^1].Lerp(pts[^2], 0.4f), tipDir, 0.8f),
				new Twig(pts[^1].Lerp(pts[^2], 0.15f), tipDir, 0.9f)
			})
			{
				if (tw.Position.Y >= canopyFloor + 0.35f)
				{
					twigs.Add(tw);
				}
			}

			return;
		}

		var childCount = rng.RangeInt(2, 4);
		for (var i = 0; i < childCount; i++)
		{
			var along = rng.Range(0.50f, 1.0f);
			var idx = Mathf.Clamp(Mathf.RoundToInt(along * segments), 1, segments);
			var childOrigin = pts[idx];
			var dominant = i == 0;

			var axis = tipDir.Cross(new Vector3(rng.Range(-1f, 1f), rng.Range(0.2f, 1f), rng.Range(-1f, 1f)));
			if (axis.LengthSquared() < 1e-6f)
			{
				axis = Vector3.Up;
			}

			axis = axis.Normalized();
			var angle = Mathf.DegToRad(dominant ? rng.Range(5f, 14f) : profile.BranchAngle * rng.Range(0.65f, 1.15f));
			var childDir = tipDir.Rotated(axis, angle).Normalized();
			if (depth >= 3)
			{
				childDir = (childDir + Vector3.Up * 0.25f).Normalized();
			}

			var childLen = length * profile.LengthFalloff * (dominant ? rng.Range(1.0f, 1.12f) : rng.Range(0.55f, 0.9f));
			var radScale = depth <= 2 ? 0.68f : 1f;
			var childRad = radius * profile.RadiusFalloff * radScale * (dominant ? 1.0f : rng.Range(0.6f, 0.85f));

			GrowBranch(wood, twigs, rng, profile, childOrigin, childDir, childLen, childRad, depth - 1, canopyFloor);
		}

		if (depth <= 2)
		{
			var mid = pts[Mathf.Max(1, segments / 2)];
			if (mid.Y >= canopyFloor + 0.5f)
			{
				twigs.Add(new Twig(mid, tipDir, 0.55f));
			}
		}
	}

	private static MultiMeshInstance3D BuildBlossoms(Profile profile, Rng rng, List<Twig> twigs,
		Material blossomMaterial, bool sparseEdge, float canopyFloor)
	{
		var centre = Vector3.Zero;
		var usable = new List<Twig>(twigs.Count);
		foreach (var t in twigs)
		{
			if (t.Position.Y < canopyFloor + 0.25f)
			{
				continue;
			}

			usable.Add(t);
			centre += t.Position;
		}

		if (usable.Count == 0)
		{
			usable.AddRange(twigs);
			centre = Vector3.Zero;
			foreach (var t in twigs)
			{
				centre += t.Position;
			}
		}

		centre /= usable.Count;

		var maxDist = 0.001f;
		foreach (var t in usable)
		{
			maxDist = Mathf.Max(maxDist, (t.Position - centre).Length());
		}

		var count = Mathf.Min(profile.BlossomCards, usable.Count * 16);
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
			var twig = usable[rng.RangeInt(0, usable.Count)];
			var jitter = rng.InsideUnitSphere() * profile.CardSize * 0.85f;
			var pos = twig.Position + twig.Direction * rng.Range(-0.05f, 0.18f) + jitter;
			// Keep canopy above the clear bole.
			if (pos.Y < canopyFloor + 0.4f)
			{
				pos.Y = canopyFloor + 0.4f + rng.Range(0f, 0.6f);
			}

			var rel = pos - centre;
			rel.Y *= 1f / Mathf.Max(profile.CanopyFlatten, 0.1f);
			var radial = new Vector3(rel.X, 0f, rel.Z).Length();
			if (radial > profile.CanopyRadius * 1.15f)
			{
				var scaleOut = profile.CanopyRadius * 1.15f / Mathf.Max(radial, 1e-3f);
				pos = centre + new Vector3(rel.X * scaleOut, (pos.Y - centre.Y), rel.Z * scaleOut);
			}

			var norm = rel.LengthSquared() > 1e-6f ? rel.Normalized() : Vector3.Up;
			var surfaceness = Mathf.Clamp((pos - centre).Length() / maxDist, 0f, 1f);
			var occlusion = Mathf.Lerp(0.30f, 1f, Mathf.Pow(surfaceness, profile.BlossomDensityFalloff));

			var scale = profile.CardSize * rng.Range(0.70f, 1.12f) * twig.Weight;
			var basis = Basis.Identity
				.Rotated(Vector3.Up, rng.Range(0f, Mathf.Tau))
				.Rotated(Vector3.Right, rng.Range(-0.35f, 0.35f))
				.Rotated(Vector3.Forward, rng.Range(-0.3f, 0.3f))
				.Scaled(Vector3.One * scale);

			mm.SetInstanceTransform(i, new Transform3D(basis, pos));

			var tint = profile.TintA.Lerp(profile.TintB, rng.Float() * 0.85f);
			tint = tint.Lerp(new Color(1f, 1f, 1f), surfaceness * 0.22f);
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
			CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
			ExtraCullMargin = profile.CanopyRadius
		};
	}

	private static ArrayMesh CrossCardMesh(float size)
	{
		var k = new MeshKit();
		var h = 0.5f;
		k.QuadUnit(new Vector3(-h, -h, 0f), new Vector3(h, -h, 0f), new Vector3(h, h, 0f), new Vector3(-h, h, 0f));
		k.QuadUnit(new Vector3(0f, -h, -h), new Vector3(0f, -h, h), new Vector3(0f, h, h), new Vector3(0f, h, -h));
		var tilt = new Transform3D(Basis.Identity.Rotated(Vector3.Right, Mathf.Pi * 0.5f).Rotated(Vector3.Up, 0.7f), Vector3.Zero);
		var c = new MeshKit();
		c.QuadUnit(new Vector3(-h, -h, 0f), new Vector3(h, -h, 0f), new Vector3(h, h, 0f), new Vector3(-h, h, 0f));
		k.Append(c, tilt);
		return k.Build();
	}
}
