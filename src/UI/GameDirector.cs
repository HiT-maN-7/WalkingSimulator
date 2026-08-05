using Godot;
using SmolProject.Player;
using SmolProject.World;

namespace SmolProject.UI;

/// <summary>
/// Owns the UI layer and the global keys. Keeping the hotkeys in one place is
/// what stops photo mode, the journal and the time scrub from fighting each
/// other over the same keystrokes.
/// </summary>
public partial class GameDirector : Node
{
	private GameHud _hud = null!;
	private JournalScreen _journal = null!;
	private PhotoMode _photo = null!;
	private ReticleHUD _reticle = null!;
	private PlayerController? _player;
	private WorldEnvironment? _worldEnv;

	public GameHud Hud => _hud;
	public ReticleHUD Reticle => _reticle;

	public override void _Ready()
	{
		var layer = new CanvasLayer { Name = "UI" };
		AddChild(layer);

		_hud = new GameHud { Name = "GameHud" };
		layer.AddChild(_hud);

		_reticle = new ReticleHUD { Name = "ReticleHUD" };
		layer.AddChild(_reticle);

		_journal = new JournalScreen { Name = "Journal" };
		layer.AddChild(_journal);

		_photo = new PhotoMode { Name = "PhotoMode" };
		layer.AddChild(_photo);
	}

	public void Bind(PlayerController player, WorldEnvironment worldEnv)
	{
		_player = player;
		_worldEnv = worldEnv;
		_photo.Bind(player, worldEnv);
	}

	public override void _UnhandledKeyInput(InputEvent @event)
	{
		if (@event is not InputEventKey { Pressed: true, Echo: false } key)
		{
			return;
		}

		// Photo mode owns almost every key while it is up.
		if (_photo.IsActive)
		{
			if (key.Keycode == Key.F)
			{
				_photo.Toggle();
				GetViewport().SetInputAsHandled();
			}

			return;
		}

		switch (key.Keycode)
		{
			case Key.F:
				if (_journal.IsOpen)
				{
					_journal.Toggle();
				}

				_photo.Toggle();
				break;

			case Key.J:
				_journal.Toggle();
				_player?.SetLookEnabled(!_journal.IsOpen);
				Input.MouseMode = _journal.IsOpen ? Input.MouseModeEnum.Visible : Input.MouseModeEnum.Captured;
				break;

			case Key.H:
				_hud.ToggleHelp();
				break;

			case Key.P:
				if (TimeOfDay.Instance != null)
				{
					TimeOfDay.Instance.Paused = !TimeOfDay.Instance.Paused;
					_hud.Toast(TimeOfDay.Instance.Paused ? "Time paused" : "Time running");
				}

				break;

			case Key.Bracketleft:
				TimeOfDay.Instance?.Nudge(-0.25f);
				break;

			case Key.Bracketright:
				TimeOfDay.Instance?.Nudge(0.25f);
				break;

			case Key.Key1:
				JumpTime(6.35f, "Morning");
				break;
			case Key.Key2:
				JumpTime(13.0f, "Noon");
				break;
			case Key.Key3:
				JumpTime(16.7f, "Afternoon");
				break;
			case Key.Key4:
				JumpTime(18.15f, "Evening");
				break;
			case Key.Key5:
				JumpTime(22.5f, "Night");
				break;

			default:
				return;
		}

		GetViewport().SetInputAsHandled();
	}

	private void JumpTime(float hour, string label)
	{
		if (TimeOfDay.Instance == null)
		{
			return;
		}

		TimeOfDay.Instance.SetHour(hour);
		_hud.Toast($"Time → {label}");
	}
}
