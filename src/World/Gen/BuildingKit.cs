using System.Collections.Generic;
using Godot;
using SmolProject.Audio;
using SmolProject.Interaction;

namespace SmolProject.World.Gen;

/// <summary>
/// Building generation. Each type is assembled from separate meshes per material —
/// wall shell, roof, trim, windows, signage — because a Japanese street reads
/// through its layering: tile roof over plaster over a timber shopfront, with the
/// pipes, meters, aircon and signs stuck on afterwards.
/// </summary>
public static class BuildingKit
{
	private const float FloorHeight = 2.85f;
	private const float GroundFloorHeight = 3.15f;

	// Muted, slightly desaturated palettes — saturated boxes were what made the
	// original blockout read as a toy.
	private static readonly Color[] PlasterTones =
	{
		new(0.78f, 0.75f, 0.69f), new(0.72f, 0.70f, 0.66f), new(0.82f, 0.79f, 0.72f),
		new(0.66f, 0.65f, 0.63f), new(0.75f, 0.71f, 0.63f), new(0.70f, 0.67f, 0.62f)
	};

	private static readonly Color[] WoodTones =
	{
		new(0.26f, 0.17f, 0.11f), new(0.32f, 0.21f, 0.14f), new(0.21f, 0.15f, 0.11f),
		new(0.38f, 0.27f, 0.18f)
	};

	private static readonly Color[] SignTones =
	{
		new(0.62f, 0.16f, 0.14f), new(0.13f, 0.28f, 0.44f), new(0.16f, 0.34f, 0.24f),
		new(0.42f, 0.32f, 0.14f), new(0.30f, 0.16f, 0.30f)
	};

	// ------------------------------------------------------------------ machiya

	/// <summary>
	/// A 町家-style townhouse/shop: narrow frontage, deep plan, tiled roof with a
	/// generous eave, timber ground floor, plaster above.
	/// </summary>
	public static Node3D Machiya(Node3D parent, Vector3 origin, float yawDegrees, float width, float depth,
		int floors, ulong seed, bool shopfront = false)
	{
		var rng = new Rng(seed);
		var root = new Node3D
		{
			Name = "Machiya",
			Position = origin,
			RotationDegrees = new Vector3(0f, yawDegrees, 0f)
		};
		parent.AddChild(root);

		var height = GroundFloorHeight + (floors - 1) * FloorHeight;
		var hw = width * 0.5f;
		var hd = depth * 0.5f;
		// Front face is at -Z (the street side after the yaw is applied).
		var frontZ = -hd;

		var wall = new MeshKit();
		var timber = new MeshKit();
		var roofKit = new MeshKit();
		var windows = new MeshKit();
		var glass = new MeshKit();

		var plaster = rng.Pick(PlasterTones);
		var woodColor = rng.Pick(WoodTones);

		// ---- shell ---------------------------------------------------------
		// Side and back walls are plain; the front is punched for openings.
		wall.Quad(new Vector3(hw, 0f, -hd), new Vector3(hw, 0f, hd), new Vector3(hw, height, hd), new Vector3(hw, height, -hd));
		wall.Quad(new Vector3(-hw, 0f, hd), new Vector3(-hw, 0f, -hd), new Vector3(-hw, height, -hd), new Vector3(-hw, height, hd));
		wall.Quad(new Vector3(hw, 0f, hd), new Vector3(-hw, 0f, hd), new Vector3(-hw, height, hd), new Vector3(hw, height, hd));

		// Front wall built floor by floor with openings.
		var groundOpening = shopfront
			? new Rect2(width * 0.07f, 0.28f, width * 0.86f, GroundFloorHeight - 0.75f)
			: new Rect2(width * 0.30f, 0.0f, width * 0.34f, 2.05f);

		wall.WallWithOpening(new Vector3(-hw, 0f, frontZ), Vector3.Right, Vector3.Up, width, GroundFloorHeight, groundOpening);

		for (var f = 1; f < floors; f++)
		{
			var y = GroundFloorHeight + (f - 1) * FloorHeight;
			var winW = Mathf.Min(width * 0.62f, 2.4f);
			var winH = 1.30f;
			var open = new Rect2((width - winW) * 0.5f, 0.72f, winW, winH);
			var kit = new MeshKit();
			kit.WallWithOpening(Vector3.Zero, Vector3.Right, Vector3.Up, width, FloorHeight, open);
			wall.Append(kit, new Transform3D(Basis.Identity, new Vector3(-hw, y, frontZ)));

			// The pane itself, inset into the reveal.
			AddWindowPane(windows, rng,
				new Vector3(-hw + open.Position.X, y + open.Position.Y, frontZ + 0.09f),
				open.Size.X, open.Size.Y, 2, 2);

			// Reveal: a shallow box frame so the opening has thickness.
			Reveal(timber, new Vector3(-hw + open.Position.X, y + open.Position.Y, frontZ), open.Size, 0.10f);

			// Balcony rail on some upper floors.
			if (rng.Chance(0.55f))
			{
				BalconyRail(timber, new Vector3(0f, y + 0.10f, frontZ - 0.42f), Mathf.Min(width * 0.86f, winW + 1.1f), 0.42f, 0.92f);
			}
		}

		// ---- ground floor: shopfront or lattice + door ----------------------
		if (shopfront)
		{
			var g = groundOpening;
			// Big single glazed shopfront with a timber frame.
			AddShopfrontPane(glass, rng,
				new Vector3(-hw + g.Position.X, g.Position.Y, frontZ + 0.06f), g.Size.X, g.Size.Y);
			Reveal(timber, new Vector3(-hw + g.Position.X, g.Position.Y, frontZ), g.Size, 0.14f);
			// Stall board / plinth under the glass.
			timber.Box(new Vector3(0f, 0.14f, frontZ - 0.06f), new Vector3(width * 0.96f, 0.28f, 0.16f), new Vector2(3f, 3f));
		}
		else
		{
			// Timber lattice (格子) either side of the entrance.
			var doorX = -hw + groundOpening.Position.X;
			Lattice(timber, new Vector3(-hw + 0.12f, 0.35f, frontZ - 0.03f), doorX - (-hw + 0.12f) - 0.12f, GroundFloorHeight - 0.9f, 9);
			var rightStart = doorX + groundOpening.Size.X + 0.12f;
			Lattice(timber, new Vector3(rightStart, 0.35f, frontZ - 0.03f), hw - 0.12f - rightStart, GroundFloorHeight - 0.9f, 9);
			// Sliding entrance door in the opening.
			AddSlidingDoor(root, glass, timber, new Vector3(doorX, 0f, frontZ + 0.02f), groundOpening.Size.X, groundOpening.Size.Y, rng);
		}

		// ---- eave + roof ----------------------------------------------------
		var eaveY = height;
		var overhang = rng.Range(0.55f, 0.85f);
		// Exposed rafter ends and a fascia board under the tiles.
		timber.Box(new Vector3(0f, eaveY + 0.06f, frontZ - overhang + 0.05f), new Vector3(width + overhang * 2f, 0.12f, 0.10f), new Vector2(3f, 3f));
		var rafters = Mathf.Max(3, Mathf.RoundToInt(width / 0.45f));
		for (var i = 0; i < rafters; i++)
		{
			var x = Mathf.Lerp(-hw - overhang * 0.6f, hw + overhang * 0.6f, (i + 0.5f) / rafters);
			timber.Box(new Vector3(x, eaveY + 0.10f, frontZ - overhang * 0.5f), new Vector3(0.07f, 0.09f, overhang), new Vector2(3f, 3f));
		}

		var rise = depth * 0.24f;
		roofKit.GableRoof(new Vector3(0f, eaveY + 0.16f, 0f), new Vector2(width, depth), rise, overhang, 0.10f, alongX: true);

		// Ridge tile capping, running along the street frontage.
		timber.Box(new Vector3(0f, eaveY + 0.16f + rise + 0.05f, 0f), new Vector3(width + overhang * 2f, 0.14f, 0.34f), new Vector2(4f, 4f));

		// ---- attachments ----------------------------------------------------
		var trim = new MeshKit();
		Drainpipe(trim, new Vector3(hw - 0.14f, 0f, frontZ + 0.10f), height + 0.2f, 0.045f);
		if (rng.Chance(0.6f))
		{
			Drainpipe(trim, new Vector3(-hw + 0.14f, 0f, frontZ + 0.10f), height + 0.2f, 0.04f);
		}

		MeterBox(trim, new Vector3(hw - 0.55f, 1.35f, frontZ - 0.06f));

		// ---- commit meshes ---------------------------------------------------
		AddMesh(root, wall, MaterialLibrary.Facade(
			floors > 1 ? MaterialLibrary.Wall.Plaster : MaterialLibrary.Wall.WoodSiding,
			plaster, plaster.Darkened(0.18f), rng.Range(0f, 100f), origin.Y), "Walls");
		AddMesh(root, timber, MaterialLibrary.Wood(woodColor), "Timber");
		AddMesh(root, roofKit, MaterialLibrary.KawaraRoof(alongX: true), "Roof");
		AddMesh(root, windows, MaterialLibrary.Window(), "Windows");
		AddMesh(root, glass, MaterialLibrary.Shopfront(), "Shopfront");
		AddMesh(root, trim, MaterialLibrary.PaintedMetal(new Color(0.30f, 0.30f, 0.29f), 0.6f), "Trim");

		// ---- signage & cloth --------------------------------------------------
		if (shopfront || rng.Chance(0.5f))
		{
			var signColor = rng.Pick(SignTones);
			// Horizontal fascia sign over the shopfront.
			PropKit.SignBoard(root, new Vector3(0f, GroundFloorHeight - 0.30f, frontZ - 0.16f), 0f,
				width * 0.88f, 0.72f, signColor, rng.Range(0f, 100f), vertical: false, rows: 5);

			// Vertical projecting sign (袖看板) on one side.
			if (shopfront || rng.Chance(0.7f))
			{
				var sx = rng.Chance(0.5f) ? hw - 0.25f : -hw + 0.25f;
				PropKit.ProjectingSign(root, new Vector3(sx, GroundFloorHeight + 0.35f, frontZ - 0.10f),
					0.52f, rng.Range(1.7f, 2.5f), rng.Pick(SignTones), rng.Range(0f, 100f));
			}

			// Noren across the entrance.
			PropKit.Noren(root, new Vector3(0f, GroundFloorHeight - 0.72f, frontZ - 0.22f), 0f,
				Mathf.Min(width * 0.75f, 2.4f), 0.72f, rng.Pick(SignTones).Darkened(0.25f), rng.Range(0f, 100f));
		}

		if (shopfront)
		{
			// Fabric awning + a couple of crates so the frontage reads as open trade.
			ShopAwning(root, timber, new Vector3(0f, GroundFloorHeight - 0.05f, frontZ), width * 0.92f, 1.15f, rng);
			if (rng.Chance(0.85f))
			{
				PropKit.CrateStack(root, new Vector3(-hw * 0.55f, 0f, frontZ - 0.55f), rng.Range(-15f, 15f), rng.NextRaw());
			}

			if (rng.Chance(0.55f))
			{
				PropKit.PlanterBox(root, new Vector3(hw * 0.55f, 0f, frontZ - 0.45f), rng.NextRaw());
			}
		}

		if (rng.Chance(0.45f))
		{
			PropKit.AirConUnit(root, new Vector3(rng.Chance(0.5f) ? hw + 0.02f : -hw - 0.02f,
				GroundFloorHeight + 0.6f, rng.Range(-hd * 0.4f, hd * 0.4f)), rng.Chance(0.5f) ? 90f : -90f);
		}

		StreetKit.AddBoxColliders(root, new[]
		{
			(new Vector3(0f, height * 0.5f, 0f), new Vector3(width, height, depth))
		}, "Shell");

		return root;
	}

