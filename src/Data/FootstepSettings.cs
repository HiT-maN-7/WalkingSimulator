using Godot;
using SmolProject.Audio;

namespace SmolProject.Data;

[GlobalClass]
public partial class FootstepSettings : Resource
{
	[Export] public float MinSpeed { get; set; } = 0.2f;
	[Export] public float StrideMin { get; set; } = 0.7f;
	[Export] public float StrideMax { get; set; } = 0.9f;
	[Export] public float VolumeDb { get; set; } = -8f;
	[Export] public float VolumeJitterDb { get; set; } = 1.5f;
	[Export] public float PitchMin { get; set; } = 0.94f;
	[Export] public float PitchMax { get; set; } = 1.06f;
	[Export] public SurfaceAudioLibrary? Library { get; set; }
}
