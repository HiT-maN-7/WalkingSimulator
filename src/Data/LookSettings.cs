using Godot;

namespace SmolProject.Data;

[GlobalClass]
public partial class LookSettings : Resource
{
	[Export] public float SensitivityX { get; set; } = 0.08f;
	[Export] public float SensitivityY { get; set; } = 0.07f;
	[Export] public float LookSmooth { get; set; } = 15f;
	[Export] public float PitchMin { get; set; } = -75f;
	[Export] public float PitchMax { get; set; } = 70f;
	[Export] public float FieldOfView { get; set; } = 72f;
}
