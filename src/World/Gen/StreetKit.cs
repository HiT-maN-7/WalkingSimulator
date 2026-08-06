using System.Collections.Generic;
using Godot;
using SmolProject.Audio;
using SmolProject.Player;

namespace SmolProject.World.Gen;

/// <summary>
/// Ground construction. A Japanese residential street is mostly read from the
/// ground up: a narrow carriageway, a raised kerb, slab pavement, the yellow
/// tactile strip, painted stop bars, drain grates and the concrete side gutter.
/// This builds all of it as merged meshes with matching collision.
/// </summary>
public static class StreetKit
{
	public const float LaneHalf = 2.4f;      // ~4.8 m carriageway
	public const float KerbWidth = 0.16f;
	public const float KerbHeight = 0.14f;
	public const float WalkWidth = 1.9f;
	public const float GutterWidth = 0.32f;

	/// <summary>
	/// A straight street segment centred on the origin, running along +Z.
	/// Everything is emitted into <paramref name="parent"/> in world space.
	/// </summary>
	public static void Street(Node3D parent, Vector3 center, float length, float rotationDegrees,
		bool tactileLeft = true, bool tactileRight = true, bool sidewalkLeft = true, bool sidewalkRight = true,
		ulong seed = 1)
	{
		var holder = new Node3D
		{
			Name = "Street",
			Position = center,
			RotationDegrees = new Vector3(0f, rotationDegrees, 0f)
		};
		parent.AddChild(holder);

		var rng = new Rng(seed);
		var half = length * 0.5f;

		// ---- carriageway ---------------------------------------------------
		var road = new MeshKit();
		road.Quad(
			new Vector3(-LaneHalf, 0f, -half),
			new Vector3(LaneHalf, 0f, -half),
			new Vector3(LaneHalf, 0f, half),
			new Vector3(-LaneHalf, 0f, half));
		AddSurface(holder, road, MaterialLibrary.Asphalt(LaneHalf), "Road", SurfaceType.Asphalt,
			new Vector3(LaneHalf * 2f, 0.4f, length), new Vector3(0f, -0.2f, 0f));

		// ---- kerb + pavement, per side ------------------------------------
		BuildKerbAndWalk(holder, +1f, half, sidewalkRight, tactileRight, rng);
		BuildKerbAndWalk(holder, -1f, half, sidewalkLeft, tactileLeft, rng);

		// ---- painted markings ---------------------------------------------
		var paint = new MeshKit();
		// Worn centre line, dashed.
		for (var z = -half + 1.2f; z < half - 1.2f; z += 4.2f)
		{
			if (rng.Chance(0.12f))
			{
				continue; // faded away entirely in places
			}

			paint.Quad(
				new Vector3(-0.06f, 0.006f, z),
				new Vector3(0.06f, 0.006f, z),
				new Vector3(0.06f, 0.006f, z + 2.1f),
				new Vector3(-0.06f, 0.006f, z + 2.1f));
		}

		// Edge lines just inside the kerb.
		foreach (var s in new[] { -1f, 1f })
		{
			paint.Quad(
				new Vector3(s * (LaneHalf - 0.22f) - 0.055f, 0.006f, -half),
				new Vector3(s * (LaneHalf - 0.22f) + 0.055f, 0.006f, -half),
				new Vector3(s * (LaneHalf - 0.22f) + 0.055f, 0.006f, half),
				new Vector3(s * (LaneHalf - 0.22f) - 0.055f, 0.006f, half));
		}

		holder.AddChild(new MeshInstance3D
		{
			Name = "RoadPaint",
			Mesh = paint.Build(),
			MaterialOverride = RoadPaint(),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		});

		// ---- drains --------------------------------------------------------
		var drains = new MeshKit();
		for (var z = -half + 6f; z < half - 4f; z += rng.Range(11f, 17f))
		{
			foreach (var s in new[] { -1f, 1f })
			{
				if (!rng.Chance(0.65f))
				{
					continue;
				}

				DrainGrate(drains, new Vector3(s * (LaneHalf + GutterWidth * 0.5f), 0.005f, z), 0.34f, 0.52f);
			}
		}

		holder.AddChild(new MeshInstance3D
		{
			Name = "Drains",
			Mesh = drains.Build(),
			MaterialOverride = MaterialLibrary.Metal(new Color(0.18f, 0.18f, 0.19f), 0.55f),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		});
	}

