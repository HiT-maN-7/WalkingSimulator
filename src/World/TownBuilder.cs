using Godot;
using SmolProject.Audio;
using SmolProject.Player;
using SmolProject.UI;
using SmolProject.World.Gen;

namespace SmolProject.World;

/// <summary>
/// Lays out the town. One continuous place rather than detached modules: you can
/// walk the whole spine from the station forecourt, up the shopping street,
/// through the crossing, along the canal and up the shrine steps without a seam —
/// and now turn off it, into the covered arcade, out to the east junction and its
/// back lanes, or west to the park and the water.
///
/// Districts (all on a 2 m grid; the spine runs along Z, the cross axis along X):
///   +62 .. +40   station forecourt, bus stop, vending bank
///   +40 .. +10   shopping street (sakura tunnel, noren, shutters)
///   +34 .. +17   covered market arcade, running east off the shopping street
///   +10 .. -10   central crossing, konbini, utility poles
///   -10 .. -34   canal street, guard rail, weeping cherries
///   -33 .. -80   shrine precinct: torii, sandō, komainu, haiden, honden
///   x +26..+52   east junction, back lanes, houses, pocket park
///   x -24..-50   west park: pond, shelter, grove, shoreline
///   side branch  back alley behind the shops
/// </summary>
public partial class TownBuilder : Node3D
{
	[Export] public ulong Seed { get; set; } = 20260402;

	/// <summary>Build only the central crossing district (fast iteration).</summary>
	[Export] public bool SliceOnly { get; set; }

	[Export(PropertyHint.Range, "0,24,0.05")] public float StartHour { get; set; } = 7.5f;

	/// <summary>People walking the streets. Off is a useful A/B for performance.</summary>
	[Export] public bool Pedestrians { get; set; } = true;

	private Rng _rng = null!;
	private PedestrianDirector _crowd = null!;

	// Pavement height, used constantly when placing props and routes.
	private const float Walk = StreetKit.KerbHeight;

	public override void _Ready()
	{
		Name = "Town";
		_rng = new Rng(Seed);

		TimeOfDay.ResetRegistrations();
		WindMaterialSync.Reset();
		TreeBuilder.ResetCache();
		PedestrianKit.ResetCache();

		var sky = BuildAtmosphere();
		_director = new UI.GameDirector { Name = "GameDirector" };
		AddChild(_director);

		_crowd = new PedestrianDirector { Seed = Seed ^ 0xC0FFEE };

		BuildGround();
		BuildDistrictCrossing();

		if (!SliceOnly)
		{
			BuildDistrictShoppingStreet();
			BuildDistrictStation();
			BuildDistrictMarketArcade();
			BuildDistrictEastJunction();
			BuildDistrictEastLanes();
			BuildDistrictCanal();
			BuildDistrictShrine();
			BuildDistrictWestPark();
			BuildBackAlley();
			AddChild(DistantScenery.Build(Seed ^ 0x5EED));
		}

		BuildVfx();
		SpawnPlayerAndUi();

		if (Pedestrians)
		{
			BuildCrowd();
			AddChild(_crowd);
		}

		sky.Apply();
	}

	// --------------------------------------------------------------- atmosphere

	private TimeOfDay BuildAtmosphere()
	{
		var skyMat = AtmosphereFactory.CreateSkyMaterial();
		var worldEnv = new WorldEnvironment
		{
			Name = "WorldEnvironment",
			Environment = AtmosphereFactory.CreateEnvironment(skyMat)
		};
		AddChild(worldEnv);

		var sun = AtmosphereFactory.CreateSun();
		var moon = AtmosphereFactory.CreateMoon();
		var fill = AtmosphereFactory.CreateSkyFill();
		AddChild(sun);
		AddChild(moon);
		AddChild(fill);
		AddChild(new WindGlobals
		{
			Name = "Wind",
			BaseStrength = 0.62f,
			GustMultiplier = 2.8f,
			GustIntervalMin = 4.5f,
			GustIntervalMax = 11f
		});
		AddChild(new WindMaterialSync { Name = "WindMaterialSync" });

		var tod = new TimeOfDay { Name = "TimeOfDay", Hour = StartHour };
		tod.Initialize(worldEnv, sun, moon, fill, skyMat);
		AddChild(tod);
		return tod;
	}

	// ------------------------------------------------------------------- ground

	private void BuildGround()
	{
		// One wide apron under everything, so no district ever drops into space.
		StreetKit.GroundPatch(this, new Vector3(2f, 0f, -6f), new Vector2(136f, 214f),
			MaterialLibrary.PackedEarth(), SurfaceType.Dirt, -0.02f, 0f, "Apron");

		if (SliceOnly)
		{
			return;
		}

		// Green fields at the rim: they read as the edge of cultivation rather
		// than as the edge of the map, and they stop the horizon being one brown
		// band in every direction.
		ParkKit.Lawn(this, new Vector3(0f, 0f, 96f), new Vector2(150f, 60f), Seed ^ 601);
		ParkKit.Lawn(this, new Vector3(0f, 0f, -112f), new Vector2(150f, 60f), Seed ^ 602);
		ParkKit.Lawn(this, new Vector3(90f, 0f, 0f), new Vector2(60f, 190f), Seed ^ 603);
		ParkKit.Lawn(this, new Vector3(-56f, 0f, -46f), new Vector2(40f, 90f), Seed ^ 604);

		BuildTreeline();
	}

	/// <summary>
	/// A ring of tall trees around the whole town. Without it every long view ends
	/// in a flat band of ground meeting the sky; with it the streets always close
	/// on something, which is what a valley town actually looks like.
	/// </summary>
	private void BuildTreeline()
	{
		var root = new Node3D { Name = "Treeline" };
		AddChild(root);

		for (var i = 0; i < 30; i++)
		{
			var a = i / 30f * Mathf.Tau + _rng.Jitter(0.08f);
			var r = _rng.Range(62f, 84f);
			var p = new Vector3(Mathf.Cos(a) * r + 6f, 0f, Mathf.Sin(a) * r * 1.15f - 8f);

			// Keep the shrine axis and the station approach clear.
			if (Mathf.Abs(p.X) < 16f && p.Z < -70f)
			{
				continue;
			}

			var profile = (i % 3) switch
			{
				0 => TreeBuilder.Profile.Cedar(),
				1 => TreeBuilder.Profile.Camphor(),
				_ => TreeBuilder.Profile.BlackPine()
			};
			PlantTree(root, p, profile);
		}
	}

