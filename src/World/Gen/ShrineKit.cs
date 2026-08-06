using System.Collections.Generic;
using Godot;
using SmolProject.Audio;
using SmolProject.Interaction;

namespace SmolProject.World.Gen;

/// <summary>
/// The shrine precinct (境内). Built as its own kit because a shrine is not a
/// building with a different colour — it is a sequence: torii, gravel approach,
/// lanterns, purification, guardians, steps, worship hall, and behind it the
/// sanctuary you are not meant to see into.
///
/// Local space: the player walks in from +Z heading toward −Z, so every front
/// face here points toward +Z (the opposite of the street convention used by
/// <see cref="BuildingKit"/>).
/// </summary>
public static class ShrineKit
{
	public static Node3D Precinct(Node3D parent, Vector3 origin, ulong seed)
	{
		var rng = new Rng(seed);
		var root = new Node3D { Name = "Shrine", Position = origin };
		parent.AddChild(root);

		BuildApproach(root, rng);
		BuildSteps(root, out var platformY);
		BuildHaiden(root, rng, platformY);
		BuildHonden(root, rng, platformY);
		BuildPrecinctFurniture(root, rng, platformY);

		return root;
	}

	// -------------------------------------------------------------- approach

	private static void BuildApproach(Node3D root, Rng rng)
	{
		// Gravel sandō. Walking on it should sound different from the street.
		StreetKit.GroundPatch(root, new Vector3(0f, 0f, -6f), new Vector2(9f, 26f),
			MaterialLibrary.Gravel(), SurfaceType.Gravel, 0.015f, 0f, "Sando");
		StreetKit.GroundPatch(root, new Vector3(0f, 0f, -24f), new Vector2(26f, 18f),
			MaterialLibrary.Gravel(), SurfaceType.Gravel, 0.015f, 0f, "Yard");

		Torii(root, new Vector3(0f, 0f, 4.5f), 4.8f, 6.2f, withShimenawa: true);
		Torii(root, new Vector3(0f, 0f, -9.5f), 3.6f, 4.9f);

		// Lantern avenue — the rhythm that makes the approach feel long.
		for (var i = 0; i < 4; i++)
		{
			var z = 1.5f - i * 3.4f;
			PropKit.StoneLantern(root, new Vector3(-3.9f, 0f, z), rng.Jitter(9f));
			PropKit.StoneLantern(root, new Vector3(3.9f, 0f, z), 180f + rng.Jitter(9f));
		}

		// Tamagaki fence lining the approach.
		Tamagaki(root, new Vector3(-5.4f, 0f, -3.5f), 20f, alongZ: true);
		Tamagaki(root, new Vector3(5.4f, 0f, -3.5f), 20f, alongZ: true);

		// Purification pavilion and the ema rack, on opposite sides of the path.
		ChozuyaPavilion(root, new Vector3(6.9f, 0f, -5.0f), -90f);
		PropKit.EmaRack(root, new Vector3(-6.9f, 0f, -6.0f), 90f, rng.NextRaw());
		OmikujiStand(root, new Vector3(-6.8f, 0f, -11.5f), 78f);

		// Guardians, just before the steps.
		Komainu(root, new Vector3(-2.9f, 0f, -12.6f), 12f, mouthOpen: true);
		Komainu(root, new Vector3(2.9f, 0f, -12.6f), -12f, mouthOpen: false);

		// Sign post naming the shrine.
		PropKit.SignBoard(root, new Vector3(-4.6f, 1.35f, 3.8f), 180f, 0.5f, 2.0f,
			new Color(0.14f, 0.13f, 0.12f), rng.Range(0f, 100f), vertical: true, rows: 5, energy: 0.4f);
	}

	/// <summary>
	/// 明神鳥居 — the curved-lintel torii. Battered posts on stone footings, a nuki
	/// tie beam through them, and a kasagi whose ends lift.
	/// </summary>
	public static Node3D Torii(Node3D parent, Vector3 position, float width, float height, bool withShimenawa = false)
	{
		var root = new Node3D { Name = "Torii", Position = position };
		parent.AddChild(root);

		var timber = new MeshKit();
		var stone = new MeshKit();
		var hw = width * 0.5f;
		var postR = height * 0.052f;
		var lean = height * 0.028f;   // 転び — posts lean inward

		foreach (var s in new[] { -1f, 1f })
		{
			// Stone footing (亀腹) then the post itself.
			stone.Cylinder(new Vector3(s * hw, -0.02f, 0f), new Vector3(s * hw, 0.24f, 0f), postR * 1.9f, postR * 1.45f, 14);
			timber.Cylinder(new Vector3(s * hw, 0.16f, 0f), new Vector3(s * (hw - lean), height * 0.94f, 0f),
				postR * 1.06f, postR * 0.90f, 14);
		}

		// Nuki: the lower tie beam, passing through and projecting past the posts.
		var nukiY = height * 0.70f;
		timber.Box(new Vector3(0f, nukiY, 0f), new Vector3(width + postR * 3.2f, height * 0.052f, postR * 1.55f), new Vector2(2f, 2f));
		// Gakuzuka: the short strut between nuki and kasagi.
		timber.Box(new Vector3(0f, height * 0.83f, 0f), new Vector3(postR * 1.5f, height * 0.20f, postR * 1.3f), new Vector2(3f, 3f));

		// Shimaki + kasagi: two stacked lintels, both bowed, ends turned up.
		const int seg = 14;
		var span = width + height * 0.30f;
		for (var i = 0; i < seg; i++)
		{
			var t0 = i / (float)seg;
			var t1 = (i + 1) / (float)seg;

			float Curve(float t)
			{
				var d = Mathf.Abs(t - 0.5f) * 2f;
				return height * 0.94f + Mathf.Pow(d, 2.2f) * height * 0.105f;
			}

			var x0 = Mathf.Lerp(-span * 0.5f, span * 0.5f, t0);
			var x1 = Mathf.Lerp(-span * 0.5f, span * 0.5f, t1);
			var y0 = Curve(t0);
			var y1 = Curve(t1);

			// Shimaki (lower, round-ish).
			timber.Cylinder(new Vector3(x0, y0, 0f), new Vector3(x1, y1, 0f), postR * 0.86f, postR * 0.86f, 10);
			// Kasagi (upper, a flattened cap with a slight overhang).
			var mid = new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f + postR * 1.35f, 0f);
			var dir = new Vector3(x1 - x0, y1 - y0, 0f);
			var basis = Basis.Identity.Rotated(Vector3.Forward, Mathf.Atan2(dir.Y, dir.X));
			timber.BoxTransformed(new Transform3D(basis, mid),
				new Vector3(span / seg + 0.03f, postR * 0.80f, postR * 3.0f), new Vector2(2f, 2f));
		}