	private static void BuildKerbAndWalk(Node3D holder, float side, float half, bool sidewalk, bool tactile, Rng rng)
	{
		// Concrete side gutter (U-shaped channel) between road and kerb.
		var gutter = new MeshKit();
		var gx0 = side * LaneHalf;
		var gx1 = side * (LaneHalf + GutterWidth);
		gutter.Quad(
			new Vector3(gx0, -0.012f, -half),
			new Vector3(gx1, -0.012f, -half),
			new Vector3(gx1, -0.012f, half),
			new Vector3(gx0, -0.012f, half));
		AddSurface(holder, gutter, MaterialLibrary.Curb(), $"Gutter{(side > 0 ? "R" : "L")}",
			SurfaceType.Concrete, new Vector3(GutterWidth, 0.3f, half * 2f),
			new Vector3((gx0 + gx1) * 0.5f, -0.16f, 0f));

		if (!sidewalk)
		{
			return;
		}

		// Kerb: vertical face + rounded top.
		var kerb = new MeshKit();
		var kx0 = side * (LaneHalf + GutterWidth);
		var kx1 = side * (LaneHalf + GutterWidth + KerbWidth);
		// Face toward the road
		kerb.Quad(
			new Vector3(kx0, 0f, side > 0 ? half : -half),
			new Vector3(kx0, 0f, side > 0 ? -half : half),
			new Vector3(kx0, KerbHeight, side > 0 ? -half : half),
			new Vector3(kx0, KerbHeight, side > 0 ? half : -half));
		// Top
		kerb.Quad(
			new Vector3(kx0, KerbHeight, -half),
			new Vector3(kx1, KerbHeight, -half),
			new Vector3(kx1, KerbHeight, half),
			new Vector3(kx0, KerbHeight, half));
		AddSurface(holder, kerb, MaterialLibrary.Curb(), $"Kerb{(side > 0 ? "R" : "L")}",
			SurfaceType.Concrete, new Vector3(KerbWidth, KerbHeight, half * 2f),
			new Vector3((kx0 + kx1) * 0.5f, KerbHeight * 0.5f, 0f));

		// Pavement slabs
		var wx0 = side * (LaneHalf + GutterWidth + KerbWidth);
		var wx1 = side * (LaneHalf + GutterWidth + KerbWidth + WalkWidth);
		var walk = new MeshKit();
		walk.Quad(
			new Vector3(wx0, KerbHeight, -half),
			new Vector3(wx1, KerbHeight, -half),
			new Vector3(wx1, KerbHeight, half),
			new Vector3(wx0, KerbHeight, half));
		AddSurface(holder, walk, MaterialLibrary.Sidewalk(), $"Walk{(side > 0 ? "R" : "L")}",
			SurfaceType.Concrete, new Vector3(WalkWidth, KerbHeight + 0.2f, half * 2f),
			new Vector3((wx0 + wx1) * 0.5f, (KerbHeight - 0.2f) * 0.5f, 0f));

		if (!tactile)
		{
			return;
		}

		// Tactile guide strip, 30 cm wide, set back from the kerb.
		var tw = 0.30f;
		var tx0 = side * (LaneHalf + GutterWidth + KerbWidth + 0.42f);
		var tx1 = tx0 + side * tw;
		var strip = new MeshKit();
		strip.Quad(
			new Vector3(Mathf.Min(tx0, tx1), KerbHeight + 0.006f, -half),
			new Vector3(Mathf.Max(tx0, tx1), KerbHeight + 0.006f, -half),
			new Vector3(Mathf.Max(tx0, tx1), KerbHeight + 0.006f, half),
			new Vector3(Mathf.Min(tx0, tx1), KerbHeight + 0.006f, half));
		holder.AddChild(new MeshInstance3D
		{
			Name = $"Tactile{(side > 0 ? "R" : "L")}",
			Mesh = strip.Build(),
			// Bars run across the direction of travel: the strip guides along Z,
			// so the ridges are oriented along X.
			MaterialOverride = MaterialLibrary.TactilePaving(bars: true, axis: 0f),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		});
	}

