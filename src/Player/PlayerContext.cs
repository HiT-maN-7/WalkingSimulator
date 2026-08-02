using Godot;
using SmolProject.UI;

namespace SmolProject.Player;

public sealed class PlayerContext
{
	public required PlayerController Player { get; init; }
	public required PlayerMotor Motor { get; init; }
	public required PlayerLook Look { get; init; }
	public required Camera3D Camera { get; init; }
	public ReticleHUD? Reticle { get; init; }
	public bool MotorEnabled { get; set; } = true;
	public bool LookEnabled { get; set; } = true;
}
