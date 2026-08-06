using System.Collections.Generic;
using Godot;

namespace SmolProject.Dev;

/// <summary>
/// Dev-only look-dev harness. Launch with:
///   Godot_console.exe --path . -- --capture &lt;out_dir&gt; [--shot-frames N]
/// Drives the active camera through a fixed set of poses, saves PNGs, then quits.
/// Also bound to F9 for an ad-hoc single screenshot during normal play.
/// </summary>
public partial class CaptureRig : Node
{
	private record struct Pose(string Name, Vector3 Position, Vector3 LookAtEuler);

	// A tour of the town spine, one pose per district, for look-dev comparison.
	private static readonly Pose[] Poses =
	{
		new("01_crossing_north", new Vector3(0.9f, 1.62f, 13f), new Vector3(-3f, 180f, 0f)),
		new("02_crossing_center", new Vector3(0.6f, 1.62f, 3.0f), new Vector3(-5f, 205f, 0f)),
		new("03_konbini", new Vector3(3.4f, 1.62f, 1.5f), new Vector3(-2f, 235f, 0f)),
		new("04_shopping_street", new Vector3(0.6f, 1.62f, 34f), new Vector3(-2f, 180f, 0f)),
		new("05_up_canopy", new Vector3(0.5f, 1.62f, 28f), new Vector3(26f, 175f, 0f)),
		new("06_station", new Vector3(0.9f, 1.62f, 50f), new Vector3(-1f, 0f, 0f)),
		new("07_canal", new Vector3(-3.4f, 1.62f, -22f), new Vector3(-4f, 8f, 0f)),
		new("08_shrine", new Vector3(0f, 1.62f, -42f), new Vector3(0f, 0f, 0f)),
		new("09_alley", new Vector3(-14.6f, 1.62f, 17.5f), new Vector3(-1f, 180f, 0f)),
		new("10_wide_backlook", new Vector3(-2.5f, 1.62f, -14f), new Vector3(3f, 15f, 0f)),
		new("11_arcade_west", new Vector3(13.0f, 1.62f, 25.5f), new Vector3(-1f, -90f, 0f)),
		new("12_arcade_east", new Vector3(26.5f, 1.62f, 25.5f), new Vector3(-2f, 90f, 0f)),
		new("13_east_junction", new Vector3(34f, 1.62f, 13f), new Vector3(-2f, 0f, 0f)),
		new("14_east_lanes", new Vector3(48f, 1.62f, 6f), new Vector3(-2f, 180f, 0f)),
		new("15_park", new Vector3(-26f, 1.62f, 8f), new Vector3(-3f, 135f, 0f)),
		new("16_pond", new Vector3(-30f, 1.62f, 24f), new Vector3(-5f, 36f, 0f)),
		new("17_precinct", new Vector3(0f, 1.62f, -56f), new Vector3(3f, 0f, 0f)),
		new("18_komainu", new Vector3(2.4f, 1.5f, -54.5f), new Vector3(-4f, 6f, 0f)),
		new("19_people", new Vector3(-5.0f, 1.62f, 50.5f), new Vector3(-4f, 118f, 0f)),
		new("20_map", new Vector3(6f, 210f, -12f), new Vector3(-90f, 0f, 0f)),
	};

	private string _outDir = "user://captures";
	private int _shotFrames = 26;
	private int _warmupFrames = 90;
	private float _hourOverride = -1f;
	private int _index = -1;
	private int _frame;
	private bool _active;
	private Camera3D? _cam;
	private readonly List<string> _written = new();

	public override void _Ready()
	{
		var args = OS.GetCmdlineUserArgs();
		for (var i = 0; i < args.Length; i++)
		{
			switch (args[i])
			{
				case "--capture":
					_active = true;
					if (i + 1 < args.Length && !args[i + 1].StartsWith("--"))
					{
						_outDir = args[i + 1];
					}

					break;
				case "--shot-frames" when i + 1 < args.Length:
					_shotFrames = args[i + 1].ToInt();
					break;
				case "--warmup" when i + 1 < args.Length:
					_warmupFrames = args[i + 1].ToInt();
					break;
				case "--hour" when i + 1 < args.Length:
					_hourOverride = args[i + 1].ToFloat();
					break;
			}
		}

		ProcessMode = ProcessModeEnum.Always;
		if (!_active)
		{
			return;
		}

		DirAccess.MakeDirRecursiveAbsolute(_outDir);
		GD.Print($"[CaptureRig] capturing to {_outDir}");
	}

	public override void _Process(double delta)
	{
		if (Input.IsKeyPressed(Key.F9) && !_active)
		{
			SaveShot("user://captures", "manual");
		}

		if (!_active)
		{
			return;
		}

		if (World.TimeOfDay.Instance != null)
		{
			World.TimeOfDay.Instance.Paused = true;
			if (_hourOverride >= 0f && Mathf.Abs(World.TimeOfDay.Instance.Hour - _hourOverride) > 0.001f)
			{
				World.TimeOfDay.Instance.SetHour(_hourOverride);
			}
		}

		_frame++;
		if (_index < 0)
		{
			if (_frame < _warmupFrames)
			{
				return;
			}

			_index = 0;
			_frame = 0;
			ApplyPose(Poses[0]);
			return;
		}

		if (_frame < _shotFrames)
		{
			return;
		}

		SaveShot(_outDir, Poses[_index].Name);
		_index++;
		_frame = 0;

		if (_index >= Poses.Length)
		{
			GD.Print($"[CaptureRig] wrote {_written.Count} shots");
			GetTree().Quit();
			return;
		}

		ApplyPose(Poses[_index]);
	}

	private void ApplyPose(Pose pose)
	{
		// Freeze the clock so every pose in a run is shot under identical light.
		if (World.TimeOfDay.Instance != null)
		{
			World.TimeOfDay.Instance.Paused = true;
			if (_hourOverride >= 0f)
			{
				World.TimeOfDay.Instance.SetHour(_hourOverride);
			}
		}

		_cam ??= GetViewport().GetCamera3D();
		if (_cam == null)
		{
			return;
		}

		// Detach the camera from the player rig so poses are absolute and stable.
		_cam.TopLevel = true;
		_cam.GlobalPosition = pose.Position;
		_cam.GlobalRotationDegrees = pose.LookAtEuler;
	}

	private void SaveShot(string dir, string name)
	{
		var img = GetViewport().GetTexture().GetImage();
		DirAccess.MakeDirRecursiveAbsolute(dir);
		var path = $"{dir}/{name}.png";
		img.SavePng(path);
		_written.Add(path);
		GD.Print($"[CaptureRig] {path}");
	}
}
