using Godot;
using SmolProject.Audio;
using SmolProject.World.Gen;

namespace SmolProject.World;

/// <summary>
/// The soundscape. A continuous wind bed whose level tracks the actual wind
/// gusts, plus one-shots placed around the player: songbirds by day, crows at
/// dusk, a wind chime on a nearby eave, a train that passes now and then.
/// Everything is synthesised — see <see cref="ProceduralAudio"/>.
/// </summary>
public partial class AmbienceDirector : Node3D
{
	[Export] public float BirdIntervalMin { get; set; } = 4f;
	[Export] public float BirdIntervalMax { get; set; } = 13f;
	[Export] public float TrainIntervalMin { get; set; } = 70f;
	[Export] public float TrainIntervalMax { get; set; } = 170f;

	private AudioStreamPlayer _wind = null!;
	private AudioStreamPlayer _windHigh = null!;
	private AudioStreamPlayer3D _train = null!;
	private readonly AudioStreamPlayer3D[] _oneShots = new AudioStreamPlayer3D[6];
	private AudioStreamPlayer3D _chime = null!;

	private float _birdTimer;
	private float _trainTimer;
	private float _chimeTimer;
	private int _nextShot;
	private readonly Rng _rng = new(0xBEEF77);
	private Camera3D? _camera;

	public override void _Ready()
	{
		_wind = new AudioStreamPlayer
		{
			Name = "WindBed",
			Stream = ProceduralAudio.WindLoop(),
			VolumeDb = -22f,
			Autoplay = true,
			Bus = "Master"
		};
		AddChild(_wind);
		_wind.Play();

		// Second copy at a different pitch and offset — two decorrelated layers
		// stop the loop from being audible as a loop.
		_windHigh = new AudioStreamPlayer
		{
			Name = "WindBedHigh",
			Stream = ProceduralAudio.WindLoop(),
			VolumeDb = -28f,
			PitchScale = 1.37f
		};
		AddChild(_windHigh);
		_windHigh.Play(3.1f);

		for (var i = 0; i < _oneShots.Length; i++)
		{
			_oneShots[i] = new AudioStreamPlayer3D
			{
				Name = $"OneShot{i}",
				MaxDistance = 60f,
				UnitSize = 8f,
				VolumeDb = -6f
			};
			AddChild(_oneShots[i]);
		}

		_train = new AudioStreamPlayer3D
		{
			Name = "Train",
			Stream = ProceduralAudio.DistantTrain(),
			MaxDistance = 400f,
			UnitSize = 90f,
			VolumeDb = -12f
		};
		AddChild(_train);

		_chime = new AudioStreamPlayer3D
		{
			Name = "Furin",
			MaxDistance = 30f,
			UnitSize = 5f,
			VolumeDb = -14f
		};
		AddChild(_chime);

		_birdTimer = _rng.Range(1f, 4f);
		_trainTimer = _rng.Range(20f, 60f);
		_chimeTimer = _rng.Range(3f, 9f);
	}

	public override void _Process(double delta)
	{
		var dt = (float)delta;
		_camera ??= GetViewport().GetCamera3D();
		var listener = _camera?.GlobalPosition ?? GlobalPosition;

		// Wind level follows the actual gust envelope, so what you hear matches
		// what the blossoms are doing.
		var wind = WindGlobals.Instance;
		var gust = wind?.GustEnvelope ?? 0f;
		var target = Mathf.Lerp(-24f, -11f, gust);
		_wind.VolumeDb = Mathf.Lerp(_wind.VolumeDb, target, 1f - Mathf.Exp(-2.5f * dt));
		_windHigh.VolumeDb = Mathf.Lerp(_windHigh.VolumeDb, target - 7f, 1f - Mathf.Exp(-3.5f * dt));
		_windHigh.PitchScale = Mathf.Lerp(1.30f, 1.52f, gust);

		var night = TimeOfDay.Instance?.NightBlend ?? 0f;
		var hour = TimeOfDay.Instance?.Hour ?? 12f;

		// ---- birds / crows ---------------------------------------------
		_birdTimer -= dt;
		if (_birdTimer <= 0f)
		{
			// Dawn chorus and dusk crows; near silence in the small hours.
			var dawn = Mathf.Clamp(1f - Mathf.Abs(hour - 6.5f) / 2.5f, 0f, 1f);
			var dusk = Mathf.Clamp(1f - Mathf.Abs(hour - 18.2f) / 2.0f, 0f, 1f);
			var day = night < 0.5f ? 1f : 0f;
			var activity = Mathf.Max(day * 0.5f, Mathf.Max(dawn, dusk));

			if (_rng.Float() < activity)
			{
				var crow = dusk > 0.45f && _rng.Chance(0.55f);
				PlayAround(listener,
					crow ? ProceduralAudio.Crow(_rng.RangeInt(0, 3)) : ProceduralAudio.Bird(_rng.RangeInt(0, 6)),
					crow ? _rng.Range(14f, 30f) : _rng.Range(5f, 16f),
					crow ? _rng.Range(6f, 11f) : _rng.Range(3f, 8f),
					crow ? -4f : -9f,
					_rng.Range(0.9f, 1.15f));
			}

			_birdTimer = _rng.Range(BirdIntervalMin, BirdIntervalMax) * Mathf.Lerp(1f, 3f, night);
		}

		// ---- wind chime -------------------------------------------------
		_chimeTimer -= dt * Mathf.Lerp(0.4f, 2.6f, gust);
		if (_chimeTimer <= 0f)
		{
			_chime.Stream = ProceduralAudio.WindChime();
			_chime.GlobalPosition = listener + new Vector3(_rng.Range(-6f, 6f), 2.8f, _rng.Range(-6f, 6f));
			_chime.PitchScale = _rng.Range(0.85f, 1.25f);
			_chime.VolumeDb = Mathf.Lerp(-22f, -10f, gust);
			_chime.Play();
			_chimeTimer = _rng.Range(2.5f, 8f);
		}

		// ---- distant train ----------------------------------------------
		_trainTimer -= dt;
		if (_trainTimer <= 0f)
		{
			// Trains run from first light to late evening.
			if (hour > 5.2f && hour < 23.5f)
			{
				_train.GlobalPosition = listener + new Vector3(_rng.Range(-40f, 40f), 3f, 120f);
				_train.Play();
			}

			_trainTimer = _rng.Range(TrainIntervalMin, TrainIntervalMax);
		}
	}

	private void PlayAround(Vector3 listener, AudioStream stream, float distance, float height, float volumeDb, float pitch)
	{
		var player = _oneShots[_nextShot];
		_nextShot = (_nextShot + 1) % _oneShots.Length;

		var a = _rng.Range(0f, Mathf.Tau);
		player.GlobalPosition = listener + new Vector3(Mathf.Cos(a) * distance, height, Mathf.Sin(a) * distance);
		player.Stream = stream;
		player.VolumeDb = volumeDb;
		player.PitchScale = pitch;
		player.Play();
	}
}
