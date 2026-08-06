using System.Collections.Generic;
using Godot;
using SmolProject.Audio;
using SmolProject.World.Gen;

namespace SmolProject.World;

/// <summary>
/// Owns the people. Routes are polylines along the pavements; each one gets a few
/// walkers spread along it plus, here and there, someone who just stands.
///
/// Everything is ticked from here rather than from each person's own _Process so
/// the update rate can fall off with distance: close by they animate every frame,
/// across the junction a few times a second, and out at the edge of town they
/// only keep walking.
/// </summary>
public partial class PedestrianDirector : Node3D
{
	private sealed class Route
	{
		public required Vector3[] Points;
		public bool PingPong;
		public int Count = 2;
	}

	private readonly List<Route> _routes = new();
	private readonly List<(Vector3 pos, float yaw)> _standing = new();
	private readonly List<Pedestrian> _people = new();
	private readonly List<float> _poseTimers = new();
	private readonly List<AudioStreamPlayer3D> _stepPool = new();

	private Camera3D? _camera;
	private int _stepCursor;
	private SurfaceAudioLibrary? _steps;

	[Export] public ulong Seed { get; set; } = 991_7717;

	/// <summary>A walked route. Points are world positions on the pavement.</summary>
	public void AddRoute(Vector3[] points, int count, bool pingPong = false)
	{
		if (points.Length >= 2)
		{
			_routes.Add(new Route { Points = points, Count = count, PingPong = pingPong });
		}
	}

	/// <summary>Somebody standing still — waiting, smoking, looking at a window.</summary>
	public void AddStanding(Vector3 position, float yawDegrees)
	{
		_standing.Add((position, yawDegrees));
	}

	public override void _Ready()
	{
		Name = "Pedestrians";
		var rng = new Rng(Seed);
		_steps = FootstepLibraryFactory.CreateDefault();

		foreach (var route in _routes)
		{
			for (var i = 0; i < route.Count; i++)
			{
				Spawn(rng.NextRaw(), Offset(route.Points, rng), route.PingPong);
			}
		}

		foreach (var (pos, yaw) in _standing)
		{
			var p = new Pedestrian { Name = $"Standing{_people.Count}", Position = pos };
			AddChild(p);
			p.Setup(rng.NextRaw(), new[] { pos }, false);
			p.Rotation = new Vector3(0f, Mathf.DegToRad(yaw), 0f);
			_people.Add(p);
			_poseTimers.Add(0f);
		}

		// A small pool of speakers, moved to whoever is closest as they step.
		for (var i = 0; i < 5; i++)
		{
			var player = new AudioStreamPlayer3D
			{
				Name = $"Step{i}",
				UnitSize = 3.5f,
				MaxDistance = 22f,
				VolumeDb = -19f,
				Bus = "Master"
			};
			AddChild(player);
			_stepPool.Add(player);
		}
	}

	/// <summary>Walk the same line but a little off it, so nobody treads a rut.</summary>
	private static Vector3[] Offset(Vector3[] points, Rng rng)
	{
		var lateral = rng.Range(-0.42f, 0.42f);
		var result = new Vector3[points.Length];
		for (var i = 0; i < points.Length; i++)
		{
			var prev = points[(i - 1 + points.Length) % points.Length];
			var next = points[(i + 1) % points.Length];
			var dir = next - prev;
			dir.Y = 0f;
			if (dir.LengthSquared() < 1e-4f)
			{
				dir = Vector3.Forward;
			}

			dir = dir.Normalized();
			var side = new Vector3(-dir.Z, 0f, dir.X);
			result[i] = points[i] + side * lateral;
		}

		return result;
	}

	private void Spawn(ulong seed, Vector3[] route, bool pingPong)
	{
		var p = new Pedestrian { Name = $"Walker{_people.Count}" };
		AddChild(p);
		p.Setup(seed, route, pingPong);
		p.FootPlanted += OnFootPlanted;
		_people.Add(p);
		_poseTimers.Add(0f);
	}

	private void OnFootPlanted(Vector3 position)
	{
		if (_camera == null || _steps == null)
		{
			return;
		}

		if (_camera.GlobalPosition.DistanceSquaredTo(position) > 18f * 18f)
		{
			return;
		}

		var player = _stepPool[_stepCursor];
		_stepCursor = (_stepCursor + 1) % _stepPool.Count;
		var clip = _steps.PickRandom(SurfaceType.Concrete);
		if (clip == null)
		{
			return;
		}

		player.GlobalPosition = position;
		player.Stream = clip;
		player.PitchScale = (float)GD.RandRange(0.92f, 1.12f);
		player.VolumeDb = -19f + (float)GD.RandRange(-2.0, 2.0);
		player.Play();
	}

	public override void _Process(double delta)
	{
		_camera ??= GetViewport().GetCamera3D();
		var camPos = _camera?.GlobalPosition ?? Vector3.Zero;
		var dt = (float)delta;

		for (var i = 0; i < _people.Count; i++)
		{
			var person = _people[i];
			var d2 = person.GlobalPosition.DistanceSquaredTo(camPos);

			// Pose rate falls off with distance; movement never stops.
			float interval;
			if (d2 < 26f * 26f)
			{
				interval = 0f;
			}
			else if (d2 < 55f * 55f)
			{
				interval = 1f / 15f;
			}
			else if (d2 < 110f * 110f)
			{
				interval = 1f / 5f;
			}
			else
			{
				interval = -1f;
			}

			var poseDelta = 0f;
			if (interval >= 0f)
			{
				_poseTimers[i] += dt;
				if (_poseTimers[i] >= interval)
				{
					poseDelta = _poseTimers[i];
					_poseTimers[i] = 0f;
				}
			}

			person.Tick(dt, poseDelta, camPos);
		}
	}
}
