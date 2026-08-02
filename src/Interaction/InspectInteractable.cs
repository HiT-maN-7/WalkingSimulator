using Godot;
using SmolProject.Player;

namespace SmolProject.Interaction;

public partial class InspectInteractable : StaticBody3D, IInteractable
{
	[Export] public string Prompt { get; set; } = "Look";
	[Export] public string Title { get; set; } = "Shelf item";
	[Export] public string Description { get; set; } = "A quietly colorful box of spring sweets.";
	[Export] public float InspectDistance { get; set; } = 0.85f;

	private bool _inspecting;
	private Vector3 _savedCameraPos;
	private Vector3 _savedCameraRot;
	private PlayerContext? _ctx;

	public override void _Ready()
	{
		CollisionLayer = 2;
		CollisionMask = 0;
	}

	public bool CanInteract(PlayerContext ctx) => true;

	public void OnFocusEnter(PlayerContext ctx) => SetHighlighted(true);

	public void OnFocusExit(PlayerContext ctx)
	{
		if (!_inspecting)
		{
			SetHighlighted(false);
		}
	}

	public void Interact(PlayerContext ctx)
	{
		if (_inspecting)
		{
			ExitInspect();
			return;
		}

		_ctx = ctx;
		_inspecting = true;
		Prompt = "Back";
		ctx.Motor.SetEnabled(false);
		ctx.Look.SetEnabled(false);
		ctx.Reticle?.SetState(UI.ReticleState.Hidden, string.Empty);

		var cam = ctx.Camera;
		_savedCameraPos = cam.GlobalPosition;
		_savedCameraRot = cam.GlobalRotation;
		var targetPos = GlobalPosition + GlobalTransform.Basis.Z * InspectDistance + Vector3.Up * 0.2f;
		var tween = CreateTween();
		tween.TweenProperty(cam, "global_position", targetPos, 0.45f).SetTrans(Tween.TransitionType.Sine);
		cam.LookAt(GlobalPosition + Vector3.Up * 0.1f, Vector3.Up);
		UI.GameHud.Instance?.ShowInspect(Title, Description);
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (!_inspecting)
		{
			return;
		}

		if (@event.IsActionPressed("interact") || @event.IsActionPressed("toggle_mouse_capture"))
		{
			ExitInspect();
			GetViewport().SetInputAsHandled();
		}
	}

	private void ExitInspect()
	{
		if (!_inspecting || _ctx == null)
		{
			return;
		}

		_inspecting = false;
		Prompt = "Look";
		UI.GameHud.Instance?.HideInspect();
		var cam = _ctx.Camera;
		var tween = CreateTween();
		tween.TweenProperty(cam, "global_position", _savedCameraPos, 0.35f);
		tween.Parallel().TweenProperty(cam, "global_rotation", _savedCameraRot, 0.35f);
		tween.TweenCallback(Callable.From(() =>
		{
			_ctx.Motor.SetEnabled(true);
			_ctx.Look.SetEnabled(true);
			_ctx.Look.CaptureMouse(true);
			SetHighlighted(false);
		}));
	}

	private void SetHighlighted(bool on)
	{
		foreach (var child in GetChildren())
		{
			if (child is MeshInstance3D mesh && mesh.GetActiveMaterial(0) is StandardMaterial3D mat)
			{
				mat.EmissionEnabled = on;
				mat.Emission = new Color(1f, 0.9f, 0.85f);
				mat.EmissionEnergyMultiplier = on ? 0.25f : 0f;
			}
		}
	}
}
