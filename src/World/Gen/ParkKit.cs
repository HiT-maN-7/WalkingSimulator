using Godot;
using SmolProject.Audio;
using SmolProject.Interaction;

namespace SmolProject.World.Gen;

/// <summary>
/// The park: a pond with a rock bank, a four-post shelter to sit under, gravel
/// paths and the planting that goes with them. Small, green, and the one place in
/// town with no traffic noise.
/// </summary>
public static class ParkKit
{
	/// <summary>Lawn / open ground with a soft edge of packed earth.</summary>
	public static void Lawn(Node3D parent, Vector3 center, Vector2 size, ulong seed)
	{
		var rng = new Rng(seed);
		var grass = MaterialLibrary.Facade(MaterialLibrary.Wall.Plaster,
			new Color(0.27f, 0.36f, 0.20f), new Color(0.19f, 0.28f, 0.15f), rng.Range(0f, 100f), center.Y);
		grass.SetShaderParameter("pattern_size", new Vector2(0.4f, 0.4f));
		grass.SetShaderParameter("roughness_base", 0.96f);
		grass.SetShaderParameter("grime_amount", 0.15f);

		StreetKit.GroundPatch(parent, center, size, grass, SurfaceType.Dirt, 0.02f, 0f, "Lawn");
	}

	/// <summary>A still pond: water plane, stone lip, rocks and reeds.</summary>
	public static Node3D Pond(Node3D parent, Vector3 center, Vector2 size, ulong seed)
	{
		var rng = new Rng(seed);
		var root = new Node3D { Name = "Pond", Position = center };
		parent.AddChild(root);

		var hx = size.X * 0.5f;
		var hz = size.Y * 0.5f;
		const float depth = 0.85f;

		var basin = new MeshKit();
		var water = new MeshKit();
		var rocks = new MeshKit();

		// An irregular basin: sample a wobbly radius so it is not a bathtub.
		const int ring = 22;
		var radii = new float[ring];
		for (var i = 0; i < ring; i++)
		{
			var a = i / (float)ring * Mathf.Tau;
			radii[i] = 0.80f + 0.20f * Mathf.Sin(a * 3f + 1.1f) + 0.10f * Mathf.Sin(a * 5f);
		}

		Vector3 Edge(int i, float scale, float y)
		{
			var a = i / (float)ring * Mathf.Tau;
			var r = radii[i % ring] * scale;
			return new Vector3(Mathf.Cos(a) * hx * r, y, Mathf.Sin(a) * hz * r);
		}

		// The pond is held above the lawn by a stone lip. A sunken pool would be
		// hidden by the ground quad it is cut into; a raised one always reads.
		const float lip = 0.26f;
		const float surface = 0.11f;

		for (var i = 0; i < ring; i++)
		{
			// Outer face of the stone lip.
			basin.Quad(Edge(i + 1, 1.10f, -0.05f), Edge(i, 1.10f, -0.05f), Edge(i, 1.10f, lip), Edge(i + 1, 1.10f, lip), new Vector2(1f, 1f));
			// Top of the lip.
			basin.Quad(Edge(i, 1.10f, lip), Edge(i, 1f, lip), Edge(i + 1, 1f, lip), Edge(i + 1, 1.10f, lip), new Vector2(1f, 1f));
			// Inner bank, falling away to the bed.
			basin.Quad(Edge(i, 1f, lip), Edge(i, 0.62f, -depth), Edge(i + 1, 0.62f, -depth), Edge(i + 1, 1f, lip), new Vector2(1f, 1f));
			// Bed.
			basin.Tri(Vector3.Down * depth, Edge(i + 1, 0.62f, -depth), Edge(i, 0.62f, -depth),
				Vector2.Zero, new Vector2(1f, 0f), new Vector2(0f, 1f));
			// Water surface, sitting just under the lip.
			water.Tri(new Vector3(0f, surface, 0f), Edge(i, 0.99f, surface), Edge(i + 1, 0.99f, surface),
				Vector2.Zero, new Vector2(1f, 0f), new Vector2(0f, 1f));
		}

		// Rocks around the rim and a couple standing in the shallows.
		for (var i = 0; i < 16; i++)
		{
			var at = rng.RangeInt(0, ring);
			var p = Edge(at, rng.Range(1.04f, 1.24f), -0.02f);
			var s = rng.Range(0.22f, 0.62f);
			rocks.Ellipsoid(p + new Vector3(0f, s * 0.35f, 0f),
				new Vector3(s, s * rng.Range(0.45f, 0.8f), s * rng.Range(0.7f, 1.2f)),
				7, 5, Basis.Identity.Rotated(Vector3.Up, rng.Range(0f, Mathf.Tau)));
		}

		var waterMat = MaterialLibrary.CanalWater();
		waterMat.SetShaderParameter("flow_speed", 0.03f);
		// Broad, slow ripples. Fine ones made the fresnel term flicker per pixel,
		// which read as television static rather than as still water.
		waterMat.SetShaderParameter("ripple_scale", 2.4f);
		waterMat.SetShaderParameter("ripple_strength", 0.10f);
		waterMat.SetShaderParameter("refraction", 0.012f);
		// A drift of petals in one corner, not a carpet: at 0.75 the surface read
		// as static rather than as water.
		waterMat.SetShaderParameter("petal_amount", 0.16f);
		waterMat.SetShaderParameter("foam_amount", 0.10f);
		waterMat.SetShaderParameter("depth_fade", 1.4f);
		waterMat.SetShaderParameter("deep_color", new Color(0.07f, 0.14f, 0.14f));

		root.AddChild(new MeshInstance3D
		{
			Name = "Basin",
			Mesh = basin.Build(),
			MaterialOverride = MaterialLibrary.Facade(MaterialLibrary.Wall.Concrete,
				new Color(0.30f, 0.28f, 0.23f), new Color(0.22f, 0.22f, 0.18f), rng.Range(0f, 100f), center.Y - depth)
		});
		root.AddChild(new MeshInstance3D
		{
			Name = "Water",
			Mesh = water.Build(),
			MaterialOverride = waterMat,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		});
		root.AddChild(new MeshInstance3D
		{
			Name = "Rocks",
			Mesh = rocks.Build(),
			MaterialOverride = MaterialLibrary.Stone(rng.Range(0f, 100f), center.Y)
		});

		// Keep the player out of the water without a visible wall.
		var body = new StaticBody3D { Name = "PondCollision", CollisionLayer = 1, CollisionMask = 0 };
		body.SetMeta("surface_type", (int)SurfaceType.Dirt);
		for (var i = 0; i < ring; i += 2)
		{
			var p = Edge(i, 0.95f, 0f);
			body.AddChild(new CollisionShape3D
			{
				Position = new Vector3(p.X, 0.35f, p.Z),
				Shape = new BoxShape3D { Size = new Vector3(hx * 0.42f, 0.7f, hz * 0.42f) }
			});
		}

		root.AddChild(body);

		var inspect = new InspectInteractable
		{
			Name = "PondInspect",
			Position = new Vector3(0f, 0.6f, hz * 0.9f),
			Title = "The pond",
			Description = "Carp somewhere under the surface, and a skin of petals blown into the far corner. It has not been dredged in years and it is better for it."
		};
		inspect.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(2.5f, 1.4f, 1.4f) } });
		root.AddChild(inspect);
		return root;
	}

	/// <summary>四阿 — the open shelter you sit in when it rains.</summary>
	public static Node3D Azumaya(Node3D parent, Vector3 position, float yawDegrees)
	{
		var root = new Node3D
		{
			Name = "Azumaya",
			Position = position,
			RotationDegrees = new Vector3(0f, yawDegrees, 0f)
		};
		parent.AddChild(root);

		var timber = new MeshKit();
		var roof = new MeshKit();
		const float half = 1.9f;
		const float h = 2.45f;

		// Stone pads, posts, and the beam ring they carry.
		foreach (var (sx, sz) in new[] { (-1f, -1f), (1f, -1f), (-1f, 1f), (1f, 1f) })
		{
			timber.Box(new Vector3(sx * half, 0.07f, sz * half), new Vector3(0.36f, 0.14f, 0.36f), new Vector2(3f, 3f));
			timber.Cylinder(new Vector3(sx * half, 0.12f, sz * half), new Vector3(sx * half, h, sz * half), 0.11f, 0.10f, 10);
		}

		timber.Box(new Vector3(0f, h, 0f), new Vector3(half * 2f + 0.3f, 0.16f, half * 2f + 0.3f), new Vector2(2f, 2f));

		// Bench seats between the posts on three sides.
		foreach (var (dx, dz, ax) in new[] { (-1f, 0f, false), (1f, 0f, false), (0f, 1f, true) })
		{
			var c = new Vector3(dx * (half - 0.30f), 0.44f, dz * (half - 0.30f));
			timber.Box(c, ax ? new Vector3(half * 1.7f, 0.09f, 0.44f) : new Vector3(0.44f, 0.09f, half * 1.7f), new Vector2(3f, 3f));
			timber.Box(c - new Vector3(0f, 0.22f, 0f), ax ? new Vector3(half * 1.4f, 0.35f, 0.08f) : new Vector3(0.08f, 0.35f, half * 1.4f), new Vector2(3f, 3f));
		}

		roof.SoriRoof(new Vector3(0f, h + 0.12f, 0f), new Vector2(half * 2.2f, half * 2.2f),
			1.05f, 0.75f, 0.12f, sori: 0.7f, cornerLift: 0.3f);
		timber.Cylinder(new Vector3(0f, h + 1.15f, 0f), new Vector3(0f, h + 1.5f, 0f), 0.10f, 0.05f, 8);

		root.AddChild(new MeshInstance3D
		{
			Name = "Frame",
			Mesh = timber.Build(),
			MaterialOverride = MaterialLibrary.AgedTimber(position.X, position.Y)
		});
		root.AddChild(new MeshInstance3D
		{
			Name = "Roof",
			Mesh = roof.Build(),
			MaterialOverride = MaterialLibrary.KawaraRoof()
		});

		var bench = new BenchInteractable
		{
			Name = "ShelterBench",
			Position = new Vector3(0f, 0.44f, half - 0.30f)
		};
		bench.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(2.6f, 0.5f, 0.6f) } });
		root.AddChild(bench);

		StreetKit.AddBoxColliders(root, new[]
		{
			(new Vector3(-half, h * 0.5f, 0f), new Vector3(0.25f, h, half * 2f)),
			(new Vector3(half, h * 0.5f, 0f), new Vector3(0.25f, h, half * 2f))
		}, "ShelterCollision");
		return root;
	}

	/// <summary>Stepping-stone path across grass.</summary>
	public static void SteppingStones(Node3D parent, Vector3 from, Vector3 to, ulong seed)
	{
		var rng = new Rng(seed);
		var k = new MeshKit();
		var dist = from.DistanceTo(to);
		var count = Mathf.Max(2, Mathf.RoundToInt(dist / 0.62f));
		var dir = (to - from).Normalized();
		var side = new Vector3(-dir.Z, 0f, dir.X);

		for (var i = 0; i < count; i++)
		{
			var p = from.Lerp(to, i / (float)(count - 1)) + side * rng.Jitter(0.12f);
			var r = rng.Range(0.24f, 0.34f);
			k.Cylinder(p + new Vector3(0f, -0.04f, 0f), p + new Vector3(0f, 0.035f, 0f), r, r * 0.94f, 9);
		}

		parent.AddChild(new MeshInstance3D
		{
			Name = "SteppingStones",
			Mesh = k.Build(),
			MaterialOverride = MaterialLibrary.Stone(rng.Range(0f, 100f), from.Y),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		});
	}

	/// <summary>A scatter of boulders and low shrubs to break up open grass.</summary>
	public static void Rockery(Node3D parent, Vector3 center, float radius, ulong seed)
	{
		var rng = new Rng(seed);
		var rocks = new MeshKit();
		var shrubs = new MeshKit();

		for (var i = 0; i < 7; i++)
		{
			var a = rng.Range(0f, Mathf.Tau);
			var r = Mathf.Sqrt(rng.Float()) * radius;
			var p = center + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
			var s = rng.Range(0.25f, 0.75f);
			rocks.Ellipsoid(p + new Vector3(0f, s * 0.32f, 0f),
				new Vector3(s, s * rng.Range(0.5f, 0.85f), s * rng.Range(0.7f, 1.15f)), 8, 5,
				Basis.Identity.Rotated(Vector3.Up, rng.Range(0f, Mathf.Tau)));
		}

		for (var i = 0; i < 9; i++)
		{
			var a = rng.Range(0f, Mathf.Tau);
			var r = Mathf.Sqrt(rng.Float()) * radius * 1.25f;
			var p = center + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
			var s = rng.Range(0.35f, 0.7f);
			// Clipped evergreen mounds — every Japanese garden has them.
			shrubs.Ellipsoid(p + new Vector3(0f, s * 0.55f, 0f), new Vector3(s, s * 0.75f, s * rng.Range(0.85f, 1.15f)), 10, 7);
		}

		parent.AddChild(new MeshInstance3D
		{
			Name = "Rocks",
			Mesh = rocks.Build(),
			MaterialOverride = MaterialLibrary.Stone(rng.Range(0f, 100f), center.Y)
		});
		parent.AddChild(new MeshInstance3D
		{
			Name = "Shrubs",
			Mesh = shrubs.Build(),
			MaterialOverride = MaterialLibrary.Leaves(new Color(0.22f, 0.31f, 0.18f))
		});
	}
}