	// ---------------------------------------------------------------- apartment

	/// <summary>
	/// A small concrete apartment block with the external access walkway,
	/// railing, meter cupboards, aircon and roof water tank that make it read
	/// unmistakably as Japanese housing.
	/// </summary>
	public static Node3D Apartment(Node3D parent, Vector3 origin, float yawDegrees, float width, float depth,
		int floors, ulong seed)
	{
		var rng = new Rng(seed);
		var root = new Node3D
		{
			Name = "Apartment",
			Position = origin,
			RotationDegrees = new Vector3(0f, yawDegrees, 0f)
		};
		parent.AddChild(root);

		var height = floors * FloorHeight;
		var hw = width * 0.5f;
		var hd = depth * 0.5f;
		var frontZ = -hd;

		var wall = new MeshKit();
		var trim = new MeshKit();
		var windows = new MeshKit();
		var rail = new MeshKit();

		var tone = rng.Pick(PlasterTones);
		var useTile = rng.Chance(0.45f);

		// Shell: sides / back plain, front punched per unit.
		wall.Quad(new Vector3(hw, 0f, -hd), new Vector3(hw, 0f, hd), new Vector3(hw, height, hd), new Vector3(hw, height, -hd));
		wall.Quad(new Vector3(-hw, 0f, hd), new Vector3(-hw, 0f, -hd), new Vector3(-hw, height, -hd), new Vector3(-hw, height, hd));
		wall.Quad(new Vector3(hw, 0f, hd), new Vector3(-hw, 0f, hd), new Vector3(-hw, height, hd), new Vector3(hw, height, hd));

		var units = Mathf.Max(1, Mathf.FloorToInt(width / 3.2f));
		var unitW = width / units;
		var walkwayDepth = 1.15f;

		for (var f = 0; f < floors; f++)
		{
			var y = f * FloorHeight;
			for (var u = 0; u < units; u++)
			{
				var x0 = -hw + u * unitW;
				// Door + window pair per unit.
				var doorW = 0.92f;
				var doorH = 2.02f;
				var winW = Mathf.Min(unitW - doorW - 0.75f, 1.5f);
				var winH = 1.25f;

				var both = new MeshKit();
				PunchTwo(both, unitW, FloorHeight,
					new Rect2(0.28f, 0.02f, doorW, doorH),
					new Rect2(0.28f + doorW + 0.35f, 0.80f, Mathf.Max(winW, 0.6f), winH));
				wall.Append(both, new Transform3D(Basis.Identity, new Vector3(x0, y, frontZ)));

				// Flat steel door.
				trim.Box(new Vector3(x0 + 0.28f + doorW * 0.5f, y + 0.02f + doorH * 0.5f, frontZ + 0.055f),
					new Vector3(doorW - 0.04f, doorH - 0.04f, 0.06f), new Vector2(2f, 2f));
				trim.Box(new Vector3(x0 + 0.28f + doorW - 0.14f, y + 1.02f, frontZ + 0.005f),
					new Vector3(0.05f, 0.12f, 0.05f));

				AddWindowPane(windows, rng,
					new Vector3(x0 + 0.28f + doorW + 0.35f, y + 0.80f, frontZ + 0.075f),
					Mathf.Max(winW, 0.6f), winH, 2, 1);

				// Meter cupboard beside each door.
				if (f == 0 || rng.Chance(0.4f))
				{
					MeterBox(trim, new Vector3(x0 + 0.14f, y + 1.5f, frontZ - 0.05f));
				}
			}

			// Access walkway slab + railing (upper floors only).
			if (f > 0)
			{
				trim.Box(new Vector3(0f, y - 0.09f, frontZ - walkwayDepth * 0.5f),
					new Vector3(width, 0.18f, walkwayDepth), new Vector2(2f, 2f));
				Railing(rail, new Vector3(-hw, y, frontZ - walkwayDepth), Vector3.Right, width, 1.05f, 0.055f, 7);
			}
			else
			{
				trim.Box(new Vector3(0f, 0.06f, frontZ - walkwayDepth * 0.5f),
					new Vector3(width, 0.12f, walkwayDepth), new Vector2(2f, 2f));
			}

			// Walkway soffit lights.
			if (f > 0 && rng.Chance(0.8f))
			{
				PropKit.SoffitLamp(root, new Vector3(rng.Range(-hw * 0.6f, hw * 0.6f), y - 0.22f, frontZ - walkwayDepth * 0.55f));
			}
		}

		// External staircase at one end.
		var stairSide = rng.Chance(0.5f) ? 1f : -1f;
		Staircase(trim, rail, new Vector3(stairSide * (hw + 0.75f), 0f, frontZ - walkwayDepth * 0.5f), floors, FloorHeight, 1.2f);

		// Roof: flat with a parapet, water tank and a forest of aerials.
		trim.Box(new Vector3(0f, height + 0.22f, 0f), new Vector3(width + 0.16f, 0.44f, depth + 0.16f), new Vector2(2f, 2f), BoxFace.Bottom);
		trim.Box(new Vector3(0f, height + 0.02f, 0f), new Vector3(width, 0.08f, depth), new Vector2(2f, 2f));
		WaterTank(trim, new Vector3(rng.Range(-hw * 0.4f, hw * 0.4f), height + 0.06f, rng.Range(0f, hd * 0.5f)));
		for (var i = 0; i < rng.RangeInt(1, 4); i++)
		{
			var p = new Vector3(rng.Range(-hw * 0.8f, hw * 0.8f), height + 0.06f, rng.Range(-hd * 0.7f, hd * 0.7f));
			trim.Cylinder(p, p + new Vector3(rng.Jitter(0.25f), rng.Range(1.2f, 2.6f), rng.Jitter(0.25f)), 0.025f, 0.015f, 5);
		}

		AddMesh(root, wall, MaterialLibrary.Facade(
			useTile ? MaterialLibrary.Wall.Tile : MaterialLibrary.Wall.Concrete,
			tone, tone.Darkened(0.15f), rng.Range(0f, 100f), origin.Y), "Walls");
		AddMesh(root, trim, MaterialLibrary.Facade(MaterialLibrary.Wall.PaintedPanel,
			tone.Lightened(0.10f), tone.Darkened(0.25f), rng.Range(0f, 100f), origin.Y), "Trim");
		AddMesh(root, rail, MaterialLibrary.PaintedMetal(new Color(0.34f, 0.35f, 0.34f), 0.5f), "Railings");
		AddMesh(root, windows, MaterialLibrary.Window(1.6f), "Windows");

		// Street-level identity: apartments on a shopping spine still need a sign
		// and a bit of ground-floor commerce so they do not read as blank blocks.
		var signColor = rng.Pick(SignTones);
		PropKit.SignBoard(root, new Vector3(0f, FloorHeight - 0.35f, frontZ - walkwayDepth - 0.08f), 0f,
			Mathf.Min(width * 0.55f, 3.6f), 0.55f, signColor, rng.Range(0f, 100f), vertical: false, rows: 4);
		PropKit.ProjectingSign(root, new Vector3(hw - 0.35f, FloorHeight + 0.2f, frontZ - 0.05f),
			0.48f, rng.Range(1.6f, 2.2f), rng.Pick(SignTones), rng.Range(0f, 100f));
		if (rng.Chance(0.7f))
		{
			PropKit.Noren(root, new Vector3(-hw + unitW * 0.5f, FloorHeight - 0.85f, frontZ - 0.15f), 0f,
				1.4f, 0.65f, signColor.Darkened(0.3f), rng.Range(0f, 100f));
		}

		// Laundry poles and a few futons over the rail — the detail that sells it.
		for (var f = 1; f < floors; f++)
		{
			if (!rng.Chance(0.65f))
			{
				continue;
			}

			PropKit.LaundryLine(root, new Vector3(rng.Range(-hw * 0.6f, hw * 0.6f), f * FloorHeight + 0.55f, frontZ - walkwayDepth - 0.06f),
				rng.Range(1.2f, 2.2f), Rng.SeedFrom(new Vector3(f, 0f, 0f), 5));
		}

		StreetKit.AddBoxColliders(root, new[]
		{
			(new Vector3(0f, height * 0.5f, 0f), new Vector3(width, height, depth)),
			(new Vector3(0f, height * 0.5f, frontZ - walkwayDepth * 0.5f), new Vector3(width, height, walkwayDepth))
		}, "Shell");

		return root;
	}

