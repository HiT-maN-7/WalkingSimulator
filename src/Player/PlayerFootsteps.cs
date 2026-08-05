using Godot;
using SmolProject.Audio;
using SmolProject.Data;

namespace SmolProject.Player;

public partial class PlayerFootsteps : Node
{
	[Export] public FootstepSettings? Settings { get; set; }

	private PlayerMotor _motor = null!;
	private RayCast3D _feetProbe = null!;
	private AudioStreamPlayer3D _player = null!;
	private AudioStreamPlayer3D _overlay = null!;
	private float _distanceAccum;

	public void Initialize(PlayerMotor motor, RayCast3D feetProbe, AudioStreamPlayer3D player, AudioStreamPlayer3D overlay, FootstepSettings? settings = null)
	{
		_motor = motor;
		_feetProbe = feetProbe;
		_player = player;
		_overlay = overlay;
		if (settings != null)
		{
			Settings = settings;
		}

		Settings ??= new FootstepSettings();
	}

	public void Tick(double delta)
	{
		var s = Settings!;
		if (!_motor.IsGrounded || _motor.Speed < s.MinSpeed)
		{
			_distanceAccum = 0f;
			return;
		}

		_distanceAccum += _motor.Speed * (float)delta;
		var walkSpeed = Mathf.Max(_motor.Settings?.WalkSpeed ?? 0.85f, 0.1f);
		var speedNorm = Mathf.Clamp(_motor.Speed / walkSpeed, 0f, 1.5f);
		var stride = Mathf.Lerp(s.StrideMax, s.StrideMin, speedNorm);

		if (_distanceAccum < stride)
		{
			return;
		}

		_distanceAccum -= stride;
		var surface = ProbeSurface();
		PlayStep(surface);
	}

	private SurfaceType ProbeSurface()
	{
		_feetProbe.ForceRaycastUpdate();
		if (!_feetProbe.IsColliding())
		{
			return SurfaceType.Asphalt;
		}

		var collider = _feetProbe.GetCollider() as Node;
		while (collider != null)
		{
			if (collider.HasMeta("surface_type"))
			{
				return (SurfaceType)(int)collider.GetMeta("surface_type").AsInt32();
			}

			if (collider is SurfaceMarker marker)
			{
				return marker.Surface;
			}

			collider = collider.GetParent();
		}

		return SurfaceType.Asphalt;
	}

	private void PlayStep(SurfaceType surface)
	{
		var s = Settings!;
		var lib = s.Library;
		var clip = lib?.PickRandom(surface);
		if (clip != null)
		{
			_player.Stream = clip;
			_player.VolumeDb = s.VolumeDb + (float)GD.RandRange(-s.VolumeJitterDb, s.VolumeJitterDb);
			_player.PitchScale = (float)GD.RandRange(s.PitchMin, s.PitchMax);
			_player.Play();
		}

		if (surface == SurfaceType.Leaves)
		{
			var overlay = lib?.PickLeafOverlay();
			if (overlay != null)
			{
				_overlay.Stream = overlay;
				_overlay.VolumeDb = s.VolumeDb - 4f;
				_overlay.PitchScale = (float)GD.RandRange(0.95f, 1.05f);
				_overlay.Play();
			}
		}
	}
}
