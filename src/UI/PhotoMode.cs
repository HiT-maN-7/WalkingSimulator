using Godot;
using SmolProject.Player;
using SmolProject.World;

namespace SmolProject.UI;

/// <summary>
/// Photo mode. Freezes the player, hides the HUD, drops in letterbox bars, and
/// gives you a free-flying camera with focal length, aperture, roll and a set of
/// looks. Shots are written to user://photos as PNG.
///
/// A town that is worth building is worth photographing; this is also the fastest
/// way to art-direct the place while working on it.
/// </summary>
public partial class PhotoMode : Control
{
	private static readonly (string name, float fov)[] Focals =
	{
		("24mm", 84f), ("35mm", 63f), ("50mm", 46f), ("85mm", 28f), ("135mm", 18f)
	};

	private static readonly (string name, float sat, float contrast, float brightness, Color tint)[] Looks =
	{
		("Neutral", 1.0f, 1.0f, 1.0f, new Color(1f, 1f, 1f)),
		("Warm print", 1.06f, 1.05f, 1.02f, new Color(1.05f, 1.0f, 0.94f)),
		("Cool eve", 0.94f, 1.10f, 0.98f, new Color(0.94f, 0.99f, 1.06f)),
		("Faded film", 0.78f, 0.92f, 1.06f, new Color(1.02f, 1.0f, 0.98f)),
		("Monochrome", 0.0f, 1.14f, 1.0f, new Color(1f, 1f, 1f))
	};

	private const float BarHeight = 92f;

	private bool _active;
	private int _focal = 2;
	private int _look;
	private float _aperture = 2.6f;
	private float _focusDistance = 8f;
	private float _roll;
	private float _flySpeed = 3.2f;

	private PlayerController? _player;
	private Camera3D? _camera;
	private WorldEnvironment? _worldEnv;
	private ColorRect _barTop = null!;
	private ColorRect _barBottom = null!;
	private Label _readout = null!;
	private Label _hint = null!;
	private ColorRect _flash = null!;
	private CameraAttributesPractical _attributes = null!;

	private Transform3D _savedCameraXf;
	private float _savedFov;
	private float _savedSat, _savedContrast, _savedBrightness;
	private Vector3 _flyPos;
	private Vector2 _flyLook;

	public bool IsActive => _active;

	public override void _Ready()
	{
		MouseFilter = MouseFilterEnum.Ignore;
		SetAnchorsPreset(LayoutPreset.FullRect);
		Visible = false;

		// Letterbox bars are driven by their offsets, not their size: an anchored
		// Control has its size recomputed by the layout pass, so animating Size
		// both warns and does not stick.
		_barTop = new ColorRect { Color = Colors.Black, MouseFilter = MouseFilterEnum.Ignore };
		_barTop.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide, LayoutPresetMode.KeepSize);
		_barTop.OffsetTop = 0f;
		_barTop.OffsetBottom = BarHeight;
		AddChild(_barTop);

