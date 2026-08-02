using Godot;

namespace SmolProject.Data;

[GlobalClass]
public partial class InteractionSettings : Resource
{
	[Export] public float Range { get; set; } = 2.2f;
	[Export] public float StickyTime { get; set; } = 0.12f;
	[Export] public uint CollisionMask { get; set; } = 2; // layer 2 = interactable
}
