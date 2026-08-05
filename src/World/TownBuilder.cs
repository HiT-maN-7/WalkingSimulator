using Godot;
using SmolProject.Audio;
using SmolProject.Player;
using SmolProject.UI;
using SmolProject.World.Gen;

namespace SmolProject.World;

/// <summary>
/// Lays out the town. One continuous place rather than detached modules: you can
/// walk the whole spine from the station forecourt, up the shopping street,
/// through the crossing, along the canal and up the shrine steps without a seam.
///
/// Districts (all on a 2 m grid, spine runs along Z):
///   +62 .. +40   station forecourt, bus stop, vending bank
///   +40 .. +10   shopping street (sakura tunnel, noren, shutters)
///   +10 .. -10   central crossing, konbini, utility poles
///   -10 .. -34   canal street, guard rail, weeping cherries
///   -34 .. -58   shrine approach, torii, stone lanterns, steps
///   side branch   back alley behind the shops
/// </summary>
public partial class TownBuilder : Node3D
{
	[Export] public ulong Seed { get; set; } = 20260402;

	/// <summary>Build only the central crossing district (fast iteration).</summary>
	[Export] public bool SliceOnly { get; set; }

	[Export(PropertyHint.Range, "0,24,0.05")] public float StartHour { get; set; } = 7.5f;

	private Rng _rng = null!;

	public override void _Ready()
	{
		Name = "Town";
		_rng = new Rng(Seed);

		TimeOfDay.ResetRegistrations();
		WindMaterialSync.Reset();

		var sky = BuildAtmosphere();
		_director = new UI.GameDirector { Name = "GameDirector" };
		AddChild(_director);
		BuildGround();
		BuildDistrictCrossing();

		if (!SliceOnly)
		{
			BuildDistrictShoppingStreet();
			BuildDistrictStation();
			BuildDistrictCanal();
			BuildDistrictShrine();
			BuildBackAlley();
			AddChild(DistantScenery.Build(Seed ^ 0x5EED));
		}

		BuildVfx();
		SpawnPlayerAndUi();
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
		// Wide continuous apron so districts never drop into empty space.
		StreetKit.GroundPatch(this, new Vector3(0f, 0f, 4f), new Vector2(220f, 260f),
			MaterialLibrary.PackedEarth(), SurfaceType.Dirt, -0.02f, 0f, "Apron");
		// Soft field rings beyond the streets so looking past shops isn't a cliff.
		StreetKit.GroundPatch(this, new Vector3(28f, 0f, 10f), new Vector2(36f, 120f),
			MaterialLibrary.PackedEarth(), SurfaceType.Dirt, -0.015f, 0f, "EastField");
		StreetKit.GroundPatch(this, new Vector3(-32f, 0f, 5f), new Vector2(28f, 100f),
			MaterialLibrary.PackedEarth(), SurfaceType.Dirt, -0.015f, 0f, "WestBank");
		StreetKit.GroundPatch(this, new Vector3(0f, 0f, 78f), new Vector2(70f, 40f),
			MaterialLibrary.PackedEarth(), SurfaceType.Dirt, -0.015f, 0f, "NorthField");
		StreetKit.GroundPatch(this, new Vector3(0f, 0f, -72f), new Vector2(80f, 45f),
			MaterialLibrary.PackedEarth(), SurfaceType.Dirt, -0.015f, 0f, "SouthGrove");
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
		PropKit.Bench(root, new Vector3(-6.1f, StreetKit.KerbHeight, 3.4f), 90f);
		PropKit.TrashPair(root, new Vector3(6.2f, StreetKit.KerbHeight, 5.2f), 180f);
		PropKit.BicycleRow(root, new Vector3(-6.3f, StreetKit.KerbHeight, -3.0f), 0f, 3, Seed ^ 61);
		PropKit.StreetLamp(root, new Vector3(5.6f, 0f, -5.5f), 0f);
		PropKit.StreetLamp(root, new Vector3(-5.6f, 0f, 12.5f), 0f);

		// Sakura around the junction: the canopy the whole look hangs on.
		PlantTree(root, new Vector3(-6.4f, StreetKit.KerbHeight, 6.9f), TreeBuilder.Profile.Old());
		PlantTree(root, new Vector3(6.6f, StreetKit.KerbHeight, -7.2f), TreeBuilder.Profile.Street());
		PlantTree(root, new Vector3(-6.5f, StreetKit.KerbHeight, -7.0f), TreeBuilder.Profile.Street());
		PlantTree(root, new Vector3(6.5f, StreetKit.KerbHeight, 12.4f), TreeBuilder.Profile.Street());

		StreetKit.PetalDrift(root, new Vector3(-4.9f, StreetKit.KerbHeight, 4.2f), new Vector2(2.2f, 3.4f), Seed ^ 71);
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
			PlantTree(root, new Vector3(side * 6.45f, StreetKit.KerbHeight, tz),
				t % 3 == 0 ? TreeBuilder.Profile.Old() : TreeBuilder.Profile.Street());
			if (t % 2 == 0)
			{
				PropKit.StreetLamp(root, new Vector3(-side * 5.7f, 0f, tz + 1.6f), 0f);
			}
		}

