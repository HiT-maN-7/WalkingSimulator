using Godot;
using SmolProject.Data;

namespace SmolProject.Player;

public partial class PlayerMotor : Node
{
	[Export] public PlayerMoveSettings? Settings { get; set; }

	public float Speed { get; private set; }
	public bool IsGrounded { get; private set; }
	public Vector3 HorizontalVelocity { get; private set; }

	private CharacterBody3D _body = null!;
	private Node3D _yawPivot = null!;
	private bool _enabled = true;

	public void Initialize(CharacterBody3D body, Node3D yawPivot, PlayerMoveSettings? settings = null)
	{
		_body = body;
		_yawPivot = yawPivot;
		if (settings != null)
		{
			Settings = settings;
		}

		Settings ??= new PlayerMoveSettings();
	}

	public void SetEnabled(bool enabled) => _enabled = enabled;

	public void PhysicsTick(double delta)
	{
		var dt = (float)delta;
		var settings = Settings!;

		if (!_enabled)
		{
			_body.Velocity = Vector3.Zero;
			Speed = 0f;
			HorizontalVelocity = Vector3.Zero;
			IsGrounded = _body.IsOnFloor();
			return;
		}

		var input = Input.GetVector("move_left", "move_right", "move_forward", "move_back");
		var basis = _yawPivot.GlobalTransform.Basis;
		var forward = -basis.Z;
		forward.Y = 0f;
		forward = forward.Normalized();
		var right = basis.X;
		right.Y = 0f;
		right = right.Normalized();

		var wish = (right * input.X + forward * -input.Y);
		if (wish.LengthSquared() > 1f)
		{
			wish = wish.Normalized();
		}

		var targetSpeed = Input.IsActionPressed("slow_walk") ? settings.SlowSpeed : settings.WalkSpeed;
		var targetVel = wish * targetSpeed;

		var velocity = _body.Velocity;
		var horizontal = new Vector3(velocity.X, 0f, velocity.Z);
		var rate = targetVel.LengthSquared() > horizontal.LengthSquared()
			? settings.Acceleration
			: settings.Deceleration;
		horizontal = horizontal.MoveToward(targetVel, rate * dt);

		if (!_body.IsOnFloor())
		{
			velocity.Y -= settings.Gravity * dt;
		}
		else
		{
			velocity.Y = -0.1f;
		}

		velocity.X = horizontal.X;
		velocity.Z = horizontal.Z;
		_body.Velocity = velocity;
		_body.MoveAndSlide();

		HorizontalVelocity = horizontal;
		Speed = horizontal.Length();
		IsGrounded = _body.IsOnFloor();
	}
}
