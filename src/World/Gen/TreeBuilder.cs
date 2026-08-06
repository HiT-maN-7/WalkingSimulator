using System.Collections.Generic;
using Godot;

namespace SmolProject.World.Gen;

/// <summary>
/// Procedural trees. A Japanese town in spring is not a row of identical pink
/// lollipops: it is sakura on the shopping street, black pine and cedar at the
/// shrine, ginkgo on the avenue, momiji by the water and bamboo in the gaps.
///
/// Four growth forms cover all of it:
///   Broadleaf  recursive limbs, canopy of cross-cards (sakura, ginkgo, momiji…)
///   Conifer    straight bole, whorls of drooping branches, conical canopy (sugi)
///   PineCloud  leaning wandering trunk, few heavy limbs, flat needle pads (matsu)
///   Bamboo     a clump of jointed culms with leaf sprays near the top
///
/// Every tree is additionally varied per instance (see <see cref="Profile.Vary"/>)
/// so no two share a silhouette even within a species.
/// </summary>
public static class TreeBuilder
{
	public enum Form
	{
		Broadleaf,
		Conifer,
		PineCloud,
		Bamboo
	}

	public enum Species
	{
		Sakura,
		SakuraOld,
		SakuraYoung,
		SakuraWeeping,
		Plum,
		Ginkgo,
		Maple,
		Camphor,
		BlackPine,
		Cedar,
		Bamboo
	}

	public sealed class Profile
	{
		public Species Species = Species.Sakura;
		public Form Form = Form.Broadleaf;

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

		/// <summary>Per-instance variation applied on top of the species defaults.</summary>
		public float SizeJitter = 0.14f;

		public Profile Clone() => (Profile)MemberwiseClone();

		/// <summary>
		/// A copy of this profile shaken by its seed. Trees planted from the same
		/// species template still differ in height, girth, canopy spread and tone.
		/// </summary>
		public Profile Vary(ulong seed)
		{
			var rng = new Rng(seed ^ 0x7A1EE5UL);
			var p = Clone();
			var s = 1f + rng.Jitter(SizeJitter * 2f);
			p.Height *= s;
			p.TrunkRadius *= Mathf.Lerp(1f, s, 0.7f) * (1f + rng.Jitter(0.12f));
			p.CanopyRadius *= s * (1f + rng.Jitter(0.14f));
			p.CanopyFlatten *= 1f + rng.Jitter(0.12f);
			p.TrunkLean *= 1f + rng.Jitter(0.6f);
			p.BranchAngle *= 1f + rng.Jitter(0.16f);
			p.CardSize *= 1f + rng.Jitter(0.12f);
			p.BlossomCards = Mathf.RoundToInt(p.BlossomCards * (1f + rng.Jitter(0.22f)) * Mathf.Max(0.5f, s));
			p.MainBranches = Mathf.Max(3, p.MainBranches + rng.RangeInt(-1, 2));
			// Tone drift: some trees are further through their bloom than others.
			p.TintA = rng.TintAround(p.TintA, 0.012f, 0.05f, 0.05f);
			p.TintB = rng.TintAround(p.TintB, 0.014f, 0.07f, 0.06f);
			return p;
		}

		// ------------------------------------------------------------- species

		public static Profile Street() => new();