		_barBottom = new ColorRect { Color = Colors.Black, MouseFilter = MouseFilterEnum.Ignore };
		_barBottom.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide, LayoutPresetMode.KeepSize);
		_barBottom.OffsetTop = -BarHeight;
		_barBottom.OffsetBottom = 0f;
		AddChild(_barBottom);

		_readout = GameHud.MakeLabel("", 15, new Color(0.94f, 0.92f, 0.90f));
		_readout.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomLeft, LayoutPresetMode.KeepSize);
		_readout.OffsetLeft = 36f;
		_readout.OffsetTop = -62f;
		_readout.OffsetRight = 900f;
		_readout.OffsetBottom = -34f;
		AddChild(_readout);

		_hint = GameHud.MakeLabel(
			"WASD+QE fly   Wheel focal   [ ] focus   , . aperture   Z X look   R roll   Space shutter   F exit",
			13, new Color(0.85f, 0.83f, 0.85f, 0.6f));
		_hint.SetAnchorsAndOffsetsPreset(LayoutPreset.TopLeft, LayoutPresetMode.KeepSize);
		_hint.OffsetLeft = 36f;
		_hint.OffsetTop = 34f;
		_hint.OffsetRight = 1400f;
		_hint.OffsetBottom = 58f;
		AddChild(_hint);

		_flash = new ColorRect { Color = new Color(1f, 1f, 1f, 0f), MouseFilter = MouseFilterEnum.Ignore };
		_flash.SetAnchorsPreset(LayoutPreset.FullRect);
		AddChild(_flash);

		DirAccess.MakeDirRecursiveAbsolute("user://photos");
	}

	public void Bind(PlayerController player, WorldEnvironment worldEnv)
	{
		_player = player;
		_camera = player.Camera;
		_worldEnv = worldEnv;
	}

	public void Toggle()
	{
		if (_active)
		{
			Exit();
		}
		else
		{
			Enter();
		}
	}

	private void Enter()
	{
		if (_player == null || _camera == null)
		{
			return;
		}

		_active = true;
		Visible = true;
		_savedCameraXf = _camera.GlobalTransform;
		_savedFov = _camera.Fov;
		_flyPos = _camera.GlobalPosition;
		var e = _camera.GlobalRotation;
		_flyLook = new Vector2(e.Y, e.X);

		_player.SetSystemsEnabled(false);
		GameHud.Instance?.SetHudVisible(false);

		_attributes = AtmosphereFactory.CreateCameraAttributes();
		_camera.Attributes = _attributes;

		var env = _worldEnv?.Environment;
		if (env != null)
		{
			_savedSat = env.AdjustmentSaturation;
			_savedContrast = env.AdjustmentContrast;
			_savedBrightness = env.AdjustmentBrightness;
		}

		// Letterbox slides in.
		_barTop.OffsetBottom = 0f;
		_barBottom.OffsetTop = 0f;
		var t = CreateTween();
		t.TweenProperty(_barTop, "offset_bottom", BarHeight, 0.35f).SetTrans(Tween.TransitionType.Cubic);
		t.Parallel().TweenProperty(_barBottom, "offset_top", -BarHeight, 0.35f).SetTrans(Tween.TransitionType.Cubic);

		ApplyLook();
		ApplyLens();
	}

	private void Exit()
	{
		if (_player == null || _camera == null)
		{
			return;
		}

		_active = false;
		Visible = false;
		_camera.TopLevel = false;
		_camera.GlobalTransform = _savedCameraXf;
		_camera.Fov = _savedFov;
		_camera.Attributes = AtmosphereFactory.CreateCameraAttributes();

		var env = _worldEnv?.Environment;
		if (env != null)
		{
			env.AdjustmentSaturation = _savedSat;
			env.AdjustmentContrast = _savedContrast;
			env.AdjustmentBrightness = _savedBrightness;
		}

		_player.SetSystemsEnabled(true);
		GameHud.Instance?.SetHudVisible(true);
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (!_active)
		{
			return;
		}

		if (@event is InputEventMouseMotion motion && Input.MouseMode == Input.MouseModeEnum.Captured)
		{
			_flyLook.X -= motion.Relative.X * 0.0022f;
			_flyLook.Y = Mathf.Clamp(_flyLook.Y - motion.Relative.Y * 0.0022f, -1.45f, 1.45f);
			GetViewport().SetInputAsHandled();
		}

		if (@event is InputEventMouseButton { Pressed: true } mb)
		{
			if (mb.ButtonIndex == MouseButton.WheelUp)
			{
				_focal = Mathf.Min(_focal + 1, Focals.Length - 1);
				ApplyLens();
			}
			else if (mb.ButtonIndex == MouseButton.WheelDown)
			{
				_focal = Mathf.Max(_focal - 1, 0);
				ApplyLens();
			}
		}

		if (@event is InputEventKey { Pressed: true, Echo: false } key)
		{
			switch (key.Keycode)
			{
				case Key.Bracketleft:
					_focusDistance = Mathf.Max(0.6f, _focusDistance * 0.85f);
					ApplyLens();
					break;
				case Key.Bracketright:
					_focusDistance = Mathf.Min(140f, _focusDistance * 1.18f);
					ApplyLens();
					break;
				case Key.Comma:
					_aperture = Mathf.Max(1.2f, _aperture - 0.4f);
					ApplyLens();
					break;
				case Key.Period:
					_aperture = Mathf.Min(16f, _aperture + 0.4f);
					ApplyLens();
					break;
				case Key.Z:
					_look = (_look - 1 + Looks.Length) % Looks.Length;
					ApplyLook();
					break;
				case Key.X:
					_look = (_look + 1) % Looks.Length;
					ApplyLook();
					break;
				case Key.R:
					_roll = Mathf.Wrap(_roll + Mathf.DegToRad(Input.IsKeyPressed(Key.Shift) ? -2f : 2f), -0.6f, 0.6f);
					break;
				case Key.Space:
					CallDeferred(nameof(Shutter));
					break;
			}
		}
	}

	public override void _Process(double delta)
	{
		if (!_active || _camera == null)
		{
			return;
		}

		var dt = (float)delta;
		var basis = new Basis(new Quaternion(Vector3.Up, _flyLook.X) * new Quaternion(Vector3.Right, _flyLook.Y));

		var move = Vector3.Zero;
		if (Input.IsKeyPressed(Key.W)) move -= basis.Z;
		if (Input.IsKeyPressed(Key.S)) move += basis.Z;
		if (Input.IsKeyPressed(Key.A)) move -= basis.X;
		if (Input.IsKeyPressed(Key.D)) move += basis.X;
		if (Input.IsKeyPressed(Key.E)) move += Vector3.Up;
		if (Input.IsKeyPressed(Key.Q)) move += Vector3.Down;

		var speed = _flySpeed * (Input.IsKeyPressed(Key.Shift) ? 3.2f : 1f) * (Input.IsKeyPressed(Key.Ctrl) ? 0.25f : 1f);
		_flyPos += move.Normalized() * speed * dt;

		_camera.TopLevel = true;
		_camera.GlobalPosition = _flyPos;
		_camera.GlobalBasis = basis.Rotated(-basis.Z.Normalized(), _roll);

		_readout.Text =
			$"{Focals[_focal].name}   f/{_aperture:0.0}   focus {_focusDistance:0.0} m   {Looks[_look].name}" +
			(World.TimeOfDay.Instance != null ? $"   {World.TimeOfDay.Instance.Hour:00.00}h" : string.Empty);
	}

	private void ApplyLens()
	{
		if (_camera == null)
		{
			return;
		}

		_camera.Fov = Focals[_focal].fov;
		_attributes.DofBlurFarEnabled = true;
		_attributes.DofBlurNearEnabled = true;
		_attributes.DofBlurFarDistance = _focusDistance;
		_attributes.DofBlurNearDistance = _focusDistance;
		// Wide aperture = shallow depth of field = short transition.
		var transition = Mathf.Lerp(0.6f, 24f, Mathf.Clamp((_aperture - 1.2f) / 14.8f, 0f, 1f));
		_attributes.DofBlurFarTransition = transition;
		_attributes.DofBlurNearTransition = transition;
		_attributes.DofBlurAmount = Mathf.Lerp(0.22f, 0.02f, Mathf.Clamp((_aperture - 1.2f) / 14.8f, 0f, 1f));
	}

	private void ApplyLook()
	{
		var env = _worldEnv?.Environment;
		if (env == null)
		{
			return;
		}

		var (_, sat, contrast, brightness, _) = Looks[_look];
		env.AdjustmentSaturation = _savedSat * sat;
		env.AdjustmentContrast = _savedContrast * contrast;
		env.AdjustmentBrightness = _savedBrightness * brightness;
	}

	private async void Shutter()
	{
		// Hide the UI for exactly one frame so it never lands in the photo.
		var wasVisible = Visible;
		Visible = false;
		await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

		var img = GetViewport().GetTexture().GetImage();
		var stamp = Time.GetDatetimeStringFromSystem().Replace(":", "-").Replace("T", "_");
		var path = $"user://photos/sakura_{stamp}.png";
		img.SavePng(path);

		Visible = wasVisible;
		_flash.Color = new Color(1f, 1f, 1f, 0.55f);
		var t = CreateTween();
		t.TweenProperty(_flash, "color:a", 0f, 0.35f);
		GD.Print($"[PhotoMode] saved {ProjectSettings.GlobalizePath(path)}");
	}
}