	// -------------------------------------------------------------- crossing

	private void BuildDistrictCrossing()
	{
		var root = new Node3D { Name = "D_Crossing" };
		AddChild(root);

		StreetKit.Crossing(root, Vector3.Zero, Seed ^ 11);
		// North-south spine through the junction, and the east-west cross street.
		StreetKit.Street(root, new Vector3(0f, 0f, -17.3f), 24f, 0f, seed: Seed ^ 21);
		StreetKit.Street(root, new Vector3(0f, 0f, 17.3f), 24f, 0f, seed: Seed ^ 22);
		StreetKit.Street(root, new Vector3(-16f, 0f, 0f), 22f, 90f, seed: Seed ^ 23);
		StreetKit.Street(root, new Vector3(16f, 0f, 0f), 22f, 90f, seed: Seed ^ 24);

		BuildingKit.Konbini(root, new Vector3(12.6f, 0f, 6.2f), 90f, Seed ^ 31);

		// Corner shops framing the junction.
		BuildingKit.Machiya(root, new Vector3(-10.4f, 0f, 8.2f), -90f, 7.5f, 8.0f, 2, Seed ^ 41, shopfront: true);
		BuildingKit.Machiya(root, new Vector3(-10.6f, 0f, -8.6f), -90f, 8.0f, 8.5f, 2, Seed ^ 42);
		BuildingKit.Apartment(root, new Vector3(11.2f, 0f, -10.5f), 90f, 10.5f, 9.5f, 4, Seed ^ 43);

		// Utility poles carrying the cable web that defines the skyline.
		var poles = new[]
		{
			new Vector3(5.1f, 0f, 5.4f),
			new Vector3(-5.3f, 0f, -5.2f),
			new Vector3(5.2f, 0f, -16.4f),
			new Vector3(-5.2f, 0f, 16.8f)
		};
		foreach (var p in poles)
		{
			PropKit.UtilityPole(root, p, _rng.Range(0f, 360f), Rng.SeedFrom(p, 3));
		}

		PropKit.CableRun(root, poles[0] + new Vector3(0f, 6.55f, 0f), poles[1] + new Vector3(0f, 6.7f, 0f), 5, 0.55f);
		PropKit.CableRun(root, poles[0] + new Vector3(0f, 6.35f, 0f), poles[2] + new Vector3(0f, 6.5f, 0f), 4, 0.75f);
		PropKit.CableRun(root, poles[1] + new Vector3(0f, 6.5f, 0f), poles[3] + new Vector3(0f, 6.4f, 0f), 4, 0.85f);

		PropKit.TrafficMirror(root, new Vector3(-5.6f, 0f, 5.6f), 135f);
		PropKit.VendingBank(root, new Vector3(6.4f, 0f, 8.4f), 180f, 2, Seed ^ 51);
		PropKit.Bench(root, new Vector3(-6.1f, Walk, 3.4f), 90f);
		PropKit.TrashPair(root, new Vector3(6.2f, Walk, 5.2f), 180f);
		PropKit.BicycleRow(root, new Vector3(-6.3f, Walk, -3.0f), 0f, 3, Seed ^ 61);
		PropKit.StreetLamp(root, new Vector3(5.6f, 0f, -5.5f), 0f);
		PropKit.StreetLamp(root, new Vector3(-5.6f, 0f, 12.5f), 0f);

		// Sakura around the junction: the canopy the whole look hangs on.
		PlantTree(root, new Vector3(-6.4f, Walk, 6.9f), TreeBuilder.Profile.Old());
		PlantTree(root, new Vector3(6.6f, Walk, -7.2f), TreeBuilder.Profile.Street());
		PlantTree(root, new Vector3(-6.5f, Walk, -7.0f), TreeBuilder.Profile.Street());
		PlantTree(root, new Vector3(6.5f, Walk, 12.4f), TreeBuilder.Profile.Ginkgo());

		StreetKit.PetalDrift(root, new Vector3(-4.9f, Walk, 4.2f), new Vector2(2.2f, 3.4f), Seed ^ 71);
		StreetKit.PetalDrift(root, new Vector3(4.95f, 0.02f, -3.1f), new Vector2(1.6f, 2.8f), Seed ^ 72);
	}

	// -------------------------------------------------------- shopping street

