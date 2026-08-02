using Godot;
using SmolProject.Audio;

namespace SmolProject.Player;

/// <summary>
/// Marks a collider hierarchy with a footstep surface type.
/// </summary>
public partial class SurfaceMarker : Node
{
	[Export] public SurfaceType Surface { get; set; } = SurfaceType.Asphalt;

	public override void _Ready()
	{
		var parent = GetParent();
		parent?.SetMeta("surface_type", (int)Surface);
	}
}