		public static Profile Old() => new()
		{
			Species = Species.SakuraOld,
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
			Species = Species.SakuraYoung,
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
			Species = Species.SakuraWeeping,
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

		/// <summary>梅 — small, gnarled, sparse, a deeper pink than sakura.</summary>
		public static Profile Plum() => new()
		{
			Species = Species.Plum,
			Height = 4.6f,
			TrunkRadius = 0.16f,
			TrunkLean = 0.22f,
			TrunkTopMin = 0.32f,
			TrunkTopMax = 0.44f,
			MainBranches = 5,
			Depth = 4,
			BranchAngle = 46f,
			LengthFalloff = 0.62f,
			CanopyRadius = 2.0f,
			CanopyFlatten = 0.72f,
			BlossomCards = 380,
			CardSize = 0.30f,
			TintA = new Color(1.0f, 0.90f, 0.93f),
			TintB = new Color(0.92f, 0.52f, 0.68f),
			SizeJitter = 0.20f
		};

		/// <summary>銀杏 — upright, narrow, fan leaves already turning gold-green.</summary>
		public static Profile Ginkgo() => new()
		{
			Species = Species.Ginkgo,
			Height = 10.5f,
			TrunkRadius = 0.30f,
			TrunkLean = 0.04f,
			TrunkTopMin = 0.34f,
			TrunkTopMax = 0.42f,
			MainBranches = 7,
			Depth = 4,
			BranchAngle = 20f,
			LengthFalloff = 0.72f,
			CanopyRadius = 2.6f,
			CanopyFlatten = 1.35f,
			BlossomCards = 1150,
			CardSize = 0.46f,
			TintA = new Color(0.83f, 0.88f, 0.52f),
			TintB = new Color(0.55f, 0.68f, 0.33f)
		};

		/// <summary>紅葉 — low, wide, layered; spring momiji is red-bronze on green.</summary>
		public static Profile Maple() => new()
		{
			Species = Species.Maple,
			Height = 5.4f,
			TrunkRadius = 0.15f,
			TrunkLean = 0.16f,
			TrunkTopMin = 0.28f,
			TrunkTopMax = 0.40f,
			MainBranches = 5,
			Depth = 4,
			BranchAngle = 42f,
			LengthFalloff = 0.66f,
			CanopyRadius = 3.0f,
			CanopyFlatten = 0.42f,
			BlossomCards = 820,
			CardSize = 0.40f,
			TintA = new Color(0.86f, 0.55f, 0.40f),
			TintB = new Color(0.42f, 0.52f, 0.26f),
			SizeJitter = 0.18f
		};

		/// <summary>楠 — the big dark evergreen that shades every shrine yard.</summary>
		public static Profile Camphor() => new()
		{
			Species = Species.Camphor,
			Height = 12.5f,
			TrunkRadius = 0.52f,
			TrunkLean = 0.10f,
			TrunkTopMin = 0.30f,
			TrunkTopMax = 0.40f,
			MainBranches = 6,
			Depth = 5,
			BranchAngle = 40f,
			LengthFalloff = 0.70f,
			RadiusFalloff = 0.62f,
			CanopyRadius = 6.2f,
			CanopyFlatten = 0.70f,
			BlossomCards = 1700,
			CardSize = 0.68f,
			TintA = new Color(0.44f, 0.56f, 0.32f),
			TintB = new Color(0.18f, 0.30f, 0.18f),
			SizeJitter = 0.10f
		};

		/// <summary>黒松 — leaning trunk, heavy horizontal limbs, flat needle pads.</summary>
		public static Profile BlackPine() => new()
		{
			Species = Species.BlackPine,
			Form = Form.PineCloud,
			Height = 7.8f,
			TrunkRadius = 0.34f,
			TrunkLean = 0.42f,
			MainBranches = 5,
			CanopyRadius = 4.2f,
			CanopyFlatten = 0.30f,
			BlossomCards = 900,
			CardSize = 0.52f,
			TintA = new Color(0.30f, 0.44f, 0.28f),
			TintB = new Color(0.11f, 0.22f, 0.15f),
			SizeJitter = 0.18f
		};

		/// <summary>杉 — the tall dark cedar column behind the shrine.</summary>
		public static Profile Cedar() => new()
		{
			Species = Species.Cedar,
			Form = Form.Conifer,
			Height = 16f,
			TrunkRadius = 0.42f,
			TrunkLean = 0.03f,
			CanopyRadius = 2.5f,
			BlossomCards = 1500,
			CardSize = 0.62f,
			TintA = new Color(0.30f, 0.42f, 0.26f),
			TintB = new Color(0.09f, 0.18f, 0.13f),
			SizeJitter = 0.16f
		};

		public static Profile Bamboo() => new()
		{
			Species = Species.Bamboo,
			Form = Form.Bamboo,
			Height = 8.5f,
			TrunkRadius = 0.055f,
			MainBranches = 9,
			CanopyRadius = 1.4f,
			BlossomCards = 620,
			CardSize = 0.36f,
			TintA = new Color(0.56f, 0.70f, 0.38f),
			TintB = new Color(0.26f, 0.42f, 0.22f),
			SizeJitter = 0.12f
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

	// ------------------------------------------------------------- materials

	private static readonly Dictionary<Species, ShaderMaterial> FoliageCache = new();
	private static readonly Dictionary<Species, ShaderMaterial> BarkCache = new();

	/// <summary>Drop cached materials — call when the town is rebuilt.</summary>
	public static void ResetCache()
	{
		FoliageCache.Clear();
		BarkCache.Clear();
	}

	/// <summary>
	/// One shared canopy material per species so every tree of a kind batches into
	/// the same draw call, and so the wind sync only has a handful to update.
	/// </summary>
	public static ShaderMaterial FoliageMaterial(Species species)
	{
		if (FoliageCache.TryGetValue(species, out var cached))
		{
			return cached;
		}

		ShaderMaterial m;
		switch (species)
		{
			case Species.Ginkgo:
				m = MaterialLibrary.Foliage(new Color(0.86f, 0.90f, 0.55f), new Color(0.44f, 0.58f, 0.26f));
				m.SetShaderParameter("cluster_tex", TextureFactory.LeafCluster(TextureFactory.LeafKind.Fan));
				m.SetShaderParameter("translucency", 1.05f);
				break;
			case Species.Maple:
				m = MaterialLibrary.Foliage(new Color(0.90f, 0.60f, 0.44f), new Color(0.34f, 0.46f, 0.22f));
				m.SetShaderParameter("cluster_tex", TextureFactory.LeafCluster(TextureFactory.LeafKind.Maple));
				m.SetShaderParameter("translucency", 1.25f);
				m.SetShaderParameter("sss_color", new Color(0.95f, 0.45f, 0.32f));
				break;
			case Species.Camphor:
				m = MaterialLibrary.Foliage(new Color(0.48f, 0.60f, 0.34f), new Color(0.13f, 0.24f, 0.15f));
				m.SetShaderParameter("cluster_tex", TextureFactory.LeafCluster(TextureFactory.LeafKind.Broad));
				m.SetShaderParameter("translucency", 0.55f);
				m.SetShaderParameter("occlusion_strength", 0.9f);
				break;
			case Species.BlackPine:
			case Species.Cedar:
				m = MaterialLibrary.Foliage(new Color(0.34f, 0.46f, 0.28f), new Color(0.07f, 0.15f, 0.11f));
				m.SetShaderParameter("cluster_tex", TextureFactory.LeafCluster(TextureFactory.LeafKind.Needle));
				m.SetShaderParameter("translucency", 0.35f);
				m.SetShaderParameter("sway_amount", 0.10f);
				m.SetShaderParameter("flutter_amount", 0.03f);
				m.SetShaderParameter("alpha_cutoff", 0.30f);
				break;
			case Species.Bamboo:
				m = MaterialLibrary.Foliage(new Color(0.66f, 0.78f, 0.42f), new Color(0.24f, 0.40f, 0.22f));
				m.SetShaderParameter("cluster_tex", TextureFactory.LeafCluster(TextureFactory.LeafKind.Lance));
				m.SetShaderParameter("sway_amount", 0.42f);
				m.SetShaderParameter("flutter_amount", 0.16f);
				break;
			case Species.Plum:
				m = MaterialLibrary.Blossom();
				m.SetShaderParameter("albedo_light", new Color(1.0f, 0.88f, 0.92f));
				m.SetShaderParameter("albedo_deep", new Color(0.80f, 0.36f, 0.55f));
				m.SetShaderParameter("cluster_tex", TextureFactory.BlossomSparse());
				break;
			case Species.SakuraOld:
				m = MaterialLibrary.Blossom();
				m.SetShaderParameter("albedo_deep", new Color(0.76f, 0.44f, 0.56f));
				break;
			case Species.SakuraYoung:
				m = MaterialLibrary.Blossom();
				m.SetShaderParameter("cluster_tex", TextureFactory.BlossomSparse());
				m.SetShaderParameter("albedo_light", new Color(1.0f, 0.90f, 0.93f));
				break;
			default:
				m = MaterialLibrary.Blossom();
				break;
		}

		WindMaterialSync.Register(m);
		FoliageCache[species] = m;
		return m;
	}

	/// <summary>Bark tuned per species — plum is nearly black, bamboo is green.</summary>
	public static ShaderMaterial BarkMaterial(Species species, float baseY)
	{
		if (BarkCache.TryGetValue(species, out var cached))
		{
			return cached;
		}

		var m = MaterialLibrary.Bark(baseY);
		switch (species)
		{
			case Species.Ginkgo:
				m.SetShaderParameter("bark_dark", new Color(0.30f, 0.29f, 0.27f));
				m.SetShaderParameter("bark_light", new Color(0.52f, 0.50f, 0.46f));
				m.SetShaderParameter("lenticel_freq", 4.0f);
				m.SetShaderParameter("fissure_amount", 0.85f);
				break;
			case Species.Maple:
				m.SetShaderParameter("bark_dark", new Color(0.24f, 0.21f, 0.20f));
				m.SetShaderParameter("bark_light", new Color(0.44f, 0.40f, 0.38f));
				m.SetShaderParameter("lenticel_freq", 6.0f);
				break;
			case Species.Camphor:
				m.SetShaderParameter("bark_dark", new Color(0.22f, 0.19f, 0.15f));
				m.SetShaderParameter("bark_light", new Color(0.42f, 0.37f, 0.30f));
				m.SetShaderParameter("fissure_amount", 0.95f);
				m.SetShaderParameter("lenticel_freq", 3.0f);
				m.SetShaderParameter("moss_height", 1.8f);
				break;
			case Species.BlackPine:
				// Plated, red-brown, the classic matsu jigsaw bark.
				m.SetShaderParameter("bark_dark", new Color(0.22f, 0.14f, 0.11f));
				m.SetShaderParameter("bark_light", new Color(0.50f, 0.33f, 0.24f));
				m.SetShaderParameter("fissure_amount", 1.0f);
				m.SetShaderParameter("lenticel_freq", 2.2f);
				m.SetShaderParameter("bump_strength", 1.5f);
				break;
			case Species.Cedar:
				// Sugi: long vertical strips of red-brown fibre.
				m.SetShaderParameter("bark_dark", new Color(0.26f, 0.16f, 0.13f));
				m.SetShaderParameter("bark_light", new Color(0.48f, 0.32f, 0.25f));
				m.SetShaderParameter("lenticel_freq", 1.4f);
				m.SetShaderParameter("fissure_amount", 0.9f);
				m.SetShaderParameter("moss_height", 2.4f);
				break;
			case Species.Bamboo:
				m.SetShaderParameter("bark_dark", new Color(0.35f, 0.44f, 0.20f));
				m.SetShaderParameter("bark_light", new Color(0.62f, 0.70f, 0.36f));
				m.SetShaderParameter("fissure_amount", 0.05f);
				m.SetShaderParameter("lenticel_freq", 1.0f);
				m.SetShaderParameter("lichen_amount", 0.12f);
				m.SetShaderParameter("bump_strength", 0.2f);
				break;
			case Species.Plum:
				m.SetShaderParameter("bark_dark", new Color(0.17f, 0.13f, 0.12f));
				m.SetShaderParameter("bark_light", new Color(0.34f, 0.28f, 0.25f));
				m.SetShaderParameter("lichen_amount", 0.55f);
				break;
		}

		BarkCache[species] = m;
		return m;
	}

	// ----------------------------------------------------------------- build

	/// <summary>Build with the species' own shared bark and canopy materials.</summary>
	public static Node3D Build(Profile profile, ulong seed)
	{
		return Build(profile, seed, BarkMaterial(profile.Species, 0f), FoliageMaterial(profile.Species));
	}

	public static Node3D Build(Profile profile, ulong seed, Material barkMaterial, Material blossomMaterial, bool sparseEdge = false)
	{
		return profile.Form switch
		{
			Form.Conifer => BuildConifer(profile, seed, barkMaterial, blossomMaterial),
			Form.PineCloud => BuildPine(profile, seed, barkMaterial, blossomMaterial),
			Form.Bamboo => BuildBamboo(profile, seed, barkMaterial, blossomMaterial),
			_ => BuildBroadleaf(profile, seed, barkMaterial, blossomMaterial, sparseEdge)
		};
	}

	// ------------------------------------------------------------- broadleaf

	private static Node3D BuildBroadleaf(Profile profile, ulong seed, Material barkMaterial, Material blossomMaterial, bool sparseEdge)
	{
		var rng = new Rng(seed);
		var root = new Node3D { Name = "Tree" };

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
		RootFlare(wood, rng, profile);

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
			root.AddChild(BuildCanopy(profile, rng, twigs, blossomMaterial, sparseEdge, trunkTop, clampRadial: true));
		}

		return root;
	}

	private static void RootFlare(MeshKit wood, Rng rng, Profile profile)
	{
		var rootCount = rng.RangeInt(3, 6);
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

	// --------------------------------------------------------------- conifer

	/// <summary>Sugi: a straight column with whorls of short drooping branches.</summary>
	private static Node3D BuildConifer(Profile profile, ulong seed, Material barkMaterial, Material foliageMaterial)
	{
		var rng = new Rng(seed);
		var root = new Node3D { Name = "Cedar" };
		var wood = new MeshKit();
		var sites = new List<Twig>(512);

		var h = profile.Height;
		var trunkPts = new List<Vector3>();
		var trunkRad = new List<float>();
		const int steps = 10;
		for (var i = 0; i <= steps; i++)
		{
			var t = i / (float)steps;
			var sway = new Vector3(Mathf.Sin(t * 2.2f + rng.Float()), 0f, Mathf.Cos(t * 1.7f)) * profile.TrunkLean * h * 0.12f;
			trunkPts.Add(new Vector3(0f, t * h, 0f) + sway * t);
			var flare = 1f + Mathf.Pow(1f - t, 3.2f) * 1.1f;
			trunkRad.Add(profile.TrunkRadius * flare * Mathf.Pow(1f - t * 0.94f, 0.85f));
		}

		wood.Tube(trunkPts, trunkRad, 10);
		RootFlare(wood, rng, profile);

		Vector3 TrunkAt(float y)
		{
			var t = Mathf.Clamp(y / h, 0f, 1f) * steps;
			var i = Mathf.Clamp((int)t, 0, steps - 1);
			return trunkPts[i].Lerp(trunkPts[i + 1], t - i);
		}

		// Whorls from a quarter of the way up to just under the leader.
		var startY = h * 0.24f;
		var whorlGap = h * 0.055f;
		for (var y = startY; y < h * 0.97f; y += whorlGap * rng.Range(0.8f, 1.3f))
		{
			var t = (y - startY) / (h * 0.97f - startY);
			// Conical: long branches low, short at the top, tapering to the leader.
			var reach = profile.CanopyRadius * Mathf.Pow(1f - t, 0.72f) * rng.Range(0.82f, 1.12f);
			if (reach < 0.18f)
			{
				continue;
			}

			var count = Mathf.Max(3, Mathf.RoundToInt(Mathf.Lerp(7f, 4f, t)));
			var phase = rng.Range(0f, Mathf.Tau);
			var origin = TrunkAt(y);

			for (var i = 0; i < count; i++)
			{
				var a = phase + i / (float)count * Mathf.Tau + rng.Jitter(0.25f);
				var outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
				var pts = new List<Vector3>();
				var rads = new List<float>();
				const int bs = 4;
				for (var s = 0; s <= bs; s++)
				{
					var bt = s / (float)bs;
					// Branch rises a little, then droops under its own weight.
					var lift = Mathf.Sin(bt * 1.5f) * reach * 0.12f - Mathf.Pow(bt, 2.2f) * reach * 0.34f;
					pts.Add(origin + outward * reach * bt + Vector3.Up * lift);
					rads.Add(Mathf.Lerp(profile.TrunkRadius * 0.20f, 0.008f, bt));
				}

				wood.Tube(pts, rads, 5, capEnds: false);

				for (var s = 1; s <= bs; s++)
				{
					var bt = s / (float)bs;
					sites.Add(new Twig(pts[s], outward, Mathf.Lerp(0.65f, 1f, bt)));
				}
			}
		}

		// The leader tip itself carries a tuft.
		sites.Add(new Twig(TrunkAt(h * 0.99f), Vector3.Up, 0.7f));

		root.AddChild(new MeshInstance3D
		{
			Name = "Wood",
			Mesh = wood.Build(),
			MaterialOverride = barkMaterial,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.On
		});
		root.AddChild(BuildCanopy(profile, rng, sites, foliageMaterial, false, h * 0.2f, clampRadial: false));
		return root;
	}

	// ------------------------------------------------------------------ pine

	/// <summary>Matsu: a leaning wandering trunk with flat pads of needles.</summary>
	private static Node3D BuildPine(Profile profile, ulong seed, Material barkMaterial, Material foliageMaterial)
	{
		var rng = new Rng(seed);
		var root = new Node3D { Name = "BlackPine" };
		var wood = new MeshKit();
		var sites = new List<Twig>(512);

		var h = profile.Height;
		var leanDir = new Vector3(rng.Range(-1f, 1f), 0f, rng.Range(-1f, 1f)).Normalized();
		var trunkPts = new List<Vector3>();
		var trunkRad = new List<float>();
		const int steps = 9;
		var cursor = Vector3.Zero;
		var dir = Vector3.Up;
		for (var i = 0; i <= steps; i++)
		{
			var t = i / (float)steps;
			trunkPts.Add(cursor);
			var flare = 1f + Mathf.Pow(1f - t, 2.6f) * 1.0f;
			trunkRad.Add(profile.TrunkRadius * flare * Mathf.Lerp(1f, 0.30f, t));
			// Wander: the trunk changes its mind repeatedly on the way up.
			var wander = leanDir * profile.TrunkLean * Mathf.Sin(t * 4.1f + 0.7f) * 0.55f
				+ new Vector3(rng.Jitter(0.14f), 0f, rng.Jitter(0.14f));
			dir = (dir + wander).Normalized();
			cursor += dir * (h * 0.78f / steps);
		}

		wood.Tube(trunkPts, trunkRad, 11);
		RootFlare(wood, rng, profile);

		// A few heavy limbs, near-horizontal, each ending in a needle pad.
		var pads = new List<(Vector3 centre, float radius)>();
		var limbs = profile.MainBranches;
		for (var i = 0; i < limbs; i++)
		{
			var a = i / (float)limbs * Mathf.Tau + rng.Jitter(0.55f);
			var outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
			var fromIdx = rng.RangeInt(steps / 2, steps + 1);
			var origin = trunkPts[Mathf.Min(fromIdx, steps)];
			var reach = profile.CanopyRadius * rng.Range(0.55f, 1.0f);
			var rise = rng.Range(0.15f, 0.75f);

			var pts = new List<Vector3> { origin };
			var rads = new List<float> { profile.TrunkRadius * rng.Range(0.30f, 0.48f) };
			const int bs = 5;
			var p = origin;
			var bd = (outward + Vector3.Up * 0.5f).Normalized();
			for (var s = 1; s <= bs; s++)
			{
				var bt = s / (float)bs;
				// Zig-zag: pine limbs bend sharply at each node.
				bd = (bd + outward * 0.35f + Vector3.Up * (rise * (0.5f - bt)) + new Vector3(rng.Jitter(0.3f), rng.Jitter(0.25f), rng.Jitter(0.3f))).Normalized();
				p += bd * (reach / bs);
				pts.Add(p);
				rads.Add(Mathf.Lerp(profile.TrunkRadius * 0.38f, 0.02f, bt));
			}

			wood.Tube(pts, rads, 7, capEnds: false);
			pads.Add((pts[^1], reach * rng.Range(0.38f, 0.58f)));

			// Secondary twigs off the limb, each with a smaller pad.
			for (var s = 2; s < bs; s++)
			{
				if (!rng.Chance(0.55f))
				{
					continue;
				}

				var tw = (pts[s] - pts[s - 1]).Normalized();
				var side = tw.Cross(Vector3.Up).Normalized() * (rng.Chance(0.5f) ? 1f : -1f);
				var tipe = pts[s] + (side * 0.7f + Vector3.Up * rng.Range(0.15f, 0.5f)).Normalized() * reach * rng.Range(0.28f, 0.45f);
				wood.Tube(new List<Vector3> { pts[s], pts[s].Lerp(tipe, 0.55f), tipe },
					new List<float> { rads[s] * 0.7f, rads[s] * 0.4f, 0.015f }, 5, capEnds: false);
				pads.Add((tipe, reach * rng.Range(0.20f, 0.34f)));
			}
		}

		// Crown pad on top of the trunk.
		pads.Add((trunkPts[^1] + Vector3.Up * 0.25f, profile.CanopyRadius * 0.55f));

		foreach (var (centre, radius) in pads)
		{
			var n = Mathf.Max(8, Mathf.RoundToInt(radius * 26f));
			for (var i = 0; i < n; i++)
			{
				// Flat disc of needle cards: the signature matsu cloud.
				var a = rng.Range(0f, Mathf.Tau);
				var r = Mathf.Sqrt(rng.Float()) * radius;
				var pos = centre + new Vector3(Mathf.Cos(a) * r, rng.Jitter(radius * 0.30f), Mathf.Sin(a) * r);
				sites.Add(new Twig(pos, Vector3.Up, Mathf.Lerp(1f, 0.65f, r / Mathf.Max(radius, 1e-3f))));
			}
		}

		root.AddChild(new MeshInstance3D
		{
			Name = "Wood",
			Mesh = wood.Build(),
			MaterialOverride = barkMaterial,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.On
		});
		root.AddChild(BuildCanopy(profile, rng, sites, foliageMaterial, false, 0f, clampRadial: false));
		return root;
	}

	// ---------------------------------------------------------------- bamboo

	private static Node3D BuildBamboo(Profile profile, ulong seed, Material barkMaterial, Material foliageMaterial)
	{
		var rng = new Rng(seed);
		var root = new Node3D { Name = "BambooClump" };
		var wood = new MeshKit();
		var sites = new List<Twig>(256);

		var culms = profile.MainBranches;
		for (var c = 0; c < culms; c++)
		{
			var a = rng.Range(0f, Mathf.Tau);
			var r = Mathf.Sqrt(rng.Float()) * 0.55f;
			var basePos = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
			var h = profile.Height * rng.Range(0.62f, 1.15f);
			var radius = profile.TrunkRadius * rng.Range(0.75f, 1.25f);
			var bend = new Vector3(rng.Range(-1f, 1f), 0f, rng.Range(-1f, 1f)).Normalized();

			var pts = new List<Vector3>();
			var rads = new List<float>();
			var nodes = Mathf.Max(6, Mathf.RoundToInt(h / 0.55f));
			for (var i = 0; i <= nodes; i++)
			{
				var t = i / (float)nodes;
				pts.Add(basePos + new Vector3(0f, t * h, 0f) + bend * Mathf.Pow(t, 2.4f) * h * 0.16f);
				rads.Add(radius * Mathf.Lerp(1f, 0.55f, t));
			}

			wood.Tube(pts, rads, 8, capEnds: false);

			// Node collars.
			for (var i = 1; i < nodes; i++)
			{
				var t = i / (float)nodes;
				wood.Cylinder(pts[i] - new Vector3(0f, 0.012f, 0f), pts[i] + new Vector3(0f, 0.012f, 0f),
					radius * Mathf.Lerp(1.18f, 0.68f, t), radius * Mathf.Lerp(1.18f, 0.68f, t), 8, capStart: false, capEnd: false);
			}

			// Leaf sprays in the top third, on short side twigs.
			for (var i = Mathf.RoundToInt(nodes * 0.55f); i < nodes; i++)
			{
				if (!rng.Chance(0.75f))
				{
					continue;
				}

				var sa = rng.Range(0f, Mathf.Tau);
				var outward = new Vector3(Mathf.Cos(sa), 0f, Mathf.Sin(sa));
				var tip = pts[i] + (outward * rng.Range(0.35f, 0.85f) + Vector3.Up * rng.Range(0.1f, 0.45f));
				wood.Tube(new List<Vector3> { pts[i], tip }, new List<float> { radius * 0.30f, 0.006f }, 4, capEnds: false);
				for (var s = 0; s < 4; s++)
				{
					sites.Add(new Twig(pts[i].Lerp(tip, rng.Range(0.45f, 1.05f)) + rng.InsideUnitSphere() * 0.12f, outward, rng.Range(0.7f, 1f)));
				}
			}
		}

		root.AddChild(new MeshInstance3D
		{
			Name = "Culms",
			Mesh = wood.Build(),
			MaterialOverride = barkMaterial,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.On
		});
		root.AddChild(BuildCanopy(profile, rng, sites, foliageMaterial, false, 0f, clampRadial: false));
		return root;
	}

	// ---------------------------------------------------------------- canopy

	private static MultiMeshInstance3D BuildCanopy(Profile profile, Rng rng, List<Twig> twigs,
		Material foliageMaterial, bool sparseEdge, float canopyFloor, bool clampRadial)
	{
		var centre = Vector3.Zero;
		var usable = new List<Twig>(twigs.Count);
		foreach (var t in twigs)
		{
			if (clampRadial && t.Position.Y < canopyFloor + 0.25f)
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

		if (usable.Count == 0)
		{
			return new MultiMeshInstance3D { Name = "Canopy" };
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

			if (clampRadial)
			{
				// Keep canopy above the clear bole.
				if (pos.Y < canopyFloor + 0.4f)
				{
					pos.Y = canopyFloor + 0.4f + rng.Range(0f, 0.6f);
				}

				var relClamp = pos - centre;
				var radial = new Vector3(relClamp.X, 0f, relClamp.Z).Length();
				if (radial > profile.CanopyRadius * 1.15f)
				{
					var scaleOut = profile.CanopyRadius * 1.15f / Mathf.Max(radial, 1e-3f);
					pos = centre + new Vector3(relClamp.X * scaleOut, pos.Y - centre.Y, relClamp.Z * scaleOut);
				}
			}

			var rel = pos - centre;
			rel.Y *= 1f / Mathf.Max(profile.CanopyFlatten, 0.1f);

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

		var mat = foliageMaterial;
		if (sparseEdge && foliageMaterial is ShaderMaterial sm)
		{
			var dup = (ShaderMaterial)sm.Duplicate();
			dup.SetShaderParameter("cluster_tex", TextureFactory.BlossomSparse());
			mat = dup;
		}

		return new MultiMeshInstance3D
		{
			Name = "Canopy",
			Multimesh = mm,
			MaterialOverride = mat,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
			ExtraCullMargin = profile.CanopyRadius
		};
	}

	private static readonly Dictionary<int, ArrayMesh> CardCache = new();

	private static ArrayMesh CrossCardMesh(float size)
	{
		// Cards are scaled per instance, so one unit mesh serves every tree; the
		// key exists only so odd sizes can still be cached if callers want them.
		var key = 1;
		if (CardCache.TryGetValue(key, out var cached))
		{
			return cached;
		}

		var k = new MeshKit();
		const float h = 0.5f;
		k.QuadUnit(new Vector3(-h, -h, 0f), new Vector3(h, -h, 0f), new Vector3(h, h, 0f), new Vector3(-h, h, 0f));
		k.QuadUnit(new Vector3(0f, -h, -h), new Vector3(0f, -h, h), new Vector3(0f, h, h), new Vector3(0f, h, -h));
		var tilt = new Transform3D(Basis.Identity.Rotated(Vector3.Right, Mathf.Pi * 0.5f).Rotated(Vector3.Up, 0.7f), Vector3.Zero);
		var c = new MeshKit();
		c.QuadUnit(new Vector3(-h, -h, 0f), new Vector3(h, -h, 0f), new Vector3(h, h, 0f), new Vector3(-h, h, 0f));
		k.Append(c, tilt);
		var mesh = k.Build();
		CardCache[key] = mesh;
		return mesh;
	}
}