	private void BuildDistrictShoppingStreet()
	{
		var root = new Node3D { Name = "D_Shopping" };
		AddChild(root);

		StreetKit.Street(root, new Vector3(0f, 0f, 27f), 16f, 0f, seed: Seed ^ 81);
		StreetKit.Street(root, new Vector3(0f, 0f, 40f), 12f, 0f, seed: Seed ^ 82);

		// Shop terrace west side, mixed frontages east side.
		var z = 21f;
		var i = 0;
		while (z < 45f)
		{
			var width = _rng.Range(4.4f, 6.8f);
			var floors = _rng.Chance(0.35f) ? 3 : 2;
			BuildingKit.Machiya(root, new Vector3(-9.0f, 0f, z + width * 0.5f), -90f, width, 7.5f, floors,
				Seed ^ (ulong)(100 + i), shopfront: true);
			z += width + _rng.Range(0.1f, 0.35f);
			i++;
		}

		z = 20f;
		i = 0;
		while (z < 45f)
		{
			var width = _rng.Range(5.0f, 8.0f);
			// Leave a gap where the arcade lane runs east off the street.
			if (z + width > 21.5f && z < 30.5f)
			{
				z = 30.5f;
				continue;
			}

			if (_rng.Chance(0.12f))
			{
				BuildingKit.Apartment(root, new Vector3(9.4f, 0f, z + width * 0.5f), 90f, width, 8.5f,
					_rng.RangeInt(3, 5), Seed ^ (ulong)(200 + i));
			}
			else
			{
				BuildingKit.Machiya(root, new Vector3(9.0f, 0f, z + width * 0.5f), 90f, width, 7.0f,
					2, Seed ^ (ulong)(300 + i), shopfront: true);
			}

			z += width + _rng.Range(0.1f, 0.4f);
			i++;
		}

		// The sakura tunnel: alternating trees down both pavements.
		for (var t = 0; t < 7; t++)
		{
			var tz = 19.5f + t * 3.9f;
			var side = t % 2 == 0 ? -1f : 1f;
			PlantTree(root, new Vector3(side * 6.45f, Walk, tz),
				t % 3 == 0 ? TreeBuilder.Profile.Old() : TreeBuilder.Profile.Street());
			if (t % 2 == 0)
			{
				PropKit.StreetLamp(root, new Vector3(-side * 5.7f, 0f, tz + 1.6f), 0f);
			}
		}

		for (var t = 0; t < 5; t++)
		{
			var tz = 21f + t * 5.2f;
			PropKit.PlanterBox(root, new Vector3(_rng.Chance(0.5f) ? -6.9f : 6.9f, Walk, tz),
				Rng.SeedFrom(new Vector3(0f, 0f, tz), 9));
		}

		PropKit.BicycleRow(root, new Vector3(6.5f, Walk, 24f), 180f, 5, Seed ^ 91);
		PropKit.BicycleRow(root, new Vector3(-6.5f, Walk, 33f), 0f, 4, Seed ^ 92);
		PropKit.VendingBank(root, new Vector3(-6.6f, 0f, 38.5f), 0f, 3, Seed ^ 93);
		PropKit.Bench(root, new Vector3(6.4f, Walk, 29f), -90f);
		PropKit.TrashPair(root, new Vector3(-6.4f, Walk, 41f), 0f);

		StreetKit.PetalDrift(root, new Vector3(-4.9f, Walk, 26f), new Vector2(2.0f, 5.5f), Seed ^ 101);
		StreetKit.PetalDrift(root, new Vector3(4.9f, Walk, 35f), new Vector2(1.8f, 4.5f), Seed ^ 102);
	}

	// ------------------------------------------------------------ market arcade

	/// <summary>
	/// 商店街 — the covered lane running east off the shopping street. Narrow
	/// frontages, no traffic, a roof of translucent panels and a permanent smell
	/// of fried batter.
	/// </summary>
	private void BuildDistrictMarketArcade()
	{
		var root = new Node3D { Name = "D_Arcade" };
		AddChild(root);

		const float laneZ = 25.5f;
		StreetKit.Street(root, new Vector3(17.5f, 0f, laneZ), 27f, 90f, seed: Seed ^ 201);

		// Two rows of small shops. The arcade is tight — 4 to 6 m frontages.
		foreach (var side in new[] { -1f, 1f })
		{
			var x = 13.5f;
			var i = 0;
			var rowZ = laneZ + side * 8.9f;
			while (x < 28.5f)
			{
				var width = _rng.Range(4.0f, 6.2f);
				var floors = _rng.Chance(0.3f) ? 3 : 2;
				// North row (higher Z) faces −Z; south row faces +Z. Both look at the lane.
				BuildingKit.Machiya(root, new Vector3(x + width * 0.5f, 0f, rowZ),
					side > 0f ? 0f : 180f, width, 7.5f, floors,
					Seed ^ (ulong)(410 + i + (side > 0f ? 40 : 0)), shopfront: true);
				x += width + _rng.Range(0.05f, 0.3f);
				i++;
			}
		}

		BuildingKit.ArcadeRoof(root, new Vector3(21.5f, 0f, laneZ), 19f, 9.6f, 5.0f, 90f, Seed ^ 211);

		// Arcade clutter: crates, bikes, a drinks machine, planters.
		PropKit.BicycleRow(root, new Vector3(15.5f, Walk, laneZ - 3.4f), 90f, 5, Seed ^ 221);
		PropKit.BicycleRow(root, new Vector3(25.0f, Walk, laneZ + 3.4f), -90f, 4, Seed ^ 222);
		PropKit.VendingBank(root, new Vector3(19.0f, Walk, laneZ + 3.6f), 180f, 2, Seed ^ 223);
		PropKit.CrateStack(root, new Vector3(22.5f, Walk, laneZ - 3.5f), 18f, Seed ^ 224);
		PropKit.CrateStack(root, new Vector3(27.0f, Walk, laneZ - 3.3f), -24f, Seed ^ 225);
		PropKit.TrashPair(root, new Vector3(17.0f, Walk, laneZ + 3.5f), 180f);
		PropKit.PlanterBox(root, new Vector3(24.0f, Walk, laneZ + 3.5f), Seed ^ 226);
		PropKit.PlanterBox(root, new Vector3(13.8f, Walk, laneZ - 3.5f), Seed ^ 227);
		PropKit.NoticeBoard(root, new Vector3(12.6f, Walk, laneZ + 3.2f), 200f, Seed ^ 228);

		// Where the arcade opens back onto daylight at its east end.
		PlantTree(root, new Vector3(30.2f, Walk, laneZ - 3.9f), TreeBuilder.Profile.Street());
		PlantTree(root, new Vector3(30.4f, Walk, laneZ + 4.1f), TreeBuilder.Profile.Young());
		StreetKit.PetalDrift(root, new Vector3(30.0f, Walk, laneZ + 2.6f), new Vector2(3.0f, 1.6f), Seed ^ 231);
	}

	// ----------------------------------------------------------- east junction

