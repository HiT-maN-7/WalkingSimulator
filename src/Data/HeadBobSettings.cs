using Godot;

namespace SmolProject.Data;

[GlobalClass]
public partial class HeadBobSettings : Resource
{
	[Export] public bool Enabled { get; set; } = true;
	[Export] public float MaxAmpY { get; set; } = 0.02f;
	[Export] public float MaxAmpX { get; set; } = 0.007f;
	[Export] public float BaseFrequency { get; set; } = 1.35f;
	[Export] public float FadeInTime { get; set; } = 0.15f;
	[Export] public float FadeOutTime { get; set; } = 0.2f;
	[Export] public float BreathAmplitude { get; set; } = 0.003f;
	[Export] public float BreathFrequency { get; set; } = 0.22f;
	[Export] public bool ReduceMotion { get; set; } = false;
}
