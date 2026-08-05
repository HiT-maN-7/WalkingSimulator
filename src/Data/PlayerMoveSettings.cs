using Godot;

namespace SmolProject.Data;

[GlobalClass]
public partial class PlayerMoveSettings : Resource
{
	/// <summary>Default WASD pace.</summary>
	[Export] public float WalkSpeed { get; set; } = 2.05f;

	/// <summary>Shift-held pace.</summary>
	[Export] public float SprintSpeed { get; set; } = 4.25f;

	[Export] public float Acceleration { get; set; } = 10f;
	[Export] public float Deceleration { get; set; } = 14f;
	[Export] public float Gravity { get; set; } = 18f;
	[Export] public float JumpVelocity { get; set; } = 4.8f;
}