	private void BuildDistrictEastJunction()
	{
		var root = new Node3D { Name = "D_East" };
		AddChild(root);

		StreetKit.Crossing(root, new Vector3(34f, 0f, 0f), Seed ^ 301);
		StreetKit.Street(root, new Vector3(34f, 0f, 15f), 28f, 0f, seed: Seed ^ 302);
		StreetKit.Street(root, new Vector3(34f, 0f, -15f), 28f, 0f, seed: Seed ^ 303);
		StreetKit.Street(root, new Vector3(37.5f, 0f, 0f), 23f, 90f, seed: Seed ^ 304);

		// Bigger blocks here: this is where the town stopped being pretty and
		// started being useful.
		// Frontages sit just clear of the pavement edge: the N–S street reaches
		// x = 34 ± 4.78, and the cross street z = 0 ± 4.78.
		BuildingKit.Apartment(root, new Vector3(24.0f, 0f, -8.5f), -90f, 12f, 10f, 5, Seed ^ 311);
		BuildingKit.Apartment(root, new Vector3(43.6f, 0f, 10.5f), 90f, 11f, 9.5f, 4, Seed ^ 312);
		BuildingKit.Machiya(root, new Vector3(43.2f, 0f, -6.0f), 90f, 7.5f, 8.5f, 2, Seed ^ 313, shopfront: true);
		BuildingKit.Machiya(root, new Vector3(43.0f, 0f, -14.5f), 90f, 6.5f, 8.0f, 2, Seed ^ 314, shopfront: true);
		BuildingKit.Machiya(root, new Vector3(25.2f, 0f, 8.5f), -90f, 6.0f, 8.0f, 3, Seed ^ 315, shopfront: true);
		BuildingKit.Machiya(root, new Vector3(24.5f, 0f, 3.0f), -90f, 5.5f, 7.5f, 2, Seed ^ 316);
		BuildingKit.Konbini(root, new Vector3(45.8f, 0f, -1.0f), 90f, Seed ^ 317);
		BuildingKit.Apartment(root, new Vector3(22.0f, 0f, -19.5f), 180f, 10f, 9f, 4, Seed ^ 318);

		// Poles and the cable run that ties the two junctions together visually.
		var poles = new[]
		{
			new Vector3(29.2f, 0f, 5.4f),
			new Vector3(38.8f, 0f, -5.3f),
			new Vector3(29.2f, 0f, -16.5f),
			new Vector3(38.8f, 0f, 17.0f)
		};
		foreach (var p in poles)
		{
			PropKit.UtilityPole(root, p, _rng.Range(0f, 360f), Rng.SeedFrom(p, 4));
		}

		PropKit.CableRun(root, poles[0] + new Vector3(0f, 6.5f, 0f), poles[1] + new Vector3(0f, 6.6f, 0f), 5, 0.6f);
		PropKit.CableRun(root, poles[0] + new Vector3(0f, 6.3f, 0f), poles[3] + new Vector3(0f, 6.4f, 0f), 4, 0.8f);
		PropKit.CableRun(root, poles[1] + new Vector3(0f, 6.4f, 0f), poles[2] + new Vector3(0f, 6.5f, 0f), 4, 0.85f);
		// The long span back toward the central crossing.
		PropKit.CableRun(root, new Vector3(29.2f, 6.4f, 5.4f), new Vector3(5.1f, 6.35f, 5.4f), 3, 1.6f);

		PropKit.TrafficMirror(root, new Vector3(29.4f, 0f, 5.8f), 45f);
		PropKit.StreetLamp(root, new Vector3(38.6f, 0f, 5.5f), 0f);
		PropKit.StreetLamp(root, new Vector3(29.4f, 0f, -6.0f), 0f);
		PropKit.StreetLamp(root, new Vector3(38.6f, 0f, -18f), 0f);
		PropKit.VendingBank(root, new Vector3(30.0f, Walk, -2.0f), 90f, 3, Seed ^ 321);
		PropKit.Bench(root, new Vector3(38.4f, Walk, 3.0f), -90f);
		PropKit.TrashPair(root, new Vector3(38.5f, Walk, -9.0f), -90f);
		PropKit.BicycleRow(root, new Vector3(30.0f, Walk, 13f), 90f, 6, Seed ^ 322);

		PlantTree(root, new Vector3(29.3f, Walk, 12.0f), TreeBuilder.Profile.Ginkgo());
		PlantTree(root, new Vector3(38.7f, Walk, -12.0f), TreeBuilder.Profile.Ginkgo());
		PlantTree(root, new Vector3(38.7f, Walk, 12.5f), TreeBuilder.Profile.Street());
		PlantTree(root, new Vector3(29.3f, Walk, -11.0f), TreeBuilder.Profile.Maple());
	}

