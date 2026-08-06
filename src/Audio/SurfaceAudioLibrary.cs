using Godot;

namespace SmolProject.Audio;

[GlobalClass]
public partial class SurfaceAudioLibrary : Resource
{
	[Export] public Godot.Collections.Array<AudioStream> Asphalt { get; set; } = [];
	[Export] public Godot.Collections.Array<AudioStream> Wood { get; set; } = [];
	[Export] public Godot.Collections.Array<AudioStream> Leaves { get; set; } = [];
	[Export] public Godot.Collections.Array<AudioStream> Concrete { get; set; } = [];
	[Export] public Godot.Collections.Array<AudioStream> Dirt { get; set; } = [];
	[Export] public Godot.Collections.Array<AudioStream> Gravel { get; set; } = [];
	[Export] public Godot.Collections.Array<AudioStream> Default { get; set; } = [];
	[Export] public Godot.Collections.Array<AudioStream> LeafOverlay { get; set; } = [];

	public Godot.Collections.Array<AudioStream> GetClips(SurfaceType surface) => surface switch
	{
		SurfaceType.Asphalt => Asphalt,
		SurfaceType.Wood => Wood,
		SurfaceType.Leaves => Leaves,
		SurfaceType.Concrete => Concrete,
		SurfaceType.Dirt => Dirt,
		SurfaceType.Gravel => Gravel,
		_ => Default
	};

	public AudioStream? PickRandom(SurfaceType surface)
	{
		var clips = GetClips(surface);
		if (clips == null || clips.Count == 0)
		{
			clips = Default;
		}

		if (clips == null || clips.Count == 0)
		{
			return null;
		}

		return clips[(int)(GD.Randi() % (uint)clips.Count)];
	}

	public AudioStream? PickLeafOverlay()
	{
		if (LeafOverlay == null || LeafOverlay.Count == 0)
		{
			return null;
		}

		return LeafOverlay[(int)(GD.Randi() % (uint)LeafOverlay.Count)];
	}
}