	/// <summary>A four-way junction plaza with crosswalks and stop bars.</summary>
	public static void Crossing(Node3D parent, Vector3 center, ulong seed = 7)
	{
		var rng = new Rng(seed);
		var holder = new Node3D { Name = "Crossing", Position = center };
		parent.AddChild(holder);

		var reach = LaneHalf + GutterWidth + KerbWidth + WalkWidth;

		// Junction asphalt: full square so the two carriageways meet cleanly.
		var road = new MeshKit();
		road.Quad(
			new Vector3(-reach, 0.001f, -reach),
			new Vector3(reach, 0.001f, -reach),
			new Vector3(reach, 0.001f, reach),
			new Vector3(-reach, 0.001f, reach));
		AddSurface(holder, road, MaterialLibrary.Asphalt(LaneHalf, 0.24f), "JunctionRoad",
			SurfaceType.Asphalt, new Vector3(reach * 2f, 0.4f, reach * 2f), new Vector3(0f, -0.2f, 0f));

		// Corner pavement quadrants.
		foreach (var (sx, sz) in new[] { (1f, 1f), (1f, -1f), (-1f, 1f), (-1f, -1f) })
		{
			var walk = new MeshKit();
			var a = LaneHalf + GutterWidth + KerbWidth;
			walk.Quad(
				new Vector3(sx * a, KerbHeight, sz * a),
				new Vector3(sx * reach, KerbHeight, sz * a),
				new Vector3(sx * reach, KerbHeight, sz * reach),
				new Vector3(sx * a, KerbHeight, sz * reach));
			AddSurface(holder, walk, MaterialLibrary.Sidewalk(), $"Corner{sx}_{sz}",
				SurfaceType.Concrete, new Vector3(reach - a, KerbHeight + 0.2f, reach - a),
				new Vector3(sx * (a + reach) * 0.5f, (KerbHeight - 0.2f) * 0.5f, sz * (a + reach) * 0.5f));

			// Kerb wrapping the corner.
			var kerb = new MeshKit();
			var k0 = LaneHalf + GutterWidth;
			var k1 = k0 + KerbWidth;
			kerb.Box(new Vector3(sx * (k0 + k1) * 0.5f, KerbHeight * 0.5f, sz * (a + reach) * 0.5f),
				new Vector3(KerbWidth, KerbHeight, reach - a));
			kerb.Box(new Vector3(sx * (a + reach) * 0.5f, KerbHeight * 0.5f, sz * (k0 + k1) * 0.5f),
				new Vector3(reach - a, KerbHeight, KerbWidth));
			AddSurface(holder, kerb, MaterialLibrary.Curb(), $"CornerKerb{sx}_{sz}",
				SurfaceType.Concrete, Vector3.One * 0.01f, Vector3.Zero, collision: false);

			// Tactile warning pad at the kerb ramp — dots, not bars.
			var pad = new MeshKit();
			pad.Quad(
				new Vector3(sx * (a + 0.05f), KerbHeight + 0.006f, sz * (a + 0.05f)),
				new Vector3(sx * (a + 0.95f), KerbHeight + 0.006f, sz * (a + 0.05f)),
				new Vector3(sx * (a + 0.95f), KerbHeight + 0.006f, sz * (a + 0.95f)),
				new Vector3(sx * (a + 0.05f), KerbHeight + 0.006f, sz * (a + 0.95f)));
			holder.AddChild(new MeshInstance3D
			{
				Name = $"TactilePad{sx}_{sz}",
				Mesh = pad.Build(),
				MaterialOverride = MaterialLibrary.TactilePaving(bars: false),
				CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
			});
		}

		// Crosswalk zebra stripes on all four approaches + stop bars.
		var paint = new MeshKit();
		var inner = LaneHalf + GutterWidth + KerbWidth;
		for (var axis = 0; axis < 2; axis++)
		{
			foreach (var s in new[] { -1f, 1f })
			{
				var bandNear = inner * s;
				var bandFar = (inner + 0.0f) * s;
				// Zebra: 45 cm bars with 45 cm gaps across the carriageway.
				for (var t = -LaneHalf + 0.28f; t < LaneHalf - 0.2f; t += 0.9f)
				{
					var w = 0.45f;
					var z0 = bandNear - s * 0.10f;
					var z1 = bandNear - s * 1.60f;
					if (axis == 0)
					{
						paint.Quad(
							new Vector3(t, 0.007f, Mathf.Min(z0, z1)),
							new Vector3(t + w, 0.007f, Mathf.Min(z0, z1)),
							new Vector3(t + w, 0.007f, Mathf.Max(z0, z1)),
							new Vector3(t, 0.007f, Mathf.Max(z0, z1)));
					}
					else
					{
						paint.Quad(
							new Vector3(Mathf.Min(z0, z1), 0.007f, t),
							new Vector3(Mathf.Min(z0, z1), 0.007f, t + w),
							new Vector3(Mathf.Max(z0, z1), 0.007f, t + w),
							new Vector3(Mathf.Max(z0, z1), 0.007f, t));
					}
				}

				// Stop bar behind the crossing.
				var sb = inner * s + s * 1.9f;
				if (axis == 0)
				{
					paint.Quad(
						new Vector3(s > 0 ? 0.12f : -LaneHalf + 0.1f, 0.007f, sb - 0.16f),
						new Vector3(s > 0 ? LaneHalf - 0.1f : -0.12f, 0.007f, sb - 0.16f),
						new Vector3(s > 0 ? LaneHalf - 0.1f : -0.12f, 0.007f, sb + 0.16f),
						new Vector3(s > 0 ? 0.12f : -LaneHalf + 0.1f, 0.007f, sb + 0.16f));
				}
				else
				{
					paint.Quad(
						new Vector3(sb - 0.16f, 0.007f, s > 0 ? -LaneHalf + 0.1f : 0.12f),
						new Vector3(sb + 0.16f, 0.007f, s > 0 ? -LaneHalf + 0.1f : 0.12f),
						new Vector3(sb + 0.16f, 0.007f, s > 0 ? -0.12f : LaneHalf - 0.1f),
						new Vector3(sb - 0.16f, 0.007f, s > 0 ? -0.12f : LaneHalf - 0.1f));
				}
			}
		}

		holder.AddChild(new MeshInstance3D
		{
			Name = "CrossingPaint",
			Mesh = paint.Build(),
			MaterialOverride = RoadPaint(),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		});

		// A manhole and an inspection cover in the middle of the junction.
		var metal = new MeshKit();
		ManholeCover(metal, new Vector3(rng.Range(-1.2f, 1.2f), 0.004f, rng.Range(-1.2f, 1.2f)), 0.33f);
		ManholeCover(metal, new Vector3(rng.Range(-2.4f, 2.4f), 0.004f, rng.Range(-2.4f, 2.4f)), 0.22f);
		holder.AddChild(new MeshInstance3D
		{
			Name = "Covers",
			Mesh = metal.Build(),
			MaterialOverride = MaterialLibrary.Metal(new Color(0.20f, 0.20f, 0.21f), 0.6f),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		});
	}