	/// <summary>The quiet residential grid behind the east junction.</summary>
	private void BuildDistrictEastLanes()
	{
		var root = new Node3D { Name = "D_EastLanes" };
		AddChild(root);

		// Two narrow lanes, no pavements — a Japanese back street is just tarmac.
		StreetKit.Street(root, new Vector3(48f, 0f, 14f), 30f, 0f,
			sidewalkLeft: false, sidewalkRight: false, seed: Seed ^ 401);
		StreetKit.Street(root, new Vector3(44f, 0f, -24f), 22f, 90f,
			sidewalkLeft: false, sidewalkRight: false, seed: Seed ^ 402);
		StreetKit.GroundPatch(root, new Vector3(48f, 0f, 30f), new Vector2(6f, 8f),
			MaterialLibrary.Asphalt(2.4f, 0.4f), SurfaceType.Asphalt, 0.005f, 0f, "LaneEnd");

		// Houses down both sides, no shopfronts: this is where people live.
		// Only 6.5 m of land between the junction street and the lane, so the west
		// row is shallow; the east row can be a normal depth.
		for (var i = 0; i < 5; i++)
		{
			var z = 3.5f + i * 6.6f;
			BuildingKit.Machiya(root, new Vector3(41.8f, 0f, z), -90f, _rng.Range(5.2f, 6.4f), 6.0f,
				_rng.Chance(0.3f) ? 3 : 2, Seed ^ (ulong)(420 + i));
			if (_rng.Chance(0.8f))
			{
				BuildingKit.Machiya(root, new Vector3(54.6f, 0f, z + 2.4f), 90f, _rng.Range(5.0f, 6.6f), 7.0f, 2,
					Seed ^ (ulong)(440 + i));
			}
		}

		for (var i = 0; i < 3; i++)
		{
			var x = 36.5f + i * 7.2f;
			BuildingKit.Machiya(root, new Vector3(x, 0f, -32.5f), 180f, _rng.Range(5.4f, 6.8f), 7.0f, 2,
				Seed ^ (ulong)(460 + i));
			BuildingKit.Shed(root, new Vector3(x + 1.5f, 0f, -16.5f), 0f, _rng.Range(3.0f, 4.2f), Seed ^ (ulong)(470 + i));
		}

		// Garden walls, pots and the clutter of a lived-in lane.
		BuildingKit.AlleyWall(root, new Vector3(51.5f, 0f, -14.0f), 0f, 12f, 2.2f, Seed ^ 481);
		PropKit.PlanterBox(root, new Vector3(44.2f, 0f, 6.5f), Seed ^ 482);
		PropKit.PlanterBox(root, new Vector3(44.2f, 0f, 19.0f), Seed ^ 483);
		PropKit.CrateStack(root, new Vector3(51.8f, 0f, 9.0f), 12f, Seed ^ 484);
		PropKit.TrashPair(root, new Vector3(44.4f, 0f, 26f), 90f);
		PropKit.BicycleRow(root, new Vector3(51.6f, 0f, 21f), -90f, 3, Seed ^ 485);
		PropKit.StreetLamp(root, new Vector3(44.5f, 0f, 12f), -90f, wallMounted: false);
		PropKit.AirConUnit(root, new Vector3(51.3f, 2.3f, 4.0f), -90f);

		// A pocket park at the end of the lane: bamboo, a bench, nothing else.
		ParkKit.Lawn(root, new Vector3(50f, 0f, 34f), new Vector2(20f, 16f), Seed ^ 491);
		ParkKit.Rockery(root, new Vector3(53f, 0f, 33f), 3.2f, Seed ^ 492);
		PlantTree(root, new Vector3(46.5f, 0f, 33.5f), TreeBuilder.Profile.Bamboo());
		PlantTree(root, new Vector3(48.5f, 0f, 36.5f), TreeBuilder.Profile.Bamboo());
		PlantTree(root, new Vector3(52.0f, 0f, 37.5f), TreeBuilder.Profile.Bamboo());
		PlantTree(root, new Vector3(55.0f, 0f, 31.0f), TreeBuilder.Profile.Ginkgo());
		PlantTree(root, new Vector3(44.5f, 0f, 30.5f), TreeBuilder.Profile.Maple());
		PropKit.Bench(root, new Vector3(50f, 0f, 30.5f), 0f);
		PropKit.StoneLantern(root, new Vector3(53.5f, 0f, 36.5f), 30f);
	}

	// ---------------------------------------------------------------- station

	private void BuildDistrictStation()
	{
		var root = new Node3D { Name = "D_Station" };
		AddChild(root);

		StreetKit.GroundPatch(root, new Vector3(0f, 0f, 55f), new Vector2(30f, 20f),
			MaterialLibrary.Sidewalk(), SurfaceType.Concrete, Walk, 0f, "Forecourt");

		BuildingKit.StationBuilding(root, new Vector3(0f, Walk, 63.5f), 0f, Seed ^ 111);
		PropKit.BusShelter(root, new Vector3(-8.5f, Walk, 52.5f), 90f, Seed ^ 112);
		PropKit.VendingBank(root, new Vector3(8.6f, Walk, 54f), 250f, 3, Seed ^ 113);
		PropKit.Bench(root, new Vector3(-3.2f, Walk, 51.5f), 0f);
		PropKit.Bench(root, new Vector3(3.2f, Walk, 51.5f), 0f);
		PropKit.BicycleRow(root, new Vector3(-11f, Walk, 58f), 90f, 8, Seed ^ 114);
		PropKit.TrashPair(root, new Vector3(6.5f, Walk, 50.5f), 200f);
		PropKit.NoticeBoard(root, new Vector3(-6.0f, Walk, 49.5f), 15f, Seed ^ 115);

		for (var i = 0; i < 4; i++)
		{
			var x = -11f + i * 7.3f;
			PlantTree(root, new Vector3(x, Walk, 47.5f), TreeBuilder.Profile.Young());
		}

		PlantTree(root, new Vector3(-12.5f, Walk, 56f), TreeBuilder.Profile.Old());
		PlantTree(root, new Vector3(13.5f, Walk, 57f), TreeBuilder.Profile.Ginkgo());
		PlantTree(root, new Vector3(15.5f, 0f, 45f), TreeBuilder.Profile.Camphor());
	}

	// ------------------------------------------------------------------ canal

	private void BuildDistrictCanal()
	{
		var root = new Node3D { Name = "D_Canal" };
		AddChild(root);

		StreetKit.Street(root, new Vector3(0f, 0f, -30f), 16f, 0f, sidewalkLeft: false, seed: Seed ^ 121);
		BuildingKit.Canal(root, new Vector3(-8.5f, 0f, -30f), 26f, Seed ^ 122);

		for (var i = 0; i < 5; i++)
		{
			var z = -22f - i * 4.2f;
			PlantTree(root, new Vector3(-6.6f, Walk, z), TreeBuilder.Profile.Weeping3());
		}

		PlantTree(root, new Vector3(-11.5f, 0f, -20f), TreeBuilder.Profile.Maple());
		PlantTree(root, new Vector3(-11.8f, 0f, -41f), TreeBuilder.Profile.Maple());

		PropKit.GuardRail(root, new Vector3(-6.05f, 0f, -30f), 0f, 24f);
		PropKit.Bench(root, new Vector3(-5.4f, 0f, -27f), 90f);
		PropKit.StreetLamp(root, new Vector3(5.6f, 0f, -26f), 0f);
		PropKit.StreetLamp(root, new Vector3(5.6f, 0f, -36f), 0f);

		BuildingKit.Machiya(root, new Vector3(9.2f, 0f, -24f), 90f, 6.0f, 8.0f, 2, Seed ^ 131, shopfront: true);
		BuildingKit.Machiya(root, new Vector3(10.0f, 0f, -32f), 90f, 7.5f, 8.5f, 2, Seed ^ 132, shopfront: true);
		BuildingKit.Machiya(root, new Vector3(9.2f, 0f, -39.5f), 90f, 6.5f, 8.0f, 2, Seed ^ 133, shopfront: true);

		StreetKit.PetalDrift(root, new Vector3(-5.3f, 0f, -33f), new Vector2(1.4f, 6f), Seed ^ 141);

		// The lane that runs east from the canal end toward the houses.
		StreetKit.Street(root, new Vector3(20f, 0f, -46f), 28f, 90f,
			sidewalkLeft: false, sidewalkRight: false, seed: Seed ^ 145);
		PropKit.StreetLamp(root, new Vector3(16f, 0f, -43.5f), 0f);
		PlantTree(root, new Vector3(24f, 0f, -43.0f), TreeBuilder.Profile.Street());
		PlantTree(root, new Vector3(31f, 0f, -49.5f), TreeBuilder.Profile.BlackPine());
	}