	// ------------------------------------------------------------------ konbini

	public static Node3D Konbini(Node3D parent, Vector3 origin, float yawDegrees, ulong seed)
	{
		var rng = new Rng(seed);
		var root = new Node3D
		{
			Name = "Konbini",
			Position = origin,
			RotationDegrees = new Vector3(0f, yawDegrees, 0f)
		};
		parent.AddChild(root);

		const float width = 11.5f;
		const float depth = 9.0f;
		const float height = 3.9f;
		var hw = width * 0.5f;
		var hd = depth * 0.5f;
		var frontZ = -hd;

		var wall = new MeshKit();
		var trim = new MeshKit();
		var glassKit = new MeshKit();

		wall.Quad(new Vector3(hw, 0f, -hd), new Vector3(hw, 0f, hd), new Vector3(hw, height, hd), new Vector3(hw, height, -hd));
		wall.Quad(new Vector3(-hw, 0f, hd), new Vector3(-hw, 0f, -hd), new Vector3(-hw, height, -hd), new Vector3(-hw, height, hd));
		wall.Quad(new Vector3(hw, 0f, hd), new Vector3(-hw, 0f, hd), new Vector3(-hw, height, hd), new Vector3(hw, height, hd));

		// Front: full-height glazing across most of the frontage.
		var glazeW = width - 1.6f;
		var glazeH = 2.55f;
		var front = new MeshKit();
		front.WallWithOpening(Vector3.Zero, Vector3.Right, Vector3.Up, width, height,
			new Rect2((width - glazeW) * 0.5f, 0.30f, glazeW, glazeH));
		wall.Append(front, new Transform3D(Basis.Identity, new Vector3(-hw, 0f, frontZ)));

		// Glazing: mullions every ~1.7 m, with the interior mapping doing the rest.
		var bays = Mathf.RoundToInt(glazeW / 1.7f);
		var bayW = glazeW / bays;
		for (var i = 0; i < bays; i++)
		{
			var x = -hw + (width - glazeW) * 0.5f + i * bayW;
			// Leave a doorway bay in the middle.
			if (i == bays / 2)
			{
				continue;
			}

			AddShopfrontPane(glassKit, rng, new Vector3(x + 0.03f, 0.30f, frontZ + 0.05f), bayW - 0.06f, glazeH, lit: 1f);
			trim.Box(new Vector3(x, 0.30f + glazeH * 0.5f, frontZ + 0.02f), new Vector3(0.07f, glazeH, 0.10f));
		}

		// Sliding automatic doors in the centre bay.
		var doorX = -hw + (width - glazeW) * 0.5f + (bays / 2) * bayW;
		AddSlidingDoor(root, glassKit, trim, new Vector3(doorX, 0.30f, frontZ + 0.03f), bayW, 2.20f, rng, automatic: true);

		// Plinth under the glazing, and the illuminated fascia band above it.
		trim.Box(new Vector3(0f, 0.15f, frontZ + 0.02f), new Vector3(width, 0.30f, 0.14f), new Vector2(2f, 2f));

		// Deep flat canopy over the frontage, on two columns.
		var canopyDepth = 2.6f;
		trim.Box(new Vector3(0f, height - 0.55f, frontZ - canopyDepth * 0.5f),
			new Vector3(width + 0.5f, 0.22f, canopyDepth), new Vector2(2f, 2f));
		foreach (var s in new[] { -1f, 1f })
		{
			trim.Cylinder(new Vector3(s * (hw - 0.3f), 0f, frontZ - canopyDepth + 0.25f),
				new Vector3(s * (hw - 0.3f), height - 0.66f, frontZ - canopyDepth + 0.25f), 0.09f, 0.09f, 10);
		}

		// The lit fascia stripe — the brightest thing on the street at dusk.
		PropKit.FasciaBand(root, new Vector3(0f, height - 0.30f, frontZ - canopyDepth - 0.02f),
			width + 0.5f, 0.52f, new Color(0.94f, 0.96f, 0.94f), new Color(0.20f, 0.55f, 0.34f), rng.Range(0f, 100f));
		PropKit.FasciaBand(root, new Vector3(0f, height - 0.30f, frontZ + 0.09f),
			width, 0.44f, new Color(0.94f, 0.96f, 0.94f), new Color(0.72f, 0.24f, 0.20f), rng.Range(0f, 100f));

		// Under-canopy strip lights: what actually lights the pavement here.
		for (var i = 0; i < 4; i++)
		{
			var x = Mathf.Lerp(-hw + 1.2f, hw - 1.2f, i / 3f);
			PropKit.CanopyLight(root, new Vector3(x, height - 0.70f, frontZ - canopyDepth * 0.5f));
		}

		// Flat roof, parapet, plant.
		trim.Box(new Vector3(0f, height + 0.20f, 0f), new Vector3(width + 0.2f, 0.40f, depth + 0.2f), new Vector2(2f, 2f), BoxFace.Bottom);
		trim.Box(new Vector3(0f, height + 0.02f, 0f), new Vector3(width, 0.06f, depth), new Vector2(2f, 2f));
		for (var i = 0; i < 3; i++)
		{
			var p = new Vector3(rng.Range(-hw * 0.6f, hw * 0.6f), height + 0.42f, rng.Range(-hd * 0.5f, hd * 0.5f));
			trim.Box(p, new Vector3(rng.Range(0.7f, 1.3f), 0.7f, rng.Range(0.7f, 1.2f)), new Vector2(2f, 2f));
		}

		AddMesh(root, wall, MaterialLibrary.Facade(MaterialLibrary.Wall.PaintedPanel,
			new Color(0.86f, 0.85f, 0.82f), new Color(0.78f, 0.78f, 0.76f), rng.Range(0f, 100f), origin.Y), "Walls");
		AddMesh(root, trim, MaterialLibrary.Facade(MaterialLibrary.Wall.PaintedPanel,
			new Color(0.90f, 0.90f, 0.88f), new Color(0.80f, 0.80f, 0.78f), rng.Range(0f, 100f), origin.Y), "Trim");
		AddMesh(root, glassKit, MaterialLibrary.Shopfront(), "Glazing");

		// Forecourt: bollards, an ice cabinet, a bin bank, parking bays.
		PropKit.IceCabinet(root, new Vector3(-hw + 1.4f, 0f, frontZ - 0.9f), 0f);
		PropKit.TrashPair(root, new Vector3(hw - 1.5f, 0f, frontZ - 1.0f), 0f);
		for (var i = 0; i < 5; i++)
		{
			PropKit.Bollard(root, new Vector3(Mathf.Lerp(-hw, hw, i / 4f), 0f, frontZ - canopyDepth - 1.3f));
		}

		StreetKit.AddBoxColliders(root, new[]
		{
			(new Vector3(0f, height * 0.5f, 0f), new Vector3(width, height, depth))
		}, "Shell");

		return root;
	}