	/// <summary>Open ground: gravel forecourt, packed earth, park floor.</summary>
	public static void GroundPatch(Node3D parent, Vector3 center, Vector2 size, Material material,
		SurfaceType surface, float y = 0f, float rotationDegrees = 0f, string name = "Ground")
	{
		var holder = new Node3D
		{
			Name = name,
			Position = center,
			RotationDegrees = new Vector3(0f, rotationDegrees, 0f)
		};
		parent.AddChild(holder);

		var k = new MeshKit();
		var hx = size.X * 0.5f;
		var hz = size.Y * 0.5f;
		k.Quad(
			new Vector3(-hx, y, -hz),
			new Vector3(hx, y, -hz),
			new Vector3(hx, y, hz),
			new Vector3(-hx, y, hz));
		AddSurface(holder, k, material, "Surface", surface,
			new Vector3(size.X, 0.4f, size.Y), new Vector3(0f, y - 0.2f, 0f));
	}

	/// <summary>Leaf / petal drift piled against a kerb — walkable, sounds different.</summary>
	public static void PetalDrift(Node3D parent, Vector3 center, Vector2 size, ulong seed)
	{
		var rng = new Rng(seed);
		var k = new MeshKit();
		var hx = size.X * 0.5f;
		var hz = size.Y * 0.5f;
		const int res = 7;

		for (var i = 0; i < res; i++)
		{
			for (var j = 0; j < res; j++)
			{
				var u0 = i / (float)res;
				var u1 = (i + 1) / (float)res;
				var v0 = j / (float)res;
				var v1 = (j + 1) / (float)res;

				float H(float u, float v)
				{
					// Dome falling off to nothing at the edges, with a rough top.
					var du = (u - 0.5f) * 2f;
					var dv = (v - 0.5f) * 2f;
					var r = Mathf.Sqrt(du * du + dv * dv);
					var dome = Mathf.Max(0f, 1f - r * r);
					return dome * (0.055f + rng.Float() * 0.02f);
				}

				var a = new Vector3(Mathf.Lerp(-hx, hx, u0), H(u0, v0), Mathf.Lerp(-hz, hz, v0));
				var b = new Vector3(Mathf.Lerp(-hx, hx, u1), H(u1, v0), Mathf.Lerp(-hz, hz, v0));
				var c = new Vector3(Mathf.Lerp(-hx, hx, u1), H(u1, v1), Mathf.Lerp(-hz, hz, v1));
				var d = new Vector3(Mathf.Lerp(-hx, hx, u0), H(u0, v1), Mathf.Lerp(-hz, hz, v1));
				k.Quad(a, b, c, d, new Vector2(2f, 2f));
			}
		}

		var body = new StaticBody3D
		{
			Name = "PetalDrift",
			Position = center,
			CollisionLayer = 1,
			CollisionMask = 0
		};
		body.SetMeta("surface_type", (int)SurfaceType.Leaves);
		body.AddChild(new SurfaceMarker { Surface = SurfaceType.Leaves });
		body.AddChild(new MeshInstance3D
		{
			Name = "Mesh",
			Mesh = k.Build(),
			MaterialOverride = MaterialLibrary.Leaves(new Color(0.92f, 0.80f, 0.84f)),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		});
		parent.AddChild(body);
	}