	// ----------------------------------------------------------------- shrine

	private void BuildDistrictShrine()
	{
		var root = new Node3D { Name = "D_Shrine" };
		AddChild(root);

		StreetKit.GroundPatch(root, new Vector3(0f, 0f, -58f), new Vector2(58f, 58f),
			MaterialLibrary.PackedEarth(), SurfaceType.Dirt, 0.008f, 0f, "ShrineGround");

		ShrineKit.Precinct(root, new Vector3(0f, 0f, -46f), Seed ^ 151);

		// The shinboku: the old camphor the shrine was probably built around.
		var shinboku = new Vector3(-11.5f, 0f, -60f);
		PlantTree(root, shinboku, TreeBuilder.Profile.Camphor());
		PropKit.Shimenawa(root, shinboku + new Vector3(0f, 2.1f, 0.85f), 1.9f);
		PropKit.StoneLantern(root, shinboku + new Vector3(2.6f, 0f, 1.4f), 40f);

		// Cedars behind the hall: the dark wall that closes the town off.
		for (var i = 0; i < 9; i++)
		{
			var a = i / 9f * Mathf.Pi + Mathf.Pi * 0.05f;
			var r = _rng.Range(15f, 23f);
			PlantTree(root, new Vector3(-Mathf.Cos(a) * r, 0f, -74f - Mathf.Sin(a) * r * 0.45f),
				TreeBuilder.Profile.Cedar());
		}

		// Pines flanking the approach — the shrine tree, planted in pairs.
		PlantTree(root, new Vector3(-8.5f, 0f, -40f), TreeBuilder.Profile.BlackPine());
		PlantTree(root, new Vector3(8.5f, 0f, -40f), TreeBuilder.Profile.BlackPine());
		PlantTree(root, new Vector3(-10.5f, 0f, -52f), TreeBuilder.Profile.BlackPine());
		PlantTree(root, new Vector3(10.5f, 0f, -52f), TreeBuilder.Profile.BlackPine());

		// A mixed grove ringing the precinct.
		for (var i = 0; i < 16; i++)
		{
			var a = i / 16f * Mathf.Tau;
			var r = _rng.Range(17f, 27f);
			var p = new Vector3(Mathf.Cos(a) * r, 0f, -58f + Mathf.Sin(a) * r * 0.75f);
			if (Mathf.Abs(p.X) < 9f && p.Z > -70f)
			{
				continue;
			}

			var profile = (i % 4) switch
			{
				0 => TreeBuilder.Profile.Old(),
				1 => TreeBuilder.Profile.Maple(),
				2 => TreeBuilder.Profile.Camphor(),
				_ => TreeBuilder.Profile.Street()
			};
			PlantTree(root, p, profile);
		}

		// Plum trees by the approach — they flower before the sakura does.
		PlantTree(root, new Vector3(-7.5f, 0f, -34f), TreeBuilder.Profile.Plum());
		PlantTree(root, new Vector3(7.0f, 0f, -33f), TreeBuilder.Profile.Plum());
		PlantTree(root, new Vector3(-13f, 0f, -44f), TreeBuilder.Profile.Bamboo());
		PlantTree(root, new Vector3(13f, 0f, -45f), TreeBuilder.Profile.Bamboo());

		StreetKit.PetalDrift(root, new Vector3(-4.2f, 0.02f, -37f), new Vector2(2.2f, 4.5f), Seed ^ 152);
	}

	// -------------------------------------------------------------- west park

