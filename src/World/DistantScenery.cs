using Godot;
using SmolProject.World.Gen;

namespace SmolProject.World;

/// <summary>
/// Everything past the playable footprint. Without this the town sits on a disc
/// in a void; with it there is a valley, ridges receding into haze, and a far
/// townscape the street appears to belong to.
///
/// The whole thing is a handful of camera-facing quads whose silhouettes are cut
/// by the ridge shader, plus one low-poly valley floor.
/// </summary>
public static class DistantScenery
{
	public static Node3D Build(ulong seed)
	{
		var rng = new Rng(seed);
		var root = new Node3D { Name = "DistantScenery" };

		root.AddChild(BuildValleyFloor(rng));
		root.AddChild(BuildWestWater(rng));
		// Soft far townscape only — ridge "slop" mountains removed per look-dev.
		root.AddChild(BuildFarTown(rng));
		return root;
	}

	/// <summary>
	/// Low-poly bay west of the canal guardrail. Fills the dark void and picks
	/// up sky colour / SSR so the horizon reads as water instead of empty space.
	/// </summary>
	private static Node3D BuildWestWater(Rng rng)
	{
		var root = new Node3D { Name = "WestWater" };
		var k = new MeshKit();

		// Broad plane starting past the west park, out toward the near ridges.
		const float x0 = -58f;
		const float x1 = -320f;
		const float z0 = -150f;
		const float z1 = 120f;
		const int nx = 18;
		const int nz = 14;
		const float y = -0.55f;

		for (var i = 0; i < nx; i++)
		{
			for (var j = 0; j < nz; j++)
			{
				var xa = Mathf.Lerp(x0, x1, i / (float)nx);
				var xb = Mathf.Lerp(x0, x1, (i + 1) / (float)nx);
				var za = Mathf.Lerp(z0, z1, j / (float)nz);
				var zb = Mathf.Lerp(z0, z1, (j + 1) / (float)nz);
				// Soft shoreline undulation so the edge is not a ruler line.
				var ya = y + Mathf.Sin(za * 0.07f + i) * 0.04f;
				var yb = y + Mathf.Sin(zb * 0.07f + i) * 0.04f;
				k.Quad(
					new Vector3(xa, ya, za), new Vector3(xb, ya, za),
					new Vector3(xb, yb, zb), new Vector3(xa, yb, zb));
			}
		}

		var mat = MaterialLibrary.CanalWater();
		mat.SetShaderParameter("flow_dir", new Vector3(0.15f, 0f, 1f));
		mat.SetShaderParameter("flow_speed", 0.08f);
		mat.SetShaderParameter("ripple_scale", 4.5f);
		mat.SetShaderParameter("ripple_strength", 0.14f);
		mat.SetShaderParameter("refraction", 0.018f);
		mat.SetShaderParameter("petal_amount", 0.12f);
		mat.SetShaderParameter("foam_amount", 0.18f);
		mat.SetShaderParameter("depth_fade", 0.35f);

		root.AddChild(new MeshInstance3D
		{
			Name = "Bay",
			Mesh = k.Build(),
			MaterialOverride = mat,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			GIMode = GeometryInstance3D.GIModeEnum.Disabled
		});

		// Soft near-bank land strip so the water does not hard-cut under the rail.
		var bank = new MeshKit();
		bank.Quad(
			new Vector3(-52f, -0.02f, z0), new Vector3(-55.5f, -0.45f, z0),
			new Vector3(-55.5f, -0.45f, z1), new Vector3(-52f, -0.02f, z1));
		bank.Quad(
			new Vector3(-55.5f, -0.45f, z0), new Vector3(-62f, -0.55f, z0),
			new Vector3(-62f, -0.55f, z1), new Vector3(-55.5f, -0.45f, z1));
		root.AddChild(new MeshInstance3D
		{
			Name = "Bank",
			Mesh = bank.Build(),
			MaterialOverride = MaterialLibrary.Solid(new Color(0.28f, 0.30f, 0.24f), 0.92f),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			GIMode = GeometryInstance3D.GIModeEnum.Disabled
		});

		return root;
	}

	/// <summary>
	/// A large, gently undulating ground plane in fields-and-paddy colours that
	/// runs out to the ridges, so the horizon line is never the edge of a box.
	/// </summary>
	private static Node3D BuildValleyFloor(Rng rng)
	{
		const float extent = 900f;
		const int grid = 40;
		var k = new MeshKit();

		float Height(float x, float z)
		{
			var d = Mathf.Sqrt(x * x + z * z);
			// Flat where the town sits, rising into the hills further out.
			var rise = Mathf.SmoothStep(120f, 620f, d);
			var undulation = Mathf.Sin(x * 0.004f + 1.3f) * Mathf.Cos(z * 0.0031f) * 9f
				+ Mathf.Sin(x * 0.011f) * 3.5f;
			return -0.6f + rise * (34f + undulation) + (1f - rise) * undulation * 0.05f;
		}

		var step = extent * 2f / grid;
		for (var i = 0; i < grid; i++)
		{
			for (var j = 0; j < grid; j++)
			{
				var x0 = -extent + i * step;
				var z0 = -extent + j * step;
				var x1 = x0 + step;
				var z1 = z0 + step;

				// Leave a hole only where the town's own apron definitely covers the
				// ground. Testing the far corner as well as the near one matters:
				// at this grid step a near-corner test punched holes past the apron
				// edge that showed straight through to the haze.
				if (x0 > -64f && x0 + step < 68f && z0 > -109f && z0 + step < 97f)
				{
					continue;
				}

				var a = new Vector3(x0, Height(x0, z0), z0);
				var b = new Vector3(x1, Height(x1, z0), z0);
				var c = new Vector3(x1, Height(x1, z1), z1);
				var d = new Vector3(x0, Height(x0, z1), z1);
				k.Quad(a, b, c, d, new Vector2(0.02f, 0.02f));
			}
		}

		var mat = MaterialLibrary.Solid(new Color(0.30f, 0.33f, 0.26f), 0.95f);
		mat.VertexColorUseAsAlbedo = false;
		// Pull the far ground toward the haze colour so it never fights the sky.
		mat.Backlight = new Color(0.10f, 0.12f, 0.10f);
		mat.BacklightEnabled = true;

		return new MeshInstance3D
		{
			Name = "ValleyFloor",
			Mesh = k.Build(),
			MaterialOverride = mat,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			GIMode = GeometryInstance3D.GIModeEnum.Disabled
		};
	}