		for (var t = 0; t < 5; t++)
		{
			var tz = 21f + t * 5.2f;
			PropKit.PlanterBox(root, new Vector3(_rng.Chance(0.5f) ? -6.9f : 6.9f, StreetKit.KerbHeight, tz),
				Rng.SeedFrom(new Vector3(0f, 0f, tz), 9));
		}

		PropKit.BicycleRow(root, new Vector3(6.5f, StreetKit.KerbHeight, 24f), 180f, 5, Seed ^ 91);
		PropKit.BicycleRow(root, new Vector3(-6.5f, StreetKit.KerbHeight, 33f), 0f, 4, Seed ^ 92);
		PropKit.VendingBank(root, new Vector3(-6.6f, 0f, 38.5f), 0f, 3, Seed ^ 93);
		PropKit.Bench(root, new Vector3(6.4f, StreetKit.KerbHeight, 29f), -90f);
		PropKit.TrashPair(root, new Vector3(-6.4f, StreetKit.KerbHeight, 41f), 0f);

		StreetKit.PetalDrift(root, new Vector3(-4.9f, StreetKit.KerbHeight, 26f), new Vector2(2.0f, 5.5f), Seed ^ 101);
		StreetKit.PetalDrift(root, new Vector3(4.9f, StreetKit.KerbHeight, 35f), new Vector2(1.8f, 4.5f), Seed ^ 102);
	}

	// ---------------------------------------------------------------- station

	private void BuildDistrictStation()
	{
		var root = new Node3D { Name = "D_Station" };
		AddChild(root);

		StreetKit.GroundPatch(root, new Vector3(0f, 0f, 55f), new Vector2(30f, 20f),
			MaterialLibrary.Sidewalk(), SurfaceType.Concrete, StreetKit.KerbHeight, 0f, "Forecourt");

		BuildingKit.StationBuilding(root, new Vector3(0f, StreetKit.KerbHeight, 63.5f), 0f, Seed ^ 111);
		PropKit.BusShelter(root, new Vector3(-8.5f, StreetKit.KerbHeight, 52.5f), 90f, Seed ^ 112);
		PropKit.VendingBank(root, new Vector3(8.6f, StreetKit.KerbHeight, 54f), 250f, 3, Seed ^ 113);
		PropKit.Bench(root, new Vector3(-3.2f, StreetKit.KerbHeight, 51.5f), 0f);
		PropKit.Bench(root, new Vector3(3.2f, StreetKit.KerbHeight, 51.5f), 0f);
		PropKit.BicycleRow(root, new Vector3(-11f, StreetKit.KerbHeight, 58f), 90f, 8, Seed ^ 114);
		PropKit.TrashPair(root, new Vector3(6.5f, StreetKit.KerbHeight, 50.5f), 200f);
		PropKit.NoticeBoard(root, new Vector3(-6.0f, StreetKit.KerbHeight, 49.5f), 15f, Seed ^ 115);

		for (var i = 0; i < 4; i++)
		{
			var x = -11f + i * 7.3f;
			PlantTree(root, new Vector3(x, StreetKit.KerbHeight, 47.5f), TreeBuilder.Profile.Young());
		}

		PlantTree(root, new Vector3(-12.5f, StreetKit.KerbHeight, 56f), TreeBuilder.Profile.Old());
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
			PlantTree(root, new Vector3(-6.6f, StreetKit.KerbHeight, z), TreeBuilder.Profile.Weeping3());
		}

		PropKit.GuardRail(root, new Vector3(-6.05f, 0f, -30f), 0f, 24f);
		PropKit.Bench(root, new Vector3(-5.4f, 0f, -27f), 90f);
		PropKit.StreetLamp(root, new Vector3(5.6f, 0f, -26f), 0f);
		PropKit.StreetLamp(root, new Vector3(5.6f, 0f, -36f), 0f);

		BuildingKit.Machiya(root, new Vector3(9.2f, 0f, -24f), 90f, 6.0f, 8.0f, 2, Seed ^ 131, shopfront: true);
		BuildingKit.Machiya(root, new Vector3(10.0f, 0f, -32f), 90f, 7.5f, 8.5f, 2, Seed ^ 132, shopfront: true);
		BuildingKit.Machiya(root, new Vector3(9.2f, 0f, -39.5f), 90f, 6.5f, 8.0f, 2, Seed ^ 133, shopfront: true);

		StreetKit.PetalDrift(root, new Vector3(-5.3f, 0f, -33f), new Vector2(1.4f, 6f), Seed ^ 141);
	}

	// ----------------------------------------------------------------- shrine

	private void BuildDistrictShrine()
	{
		var root = new Node3D { Name = "D_Shrine" };
		AddChild(root);

		StreetKit.GroundPatch(root, new Vector3(0f, 0f, -50f), new Vector2(40f, 28f),
			MaterialLibrary.PackedEarth(), SurfaceType.Dirt, 0.01f, 0f, "Approach");
		StreetKit.GroundPatch(root, new Vector3(0f, 0f, -62f), new Vector2(32f, 18f),
			MaterialLibrary.PackedEarth(), SurfaceType.Dirt, 0.01f, 0f, "HallYard");

		BuildingKit.ShrineApproach(root, new Vector3(0f, 0f, -52f), Seed ^ 151);

		// A grove behind the shrine, dense and old.
		for (var i = 0; i < 14; i++)
		{
			var a = i / 14f * Mathf.Tau;
			var r = _rng.Range(10f, 18f);
			var p = new Vector3(Mathf.Cos(a) * r, 0f, -60f + Mathf.Sin(a) * r * 0.55f);
			if (Mathf.Abs(p.X) < 3.5f && p.Z > -62f)
			{
				continue;
			}

			PlantTree(root, p, i % 3 == 0 ? TreeBuilder.Profile.Old() : TreeBuilder.Profile.Street());
		}

		// Extra approach trees framing the path.
		PlantTree(root, new Vector3(-5.5f, 0f, -44f), TreeBuilder.Profile.Street());
		PlantTree(root, new Vector3(5.5f, 0f, -44f), TreeBuilder.Profile.Street());

		PropKit.StoneLantern(root, new Vector3(-2.6f, 0f, -47f), 12f);
		PropKit.StoneLantern(root, new Vector3(2.6f, 0f, -47f), -8f);
		PropKit.StoneLantern(root, new Vector3(-2.6f, 0f, -51f), -5f);
		PropKit.StoneLantern(root, new Vector3(2.6f, 0f, -51f), 6f);
		PropKit.Bench(root, new Vector3(-5.4f, 0f, -45f), 60f);
		PropKit.Bench(root, new Vector3(5.2f, 0f, -46f), -50f);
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

	private void PlantTree(Node3D parent, Vector3 position, TreeBuilder.Profile profile)
	{
		var seed = Rng.SeedFrom(position, 17);
		var tree = TreeBuilder.Build(profile, seed, MaterialLibrary.Bark(position.Y),
			SharedBlossom(), sparseEdge: false);
		tree.Position = position;
		tree.RotationDegrees = new Vector3(0f, new Rng(seed).Range(0f, 360f), 0f);
		parent.AddChild(tree);

		// A trunk collider so you cannot walk through the tree.
		var body = new StaticBody3D { Name = "TrunkCollision", Position = position, CollisionLayer = 1, CollisionMask = 0 };
		body.AddChild(new CollisionShape3D
		{
			Position = new Vector3(0f, profile.Height * 0.25f, 0f),
			Shape = new CylinderShape3D { Radius = profile.TrunkRadius * 1.5f, Height = profile.Height * 0.5f }
		});
		parent.AddChild(body);
	}

	private ShaderMaterial? _blossom;

	/// <summary>One blossom material for the whole town so the canopy batches.</summary>
	private ShaderMaterial SharedBlossom()
	{
		if (_blossom == null)
		{
			_blossom = MaterialLibrary.Blossom();
			WindMaterialSync.Register(_blossom);
		}

		return _blossom;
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
