using Godot;
using SmolProject.Data;
using SmolProject.Interaction;
using SmolProject.UI;

namespace SmolProject.Player;

public partial class PlayerInteractor : Node
{
	[Export] public InteractionSettings? Settings { get; set; }

	private Camera3D _camera = null!;
	private PlayerContext _context = null!;
	private ReticleHUD? _reticle;
	private IInteractable? _focus;
	private float _lostFocusTimer;
	private bool _enabled = true;

	public IInteractable? CurrentFocus => _focus;

	public void Initialize(Camera3D camera, PlayerContext context, ReticleHUD? reticle, InteractionSettings? settings = null)
	{
		_camera = camera;
		_context = context;
		_reticle = reticle;
		if (settings != null)
		{
			Settings = settings;
		}

		Settings ??= new InteractionSettings();
	}

	public void SetEnabled(bool enabled)
	{
		_enabled = enabled;
		if (!enabled)
		{
			ClearFocus();
		}
	}

	public void Tick(double delta)
	{
		if (!_enabled)
		{
			_reticle?.SetState(ReticleState.Hidden, string.Empty);
			return;
		}

		var settings = Settings!;
		var space = _camera.GetWorld3D().DirectSpaceState;
		var origin = _camera.GlobalPosition;
		var to = origin + (-_camera.GlobalTransform.Basis.Z) * settings.Range;
		var query = PhysicsRayQueryParameters3D.Create(origin, to);
		query.CollisionMask = settings.CollisionMask;
		query.CollideWithAreas = true;
		query.CollideWithBodies = true;

		var result = space.IntersectRay(query);
		IInteractable? next = null;
		if (result.Count > 0 && result.TryGetValue("collider", out var colliderVariant))
		{
			var collider = colliderVariant.AsGodotObject() as Node;
			next = FindInteractable(collider);
		}

		if (next == null)
		{
			_lostFocusTimer += (float)delta;
			if (_lostFocusTimer >= settings.StickyTime)
			{
				ClearFocus();
			}
		}
		else
		{
			_lostFocusTimer = 0f;
			if (!ReferenceEquals(next, _focus))
			{
				_focus?.OnFocusExit(_context);
				_focus = next;
				_focus.OnFocusEnter(_context);
			}
		}

		if (_focus != null && _focus.CanInteract(_context))
		{
			_reticle?.SetState(ReticleState.Active, _focus.Prompt);
			if (Input.IsActionJustPressed("interact"))
			{
				_focus.Interact(_context);
			}
		}
		else
		{
			_reticle?.SetState(ReticleState.Idle, string.Empty);
		}
	}

	private void ClearFocus()
	{
		if (_focus != null)
		{
			_focus.OnFocusExit(_context);
			_focus = null;
		}

		_reticle?.SetState(ReticleState.Idle, string.Empty);
	}

	private static IInteractable? FindInteractable(Node? node)
	{
		while (node != null)
		{
			if (node is IInteractable interactable)
			{
				return interactable;
			}

			node = node.GetParent();
		}

		return null;
	}
}
