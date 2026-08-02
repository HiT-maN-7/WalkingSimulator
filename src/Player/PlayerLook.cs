using Godot;
using SmolProject.Data;

namespace SmolProject.Player;

public partial class PlayerLook : Node
{
	[Export] public LookSettings? Settings { get; set; }

	private Node3D _yawPivot = null!;
	private Node3D _pitchPivot = null!;
	private Camera3D _camera = null!;
	private float _desiredYaw;
	private float _desiredPitch;
	private float _yaw;
	private float _pitch;
	private bool _enabled = true;

	public float YawDegrees => _yaw;
	public float PitchDegrees => _pitch;

	public void Initialize(Node3D yawPivot, Node3D pitchPivot, Camera3D camera, LookSettings? settings = null)
	{
		_yawPivot = yawPivot;
		_pitchPivot = pitchPivot;
		_camera = camera;
		if (settings != null)
		{
			Settings = settings;
		}

		Settings ??= new LookSettings();
		_camera.Fov = Settings.FieldOfView;
		_desiredYaw = _yawPivot.RotationDegrees.Y;
		_desiredPitch = _pitchPivot.RotationDegrees.X;
		_yaw = _desiredYaw;
		_pitch = _desiredPitch;
	}

	public void SetEnabled(bool enabled) => _enabled = enabled;

	public void CaptureMouse(bool capture)
	{
		Input.MouseMode = capture ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible;
	}

	public void HandleInput(InputEvent @event)
	{
		if (!_enabled || Input.MouseMode != Input.MouseModeEnum.Captured)
		{
			return;
		}

		if (@event is InputEventMouseMotion motion)
		{
			var s = Settings!;
			_desiredYaw -= motion.Relative.X * s.SensitivityX;
			_desiredPitch -= motion.Relative.Y * s.SensitivityY;
			_desiredPitch = Mathf.Clamp(_desiredPitch, s.PitchMin, s.PitchMax);
		}
	}

	public void Tick(double delta)
	{
		var s = Settings!;
		var t = 1f - Mathf.Exp(-s.LookSmooth * (float)delta);
		_yaw = Mathf.RadToDeg(Mathf.LerpAngle(Mathf.DegToRad(_yaw), Mathf.DegToRad(_desiredYaw), t));
		_pitch = Mathf.Lerp(_pitch, _desiredPitch, t);

		_yawPivot.RotationDegrees = new Vector3(0f, _yaw, 0f);
		_pitchPivot.RotationDegrees = new Vector3(_pitch, 0f, 0f);
	}

	public void SetYawPitch(float yawDegrees, float pitchDegrees)
	{
		_desiredYaw = yawDegrees;
		_desiredPitch = Mathf.Clamp(pitchDegrees, Settings!.PitchMin, Settings.PitchMax);
		_yaw = _desiredYaw;
		_pitch = _desiredPitch;
		_yawPivot.RotationDegrees = new Vector3(0f, _yaw, 0f);
		_pitchPivot.RotationDegrees = new Vector3(_pitch, 0f, 0f);
	}
}
