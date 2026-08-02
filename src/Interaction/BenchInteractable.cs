using Godot;
using SmolProject.Player;

namespace SmolProject.Interaction;

public partial class BenchInteractable : StaticBody3D, IInteractable
{
	[Export] public string Prompt { get; set; } = "Sit";
	[Export] public Marker3D? SitPoint { get; set; }
	[Export] public float SitBlendTime { get; set; } = 0.55f;

	private bool _sitting;
	private PlayerContext? _ctx;
	private Vector3 _savedPlayerPos;
	private float _savedYaw;
	private float _savedPitch;

	public override void _Ready()
	{
		CollisionLayer = 2;
		CollisionMask = 0;
	}

	public bool CanInteract(PlayerContext ctx) => true;

	public void OnFocusEnter(PlayerContext ctx) { }

	public void OnFocusExit(PlayerContext ctx) { }

	public void Interact(PlayerContext ctx)
	{
		if (_sitting)
		{
			StandUp();
			return;
		}

		_ctx = ctx;
		_sitting = true;
		Prompt = "Stand";
		_savedPlayerPos = ctx.Player.GlobalPosition;
		_savedYaw = ctx.Look.YawDegrees;
		_savedPitch = ctx.Look.PitchDegrees;

		ctx.Motor.SetEnabled(false);
		ctx.Look.SetEnabled(false);

		var sitPos = SitPoint?.GlobalPosition ?? GlobalPosition + Vector3.Up * 0.55f;
		var sitYaw = SitPoint?.GlobalRotationDegrees.Y ?? GlobalRotationDegrees.Y;
		var tween = CreateTween();
		tween.TweenProperty(ctx.Player, "global_position", sitPos, SitBlendTime)
			.SetTrans(Tween.TransitionType.Sine)
			.SetEase(Tween.EaseType.Out);
		ctx.Look.SetYawPitch(sitYaw, -8f);
		ctx.Reticle?.SetState(UI.ReticleState.Idle, "Stand");
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (!_sitting)
		{
			return;
		}

		if (@event.IsActionPressed("interact"))
		{
			StandUp();
			GetViewport().SetInputAsHandled();
		}
	}

	private void StandUp()
	{
		if (!_sitting || _ctx == null)
		{
			return;
		}

		_sitting = false;
		Prompt = "Sit";
		var standPos = _savedPlayerPos;
		standPos.Y = _ctx.Player.GlobalPosition.Y;
		// Step slightly forward off the bench.
		var forward = -_ctx.Camera.GlobalTransform.Basis.Z;
		forward.Y = 0f;
		if (forward.LengthSquared() > 0.001f)
		{
			standPos = _ctx.Player.GlobalPosition + forward.Normalized() * 0.7f;
		}

		var tween = CreateTween();
		tween.TweenProperty(_ctx.Player, "global_position", standPos, 0.35f);
		tween.TweenCallback(Callable.From(() =>
		{
			_ctx.Look.SetYawPitch(_savedYaw, _savedPitch);
			_ctx.Motor.SetEnabled(true);
			_ctx.Look.SetEnabled(true);
			_ctx.Look.CaptureMouse(true);
			_ctx.Reticle?.SetState(UI.ReticleState.Idle, string.Empty);
		}));
	}
}
