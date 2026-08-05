using Godot;
using SmolProject.Data;

namespace SmolProject.Player;

public partial class PlayerHeadBob : Node
{
	[Export] public HeadBobSettings? Settings { get; set; }

	private Node3D _bobOffset = null!;
	private PlayerMotor _motor = null!;
	private float _phase;
	private float _weight;
	private float _breathPhase;
	private Vector3 _baseLocalPos;
	private float _lean;
	private float _sway;

	public void Initialize(Node3D bobOffset, PlayerMotor motor, HeadBobSettings? settings = null)
	{
		_bobOffset = bobOffset;
		_motor = motor;
		if (settings != null)
		{
			Settings = settings;
		}

		Settings ??= new HeadBobSettings();
		_baseLocalPos = _bobOffset.Position;
	}

	public void Tick(double delta)
	{
		var s = Settings!;
		var dt = (float)delta;

		if (!s.Enabled || s.ReduceMotion)
		{
			_bobOffset.Position = _baseLocalPos;
			_bobOffset.RotationDegrees = Vector3.Zero;
			return;
		}

		var walkSpeed = Mathf.Max(_motor.Settings?.WalkSpeed ?? 0.85f, 0.1f);
		var speedNorm = Mathf.Clamp(_motor.Speed / walkSpeed, 0f, 1.2f);
		var moving = _motor.IsGrounded && speedNorm > 0.05f;
		var fadeRate = moving ? (1f / Mathf.Max(0.01f, s.FadeInTime)) : (1f / Mathf.Max(0.01f, s.FadeOutTime));
		_weight = Mathf.MoveToward(_weight, moving ? 1f : 0f, fadeRate * dt);

		var freq = Mathf.Lerp(1.1f, s.BaseFrequency * 1.2f, speedNorm);
		_phase += dt * freq * Mathf.Tau * Mathf.Max(speedNorm, 0.01f) * _weight;

		var ampY = s.MaxAmpY * speedNorm * _weight;
		var ampX = s.MaxAmpX * speedNorm * _weight;
		var bobY = Mathf.Sin(_phase) * ampY;
		var bobX = Mathf.Sin(_phase * 0.5f) * ampX;

		_breathPhase += dt * s.BreathFrequency * Mathf.Tau;
		var breath = Mathf.Sin(_breathPhase) * s.BreathAmplitude * (1f - _weight);

		// Lean into a strafe, and let the head trail the turn slightly. Both are
		// tiny, but they are the difference between a camera and a person.
		var localVel = _bobOffset.GlobalTransform.Basis.Inverse() * _motor.HorizontalVelocity;
		var targetLean = Mathf.Clamp(-localVel.X / 1.6f, -1f, 1f) * 1.15f;
		_lean = Mathf.Lerp(_lean, targetLean, 1f - Mathf.Exp(-6f * dt));
		var targetSway = Mathf.Clamp(localVel.X * 0.012f, -0.02f, 0.02f);
		_sway = Mathf.Lerp(_sway, targetSway, 1f - Mathf.Exp(-7f * dt));

		_bobOffset.Position = _baseLocalPos + new Vector3(bobX + _sway, bobY + breath, 0f);
		_bobOffset.RotationDegrees = new Vector3(0f, 0f, _lean + Mathf.Sin(_phase * 0.5f) * 0.35f * _weight);
	}
}
