using System.Collections.Generic;
using System.Linq;
using Godot;
using SmolProject.UI;

namespace SmolProject.World;

/// <summary>
/// The quiet goal of the game: find the places worth stopping at. Each district
/// and landmark has a radius; walk into it and it is written into the journal
/// with a line of text. No markers, no waypoints — you find them by looking.
/// </summary>
public partial class DiscoveryDirector : Node3D
{
	public sealed class Spot
	{
		public required string Id;
		public required string Name;
		public required string District;
		public required string Note;
		public required Vector3 Position;
		public float Radius = 7f;
		public bool Found;
		/// <summary>Only counts once the player is actually looking at it.</summary>
		public bool RequiresLineOfSight;
	}

	public static DiscoveryDirector? Instance { get; private set; }

	private readonly List<Spot> _spots = new();
	private Camera3D? _camera;
	private string _currentDistrict = string.Empty;
	private float _checkTimer;

	public IReadOnlyList<Spot> Spots => _spots;
	public int FoundCount => _spots.Count(s => s.Found);

	public override void _Ready()
	{
		Instance = this;
		BuildSpotList();
	}

	public override void _ExitTree()
	{
		if (Instance == this)
		{
			Instance = null;
		}
	}

	private void BuildSpotList()
	{
		void Add(string id, string name, string district, string note, Vector3 pos, float radius = 7f)
		{
			_spots.Add(new Spot { Id = id, Name = name, District = district, Note = note, Position = pos, Radius = radius });
		}

		Add("station", "The last train stop", "Station forecourt",
			"Two platforms, one clock, and a timetable that only fills half the board. Everyone here knows the 18:42 by its sound.",
			new Vector3(0f, 0f, 56f), 11f);

		Add("bus_stop", "Bus shelter", "Station forecourt",
			"The route map has been sun-bleached to a ghost. Someone has pencilled the real times underneath.",
			new Vector3(-8.5f, 0f, 52.5f), 5f);

		Add("promenade", "The blossom tunnel", "Shopping street",
			"Seven cherries on each side, planted the year the street was widened. For two weeks a year the road has a ceiling.",
			new Vector3(0f, 0f, 32f), 12f);

		Add("shutters", "Closed for the evening", "Shopping street",
			"Half the shutters are already down. The ones still open spill light across the tactile paving.",
			new Vector3(0f, 0f, 22f), 8f);

		Add("crossing", "The crossing", "Central crossing",
			"Four roads, one traffic mirror, and a cable web overhead thick enough to read as weather.",
			new Vector3(0f, 0f, 0f), 9f);

		Add("konbini", "Konbini", "Central crossing",
			"The brightest thing for a hundred metres. You can hear the door chime from the far kerb.",
			new Vector3(11f, 0f, 5f), 8f);

		Add("alley", "Back alley", "Behind the shops",
			"Crates, an aircon condenser dripping onto the tarmac, and a drinks machine humming to nobody.",
			new Vector3(-14.8f, 0f, 27f), 9f);

		Add("canal", "The canal", "Canal street",
			"Ankle-deep and perfectly clear. Petals collect against the upstream side of the footbridge.",
			new Vector3(-8.5f, 0f, -30f), 10f);

		Add("weeping", "Weeping cherries", "Canal street",
			"Older than the concrete channel they lean over. Their branches touch the water when the wind drops.",
			new Vector3(-6.6f, 0f, -26f), 7f);

		Add("torii", "The first torii", "Shrine approach",
			"Vermilion, repainted often enough that the grain has vanished under it.",
			new Vector3(0f, 0f, -48f), 7f);

		Add("shrine", "Haiden", "Shrine approach",
			"Two bows, two claps, one bow. The offering box is worn pale where a thousand hands have rested.",
			new Vector3(0f, 0f, -62f), 10f);

		Add("grove", "The grove", "Shrine approach",
			"Behind the hall the cherries grow close and old, and the town noise finally stops.",
			new Vector3(0f, 0f, -70f), 12f);
	}

	public override void _Process(double delta)
	{
		_camera ??= GetViewport().GetCamera3D();
		if (_camera == null)
		{
			return;
		}

		// Discovery is not frame-critical; a few checks a second is plenty.
		_checkTimer -= (float)delta;
		if (_checkTimer > 0f)
		{
			return;
		}

		_checkTimer = 0.25f;
		var p = _camera.GlobalPosition;

		Spot? nearest = null;
		var nearestDist = float.MaxValue;

		foreach (var spot in _spots)
		{
			var d = new Vector2(spot.Position.X - p.X, spot.Position.Z - p.Z).Length();
			if (d < nearestDist)
			{
				nearestDist = d;
				nearest = spot;
			}

			if (spot.Found || d > spot.Radius)
			{
				continue;
			}

			spot.Found = true;
			GameHud.Instance?.Toast($"Found — {spot.Name}", $"{FoundCount} of {_spots.Count} places");
		}

		if (nearest != null && nearest.District != _currentDistrict && nearestDist < nearest.Radius * 2.4f)
		{
			_currentDistrict = nearest.District;
			GameHud.Instance?.SetPlace(_currentDistrict);
		}
	}
}
