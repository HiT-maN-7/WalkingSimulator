using Godot;
using SmolProject.Data;
using SmolProject.UI;

namespace SmolProject.Player;

public partial class PlayerController : CharacterBody3D
{
	[Export] public PlayerMoveSettings? MoveSettings { get; set; }
	[Export] public LookSettings? LookSettings { get; set; }
	[Export] public HeadBobSettings? BobSettings { get; set; }
	[Export] public InteractionSettings? InteractionSettings { get; set; }
	[Export] public FootstepSettings? FootstepSettings { get; set; }

	private PlayerMotor _motor = null!;
	private PlayerLook _look = null!;
	private PlayerHeadBob _bob = null!;
	private PlayerInteractor _interactor = null!;
	private PlayerFootsteps _footsteps = null!;
	private PlayerContext _context = null!;

	private Node3D _yaw = null!;
	private Node3D _pitch = null!;
	private Node3D _bobOffset = null!;
	private Camera3D _camera = null!;
	private RayCast3D _feetProbe = null!;
	private ReticleHUD? _reticle;

	public Camera3D Camera => _camera;
	public PlayerMotor Motor => _motor;
	public PlayerLook Look => _look;
	public PlayerContext Context => _context;

	public override void _Ready()
	{
		CollisionLayer = 4;
		CollisionMask = 1;
		// Climb small kerbs / slope seams without getting stuck; jump covers the rest.
		FloorMaxAngle = Mathf.DegToRad(52f);
		FloorSnapLength = 0.35f;
		SafeMargin = 0.06f;
		MaxSlides = 6;

		EnsureHierarchy();
		MoveSettings ??= new PlayerMoveSettings();
		LookSettings ??= new LookSettings();
		BobSettings ??= new HeadBobSettings();
		InteractionSettings ??= new InteractionSettings();
		FootstepSettings ??= new FootstepSettings();
		FootstepSettings.Library ??= Audio.FootstepLibraryFactory.CreateDefault();

		_motor = new PlayerMotor();
		_look = new PlayerLook();
		_bob = new PlayerHeadBob();
		_interactor = new PlayerInteractor();
		_footsteps = new PlayerFootsteps();
		AddChild(_motor);
		AddChild(_look);
		AddChild(_bob);
		AddChild(_interactor);
		AddChild(_footsteps);

		_reticle = GetTree().Root.FindChild("ReticleHUD", recursive: true, owned: false) as ReticleHUD;

		_context = new PlayerContext
		{
			Player = this,
			Motor = _motor,
			Look = _look,
			Camera = _camera,
			Reticle = _reticle
		};

		_motor.Initialize(this, _yaw, MoveSettings);
		_look.Initialize(_yaw, _pitch, _camera, LookSettings);
		if (_pendingYaw.HasValue)
		{
			_look.SetYawPitch(_pendingYaw.Value, -3f);
			_pendingYaw = null;
		}

		_bob.Initialize(_bobOffset, _motor, BobSettings);
		_interactor.Initialize(_camera, _context, _reticle, InteractionSettings);

		var stepPlayer = GetNode<AudioStreamPlayer3D>("StepPlayer");
		var overlayPlayer = GetNode<AudioStreamPlayer3D>("OverlayPlayer");
		_footsteps.Initialize(_motor, _feetProbe, stepPlayer, overlayPlayer, FootstepSettings);

		_look.CaptureMouse(true);
	}

	/// <summary>Freeze/unfreeze the whole player rig (photo mode, cutscenes).</summary>
	public void SetSystemsEnabled(bool enabled)
	{
		_motor.SetEnabled(enabled);
		_look.SetEnabled(enabled);
		_interactor.SetEnabled(enabled);
		if (enabled)
		{
			_look.CaptureMouse(true);
		}
	}

	/// <summary>Suspend only look, e.g. while a full-screen panel is up.</summary>
	public void SetLookEnabled(bool enabled)
	{
		_look.SetEnabled(enabled);
		_interactor.SetEnabled(enabled);
	}

	/// <summary>Point the player somewhere sensible on spawn.</summary>
	public void SetInitialFacing(float yawDegrees)
	{
		if (_look != null)
		{
			_look.SetYawPitch(yawDegrees, -3f);
		}
		else
		{
			// Called before _Ready; stash it for Initialize.
			_pendingYaw = yawDegrees;
		}
	}

	private float? _pendingYaw;

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event.IsActionPressed("toggle_mouse_capture"))
		{
			var captured = Input.MouseMode != Input.MouseModeEnum.Captured;
			_look.CaptureMouse(captured);
			GetViewport().SetInputAsHandled();
			return;
		}

		_look.HandleInput(@event);
	}

	public override void _PhysicsProcess(double delta)
	{
		_motor.PhysicsTick(delta);
		_footsteps.Tick(delta);
	}

	public override void _Process(double delta)
	{
		_look.Tick(delta);
		_bob.Tick(delta);
		_interactor.Tick(delta);
	}

	private void EnsureHierarchy()
	{
		_yaw = GetNodeOrNull<Node3D>("PivotYaw") ?? AddNewChild(this, new Node3D { Name = "PivotYaw" });
		_pitch = _yaw.GetNodeOrNull<Node3D>("PivotPitch") ?? AddNewChild(_yaw, new Node3D { Name = "PivotPitch" });
		_bobOffset = _pitch.GetNodeOrNull<Node3D>("BobOffset") ?? AddNewChild(_pitch, new Node3D { Name = "BobOffset" });
		_camera = _bobOffset.GetNodeOrNull<Camera3D>("Camera3D") ?? AddNewChild(_bobOffset, new Camera3D { Name = "Camera3D" });
		_camera.Current = true;
		_camera.Fov = LookSettings?.FieldOfView ?? 72f;
		_camera.Attributes = World.AtmosphereFactory.CreateCameraAttributes();

		if (GetNodeOrNull("CollisionShape3D") == null)
		{
			var shape = new CollisionShape3D
			{
				Name = "CollisionShape3D",
				Shape = new CapsuleShape3D { Radius = 0.3f, Height = 1.45f },
				Position = new Vector3(0f, 0.9f, 0f)
			};
			AddChild(shape);
		}

		_feetProbe = GetNodeOrNull<RayCast3D>("FeetProbe") ?? AddNewChild(this, new RayCast3D { Name = "FeetProbe" });
		_feetProbe.Position = new Vector3(0f, 0.2f, 0f);
		_feetProbe.TargetPosition = new Vector3(0f, -0.5f, 0f);
		_feetProbe.CollisionMask = 1;
		_feetProbe.Enabled = true;

		_yaw.Position = new Vector3(0f, 1.6f, 0f);

		if (GetNodeOrNull("StepPlayer") == null)
		{
			AddChild(new AudioStreamPlayer3D { Name = "StepPlayer", MaxDistance = 18f });
		}

		if (GetNodeOrNull("OverlayPlayer") == null)
		{
			AddChild(new AudioStreamPlayer3D { Name = "OverlayPlayer", MaxDistance = 18f });
		}
	}

	private static T AddNewChild<T>(Node parent, T node) where T : Node
	{
		parent.AddChild(node);
		return node;
	}
}