		root.AddChild(new MeshInstance3D
		{
			Name = "Frame",
			Mesh = timber.Build(),
			MaterialOverride = MaterialLibrary.Vermilion(position.Z, position.Y)
		});
		root.AddChild(new MeshInstance3D
		{
			Name = "Footings",
			Mesh = stone.Build(),
			MaterialOverride = MaterialLibrary.Stone(position.X, position.Y)
		});

		if (withShimenawa)
		{
			PropKit.Shimenawa(root, new Vector3(0f, nukiY - 0.08f, 0f), width * 0.86f);
		}

		var body = new StaticBody3D { Name = "Collision", CollisionLayer = 1, CollisionMask = 0 };
		foreach (var s in new[] { -1f, 1f })
		{
			body.AddChild(new CollisionShape3D
			{
				Position = new Vector3(s * hw, height * 0.5f, 0f),
				Shape = new CylinderShape3D { Radius = postR * 1.3f, Height = height }
			});
		}

		root.AddChild(body);
		return root;
	}

	/// <summary>玉垣 — the low vermilion picket fence enclosing the precinct.</summary>
	public static Node3D Tamagaki(Node3D parent, Vector3 center, float length, bool alongZ)
	{
		var root = new Node3D { Name = "Tamagaki", Position = center };
		parent.AddChild(root);

		var k = new MeshKit();
		var axis = alongZ ? Vector3.Back : Vector3.Right;
		var across = alongZ ? Vector3.Right : Vector3.Back;
		var half = length * 0.5f;
		const float h = 1.15f;

		// Posts every 1.8 m, with a capping rail and two horizontal rails.
		var posts = Mathf.Max(2, Mathf.RoundToInt(length / 1.8f));
		for (var i = 0; i <= posts; i++)
		{
			var p = axis * Mathf.Lerp(-half, half, i / (float)posts);
			k.Box(p + Vector3.Up * (h * 0.5f), Size(0.13f, h, 0.13f), new Vector2(3f, 3f));
			k.Box(p + Vector3.Up * (h + 0.05f), Size(0.19f, 0.10f, 0.19f), new Vector2(3f, 3f));
		}

		// Pickets.
		var pickets = Mathf.Max(4, Mathf.RoundToInt(length / 0.34f));
		for (var i = 0; i < pickets; i++)
		{
			var p = axis * Mathf.Lerp(-half + 0.2f, half - 0.2f, i / (float)(pickets - 1));
			k.Box(p + Vector3.Up * (h * 0.48f), Size(0.075f, h * 0.9f, 0.055f), new Vector2(4f, 4f));
		}

		foreach (var y in new[] { h * 0.30f, h * 0.82f })
		{
			k.Box(Vector3.Up * y, Size(length, 0.07f, 0.09f), new Vector2(2f, 2f));
		}

		root.AddChild(new MeshInstance3D
		{
			Name = "Fence",
			Mesh = k.Build(),
			MaterialOverride = MaterialLibrary.Vermilion(center.Z * 0.3f, center.Y)
		});

		var body = new StaticBody3D { Name = "Collision", CollisionLayer = 1, CollisionMask = 0 };
		body.AddChild(new CollisionShape3D
		{
			Position = Vector3.Up * (h * 0.5f),
			Shape = new BoxShape3D { Size = Size(length, h, 0.16f) }
		});
		root.AddChild(body);
		return root;

		Vector3 Size(float along, float up, float thick) =>
			alongZ ? new Vector3(thick, up, along) : new Vector3(along, up, thick);
	}

	// ----------------------------------------------------------------- steps

	private static void BuildSteps(Node3D root, out float platformY)
	{
		var stone = new MeshKit();
		const int steps = 9;
		const float riser = 0.17f;
		const float tread = 0.46f;
		var z0 = -14.0f;

		for (var i = 0; i < steps; i++)
		{
			var w = 6.4f - i * 0.10f;
			stone.Box(new Vector3(0f, riser * 0.5f + i * riser, z0 - i * tread),
				new Vector3(w, riser, tread + 0.02f), new Vector2(1.6f, 1.6f));
		}

		platformY = steps * riser;

		// Flanking cheek walls so the flight reads as masonry, not floating slabs.
		foreach (var s in new[] { -1f, 1f })
		{
			for (var i = 0; i < steps; i++)
			{
				stone.Box(new Vector3(s * 3.35f, (i * riser) * 0.5f + 0.06f, z0 - i * tread),
					new Vector3(0.34f, i * riser + 0.24f, tread + 0.02f), new Vector2(1.2f, 1.2f));
			}
		}

		// Precinct platform.
		stone.Box(new Vector3(0f, platformY * 0.5f, -26.5f), new Vector3(18f, platformY, 20f), new Vector2(1.1f, 1.1f), BoxFace.Bottom);

		root.AddChild(new MeshInstance3D
		{
			Name = "Steps",
			Mesh = stone.Build(),
			MaterialOverride = MaterialLibrary.Stone(3f)
		});

		var body = new StaticBody3D { Name = "StepCollision", CollisionLayer = 1, CollisionMask = 0 };
		body.SetMeta("surface_type", (int)SurfaceType.Concrete);
		for (var i = 0; i < steps; i++)
		{
			body.AddChild(new CollisionShape3D
			{
				Position = new Vector3(0f, riser * 0.5f + i * riser, z0 - i * tread),
				Shape = new BoxShape3D { Size = new Vector3(6.4f, riser, tread + 0.02f) }
			});
		}

		body.AddChild(new CollisionShape3D
		{
			Position = new Vector3(0f, platformY * 0.5f, -26.5f),
			Shape = new BoxShape3D { Size = new Vector3(18f, platformY, 20f) }
		});
		root.AddChild(body);
	}

	// ---------------------------------------------------------------- haiden

	/// <summary>拝殿 — the worship hall you stand in front of, ring the bell, and bow.</summary>
	private static void BuildHaiden(Node3D root, Rng rng, float platformY)
	{
		const float w = 8.2f;
		const float d = 6.0f;
		const float wallH = 3.15f;
		const float floorH = 0.62f;
		var cz = -23.2f;
		var y0 = platformY + floorH;
		var frontZ = cz + d * 0.5f;
		var backZ = cz - d * 0.5f;

		var timber = new MeshKit();     // vermilion structure
		var plaster = new MeshKit();    // white walls
		var deck = new MeshKit();       // veranda / floor boards
		var interior = new MeshKit();
		var roofKit = new MeshKit();
		var trim = new MeshKit();       // copper details

		// ---- podium and veranda (縁) -------------------------------------
		deck.Box(new Vector3(0f, platformY + floorH * 0.5f, cz),
			new Vector3(w + 1.6f, floorH, d + 1.6f), new Vector2(2f, 2f), BoxFace.Bottom);
		// Deck boards on top of the veranda ring.
		for (var i = 0; i < 26; i++)
		{
			var x = Mathf.Lerp(-(w + 1.6f) * 0.5f, (w + 1.6f) * 0.5f, i / 25f);
			deck.Box(new Vector3(x, y0 + 0.012f, cz), new Vector3((w + 1.6f) / 26f - 0.012f, 0.03f, d + 1.6f), new Vector2(3f, 3f));
		}

		// Front steps up onto the veranda.
		for (var i = 0; i < 3; i++)
		{
			deck.Box(new Vector3(0f, platformY + 0.10f + i * 0.20f, frontZ + 1.55f - i * 0.34f),
				new Vector3(3.4f, 0.20f, 0.36f), new Vector2(3f, 3f));
		}

		// Kōran: the low railing around the veranda, open at the front centre.
		foreach (var s in new[] { -1f, 1f })
		{
			Railing(timber, new Vector3(s * (w + 1.6f) * 0.5f, y0, cz - (d + 1.6f) * 0.5f), Vector3.Back, d + 1.6f, 0.86f);
		}

		// Back rail runs the full width; the front is left open for the steps.
		Railing(timber, new Vector3(-(w + 1.6f) * 0.5f, y0, backZ - 0.8f), Vector3.Right, w + 1.6f, 0.86f);
		foreach (var s in new[] { -1f, 1f })
		{
			var x0 = s > 0f ? (w + 1.6f) * 0.5f - 2.3f : -(w + 1.6f) * 0.5f;
			Railing(timber, new Vector3(x0, y0, frontZ + 0.8f), Vector3.Right, 2.3f, 0.86f);
		}

		// ---- columns ------------------------------------------------------
		var colR = 0.19f;
		var colXs = new[] { -w * 0.5f, -w * 0.5f + w / 4f, w * 0.5f - w / 4f, w * 0.5f };
		foreach (var x in colXs)
		{
			foreach (var z in new[] { frontZ, backZ })
			{
				timber.Cylinder(new Vector3(x, y0, z), new Vector3(x, y0 + wallH, z), colR, colR * 0.94f, 14);
				// Stone base under each column.
				trim.Cylinder(new Vector3(x, y0 - 0.06f, z), new Vector3(x, y0 + 0.04f, z), colR * 1.35f, colR * 1.2f, 14);
			}
		}

		// Nageshi: horizontal ties at head height and just under the roof.
		foreach (var y in new[] { y0 + 1.95f, y0 + wallH - 0.16f })
		{
			timber.Box(new Vector3(0f, y, frontZ), new Vector3(w + colR * 2f, 0.20f, 0.16f), new Vector2(2f, 2f));
			timber.Box(new Vector3(0f, y, backZ), new Vector3(w + colR * 2f, 0.20f, 0.16f), new Vector2(2f, 2f));
			foreach (var s in new[] { -1f, 1f })
			{
				timber.Box(new Vector3(s * w * 0.5f, y, cz), new Vector3(0.16f, 0.20f, d), new Vector2(2f, 2f));
			}
		}

		// ---- walls --------------------------------------------------------
		// Side and back: white plaster between the columns.
		foreach (var s in new[] { -1f, 1f })
		{
			plaster.Box(new Vector3(s * (w * 0.5f - 0.02f), y0 + wallH * 0.5f, cz),
				new Vector3(0.12f, wallH, d - 0.1f), new Vector2(2f, 2f));
		}

		plaster.Box(new Vector3(0f, y0 + wallH * 0.5f, backZ + 0.02f), new Vector3(w - 0.1f, wallH, 0.12f), new Vector2(2f, 2f));

		// Front: lattice doors either side of an open central bay.
		var bay = w / 4f;
		foreach (var s in new[] { -1f, 1f })
		{
			LatticeDoor(timber, new Vector3(s * (w * 0.5f - bay * 0.5f), y0, frontZ - 0.04f), bay - 0.12f, wallH - 0.42f);
			// Transom above the doors.
			plaster.Box(new Vector3(s * (w * 0.5f - bay * 0.5f), y0 + wallH - 0.28f, frontZ - 0.02f),
				new Vector3(bay - 0.12f, 0.36f, 0.08f), new Vector2(3f, 3f));
		}

		// ---- interior ------------------------------------------------------
		// Dark boarded floor, ceiling and back wall — a lit room, never a void.
		interior.Quad(
			new Vector3(-w * 0.46f, y0 + 0.03f, backZ + 0.1f), new Vector3(w * 0.46f, y0 + 0.03f, backZ + 0.1f),
			new Vector3(w * 0.46f, y0 + 0.03f, frontZ - 0.1f), new Vector3(-w * 0.46f, y0 + 0.03f, frontZ - 0.1f));
		interior.Quad(
			new Vector3(-w * 0.46f, y0 + wallH - 0.08f, frontZ - 0.1f), new Vector3(w * 0.46f, y0 + wallH - 0.08f, frontZ - 0.1f),
			new Vector3(w * 0.46f, y0 + wallH - 0.08f, backZ + 0.1f), new Vector3(-w * 0.46f, y0 + wallH - 0.08f, backZ + 0.1f));
		// Back wall faces +Z toward the approach.
		interior.Quad(
			new Vector3(-w * 0.46f, y0 + 0.03f, backZ + 0.12f), new Vector3(w * 0.46f, y0 + 0.03f, backZ + 0.12f),
			new Vector3(w * 0.46f, y0 + wallH - 0.1f, backZ + 0.12f), new Vector3(-w * 0.46f, y0 + wallH - 0.1f, backZ + 0.12f));

		// Altar table and a mirror on a stand — what you actually see inside.
		timber.Box(new Vector3(0f, y0 + 0.42f, backZ + 0.75f), new Vector3(2.6f, 0.10f, 0.7f), new Vector2(2f, 2f));
		foreach (var s in new[] { -1f, 1f })
		{
			timber.Box(new Vector3(s * 1.15f, y0 + 0.20f, backZ + 0.75f), new Vector3(0.10f, 0.44f, 0.6f), new Vector2(3f, 3f));
		}

		trim.Cylinder(new Vector3(0f, y0 + 0.48f, backZ + 0.7f), new Vector3(0f, y0 + 0.50f, backZ + 0.7f), 0.26f, 0.26f, 18);
		trim.Box(new Vector3(0f, y0 + 0.75f, backZ + 0.62f), new Vector3(0.06f, 0.5f, 0.06f));

		// ---- roof ----------------------------------------------------------
		var eaveY = y0 + wallH + 0.10f;
		// Bracket-ish beam ring under the eaves.
		timber.Box(new Vector3(0f, eaveY - 0.02f, cz), new Vector3(w + 0.9f, 0.22f, d + 0.9f), new Vector2(2f, 2f));
		// Rafter tails, visible from below — the detail that reads as "temple".
		var rafters = 22;
		for (var i = 0; i < rafters; i++)
		{
			var x = Mathf.Lerp(-(w + 1.9f) * 0.5f, (w + 1.9f) * 0.5f, (i + 0.5f) / rafters);
			foreach (var s in new[] { -1f, 1f })
			{
				timber.Box(new Vector3(x, eaveY + 0.10f, cz + s * (d * 0.5f + 0.75f)),
					new Vector3(0.075f, 0.10f, 1.5f), new Vector2(3f, 3f));
			}
		}

		roofKit.SoriRoof(new Vector3(0f, eaveY + 0.16f, cz), new Vector2(w + 0.4f, d + 0.4f),
			2.35f, 1.55f, 0.20f, sori: 0.75f, cornerLift: 0.42f, alongX: true);

		// Chidori-hafu: the small decorative gable over the entrance bay.
		var dormer = new MeshKit();
		dormer.SoriRoof(new Vector3(0f, eaveY + 0.95f, cz + d * 0.30f), new Vector2(2.9f, 1.9f),
			0.95f, 0.45f, 0.14f, sori: 0.85f, cornerLift: 0.22f, alongX: false);
		roofKit.Append(dormer);

		// Ridge cap and finials.
		trim.Box(new Vector3(0f, eaveY + 0.16f + 2.35f + 0.10f, cz), new Vector3(w + 2.6f, 0.26f, 0.52f), new Vector2(2f, 2f));
		foreach (var s in new[] { -1f, 1f })
		{
			// Onigawara — the blunt ornament capping each ridge end.
			trim.Box(new Vector3(s * (w * 0.5f + 1.3f), eaveY + 2.72f, cz), new Vector3(0.22f, 0.62f, 0.55f), new Vector2(3f, 3f));
		}

		// ---- commit --------------------------------------------------------
		AddMesh(root, timber, MaterialLibrary.Vermilion(rng.Range(0f, 100f), platformY), "HaidenTimber");
		AddMesh(root, plaster, MaterialLibrary.Facade(MaterialLibrary.Wall.Plaster,
			new Color(0.88f, 0.86f, 0.80f), new Color(0.76f, 0.74f, 0.68f), rng.Range(0f, 100f), platformY), "HaidenWalls");
		AddMesh(root, deck, MaterialLibrary.AgedTimber(rng.Range(0f, 100f), platformY), "HaidenDeck");
		AddMesh(root, interior, MaterialLibrary.Wood(new Color(0.26f, 0.17f, 0.11f)), "HaidenInterior");
		AddMesh(root, roofKit, MaterialLibrary.KawaraRoof(alongX: true), "HaidenRoof");
		AddMesh(root, trim, MaterialLibrary.CopperPatina(), "HaidenTrim");

		// ---- fittings -------------------------------------------------------
		PropKit.Shimenawa(root, new Vector3(0f, y0 + wallH - 0.30f, frontZ + 0.15f), w * 0.46f);
		SuzuBell(root, new Vector3(0f, y0 + wallH - 0.45f, frontZ + 0.30f));
		PropKit.OfferingBox(root, new Vector3(0f, platformY + 0.02f, frontZ + 2.35f));

		for (var i = 0; i < 4; i++)
		{
			var x = Mathf.Lerp(-w * 0.5f + 0.7f, w * 0.5f - 0.7f, i / 3f);
			PropKit.HangingLantern(root, new Vector3(x, y0 + wallH - 0.12f, frontZ + 0.42f), 0.30f);
		}

		// Warm interior light so the hall reads as occupied at every hour.
		var lamp = new OmniLight3D
		{
			Name = "HaidenLamp",
			Position = new Vector3(0f, y0 + wallH - 0.55f, cz),
			LightColor = new Color(1.0f, 0.87f, 0.63f),
			LightEnergy = 2.1f,
			OmniRange = 9f,
			ShadowEnabled = false
		};
		lamp.SetMeta("base_energy", 2.1f);
		root.AddChild(lamp);
		TimeOfDay.RegisterStreetLight(lamp);

		var inspect = new InspectInteractable
		{
			Name = "HaidenInspect",
			Position = new Vector3(0f, platformY + 1.2f, frontZ + 2.4f),
			Title = "Haiden",
			Description = "Ring the bell, drop a coin, two bows, two claps, one bow. The rope is worn pale where a thousand hands have pulled it."
		};
		inspect.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(3f, 2.2f, 1.4f) } });
		root.AddChild(inspect);

		StreetKit.AddBoxColliders(root, new[]
		{
			(new Vector3(0f, y0 + wallH * 0.5f, cz - 0.4f), new Vector3(w, wallH, d - 0.6f)),
			(new Vector3(0f, platformY + floorH * 0.5f, cz), new Vector3(w + 1.6f, floorH, d + 1.6f))
		}, "HaidenCollision", SurfaceType.Wood);
	}

	// ---------------------------------------------------------------- honden

	/// <summary>本殿 — raised, closed, fenced off. Chigi and katsuogi on the ridge.</summary>
	private static void BuildHonden(Node3D root, Rng rng, float platformY)
	{
		const float w = 4.4f;
		const float d = 3.8f;
		const float wallH = 2.5f;
		const float stilt = 1.25f;
		var cz = -31.2f;
		var y0 = platformY + stilt;

		var timber = new MeshKit();
		var deck = new MeshKit();
		var roofKit = new MeshKit();
		var trim = new MeshKit();

		// Stilts holding the floor clear of the ground.
		for (var i = 0; i < 3; i++)
		{
			for (var j = 0; j < 3; j++)
			{
				var x = Mathf.Lerp(-w * 0.5f + 0.3f, w * 0.5f - 0.3f, i / 2f);
				var z = cz + Mathf.Lerp(-d * 0.5f + 0.3f, d * 0.5f - 0.3f, j / 2f);
				timber.Cylinder(new Vector3(x, platformY, z), new Vector3(x, y0, z), 0.15f, 0.14f, 10);
			}
		}

		deck.Box(new Vector3(0f, y0 + 0.09f, cz), new Vector3(w + 0.9f, 0.18f, d + 0.9f), new Vector2(2f, 2f));
		timber.Box(new Vector3(0f, y0 + 0.18f + wallH * 0.5f, cz), new Vector3(w, wallH, d), new Vector2(2f, 2f), BoxFace.Bottom);

		// Veranda railing and the short flight of steps up to the closed door.
		Railing(timber, new Vector3(-(w + 0.9f) * 0.5f, y0 + 0.18f, cz), Vector3.Right, w + 0.9f, 0.62f);
		for (var i = 0; i < 5; i++)
		{
			deck.Box(new Vector3(0f, platformY + 0.13f + i * 0.26f, cz + d * 0.5f + 1.15f - i * 0.24f),
				new Vector3(1.5f, 0.13f, 0.26f), new Vector2(3f, 3f));
		}

		// Roof: nagare-zukuri — the front slope runs on much further than the back.
		var eaveY = y0 + 0.18f + wallH;
		roofKit.SoriRoof(new Vector3(0f, eaveY + 0.10f, cz + 0.55f), new Vector2(w + 0.6f, d + 2.4f),
			1.75f, 0.95f, 0.16f, sori: 0.7f, cornerLift: 0.3f, alongX: true);

		var ridgeY = eaveY + 0.10f + 1.75f;
		// Katsuogi: short logs laid across the ridge.
		for (var i = 0; i < 5; i++)
		{
			var x = Mathf.Lerp(-w * 0.36f, w * 0.36f, i / 4f);
			trim.Cylinder(new Vector3(x, ridgeY + 0.14f, cz + 0.55f - 0.42f), new Vector3(x, ridgeY + 0.14f, cz + 0.55f + 0.42f), 0.10f, 0.10f, 10);
		}

		// Chigi: the crossed finials at each end of the ridge.
		foreach (var s in new[] { -1f, 1f })
		{
			foreach (var t in new[] { -1f, 1f })
			{
				var baseP = new Vector3(s * (w * 0.5f + 0.30f), ridgeY - 0.35f, cz + 0.55f + t * 0.45f);
				var tip = baseP + new Vector3(s * 0.30f, 1.25f, -t * 0.55f);
				trim.Cylinder(baseP, tip, 0.075f, 0.055f, 8);
			}
		}

		trim.Box(new Vector3(0f, ridgeY + 0.04f, cz + 0.55f), new Vector3(w + 1.0f, 0.16f, 0.34f), new Vector2(2f, 2f));

		AddMesh(root, timber, MaterialLibrary.Vermilion(rng.Range(0f, 100f), platformY), "HondenBody");
		AddMesh(root, deck, MaterialLibrary.AgedTimber(rng.Range(0f, 100f), platformY), "HondenDeck");
		AddMesh(root, roofKit, MaterialLibrary.KawaraRoof(alongX: true), "HondenRoof");
		AddMesh(root, trim, MaterialLibrary.CopperPatina(), "HondenTrim");

		// Sacred enclosure: you can walk around it but not up to it.
		Tamagaki(root, new Vector3(-4.4f, platformY, cz), 7.5f, alongZ: true);
		Tamagaki(root, new Vector3(4.4f, platformY, cz), 7.5f, alongZ: true);
		Tamagaki(root, new Vector3(0f, platformY, cz - 3.9f), 8.8f, alongZ: false);

		StreetKit.AddBoxColliders(root, new[]
		{
			(new Vector3(0f, y0 + wallH * 0.5f, cz), new Vector3(w + 0.9f, wallH + stilt, d + 0.9f))
		}, "HondenCollision");
	}

	// ------------------------------------------------------------ furniture

	private static void BuildPrecinctFurniture(Node3D root, Rng rng, float platformY)
	{
		// Lanterns flanking the hall, up on the platform.
		PropKit.StoneLantern(root, new Vector3(-5.8f, platformY, -19.6f), 20f);
		PropKit.StoneLantern(root, new Vector3(5.8f, platformY, -19.6f), 200f);

		// A pair of benches at the edge of the yard, facing back down the steps.
		PropKit.Bench(root, new Vector3(-7.6f, platformY, -24.5f), 90f);
		PropKit.Bench(root, new Vector3(7.6f, platformY, -24.5f), -90f);

		// Notice board with the festival dates.
		PropKit.NoticeBoard(root, new Vector3(-6.4f, 0f, -1.5f), 108f, rng.NextRaw());
	}

	/// <summary>おみくじ — the fortune-slip stand, a drawer cabinet under a small roof.</summary>
	private static Node3D OmikujiStand(Node3D parent, Vector3 position, float yawDegrees)
	{
		var root = new Node3D
		{
			Name = "Omikuji",
			Position = position,
			RotationDegrees = new Vector3(0f, yawDegrees, 0f)
		};
		parent.AddChild(root);

		var body = new MeshKit();
		var roof = new MeshKit();
		body.Box(new Vector3(0f, 0.55f, 0f), new Vector3(1.25f, 1.10f, 0.62f), new Vector2(2f, 2f), BoxFace.Bottom);

		// A grid of little drawers on the front face.
		for (var i = 0; i < 4; i++)
		{
			for (var j = 0; j < 3; j++)
			{
				var x = Mathf.Lerp(-0.44f, 0.44f, i / 3f);
				var y = 0.24f + j * 0.28f;
				body.Box(new Vector3(x, y, -0.32f), new Vector3(0.24f, 0.22f, 0.03f), new Vector2(4f, 4f));
				body.Cylinder(new Vector3(x, y, -0.34f), new Vector3(x, y, -0.37f), 0.016f, 0.016f, 6);
			}
		}

		// Hexagonal shaker tube standing on top.
		body.Cylinder(new Vector3(0.4f, 1.10f, 0f), new Vector3(0.4f, 1.52f, 0f), 0.075f, 0.070f, 6);
		roof.SoriRoof(new Vector3(0f, 1.62f, 0f), new Vector2(1.5f, 0.9f), 0.34f, 0.30f, 0.06f, sori: 0.6f, cornerLift: 0.12f);
		foreach (var s in new[] { -1f, 1f })
		{
			body.Cylinder(new Vector3(s * 0.55f, 1.10f, 0f), new Vector3(s * 0.55f, 1.62f, 0f), 0.045f, 0.045f, 8);
		}

		root.AddChild(new MeshInstance3D
		{
			Name = "Body",
			Mesh = body.Build(),
			MaterialOverride = MaterialLibrary.Wood(new Color(0.30f, 0.19f, 0.12f))
		});
		root.AddChild(new MeshInstance3D
		{
			Name = "Roof",
			Mesh = roof.Build(),
			MaterialOverride = MaterialLibrary.KawaraRoof()
		});

		var inspect = new InspectInteractable
		{
			Name = "OmikujiInspect",
			Position = new Vector3(0f, 0.9f, -0.4f),
			Title = "Omikuji",
			Description = "A hundred yen, shake the tin, read your luck. If it is bad you tie it to the rack and leave it behind."
		};
		inspect.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.3f, 1.2f, 0.8f) } });
		root.AddChild(inspect);
		return root;
	}

	/// <summary>手水舎 — the roofed purification basin.</summary>
	private static Node3D ChozuyaPavilion(Node3D parent, Vector3 position, float yawDegrees)
	{
		var root = new Node3D
		{
			Name = "ChozuyaPavilion",
			Position = position,
			RotationDegrees = new Vector3(0f, yawDegrees, 0f)
		};
		parent.AddChild(root);

		PropKit.Chozuya(root, Vector3.Zero, 0f);

		var posts = new MeshKit();
		var roof = new MeshKit();
		foreach (var (sx, sz) in new[] { (-1f, -1f), (1f, -1f), (-1f, 1f), (1f, 1f) })
		{
			posts.Cylinder(new Vector3(sx * 1.25f, 0f, sz * 1.0f), new Vector3(sx * 1.25f, 2.35f, sz * 1.0f), 0.10f, 0.09f, 10);
			posts.Box(new Vector3(sx * 1.25f, 0.05f, sz * 1.0f), new Vector3(0.28f, 0.10f, 0.28f), new Vector2(3f, 3f));
		}

		posts.Box(new Vector3(0f, 2.30f, 0f), new Vector3(2.7f, 0.14f, 2.2f), new Vector2(2f, 2f));
		roof.SoriRoof(new Vector3(0f, 2.42f, 0f), new Vector2(2.9f, 2.4f), 0.85f, 0.60f, 0.12f, sori: 0.7f, cornerLift: 0.24f);

		root.AddChild(new MeshInstance3D
		{
			Name = "Posts",
			Mesh = posts.Build(),
			MaterialOverride = MaterialLibrary.AgedTimber(position.Z, position.Y)
		});
		root.AddChild(new MeshInstance3D
		{
			Name = "Roof",
			Mesh = roof.Build(),
			MaterialOverride = MaterialLibrary.KawaraRoof()
		});
		return root;
	}

	/// <summary>鈴 — the big hollow bell and its striped pull rope.</summary>
	private static Node3D SuzuBell(Node3D parent, Vector3 position)
	{
		var root = new Node3D { Name = "SuzuBell", Position = position };
		parent.AddChild(root);

		var bell = new MeshKit();
		bell.Ellipsoid(Vector3.Zero, new Vector3(0.30f, 0.26f, 0.30f), 16, 10);
		bell.Cylinder(new Vector3(0f, -0.20f, 0f), new Vector3(0f, -0.26f, 0f), 0.20f, 0.16f, 16);
		bell.Cylinder(new Vector3(0f, 0.24f, 0f), new Vector3(0f, 0.46f, 0f), 0.035f, 0.035f, 8);
		// Raised bands around the body.
		foreach (var y in new[] { 0.06f, -0.06f })
		{
			bell.Cylinder(new Vector3(0f, y, 0f), new Vector3(0f, y + 0.025f, 0f), 0.305f, 0.305f, 16, capStart: false, capEnd: false);
		}

		root.AddChild(new MeshInstance3D
		{
			Name = "Bell",
			Mesh = bell.Build(),
			MaterialOverride = MaterialLibrary.Metal(new Color(0.42f, 0.36f, 0.20f), 0.45f)
		});

		// Rope: a thick plait, red and white, hanging to chest height.
		var rope = new MeshKit();
		var pts = new List<Vector3>();
		var radii = new List<float>();
		const int seg = 12;
		for (var i = 0; i <= seg; i++)
		{
			var t = i / (float)seg;
			pts.Add(new Vector3(Mathf.Sin(t * 2.1f) * 0.03f, -0.22f - t * 1.55f, Mathf.Cos(t * 1.7f) * 0.02f));
			radii.Add(Mathf.Lerp(0.075f, 0.055f, t));
		}

		rope.Tube(pts, radii, 9);
		// Tassel at the bottom.
		rope.Cylinder(pts[^1], pts[^1] + new Vector3(0f, -0.28f, 0f), 0.09f, 0.02f, 10);

		root.AddChild(new MeshInstance3D
		{
			Name = "Rope",
			Mesh = rope.Build(),
			MaterialOverride = MaterialLibrary.Solid(new Color(0.80f, 0.74f, 0.66f), 0.95f)
		});
		return root;
	}

	// -------------------------------------------------------------- komainu

	/// <summary>
	/// 狛犬 — the guardian lion-dog. Built from stacked ellipsoids because a seated
	/// stone animal is mostly a set of round masses; the mane and the open or shut
	/// mouth are what make the pair read as a pair.
	/// </summary>
	public static Node3D Komainu(Node3D parent, Vector3 position, float yawDegrees, bool mouthOpen)
	{
		var root = new Node3D
		{
			Name = mouthOpen ? "KomainuAgyo" : "KomainuUngyo",
			Position = position,
			RotationDegrees = new Vector3(0f, yawDegrees, 0f)
		};
		parent.AddChild(root);

		var rng = new Rng(Rng.SeedFrom(position, mouthOpen ? 11 : 12));
		var k = new MeshKit();

		// Pedestal — a tapered plinth with a capping slab.
		k.Box(new Vector3(0f, 0.10f, 0f), new Vector3(1.15f, 0.20f, 1.05f), new Vector2(1.5f, 1.5f), BoxFace.Bottom);
		k.Box(new Vector3(0f, 0.62f, 0f), new Vector3(0.92f, 0.86f, 0.86f), new Vector2(1.5f, 1.5f), BoxFace.Bottom);
		k.Box(new Vector3(0f, 1.10f, 0f), new Vector3(1.10f, 0.14f, 1.00f), new Vector2(1.5f, 1.5f));

		var y = 1.17f;

		// Haunches and body: seated, chest up, weight back.
		k.Ellipsoid(new Vector3(0f, y + 0.30f, -0.22f), new Vector3(0.34f, 0.32f, 0.36f), 14, 9);
		k.Ellipsoid(new Vector3(0f, y + 0.52f, 0.05f), new Vector3(0.30f, 0.34f, 0.30f), 14, 9);
		// Rear thighs.
		foreach (var s in new[] { -1f, 1f })
		{
			k.Ellipsoid(new Vector3(s * 0.24f, y + 0.22f, -0.20f), new Vector3(0.16f, 0.20f, 0.26f), 12, 8);
			// Front legs, straight down to spread paws.
			k.Limb(new Vector3(s * 0.17f, y + 0.62f, 0.20f), new Vector3(s * 0.19f, y + 0.06f, 0.30f), 0.085f, 0.065f, 9);
			k.Ellipsoid(new Vector3(s * 0.19f, y + 0.05f, 0.36f), new Vector3(0.10f, 0.055f, 0.13f), 10, 6);
			// Rear paws tucked under.
			k.Ellipsoid(new Vector3(s * 0.25f, y + 0.05f, -0.30f), new Vector3(0.10f, 0.055f, 0.12f), 10, 6);
		}

		// Neck and head.
		var headP = new Vector3(0f, y + 0.90f, 0.16f);
		k.Limb(new Vector3(0f, y + 0.66f, 0.06f), headP, 0.13f, 0.16f, 10);
		k.Ellipsoid(headP, new Vector3(0.19f, 0.18f, 0.20f), 14, 9);
		// Muzzle.
		k.Ellipsoid(headP + new Vector3(0f, -0.045f, 0.16f), new Vector3(0.11f, 0.085f, 0.12f), 12, 8);
		k.Sphere(headP + new Vector3(0f, -0.02f, 0.27f), 0.035f, 8, 5);

		if (mouthOpen)
		{
			// 阿 — jaw dropped, a dark void inside.
			k.Ellipsoid(headP + new Vector3(0f, -0.115f, 0.16f), new Vector3(0.085f, 0.05f, 0.10f), 10, 6);
			k.Ellipsoid(headP + new Vector3(0f, -0.075f, 0.19f), new Vector3(0.06f, 0.035f, 0.07f), 8, 5);
		}

		// Eyes, brows, ears.
		foreach (var s in new[] { -1f, 1f })
		{
			k.Sphere(headP + new Vector3(s * 0.095f, 0.045f, 0.145f), 0.045f, 8, 5);
			k.Ellipsoid(headP + new Vector3(s * 0.10f, 0.105f, 0.10f), new Vector3(0.06f, 0.028f, 0.05f), 8, 5);
			k.Ellipsoid(headP + new Vector3(s * 0.155f, 0.10f, -0.02f), new Vector3(0.045f, 0.075f, 0.055f), 8, 6);
		}

		// Mane: a ring of curls around the neck plus a crest over the skull.
		for (var i = 0; i < 11; i++)
		{
			var a = i / 11f * Mathf.Tau;
			var p = headP + new Vector3(Mathf.Cos(a) * 0.20f, -0.12f + Mathf.Sin(a) * 0.10f, -0.10f + Mathf.Abs(Mathf.Sin(a)) * 0.04f);
			k.Ellipsoid(p, Vector3.One * rng.Range(0.055f, 0.085f), 8, 5);
		}

		for (var i = 0; i < 5; i++)
		{
			var t = i / 4f;
			k.Ellipsoid(headP + new Vector3(rng.Jitter(0.06f), 0.15f - t * 0.10f, -0.08f - t * 0.22f),
				Vector3.One * rng.Range(0.055f, 0.08f), 8, 5);
		}

		// Tail: a flame of curls sweeping up behind.
		for (var i = 0; i < 7; i++)
		{
			var t = i / 6f;
			var p = new Vector3(rng.Jitter(0.05f), y + 0.40f + t * 0.60f, -0.42f - Mathf.Sin(t * 2.2f) * 0.12f);
			k.Ellipsoid(p, new Vector3(0.10f, 0.10f, 0.075f) * Mathf.Lerp(1.1f, 0.55f, t), 9, 6);
		}

		root.AddChild(new MeshInstance3D
		{
			Name = "Statue",
			Mesh = k.Build(),
			MaterialOverride = MaterialLibrary.Stone(position.X * 3f, position.Y),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.On
		});

		var inspect = new InspectInteractable
		{
			Name = "KomainuInspect",
			Position = new Vector3(0f, 1.2f, 0f),
			Title = mouthOpen ? "Komainu (a)" : "Komainu (un)",
			Description = mouthOpen
				? "Mouth open on the first sound. Moss has taken the north side of the plinth; someone still wipes the face clean."
				: "Mouth shut on the last sound. Between the two of them they say everything there is to say."
		};
		inspect.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.0f, 2.2f, 1.1f) } });
		root.AddChild(inspect);
		return root;
	}

	// -------------------------------------------------------------- helpers

	private static void Railing(MeshKit k, Vector3 start, Vector3 dir, float length, float height)
	{
		if (length < 0.2f)
		{
			return;
		}

		var end = start + dir * length;
		k.Box((start + end) * 0.5f + Vector3.Up * height, Abs(end - start) + new Vector3(0.09f, 0.09f, 0.09f), new Vector2(2f, 2f));
		var posts = Mathf.Max(3, Mathf.RoundToInt(length / 0.55f));
		for (var i = 0; i < posts; i++)
		{
			var p = start.Lerp(end, i / (float)(posts - 1));
			k.Box(p + Vector3.Up * height * 0.5f, new Vector3(0.055f, height, 0.055f));
		}

		k.Box((start + end) * 0.5f + Vector3.Up * height * 0.45f, Abs(end - start) + new Vector3(0.05f, 0.05f, 0.05f), new Vector2(2f, 2f));

		static Vector3 Abs(Vector3 v) => new(Mathf.Abs(v.X), Mathf.Abs(v.Y), Mathf.Abs(v.Z));
	}

	/// <summary>格子戸 — a timber lattice door leaf, front facing +Z.</summary>
	private static void LatticeDoor(MeshKit k, Vector3 origin, float width, float height)
	{
		k.Box(origin + new Vector3(0f, height * 0.5f, 0f), new Vector3(width, height, 0.10f), new Vector2(2f, 2f));
		var bars = Mathf.Max(5, Mathf.RoundToInt(width / 0.14f));
		for (var i = 0; i < bars; i++)
		{
			var x = Mathf.Lerp(-width * 0.5f + 0.05f, width * 0.5f - 0.05f, i / (float)(bars - 1));
			k.Box(origin + new Vector3(x, height * 0.5f, 0.06f), new Vector3(0.032f, height - 0.08f, 0.045f), new Vector2(4f, 4f));
		}

		for (var i = 1; i <= 3; i++)
		{
			k.Box(origin + new Vector3(0f, height * i / 4f, 0.055f), new Vector3(width - 0.06f, 0.05f, 0.04f), new Vector2(3f, 3f));
		}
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
			CastShadow = GeometryInstance3D.ShadowCastingSetting.On
		});
	}
}