	private void BuildDistrictWestPark()
	{
		var root = new Node3D { Name = "D_Park" };
		AddChild(root);

		// The street out to the park, continuing the cross street west.
		StreetKit.Street(root, new Vector3(-34f, 0f, 0f), 22f, 90f, seed: Seed ^ 501);

		ParkKit.Lawn(root, new Vector3(-34f, 0f, 16f), new Vector2(34f, 34f), Seed ^ 502);
		ParkKit.Lawn(root, new Vector3(-34f, 0f, -16f), new Vector2(30f, 26f), Seed ^ 503);

		ParkKit.Pond(root, new Vector3(-35f, 0f, 17f), new Vector2(15f, 11f), Seed ^ 504);
		ParkKit.Azumaya(root, new Vector3(-25.5f, 0f, 22f), -35f);
		ParkKit.SteppingStones(root, new Vector3(-25f, 0.02f, 8f), new Vector3(-32f, 0.02f, 24f), Seed ^ 505);
		ParkKit.SteppingStones(root, new Vector3(-32f, 0.02f, 24f), new Vector3(-42f, 0.02f, 26f), Seed ^ 506);
		ParkKit.Rockery(root, new Vector3(-43f, 0f, 12f), 4.5f, Seed ^ 507);
		ParkKit.Rockery(root, new Vector3(-27f, 0f, -14f), 3.5f, Seed ^ 508);

		// Planting: the park is where the species mix is most obvious.
		PlantTree(root, new Vector3(-28f, 0f, 12f), TreeBuilder.Profile.Weeping3());
		PlantTree(root, new Vector3(-41f, 0f, 22f), TreeBuilder.Profile.Weeping3());
		PlantTree(root, new Vector3(-31f, 0f, 27f), TreeBuilder.Profile.Old());
		PlantTree(root, new Vector3(-44f, 0f, 6f), TreeBuilder.Profile.BlackPine());
		PlantTree(root, new Vector3(-25f, 0f, 30f), TreeBuilder.Profile.BlackPine());
		PlantTree(root, new Vector3(-38f, 0f, 30f), TreeBuilder.Profile.Camphor());
		PlantTree(root, new Vector3(-46f, 0f, 18f), TreeBuilder.Profile.Cedar());
		PlantTree(root, new Vector3(-47f, 0f, 26f), TreeBuilder.Profile.Cedar());
		PlantTree(root, new Vector3(-30f, 0f, 4f), TreeBuilder.Profile.Maple());
		PlantTree(root, new Vector3(-40f, 0f, -4f), TreeBuilder.Profile.Maple());
		PlantTree(root, new Vector3(-24f, 0f, -10f), TreeBuilder.Profile.Ginkgo());
		PlantTree(root, new Vector3(-36f, 0f, -20f), TreeBuilder.Profile.Street());
		PlantTree(root, new Vector3(-43f, 0f, -18f), TreeBuilder.Profile.Bamboo());
		PlantTree(root, new Vector3(-45f, 0f, -22f), TreeBuilder.Profile.Bamboo());
		PlantTree(root, new Vector3(-41f, 0f, -24f), TreeBuilder.Profile.Bamboo());
		PlantTree(root, new Vector3(-28f, 0f, -22f), TreeBuilder.Profile.Plum());

		PropKit.Bench(root, new Vector3(-29.5f, 0f, 14f), -70f);
		PropKit.Bench(root, new Vector3(-40f, 0f, 10f), 60f);
		PropKit.Bench(root, new Vector3(-33f, 0f, -12f), 0f);
		PropKit.TrashPair(root, new Vector3(-26.5f, 0f, 8.5f), 45f);
		PropKit.StoneLantern(root, new Vector3(-30f, 0f, 20.5f), 25f);
		PropKit.StoneLantern(root, new Vector3(-40.5f, 0f, 14.5f), -40f);
		PropKit.StreetLamp(root, new Vector3(-26f, 0f, 4.5f), 0f);
		PropKit.StreetLamp(root, new Vector3(-26f, 0f, -8f), 0f);
		PropKit.NoticeBoard(root, new Vector3(-24.5f, 0f, 2.5f), 250f, Seed ^ 509);

		StreetKit.PetalDrift(root, new Vector3(-30f, 0.02f, 24f), new Vector2(3.5f, 3.0f), Seed ^ 510);
		StreetKit.PetalDrift(root, new Vector3(-41f, 0.02f, 9f), new Vector2(2.5f, 3.5f), Seed ^ 511);
	}

	// ------------------------------------------------------------------- alley

	private void BuildBackAlley()
	{
		var root = new Node3D { Name = "D_Alley" };
		AddChild(root);

		StreetKit.GroundPatch(root, new Vector3(-14.5f, 0f, 28f), new Vector2(3.0f, 26f),
			MaterialLibrary.Asphalt(1.5f, 0.45f), SurfaceType.Asphalt, 0.01f, 0f, "AlleyFloor");

		// Back walls of the shop terrace and a run of small sheds opposite.
		BuildingKit.AlleyWall(root, new Vector3(-12.9f, 0f, 28f), 90f, 26f, 7.0f, Seed ^ 161);
		for (var i = 0; i < 5; i++)
		{
			var z = 18f + i * 5.2f;
			BuildingKit.Shed(root, new Vector3(-17.4f, 0f, z), -90f, _rng.Range(3.2f, 4.6f), Seed ^ (ulong)(400 + i));
		}

		BuildingKit.AlleyWall(root, new Vector3(-15.2f, 0f, 14.6f), 0f, 6.5f, 5.5f, Seed ^ 162);
		BuildingKit.AlleyWall(root, new Vector3(-15.2f, 0f, 41.4f), 180f, 6.5f, 5.0f, Seed ^ 163);

		PropKit.VendingBank(root, new Vector3(-13.4f, 0f, 22f), -90f, 1, Seed ^ 171);
		PropKit.CrateStack(root, new Vector3(-16.3f, 0f, 26f), 20f, Seed ^ 172);
		PropKit.CrateStack(root, new Vector3(-13.6f, 0f, 33f), -35f, Seed ^ 173);
		PropKit.TrashPair(root, new Vector3(-16.4f, 0f, 30f), 90f);
		PropKit.AirConUnit(root, new Vector3(-13.3f, 2.4f, 25f), -90f);
		PropKit.AirConUnit(root, new Vector3(-13.3f, 3.9f, 31f), -90f);
		PropKit.StreetLamp(root, new Vector3(-13.3f, 0f, 36f), -90f, wallMounted: true);

		StreetKit.PetalDrift(root, new Vector3(-16.0f, 0.02f, 20f), new Vector2(1.2f, 3f), Seed ^ 181);
	}

	// --------------------------------------------------------------------- vfx

	private void BuildVfx()
	{
		AddChild(new PetalSystem
		{
			Name = "Petals",
			AreaSize = SliceOnly ? 26f : 34f,
			Ceiling = 8.5f
		});

		AddChild(new AmbienceDirector { Name = "Ambience" });
	}

	// ------------------------------------------------------------------ crowd

