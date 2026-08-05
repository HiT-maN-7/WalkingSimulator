using Godot;
using SmolProject.Data;

namespace SmolProject.Player;

public partial class PlayerMotor : Node
{
	[Export] public PlayerMoveSettings? Settings { get; set; }

	public float Speed { get; private set; }
	public bool IsGrounded { get; private set; }
	public bool IsSprinting { get; private set; }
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
			IsSprinting = false;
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

		IsSprinting = Input.IsActionPressed("sprint") && wish.LengthSquared() > 0.01f;
		var targetSpeed = IsSprinting ? settings.SprintSpeed : settings.WalkSpeed;
		var targetVel = wish * targetSpeed;

		var velocity = _body.Velocity;
		var horizontal = new Vector3(velocity.X, 0f, velocity.Z);
		var rate = targetVel.LengthSquared() > horizontal.LengthSquared()
			? settings.Acceleration
			: settings.Deceleration;
		horizontal = horizontal.MoveToward(targetVel, rate * dt);

		var onFloor = _body.IsOnFloor();
		if (onFloor)
		{
			if (Input.IsActionJustPressed("jump") && settings.JumpVelocity > 0f)
			{
				velocity.Y = settings.JumpVelocity;
			}
			else
			{
				velocity.Y = -0.1f;
			}
		}
		else
		{
			velocity.Y -= settings.Gravity * dt;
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