	// ------------------------------------------------------------------ details

	private static void DrainGrate(MeshKit k, Vector3 center, float width, float depth)
	{
		// Recessed frame with slots.
		var hx = width * 0.5f;
		var hz = depth * 0.5f;
		k.Box(center + new Vector3(0f, -0.012f, 0f), new Vector3(width, 0.03f, depth), new Vector2(4f, 4f), BoxFace.Bottom);
		const int slots = 5;
		for (var i = 0; i < slots; i++)
		{
			var t = (i + 0.5f) / slots;
			var z = Mathf.Lerp(-hz + 0.03f, hz - 0.03f, t);
			k.Box(center + new Vector3(0f, -0.028f, z), new Vector3(width - 0.06f, 0.02f, depth / slots * 0.45f));
		}
	}

	private static void ManholeCover(MeshKit k, Vector3 center, float radius)
	{
		k.Cylinder(center + new Vector3(0f, -0.014f, 0f), center + new Vector3(0f, 0.004f, 0f), radius, radius * 0.97f, 18);
		// Concentric relief so it is not a plain disc.
		k.Cylinder(center + new Vector3(0f, 0.004f, 0f), center + new Vector3(0f, 0.010f, 0f), radius * 0.72f, radius * 0.70f, 18, capStart: false);
		k.Cylinder(center + new Vector3(0f, 0.010f, 0f), center + new Vector3(0f, 0.014f, 0f), radius * 0.36f, radius * 0.34f, 14, capStart: false);
	}

	private static StandardMaterial3D? _paint;

	private static StandardMaterial3D RoadPaint()
	{
		// Worn thermoplastic: bright but grubby, low spec, never pure white.
		return _paint ??= new StandardMaterial3D
		{
			AlbedoColor = new Color(0.70f, 0.69f, 0.64f),
			Roughness = 0.82f,
			Metallic = 0f,
			MetallicSpecular = 0.28f
		};
	}

	/// <summary>Merge a kit into a StaticBody3D with a box collider and a surface tag.</summary>
	public static StaticBody3D AddSurface(Node3D parent, MeshKit kit, Material material, string name,
		SurfaceType surface, Vector3 colliderSize, Vector3 colliderCenter, bool collision = true,
		GeometryInstance3D.ShadowCastingSetting shadows = GeometryInstance3D.ShadowCastingSetting.On)
	{
		var body = new StaticBody3D
		{
			Name = name,
			CollisionLayer = 1,
			CollisionMask = 0
		};
		body.SetMeta("surface_type", (int)surface);
		body.AddChild(new SurfaceMarker { Surface = surface });
		body.AddChild(new MeshInstance3D
		{
			Name = "Mesh",
			Mesh = kit.Build(),
			MaterialOverride = material,
			CastShadow = shadows
		});

		if (collision)
		{
			body.AddChild(new CollisionShape3D
			{
				Name = "Collider",
				Position = colliderCenter,
				Shape = new BoxShape3D { Size = colliderSize }
			});
		}

		parent.AddChild(body);
		return body;
	}

	/// <summary>Static collision from a list of boxes — used for building shells.</summary>
	public static void AddBoxColliders(Node3D parent, IEnumerable<(Vector3 center, Vector3 size)> boxes,
		string name = "Collision", SurfaceType surface = SurfaceType.Concrete)
	{
		var body = new StaticBody3D
		{
			Name = name,
			CollisionLayer = 1,
			CollisionMask = 0
		};
		body.SetMeta("surface_type", (int)surface);
		var i = 0;
		foreach (var (center, size) in boxes)
		{
			body.AddChild(new CollisionShape3D
			{
				Name = $"Box{i++}",
				Position = center,
				Shape = new BoxShape3D { Size = size }
			});
		}

		parent.AddChild(body);
	}
}