	/// <summary>
	/// Routes the townspeople walk. They are pavement polylines, deliberately not
	/// symmetrical: the arcade and the station are busy, the shrine has two people
	/// on it, the back lanes have one.
	/// </summary>
	private void BuildCrowd()
	{
		if (SliceOnly)
		{
			_crowd.AddRoute(new[]
			{
				new Vector3(-6.2f, Walk, 12f), new Vector3(-6.2f, Walk, -12f),
				new Vector3(6.2f, Walk, -12f), new Vector3(6.2f, Walk, 12f)
			}, 4);
			return;
		}

		// The spine: station forecourt down the shopping street to the crossing.
		_crowd.AddRoute(new[]
		{
			new Vector3(-6.3f, Walk, 48f), new Vector3(-6.3f, Walk, 20f),
			new Vector3(-6.3f, Walk, 6f), new Vector3(-6.3f, Walk, -8f),
			new Vector3(6.3f, Walk, -8f), new Vector3(6.3f, Walk, 8f),
			new Vector3(6.3f, Walk, 22f), new Vector3(6.3f, Walk, 46f),
			new Vector3(0f, Walk, 50f)
		}, 6);

		// Around the central crossing.
		_crowd.AddRoute(new[]
		{
			new Vector3(6.4f, Walk, 6.4f), new Vector3(6.4f, Walk, -6.4f),
			new Vector3(-6.4f, Walk, -6.4f), new Vector3(-6.4f, Walk, 6.4f)
		}, 3);

		// The arcade, both ways.
		_crowd.AddRoute(new[]
		{
			new Vector3(6.5f, Walk, 22.2f), new Vector3(14f, Walk, 22.2f),
			new Vector3(28f, Walk, 22.2f), new Vector3(31f, Walk, 25.5f),
			new Vector3(28f, Walk, 28.8f), new Vector3(14f, Walk, 28.8f),
			new Vector3(6.5f, Walk, 28.8f), new Vector3(4f, Walk, 25.5f)
		}, 6);

		// East junction and the cross street back toward town.
		_crowd.AddRoute(new[]
		{
			new Vector3(29.4f, Walk, 12f), new Vector3(29.4f, Walk, -4.5f),
			new Vector3(16f, Walk, -4.5f), new Vector3(8f, Walk, -4.5f),
			new Vector3(8f, Walk, 4.5f), new Vector3(20f, Walk, 4.5f),
			new Vector3(38.6f, Walk, 4.5f), new Vector3(38.6f, Walk, 14f)
		}, 4);

		// Canal walk.
		_crowd.AddRoute(new[]
		{
			new Vector3(6.3f, Walk, -20f), new Vector3(6.3f, Walk, -40f),
			new Vector3(2f, 0.02f, -44f), new Vector3(-4.5f, 0f, -34f),
			new Vector3(-4.5f, 0f, -22f)
		}, 3, pingPong: true);

		// Up the shrine approach and back down again.
		_crowd.AddRoute(new[]
		{
			new Vector3(1.6f, 0.02f, -33f), new Vector3(1.6f, 0.02f, -44f),
			new Vector3(1.6f, 0.02f, -56f), new Vector3(1.2f, 1.55f, -63f),
			new Vector3(1.2f, 1.55f, -66f)
		}, 3, pingPong: true);

		// The park.
		_crowd.AddRoute(new[]
		{
			new Vector3(-25f, 0.02f, 8f), new Vector3(-32f, 0.02f, 24f),
			new Vector3(-42f, 0.02f, 26f), new Vector3(-44f, 0.02f, 10f),
			new Vector3(-30f, 0.02f, 2f), new Vector3(-24f, Walk, 4.5f)
		}, 3);

		// The residential lane.
		_crowd.AddRoute(new[]
		{
			new Vector3(48f, 0.01f, 2f), new Vector3(48f, 0.01f, 28f),
			new Vector3(50f, 0.02f, 31f), new Vector3(48f, 0.01f, 28f)
		}, 2, pingPong: true);

		// People who are not going anywhere.
		_crowd.AddStanding(new Vector3(-6.7f, Walk, 51.0f), 20f);      // waiting for the bus
		_crowd.AddStanding(new Vector3(-10.4f, Walk, 55.6f), 200f);    // by the bike racks
		_crowd.AddStanding(new Vector3(9.6f, Walk, 3.4f), 250f);       // konbini forecourt
		_crowd.AddStanding(new Vector3(-6.9f, Walk, 30.5f), 265f);     // shop window
		_crowd.AddStanding(new Vector3(20.5f, Walk, 22.6f), 175f);     // arcade shopfront
		_crowd.AddStanding(new Vector3(24.8f, Walk, 28.4f), 8f);       // arcade, other side
		_crowd.AddStanding(new Vector3(4.9f, 0.02f, -51f), 185f);      // chozuya
		_crowd.AddStanding(new Vector3(-27.5f, 0f, 22.5f), 120f);      // park shelter
		_crowd.AddStanding(new Vector3(38.4f, Walk, 2.6f), 270f);      // bench, east junction
	}

	// ------------------------------------------------------------------ trees

	private void PlantTree(Node3D parent, Vector3 position, TreeBuilder.Profile profile)
	{
		var seed = Rng.SeedFrom(position, 17);
		// Vary every instance so a species reads as a species, not as a stamp.
		var varied = profile.Vary(seed);
		var tree = TreeBuilder.Build(varied, seed,
			TreeBuilder.BarkMaterial(varied.Species, position.Y),
			TreeBuilder.FoliageMaterial(varied.Species));
		tree.Position = position;
		tree.RotationDegrees = new Vector3(0f, new Rng(seed).Range(0f, 360f), 0f);
		parent.AddChild(tree);

		// A trunk collider so you cannot walk through the tree. Bamboo is a clump
		// of thin poles, so it gets one wider soft collider instead.
		var radius = varied.Form == TreeBuilder.Form.Bamboo
			? 0.8f
			: varied.TrunkRadius * 1.6f;
		var height = varied.Form == TreeBuilder.Form.Bamboo ? 2.5f : varied.Height * 0.5f;

		var body = new StaticBody3D { Name = "TrunkCollision", Position = position, CollisionLayer = 1, CollisionMask = 0 };
		body.AddChild(new CollisionShape3D
		{
			Position = new Vector3(0f, height * 0.5f, 0f),
			Shape = new CylinderShape3D { Radius = radius, Height = height }
		});
		parent.AddChild(body);
	}

	private void SpawnPlayerAndUi()
	{
		// You arrive at the station and walk into town; the spine runs south.
		var spawn = SliceOnly ? new Vector3(0.8f, 0.2f, 13f) : new Vector3(0.9f, 0.30f, 50f);

		var player = new PlayerController
		{
			Name = "Player",
			Position = spawn
		};
		AddChild(player);
		player.SetInitialFacing(180f);

		_director.Bind(player, GetNode<WorldEnvironment>("WorldEnvironment"));

		if (!SliceOnly)
		{
			AddChild(new DiscoveryDirector { Name = "Discoveries" });
		}
	}

	private UI.GameDirector _director = null!;
}