	// ------------------------------------------------------------------ station

	public static Node3D StationBuilding(Node3D parent, Vector3 origin, float yawDegrees, ulong seed)
	{
		var rng = new Rng(seed);
		var root = new Node3D
		{
			Name = "Station",
			Position = origin,
			RotationDegrees = new Vector3(0f, yawDegrees, 0f)
		};
		parent.AddChild(root);

		const float width = 16f;
		const float depth = 8f;
		const float height = 4.6f;
		var hw = width * 0.5f;
		var hd = depth * 0.5f;
		var frontZ = -hd;

		var wall = new MeshKit();
		var trim = new MeshKit();
		var roof = new MeshKit();
		var glass = new MeshKit();

		wall.Quad(new Vector3(hw, 0f, -hd), new Vector3(hw, 0f, hd), new Vector3(hw, height, hd), new Vector3(hw, height, -hd));
		wall.Quad(new Vector3(-hw, 0f, hd), new Vector3(-hw, 0f, -hd), new Vector3(-hw, height, -hd), new Vector3(-hw, height, hd));
		wall.Quad(new Vector3(hw, 0f, hd), new Vector3(-hw, 0f, hd), new Vector3(-hw, height, hd), new Vector3(hw, height, hd));

		// Entrance: three wide openings under a deep canopy.
		var front = new MeshKit();
		const float openW = 3.0f;
		const float openH = 2.6f;
		PunchMany(front, width, height, new[]
		{
			new Rect2(2.2f, 0f, openW, openH),
			new Rect2(6.4f, 0f, openW, openH),
			new Rect2(10.6f, 0f, openW, openH)
		});
		wall.Append(front, new Transform3D(Basis.Identity, new Vector3(-hw, 0f, frontZ)));

		for (var i = 0; i < 3; i++)
		{
			var x = -hw + 2.2f + i * 4.2f;
			AddShopfrontPane(glass, rng, new Vector3(x + 0.05f, 0.0f, frontZ + 0.07f), openW - 0.1f, openH, lit: 1f);
			trim.Box(new Vector3(x + openW * 0.5f, openH + 0.09f, frontZ + 0.02f), new Vector3(openW + 0.14f, 0.18f, 0.12f));
		}

		// Deep entrance canopy on slender columns.
		const float canopyDepth = 3.4f;
		roof.ShedRoof(new Vector3(0f, height - 0.9f, frontZ - canopyDepth), width + 1.2f, canopyDepth, 0.55f, Vector3.Back, 0.12f);
		foreach (var s in new[] { -1f, 0f, 1f })
		{
			trim.Cylinder(new Vector3(s * (hw - 0.6f), 0f, frontZ - canopyDepth + 0.2f),
				new Vector3(s * (hw - 0.6f), height - 0.95f, frontZ - canopyDepth + 0.2f), 0.10f, 0.10f, 10);
		}

		// Hipped tile roof over the hall.
		roof.GableRoof(new Vector3(0f, height, 0f), new Vector2(width, depth), 1.5f, 0.7f, 0.14f, alongX: true);

		// Station name board and a clock.
		PropKit.SignBoard(root, new Vector3(0f, height - 0.45f, frontZ - canopyDepth - 0.06f), 0f,
			5.2f, 0.85f, new Color(0.16f, 0.28f, 0.44f), rng.Range(0f, 100f), vertical: false, rows: 4, energy: 2.0f);
		PropKit.Clock(root, new Vector3(hw - 2.0f, height - 0.5f, frontZ - canopyDepth - 0.08f));

		for (var i = 0; i < 3; i++)
		{
			PropKit.CanopyLight(root, new Vector3(Mathf.Lerp(-hw + 2f, hw - 2f, i / 2f), height - 1.05f, frontZ - canopyDepth * 0.5f));
		}

		AddMesh(root, wall, MaterialLibrary.Facade(MaterialLibrary.Wall.Plaster,
			new Color(0.80f, 0.77f, 0.70f), new Color(0.70f, 0.67f, 0.61f), rng.Range(0f, 100f), origin.Y), "Walls");
		AddMesh(root, trim, MaterialLibrary.Wood(new Color(0.24f, 0.16f, 0.11f)), "Trim");
		AddMesh(root, roof, MaterialLibrary.KawaraRoof(alongX: true), "Roof");
		AddMesh(root, glass, MaterialLibrary.Shopfront(), "Glazing");

		StreetKit.AddBoxColliders(root, new[]
		{
			(new Vector3(0f, height * 0.5f, 0f), new Vector3(width, height, depth))
		}, "Shell");

		return root;
	}

	// --------------------------------------------------------------------- shed

	public static Node3D Shed(Node3D parent, Vector3 origin, float yawDegrees, float width, ulong seed)
	{
		var rng = new Rng(seed);
		var root = new Node3D
		{
			Name = "Shed",
			Position = origin,
			RotationDegrees = new Vector3(0f, yawDegrees, 0f)
		};
		parent.AddChild(root);

		var depth = rng.Range(2.4f, 3.4f);
		var height = rng.Range(2.3f, 2.9f);
		var hw = width * 0.5f;
		var hd = depth * 0.5f;

		var k = new MeshKit();
		k.Box(new Vector3(0f, height * 0.5f, 0f), new Vector3(width, height, depth), new Vector2(2f, 2f), BoxFace.Bottom);

		// Lean-to roof sitting ON the shed with a short eave, not projecting a
		// three-metre awning across the alley.
		var roof = new MeshKit();
		roof.ShedRoof(new Vector3(0f, height, -hd - 0.28f), width + 0.30f, depth + 0.44f, 0.38f, Vector3.Forward, 0.06f);
		// Front fascia closing the gap under the eave.
		roof.Box(new Vector3(0f, height + 0.05f, -hd - 0.26f), new Vector3(width + 0.30f, 0.14f, 0.06f), new Vector2(3f, 3f));

		var tone = new Color(0.42f, 0.40f, 0.36f).Lerp(rng.Pick(PlasterTones), 0.4f);
		AddMesh(root, k, MaterialLibrary.Facade(MaterialLibrary.Wall.Corrugated, tone, tone.Darkened(0.3f), rng.Range(0f, 100f), origin.Y), "Body");
		AddMesh(root, roof, MaterialLibrary.MetalRoof(tone.Darkened(0.25f)), "Roof");

		StreetKit.AddBoxColliders(root, new[]
		{
			(new Vector3(0f, height * 0.5f, 0f), new Vector3(width, height, depth))
		}, "Shell");

		return root;
	}

	// ---------------------------------------------------------------- alleywall

