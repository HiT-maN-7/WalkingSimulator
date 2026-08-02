using Godot;

namespace SmolProject.Data;

[GlobalClass]
public partial class PlayerMoveSettings : Resource
{
	[Export] public float WalkSpeed { get; set; } = 1.35f;
	[Export] public float SlowSpeed { get; set; } = 0.85f;
	[Export] public float Acceleration { get; set; } = 5f;
	[Export] public float Deceleration { get; set; } = 10f;
	[Export] public float Gravity { get; set; } = 18f;
	[Export] public float JumpVelocity { get; set; } = 0f;
}
