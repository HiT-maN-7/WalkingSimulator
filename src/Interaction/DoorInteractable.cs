using Godot;
using SmolProject.Audio;
using SmolProject.Player;

namespace SmolProject.Interaction;

/// <summary>
/// Doors come in two flavours here: a hinged leaf, and the sliding pair used by
/// shopfronts and the konbini. Sliding doors auto-close after a beat, and the
/// konbini plays its entry chime.
/// </summary>
public partial class DoorInteractable : StaticBody3D, IInteractable
{
	[Export] public string Prompt { get; set; } = "Open";
	[Export] public Node3D? DoorPivot { get; set; }
	[Export] public float OpenAngleDegrees { get; set; } = 85f;
	[Export] public float AnimDuration { get; set; } = 0.55f;
	[Export] public bool StartsOpen { get; set; }

	/// <summary>Slide the two leaves apart instead of swinging a single leaf.</summary>
	[Export] public bool Sliding { get; set; }

	[Export] public float SlideDistance { get; set; } = 0.8f;

	/// <summary>Seconds before a sliding door closes itself. 0 disables.</summary>
	[Export] public float AutoCloseDelay { get; set; } = 3.5f;

	[Export] public Node3D? LeftLeaf { get; set; }
	[Export] public Node3D? RightLeaf { get; set; }

	private bool _isOpen;
	private bool _busy;
	private float _autoCloseTimer;
	private AudioStreamPlayer3D _audio = null!;
	private CollisionShape3D? _blocker;

	public override void _Ready()
	{
		CollisionLayer = 2;
		CollisionMask = 0;

		_audio = new AudioStreamPlayer3D
		{
			Name = "Audio",
			MaxDistance = 22f,
			VolumeDb = -4f,
			Position = new Vector3(0f, 1.2f, 0f)
		};
		AddChild(_audio);

		_isOpen = StartsOpen;
		if (_isOpen)
		{
			ApplyOpenState(1f);
		}
	}

	public override void _Process(double delta)
	{
		if (!Sliding || !_isOpen || AutoCloseDelay <= 0f || _busy)
		{
			return;
		}

		_autoCloseTimer -= (float)delta;
		if (_autoCloseTimer <= 0f)
		{
			Toggle();
		}
	}

	public bool CanInteract(PlayerContext ctx) => !_busy;

	public void OnFocusEnter(PlayerContext ctx)
	{
	}

	public void OnFocusExit(PlayerContext ctx)
	{
	}

	public void Interact(PlayerContext ctx)
	{
		if (_busy)
		{
			return;
		}

		Toggle();
	}

	private void Toggle()
	{
		_busy = true;
		_isOpen = !_isOpen;
		Prompt = _isOpen ? "Close" : (Sliding ? "Enter" : "Open");
		_autoCloseTimer = AutoCloseDelay;

		var tween = CreateTween();
		if (Sliding && LeftLeaf != null && RightLeaf != null)
		{
			var offset = _isOpen ? SlideDistance : 0f;
			tween.TweenProperty(LeftLeaf, "position:x", -offset, AnimDuration)
				.SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
			tween.Parallel().TweenProperty(RightLeaf, "position:x", offset, AnimDuration)
				.SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
			if (_isOpen)
			{
				_audio.Stream = ProceduralAudio.DoorChime();
				_audio.Play();
			}
		}
		else
		{
			var pivot = DoorPivot ?? this;
			tween.TweenProperty(pivot, "rotation_degrees:y", _isOpen ? OpenAngleDegrees : 0f, AnimDuration)
				.SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
			_audio.Stream = ProceduralAudio.DoorSlide();
			_audio.Play();
		}

		tween.TweenCallback(Callable.From(() => _busy = false));
	}

	private void ApplyOpenState(float t)
	{
		if (Sliding && LeftLeaf != null && RightLeaf != null)
		{
			LeftLeaf.Position = new Vector3(-SlideDistance * t, 0f, 0f);
			RightLeaf.Position = new Vector3(SlideDistance * t, 0f, 0f);
		}
		else if (DoorPivot != null)
		{
			DoorPivot.RotationDegrees = new Vector3(0f, OpenAngleDegrees * t, 0f);
		}
	}
}