	/// <summary>A long back wall: pipes, meters, vents, high frosted windows.</summary>
	public static Node3D AlleyWall(Node3D parent, Vector3 origin, float yawDegrees, float length, float height, ulong seed)
	{
		var rng = new Rng(seed);
		var root = new Node3D
		{
			Name = "AlleyWall",
			Position = origin,
			RotationDegrees = new Vector3(0f, yawDegrees, 0f)
		};
		parent.AddChild(root);

		var wall = new MeshKit();
		var trim = new MeshKit();
		var windows = new MeshKit();

		var hl = length * 0.5f;
		wall.Box(new Vector3(0f, height * 0.5f, 0.3f), new Vector3(length, height, 0.6f), new Vector2(2f, 2f), BoxFace.Bottom);

		for (var x = -hl + 1.5f; x < hl - 1.0f; x += rng.Range(2.4f, 4.2f))
		{
			if (rng.Chance(0.6f))
			{
				var y = rng.Chance(0.5f) ? 1.9f : 3.9f;
				AddWindowPane(windows, rng, new Vector3(x, y, -0.01f), 0.75f, 0.60f, 1, 1, forceCurtain: 0.9f);
				trim.Box(new Vector3(x + 0.375f, y + 0.30f, 0.02f), new Vector3(0.85f, 0.70f, 0.06f));
			}

			if (rng.Chance(0.5f))
			{
				Drainpipe(trim, new Vector3(x, 0f, -0.06f), height, rng.Range(0.035f, 0.055f));
			}

			if (rng.Chance(0.35f))
			{
				MeterBox(trim, new Vector3(x + 0.6f, 1.4f, -0.03f));
			}

			if (rng.Chance(0.3f))
			{
				PropKit.AirConUnit(root, new Vector3(x, rng.Range(2.2f, 4.4f), -0.05f), 0f);
			}
		}

		var tone = new Color(0.52f, 0.51f, 0.48f);
		var wallMat = MaterialLibrary.Facade(MaterialLibrary.Wall.Concrete, tone, tone.Darkened(0.22f), rng.Range(0f, 100f), origin.Y);
		wallMat.SetShaderParameter("pattern_size", new Vector2(0.10f, 0.10f));
		wallMat.SetShaderParameter("grime_amount", 1.0f);
		wallMat.SetShaderParameter("streak_amount", 0.9f);
		wallMat.SetShaderParameter("base_splash", 1.4f);
		AddMesh(root, wall, wallMat, "Wall");
		AddMesh(root, trim, MaterialLibrary.PaintedMetal(new Color(0.34f, 0.33f, 0.31f), 0.6f), "Trim");
		AddMesh(root, windows, MaterialLibrary.Window(0.9f), "Windows");

		StreetKit.AddBoxColliders(root, new[]
		{
			(new Vector3(0f, height * 0.5f, 0.3f), new Vector3(length, height, 0.6f))
		}, "Shell");

		return root;
	}

	// -------------------------------------------------------------------- canal

	/// <summary>Concrete channel with water, a coping edge and a small footbridge.</summary>
	public static Node3D Canal(Node3D parent, Vector3 origin, float length, ulong seed)
	{
		var rng = new Rng(seed);
		var root = new Node3D { Name = "Canal", Position = origin };
		parent.AddChild(root);

		const float width = 3.2f;
		const float depth = 1.5f;
		var hl = length * 0.5f;
		var hw = width * 0.5f;

		var k = new MeshKit();
		// Bed
		k.Quad(new Vector3(-hw, -depth, -hl), new Vector3(hw, -depth, -hl), new Vector3(hw, -depth, hl), new Vector3(-hw, -depth, hl));
		// Walls
		k.Quad(new Vector3(-hw, -depth, hl), new Vector3(-hw, -depth, -hl), new Vector3(-hw, 0f, -hl), new Vector3(-hw, 0f, hl));
		k.Quad(new Vector3(hw, -depth, -hl), new Vector3(hw, -depth, hl), new Vector3(hw, 0f, hl), new Vector3(hw, 0f, -hl));
		// Coping
		k.Box(new Vector3(-hw - 0.18f, 0.05f, 0f), new Vector3(0.36f, 0.10f, length), new Vector2(1.5f, 1.5f));
		k.Box(new Vector3(hw + 0.18f, 0.05f, 0f), new Vector3(0.36f, 0.10f, length), new Vector2(1.5f, 1.5f));

		AddMesh(root, k, MaterialLibrary.Facade(MaterialLibrary.Wall.Concrete,
			new Color(0.50f, 0.50f, 0.47f), new Color(0.40f, 0.42f, 0.36f), rng.Range(0f, 100f), origin.Y - depth), "Channel");

		// Water surface, a little below the coping.
		var water = new MeshKit();
		const int res = 10;
		for (var i = 0; i < res; i++)
		{
			for (var j = 0; j < 3; j++)
			{
				var z0 = Mathf.Lerp(-hl, hl, i / (float)res);
				var z1 = Mathf.Lerp(-hl, hl, (i + 1) / (float)res);
				var x0 = Mathf.Lerp(-hw + 0.05f, hw - 0.05f, j / 3f);
				var x1 = Mathf.Lerp(-hw + 0.05f, hw - 0.05f, (j + 1) / 3f);
				water.Quad(
					new Vector3(x0, -0.95f, z0), new Vector3(x1, -0.95f, z0),
					new Vector3(x1, -0.95f, z1), new Vector3(x0, -0.95f, z1));
			}
		}

		var waterMat = MaterialLibrary.CanalWater();
		waterMat.SetShaderParameter("flow_dir", new Vector3(0f, 0f, 1f));
		root.AddChild(new MeshInstance3D
		{
			Name = "Water",
			Mesh = water.Build(),
			MaterialOverride = waterMat,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		});

		// Footbridge across the middle.
		var bridge = new MeshKit();
		var railKit = new MeshKit();
		bridge.Box(new Vector3(0f, 0.10f, 0f), new Vector3(width + 1.4f, 0.16f, 1.5f), new Vector2(2f, 2f));
		foreach (var s in new[] { -1f, 1f })
		{
			Railing(railKit, new Vector3(-(hw + 0.7f), 0.18f, s * 0.72f), Vector3.Right, width + 1.4f, 0.95f, 0.045f, 6);
		}

		AddMesh(root, bridge, MaterialLibrary.Wood(new Color(0.28f, 0.19f, 0.13f)), "Bridge");
		AddMesh(root, railKit, MaterialLibrary.PaintedMetal(new Color(0.30f, 0.32f, 0.30f), 0.55f), "BridgeRail");

		StreetKit.AddBoxColliders(root, new[]
		{
			(new Vector3(0f, -depth * 0.5f, 0f), new Vector3(width, depth, length)),
			(new Vector3(0f, 0.1f, 0f), new Vector3(width + 1.4f, 0.3f, 1.5f))
		}, "Channel");

		return root;
	}

	// ------------------------------------------------------------------- shrine