	/// <summary>Four ridge layers at increasing distance, each hazier than the last.</summary>
	private static Node3D BuildRidgeBelt(Rng rng)
	{
		var root = new Node3D { Name = "Ridges" };
		// (distance, height, base offset, snow line)
		var layers = new[]
		{
			(dist: 260f, height: 62f, baseY: -6f, snow: 1.4f, ridgeH: 0.42f),
			(dist: 420f, height: 110f, baseY: -10f, snow: 1.4f, ridgeH: 0.50f),
			(dist: 640f, height: 180f, baseY: -14f, snow: 0.88f, ridgeH: 0.58f),
			(dist: 900f, height: 300f, baseY: -20f, snow: 0.72f, ridgeH: 0.66f)
		};

		for (var i = 0; i < layers.Length; i++)
		{
			var (dist, height, baseY, snow, ridgeH) = layers[i];
			// Ring of quads so ridges surround the valley, with a gap toward the
			// spine so the shrine axis keeps a long view.
			var facets = 12;
			for (var f = 0; f < facets; f++)
			{
				var a0 = f / (float)facets * Mathf.Tau;
				var a1 = (f + 1) / (float)facets * Mathf.Tau;
				var p0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * dist;
				var p1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * dist;

				var k = new MeshKit();
				k.QuadUnit(
					new Vector3(p0.X, baseY, p0.Z),
					new Vector3(p1.X, baseY, p1.Z),
					new Vector3(p1.X, baseY + height, p1.Z),
					new Vector3(p0.X, baseY + height, p0.Z),
					flipV: true);

				var mat = MaterialLibrary.Ridge(i, rng.Range(0f, 100f));
				mat.SetShaderParameter("ridge_height", ridgeH);
				mat.SetShaderParameter("snow_line", snow);
				mat.SetShaderParameter("ridge_base", i == 0 ? 0.05f : 0.10f);

				root.AddChild(new MeshInstance3D
				{
					Name = $"Ridge{i}_{f}",
					Mesh = k.Build(),
					MaterialOverride = mat,
					CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
					GIMode = GeometryInstance3D.GIModeEnum.Disabled,
					// Draw far layers first so blending stacks correctly.
					SortingOffset = -i * 10f
				});
			}
		}

		return root;
	}

	/// <summary>
	/// Silhouetted rooftops beyond the playable streets — apartment blocks, a
	/// water tower, a distant temple roof — so the town reads as bigger than it is.
	/// </summary>
	private static Node3D BuildFarTown(Rng rng)
	{
		var root = new Node3D { Name = "FarTown" };
		var k = new MeshKit();

		// Rings of low blocks — denser, so the horizon never reads as empty.
		for (var i = 0; i < 280; i++)
		{
			var a = rng.Range(0f, Mathf.Tau);
			// Pushed out to clear the enlarged town footprint.
			var d = rng.Range(200f, 380f);
			var pos = new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
			var w = rng.Range(8f, 28f);
			var dp = rng.Range(8f, 24f);
			var h = rng.Range(5f, 20f);
			if (rng.Chance(0.10f))
			{
				h = rng.Range(22f, 42f);
				w = rng.Range(9f, 16f);
				dp = w * rng.Range(0.8f, 1.2f);
			}

			var xf = new Transform3D(Basis.Identity.Rotated(Vector3.Up, rng.Range(0f, Mathf.Tau)), pos + new Vector3(0f, h * 0.5f, 0f));
			k.SetColor(new Color(1f, 1f, 1f));
			k.BoxTransformed(xf, new Vector3(w, h, dp), new Vector2(0.1f, 0.1f), BoxFace.Bottom);

			if (rng.Chance(0.45f))
			{
				var top = pos + new Vector3(0f, h, 0f);
				k.BoxTransformed(new Transform3D(xf.Basis, top + new Vector3(0f, 1.1f, 0f)),
					new Vector3(w * rng.Range(0.2f, 0.4f), 2.2f, dp * rng.Range(0.2f, 0.4f)), new Vector2(0.1f, 0.1f));
			}
		}

		var mat = MaterialLibrary.Solid(new Color(0.36f, 0.37f, 0.40f), 0.88f);
		root.AddChild(new MeshInstance3D
		{
			Name = "Blocks",
			Mesh = k.Build(),
			MaterialOverride = mat,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			GIMode = GeometryInstance3D.GIModeEnum.Disabled
		});

		return root;
	}
}