	public static Node3D ShrineApproach(Node3D parent, Vector3 origin, ulong seed)
	{
		var rng = new Rng(seed);
		var root = new Node3D { Name = "Shrine", Position = origin };
		parent.AddChild(root);

		PropKit.Torii(root, new Vector3(0f, 0f, 4f), 3.3f, 4.4f);
		PropKit.Torii(root, new Vector3(0f, 0f, -3.5f), 2.7f, 3.7f);

		// Stone steps rising toward the hall.
		var stone = new MeshKit();
		const int steps = 7;
		for (var i = 0; i < steps; i++)
		{
			stone.Box(new Vector3(0f, 0.09f + i * 0.18f, -6.0f - i * 0.42f),
				new Vector3(5.2f - i * 0.12f, 0.18f, 0.44f), new Vector2(1.5f, 1.5f));
		}

		var platformY = steps * 0.18f;
		stone.Box(new Vector3(0f, platformY * 0.5f, -11.5f), new Vector3(9.5f, platformY, 6.5f), new Vector2(1.2f, 1.2f), BoxFace.Bottom);

		AddMesh(root, stone, MaterialLibrary.Facade(MaterialLibrary.Wall.Concrete,
			new Color(0.52f, 0.51f, 0.47f), new Color(0.44f, 0.45f, 0.40f), rng.Range(0f, 100f), origin.Y), "Steps");

		// Haiden: closed timber hall with a lit interior so it never reads as a black void.
		var hall = new MeshKit();
		var interior = new MeshKit();
		var timber = new MeshKit();
		var roof = new MeshKit();
		const float hallW = 6.0f;
		const float hallD = 4.4f;
		const float hallH = 3.0f;
		var y0 = platformY;

		// Outer shell — keep the front open via WallWithOpening (street-facing −Z).
		hall.Quad(new Vector3(hallW * 0.5f, y0, -12.2f - hallD * 0.5f),
			new Vector3(hallW * 0.5f, y0, -12.2f + hallD * 0.5f),
			new Vector3(hallW * 0.5f, y0 + hallH, -12.2f + hallD * 0.5f),
			new Vector3(hallW * 0.5f, y0 + hallH, -12.2f - hallD * 0.5f));
		hall.Quad(new Vector3(-hallW * 0.5f, y0, -12.2f + hallD * 0.5f),
			new Vector3(-hallW * 0.5f, y0, -12.2f - hallD * 0.5f),
			new Vector3(-hallW * 0.5f, y0 + hallH, -12.2f - hallD * 0.5f),
			new Vector3(-hallW * 0.5f, y0 + hallH, -12.2f + hallD * 0.5f));
		hall.Quad(new Vector3(hallW * 0.5f, y0, -12.2f + hallD * 0.5f),
			new Vector3(-hallW * 0.5f, y0, -12.2f + hallD * 0.5f),
			new Vector3(-hallW * 0.5f, y0 + hallH, -12.2f + hallD * 0.5f),
			new Vector3(hallW * 0.5f, y0 + hallH, -12.2f + hallD * 0.5f));
		// Front facade with porch opening.
		var frontKit = new MeshKit();
		frontKit.WallWithOpening(new Vector3(-hallW * 0.5f, y0, -12.2f - hallD * 0.5f),
			Vector3.Right, Vector3.Up, hallW, hallH, new Rect2(0.55f, 0.0f, hallW - 1.1f, hallH - 0.35f));
		hall.Append(frontKit);

		// Interior: floor, ceiling, back altar wall — opaque so the porch isn't a void.
		interior.Quad(
			new Vector3(-hallW * 0.48f, y0 + 0.02f, -12.2f - hallD * 0.48f),
			new Vector3(hallW * 0.48f, y0 + 0.02f, -12.2f - hallD * 0.48f),
			new Vector3(hallW * 0.48f, y0 + 0.02f, -12.2f + hallD * 0.48f),
			new Vector3(-hallW * 0.48f, y0 + 0.02f, -12.2f + hallD * 0.48f));
		interior.Quad(
			new Vector3(-hallW * 0.48f, y0 + hallH - 0.04f, -12.2f + hallD * 0.48f),
			new Vector3(hallW * 0.48f, y0 + hallH - 0.04f, -12.2f + hallD * 0.48f),
			new Vector3(hallW * 0.48f, y0 + hallH - 0.04f, -12.2f - hallD * 0.48f),
			new Vector3(-hallW * 0.48f, y0 + hallH - 0.04f, -12.2f - hallD * 0.48f));
		// Back wall (faces −Z toward approach).
		interior.Quad(
			new Vector3(hallW * 0.46f, y0 + 0.02f, -12.2f + hallD * 0.46f),
			new Vector3(-hallW * 0.46f, y0 + 0.02f, -12.2f + hallD * 0.46f),
			new Vector3(-hallW * 0.46f, y0 + hallH - 0.05f, -12.2f + hallD * 0.46f),
			new Vector3(hallW * 0.46f, y0 + hallH - 0.05f, -12.2f + hallD * 0.46f));
		// Simple altar shelf.
		timber.Box(new Vector3(0f, y0 + 0.85f, -12.2f + hallD * 0.35f),
			new Vector3(2.4f, 0.12f, 0.55f), new Vector2(2f, 2f));
		timber.Box(new Vector3(0f, y0 + 1.35f, -12.2f + hallD * 0.40f),
			new Vector3(1.1f, 0.9f, 0.18f), new Vector2(2f, 2f));

		// Open front with four posts.
		for (var i = 0; i < 4; i++)
		{
			var x = Mathf.Lerp(-hallW * 0.5f + 0.25f, hallW * 0.5f - 0.25f, i / 3f);
			timber.Cylinder(new Vector3(x, y0, -12.2f - hallD * 0.5f + 0.08f),
				new Vector3(x, y0 + hallH, -12.2f - hallD * 0.5f + 0.08f), 0.13f, 0.12f, 9);
		}

		timber.Box(new Vector3(0f, y0 + hallH + 0.10f, -12.2f), new Vector3(hallW + 0.5f, 0.20f, hallD + 0.6f), new Vector2(2f, 2f));
		roof.GableRoof(new Vector3(0f, y0 + hallH + 0.20f, -12.2f), new Vector2(hallW, hallD), 1.5f, 1.1f, 0.14f, alongX: true);

		AddMesh(root, hall, MaterialLibrary.Facade(MaterialLibrary.Wall.Plaster,
			new Color(0.86f, 0.82f, 0.74f), new Color(0.74f, 0.70f, 0.62f), rng.Range(0f, 100f), origin.Y), "Hall");
		AddMesh(root, interior, MaterialLibrary.Wood(new Color(0.42f, 0.28f, 0.18f)), "HallInterior");
		AddMesh(root, timber, MaterialLibrary.Wood(new Color(0.36f, 0.14f, 0.09f)), "Posts");
		AddMesh(root, roof, MaterialLibrary.KawaraRoof(alongX: true), "HallRoof");

		// Warm porch light so the hall never falls into silhouette.
		var porchLight = new OmniLight3D
		{
			Name = "PorchLamp",
			Position = new Vector3(0f, y0 + hallH - 0.35f, -12.2f - hallD * 0.15f),
			LightColor = new Color(1.0f, 0.88f, 0.65f),
			LightEnergy = 1.8f,
			OmniRange = 6.5f,
			ShadowEnabled = false
		};
		porchLight.SetMeta("base_energy", 1.8f);
		root.AddChild(porchLight);
		TimeOfDay.RegisterStreetLight(porchLight);

		PropKit.OfferingBox(root, new Vector3(0f, y0, -10.6f));
		PropKit.Shimenawa(root, new Vector3(0f, y0 + hallH - 0.25f, -10.05f), hallW * 0.72f);
		PropKit.HangingLantern(root, new Vector3(-1.6f, y0 + hallH - 0.15f, -10.15f), 0.32f);
		PropKit.HangingLantern(root, new Vector3(1.6f, y0 + hallH - 0.15f, -10.15f), 0.32f);

		// Ema board and a purification trough beside the approach.
		PropKit.EmaRack(root, new Vector3(-4.6f, 0f, -6.5f), 25f, rng.NextRaw());
		PropKit.Chozuya(root, new Vector3(4.4f, 0f, -6.0f), -20f);

		StreetKit.AddBoxColliders(root, new[]
		{
			(new Vector3(0f, y0 + hallH * 0.5f, -12.6f), new Vector3(hallW, hallH, hallD * 0.8f)),
			(new Vector3(0f, platformY * 0.5f, -11.5f), new Vector3(9.5f, platformY, 6.5f))
		}, "Hall");

		return root;
	}

	// --------------------------------------------------------------- primitives

	private static void AddMesh(Node3D parent, MeshKit kit, Material material, string name,
		GeometryInstance3D.ShadowCastingSetting shadows = GeometryInstance3D.ShadowCastingSetting.On)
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
			CastShadow = shadows
		});
	}

	/// <summary>Wall with two rectangular openings.</summary>
	private static void PunchTwo(MeshKit k, float width, float height, Rect2 a, Rect2 b)
	{
		PunchMany(k, width, height, new[] { a, b });
	}

	/// <summary>
	/// Wall with N openings. Splits the wall on every opening edge and emits the
	/// cells that are not inside an opening — a scanline approach that keeps the
	/// mesh watertight regardless of how the holes overlap the grid.
	/// </summary>
	private static void PunchMany(MeshKit k, float width, float height, IReadOnlyList<Rect2> openings)
	{
		var xs = new List<float> { 0f, width };
		var ys = new List<float> { 0f, height };
		foreach (var o in openings)
		{
			xs.Add(Mathf.Clamp(o.Position.X, 0f, width));
			xs.Add(Mathf.Clamp(o.Position.X + o.Size.X, 0f, width));
			ys.Add(Mathf.Clamp(o.Position.Y, 0f, height));
			ys.Add(Mathf.Clamp(o.Position.Y + o.Size.Y, 0f, height));
		}

		xs.Sort();
		ys.Sort();

		for (var i = 0; i < xs.Count - 1; i++)
		{
			var x0 = xs[i];
			var x1 = xs[i + 1];
			if (x1 - x0 < 1e-4f)
			{
				continue;
			}

			for (var j = 0; j < ys.Count - 1; j++)
			{
				var y0 = ys[j];
				var y1 = ys[j + 1];
				if (y1 - y0 < 1e-4f)
				{
					continue;
				}

				var cx = (x0 + x1) * 0.5f;
				var cy = (y0 + y1) * 0.5f;
				var inside = false;
				foreach (var o in openings)
				{
					if (cx > o.Position.X && cx < o.Position.X + o.Size.X &&
						cy > o.Position.Y && cy < o.Position.Y + o.Size.Y)
					{
						inside = true;
						break;
					}
				}

				if (inside)
				{
					continue;
				}

				k.Quad(
					new Vector3(x1, y0, 0f), new Vector3(x0, y0, 0f),
					new Vector3(x0, y1, 0f), new Vector3(x1, y1, 0f));
			}
		}
	}

	/// <summary>Glazed pane carrying per-window randomisation in its vertex colour.
	/// Quads face −Z (street side) so cull_back does not hide them from outside.</summary>
	private static void AddWindowPane(MeshKit k, Rng rng, Vector3 origin, float width, float height,
		int gridX, int gridY, float forceCurtain = -1f)
	{
		var seed = rng.Float();
		var lit = rng.Chance(0.55f) ? rng.Range(0.5f, 1f) : rng.Range(0f, 0.2f);
		var curtain = forceCurtain >= 0f ? forceCurtain : (rng.Chance(0.45f) ? rng.Range(0.25f, 0.95f) : 0f);
		k.SetColor(new Color(seed, lit, curtain, 1f));
		StreetFacingPane(k, origin, width, height);
		k.SetColor(Colors.White);
	}

	private static void AddShopfrontPane(MeshKit k, Rng rng, Vector3 origin, float width, float height, float lit = -1f)
	{
		var seed = rng.Float();
		var litValue = lit >= 0f ? lit : rng.Range(0.65f, 1f);
		// Curtain amount in B stays low so the interior mapping stays readable.
		k.SetColor(new Color(seed, litValue, rng.Chance(0.2f) ? 0.25f : 0f, 1f));
		StreetFacingPane(k, origin, width, height);
		k.SetColor(Colors.White);
	}

	/// <summary>XY pane at origin facing −Z (toward the street).</summary>
	private static void StreetFacingPane(MeshKit k, Vector3 origin, float width, float height)
	{
		k.QuadUnit(
			origin + new Vector3(width, 0f, 0f),
			origin,
			origin + new Vector3(0f, height, 0f),
			origin + new Vector3(width, height, 0f));
	}

	/// <summary>Interactable sliding entrance door.</summary>
	private static void AddSlidingDoor(Node3D root, MeshKit glass, MeshKit frame, Vector3 origin,
		float width, float height, Rng rng, bool automatic = false)
	{
		var door = new DoorInteractable
		{
			Name = automatic ? "KonbiniDoor" : "ShopDoor",
			Position = origin + new Vector3(width * 0.5f, 0f, 0f),
			Prompt = automatic ? "Enter" : "Open",
			Sliding = true,
			SlideDistance = width * 0.46f
		};
		root.AddChild(door);

		var leafRoot = new Node3D { Name = "Leaves" };
		door.AddChild(leafRoot);
		door.DoorPivot = leafRoot;

		var leafKit = new MeshKit();
		var glassKit = new MeshKit();
		var half = width * 0.5f;
		foreach (var s in new[] { -1f, 1f })
		{
			// Frame
			leafKit.Box(new Vector3(s * half * 0.5f, height * 0.5f, 0f), new Vector3(half - 0.02f, 0.06f, 0.05f));
			leafKit.Box(new Vector3(s * half * 0.5f, height - 0.03f, 0f), new Vector3(half - 0.02f, 0.06f, 0.05f));
			leafKit.Box(new Vector3(s * (half - 0.03f), height * 0.5f, 0f), new Vector3(0.06f, height, 0.05f));
			leafKit.Box(new Vector3(s * 0.02f, height * 0.5f, 0f), new Vector3(0.05f, height, 0.05f));
			glassKit.SetColor(new Color(rng.Float(), 0.9f, 0f, 1f));
			glassKit.QuadUnit(
				new Vector3(s > 0 ? 0.04f : -half + 0.04f, 0.06f, 0.028f),
				new Vector3(s > 0 ? half - 0.04f : -0.04f, 0.06f, 0.028f),
				new Vector3(s > 0 ? half - 0.04f : -0.04f, height - 0.06f, 0.028f),
				new Vector3(s > 0 ? 0.04f : -half + 0.04f, height - 0.06f, 0.028f));
			glassKit.SetColor(Colors.White);
		}

		var leftLeaf = new Node3D { Name = "Left" };
		var rightLeaf = new Node3D { Name = "Right" };
		leafRoot.AddChild(leftLeaf);
		leafRoot.AddChild(rightLeaf);
		door.LeftLeaf = leftLeaf;
		door.RightLeaf = rightLeaf;

		// Split the built kit across two leaves by building each side separately.
		foreach (var (node, sign) in new[] { (leftLeaf, -1f), (rightLeaf, 1f) })
		{
			var lk = new MeshKit();
			var gk = new MeshKit();
			lk.Box(new Vector3(sign * half * 0.5f, 0.03f, 0f), new Vector3(half - 0.02f, 0.06f, 0.05f));
			lk.Box(new Vector3(sign * half * 0.5f, height - 0.03f, 0f), new Vector3(half - 0.02f, 0.06f, 0.05f));
			lk.Box(new Vector3(sign * (half - 0.03f), height * 0.5f, 0f), new Vector3(0.06f, height, 0.05f));
			lk.Box(new Vector3(sign * 0.02f, height * 0.5f, 0f), new Vector3(0.05f, height, 0.05f));
			var x0 = sign > 0 ? 0.05f : -half + 0.04f;
			var x1 = sign > 0 ? half - 0.04f : -0.05f;
			gk.SetColor(new Color(rng.Float(), 0.85f, 0f, 1f));
			gk.QuadUnit(
				new Vector3(x1, 0.06f, 0.028f), new Vector3(x0, 0.06f, 0.028f),
				new Vector3(x0, height - 0.06f, 0.028f), new Vector3(x1, height - 0.06f, 0.028f));

			node.AddChild(new MeshInstance3D
			{
				Name = "Frame",
				Mesh = lk.Build(),
				MaterialOverride = MaterialLibrary.PaintedMetal(new Color(0.24f, 0.25f, 0.26f), 0.4f)
			});
			node.AddChild(new MeshInstance3D
			{
				Name = "Glass",
				Mesh = gk.Build(),
				MaterialOverride = MaterialLibrary.Shopfront()
			});
		}

		door.AddChild(new CollisionShape3D
		{
			Position = new Vector3(0f, height * 0.5f, 0f),
			Shape = new BoxShape3D { Size = new Vector3(width, height, 0.22f) }
		});
	}

	private static void Reveal(MeshKit k, Vector3 origin, Vector2 size, float depth)
	{
		// Frame around an opening: four thin boxes set into the wall plane.
		k.Box(origin + new Vector3(size.X * 0.5f, -0.045f, depth * 0.5f - 0.02f), new Vector3(size.X + 0.14f, 0.09f, depth), new Vector2(3f, 3f));
		k.Box(origin + new Vector3(size.X * 0.5f, size.Y + 0.045f, depth * 0.5f - 0.02f), new Vector3(size.X + 0.14f, 0.09f, depth), new Vector2(3f, 3f));
		k.Box(origin + new Vector3(-0.045f, size.Y * 0.5f, depth * 0.5f - 0.02f), new Vector3(0.09f, size.Y, depth), new Vector2(3f, 3f));
		k.Box(origin + new Vector3(size.X + 0.045f, size.Y * 0.5f, depth * 0.5f - 0.02f), new Vector3(0.09f, size.Y, depth), new Vector2(3f, 3f));
	}

	private static void Lattice(MeshKit k, Vector3 origin, float width, float height, int bars)
	{
		if (width < 0.2f)
		{
			return;
		}

		// Frame
		k.Box(origin + new Vector3(width * 0.5f, height + 0.035f, 0f), new Vector3(width + 0.06f, 0.07f, 0.09f), new Vector2(3f, 3f));
		k.Box(origin + new Vector3(width * 0.5f, -0.035f, 0f), new Vector3(width + 0.06f, 0.07f, 0.09f), new Vector2(3f, 3f));
		// Vertical slats
		var n = Mathf.Max(3, Mathf.RoundToInt(width / 0.11f));
		for (var i = 0; i < n; i++)
		{
			var x = Mathf.Lerp(0.03f, width - 0.03f, i / (float)(n - 1));
			k.Box(origin + new Vector3(x, height * 0.5f, 0f), new Vector3(0.028f, height, 0.055f), new Vector2(4f, 4f));
		}

		// Two horizontal rails
		for (var i = 1; i <= 2; i++)
		{
			k.Box(origin + new Vector3(width * 0.5f, height * i / 3f, -0.012f), new Vector3(width, 0.04f, 0.035f), new Vector2(3f, 3f));
		}
	}

	private static void BalconyRail(MeshKit k, Vector3 center, float width, float depth, float height)
	{
		k.Box(center + new Vector3(0f, 0.06f, -depth * 0.5f), new Vector3(width, 0.10f, depth), new Vector2(2f, 2f));
		k.Box(center + new Vector3(0f, height, -depth), new Vector3(width, 0.06f, 0.08f), new Vector2(3f, 3f));
		var n = Mathf.Max(4, Mathf.RoundToInt(width / 0.18f));
		for (var i = 0; i < n; i++)
		{
			var x = Mathf.Lerp(-width * 0.5f + 0.04f, width * 0.5f - 0.04f, i / (float)(n - 1));
			k.Box(center + new Vector3(x, height * 0.5f + 0.06f, -depth), new Vector3(0.025f, height, 0.025f));
		}
	}

	private static void Railing(MeshKit k, Vector3 start, Vector3 dir, float length, float height, float radius, int posts)
	{
		var end = start + dir * length;
		// Top and mid rails.
		k.Cylinder(start + Vector3.Up * height, end + Vector3.Up * height, radius, radius, 8);
		k.Cylinder(start + Vector3.Up * height * 0.55f, end + Vector3.Up * height * 0.55f, radius * 0.7f, radius * 0.7f, 6);
		for (var i = 0; i < posts; i++)
		{
			var p = start.Lerp(end, i / (float)(posts - 1));
			k.Cylinder(p, p + Vector3.Up * height, radius * 0.9f, radius * 0.85f, 8);
		}
	}

	private static void Staircase(MeshKit body, MeshKit rail, Vector3 basePos, int floors, float floorHeight, float width)
	{
		for (var f = 0; f < floors - 1; f++)
		{
			var y0 = f * floorHeight;
			var y1 = (f + 1) * floorHeight;
			const int steps = 12;
			for (var s = 0; s < steps; s++)
			{
				var t = s / (float)steps;
				var y = Mathf.Lerp(y0, y1, t);
				var z = basePos.Z + (f % 2 == 0 ? 1f : -1f) * Mathf.Lerp(-1.4f, 1.4f, t);
				body.Box(new Vector3(basePos.X, y + 0.04f, z), new Vector3(width, 0.08f, 0.26f), new Vector2(2f, 2f));
			}

			// Landing
			body.Box(new Vector3(basePos.X, y1 - 0.05f, basePos.Z + (f % 2 == 0 ? 1.6f : -1.6f)),
				new Vector3(width, 0.14f, 1.1f), new Vector2(2f, 2f));

			foreach (var s in new[] { -1f, 1f })
			{
				rail.Cylinder(
					new Vector3(basePos.X + s * width * 0.5f, y0 + 1.0f, basePos.Z - 1.4f),
					new Vector3(basePos.X + s * width * 0.5f, y1 + 1.0f, basePos.Z + 1.4f), 0.035f, 0.035f, 6);
			}
		}
	}

	private static void Drainpipe(MeshKit k, Vector3 basePos, float height, float radius)
	{
		k.Cylinder(basePos, basePos + Vector3.Up * height, radius, radius, 9, capStart: false, capEnd: false);
		// Brackets
		for (var y = 0.6f; y < height; y += 1.4f)
		{
			k.Box(basePos + new Vector3(0f, y, radius * 0.6f), new Vector3(radius * 2.6f, 0.035f, radius * 1.6f));
		}

		// Shoe at the bottom.
		k.Cylinder(basePos + new Vector3(0f, 0.12f, 0f), basePos + new Vector3(0f, 0.02f, -radius * 1.8f), radius * 1.1f, radius * 1.2f, 8);
	}

	private static void MeterBox(MeshKit k, Vector3 center)
	{
		k.Box(center, new Vector3(0.30f, 0.42f, 0.14f), new Vector2(3f, 3f));
		k.Box(center + new Vector3(0f, 0f, -0.075f), new Vector3(0.22f, 0.30f, 0.02f), new Vector2(4f, 4f));
		k.Cylinder(center + new Vector3(0f, -0.26f, 0f), center + new Vector3(0f, -0.55f, 0f), 0.022f, 0.022f, 6);
	}

	/// <summary>Fabric shop awning: timber arms + a sloping cloth panel.</summary>
	private static void ShopAwning(Node3D root, MeshKit _, Vector3 hinge, float width, float depth, Rng rng)
	{
		var frame = new MeshKit();
		var cloth = new MeshKit();
		var hw = width * 0.5f;
		var drop = rng.Range(0.28f, 0.42f);
		foreach (var s in new[] { -1f, 1f })
		{
			frame.Box(new Vector3(s * (hw - 0.12f), -0.04f, -depth * 0.45f),
				new Vector3(0.06f, 0.06f, depth * 0.9f), new Vector2(3f, 3f));
		}

		frame.Box(new Vector3(0f, -0.02f, -0.04f), new Vector3(width * 0.96f, 0.05f, 0.08f), new Vector2(3f, 3f));
		frame.Box(new Vector3(0f, -drop, -depth + 0.04f), new Vector3(width * 0.96f, 0.05f, 0.08f), new Vector2(3f, 3f));

		const int cols = 10;
		const int rows = 4;
		for (var i = 0; i < cols; i++)
		{
			for (var j = 0; j < rows; j++)
			{
				var u0 = i / (float)cols;
				var u1 = (i + 1) / (float)cols;
				var v0 = j / (float)rows;
				var v1 = (j + 1) / (float)rows;
				var y0 = Mathf.Lerp(0f, -drop, v0);
				var y1 = Mathf.Lerp(0f, -drop, v1);
				var z0 = Mathf.Lerp(-0.05f, -depth, v0);
				var z1 = Mathf.Lerp(-0.05f, -depth, v1);
				cloth.Quad(
					new Vector3(Mathf.Lerp(-hw, hw, u0), y0, z0),
					new Vector3(Mathf.Lerp(-hw, hw, u1), y0, z0),
					new Vector3(Mathf.Lerp(-hw, hw, u1), y1, z1),
					new Vector3(Mathf.Lerp(-hw, hw, u0), y1, z1),
					explicitUv: true,
					uvA: new Vector2(u0, v0), uvB: new Vector2(u1, v0),
					uvC: new Vector2(u1, v1), uvD: new Vector2(u0, v1));
			}
		}

		var awningRoot = new Node3D { Name = "Awning", Position = hinge };
		root.AddChild(awningRoot);
		awningRoot.AddChild(new MeshInstance3D
		{
			Name = "Frame",
			Mesh = frame.Build(),
			MaterialOverride = MaterialLibrary.Wood(new Color(0.28f, 0.18f, 0.12f))
		});
		awningRoot.AddChild(new MeshInstance3D
		{
			Name = "Cloth",
			Mesh = cloth.Build(),
			MaterialOverride = MaterialLibrary.Cloth(
				rng.Pick(SignTones).Lightened(0.15f), rng.Range(0f, 100f), slits: 0, slitStart: 1f, markRows: 1),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		});
	}

	private static void WaterTank(MeshKit k, Vector3 basePos)
	{
		// Legs
		foreach (var (dx, dz) in new[] { (-0.5f, -0.4f), (0.5f, -0.4f), (-0.5f, 0.4f), (0.5f, 0.4f) })
		{
			k.Box(basePos + new Vector3(dx, 0.35f, dz), new Vector3(0.07f, 0.7f, 0.07f));
		}

		k.Box(basePos + new Vector3(0f, 1.10f, 0f), new Vector3(1.3f, 0.8f, 1.0f), new Vector2(2f, 2f));
		k.Box(basePos + new Vector3(0f, 1.54f, 0f), new Vector3(1.36f, 0.08f, 1.06f), new Vector2(2f, 2f));
		k.Cylinder(basePos + new Vector3(0.5f, 0.7f, 0f), basePos + new Vector3(0.5f, 0.02f, 0f), 0.035f, 0.035f, 6);
	}
}
