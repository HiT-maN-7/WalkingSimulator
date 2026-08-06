using Godot;

namespace SmolProject.Audio;

/// <summary>
/// Builds the footstep library by synthesising per-surface variants rather than
/// loading samples — see <see cref="ProceduralAudio.Footstep"/>. Eight variants per
/// surface is enough that repeats are not audible at walking pace.
/// </summary>
public static class FootstepLibraryFactory
{
	private const int VariantsPerSurface = 8;

	public static SurfaceAudioLibrary CreateDefault()
	{
		return new SurfaceAudioLibrary
		{
			Asphalt = Bank(SurfaceType.Asphalt),
			Wood = Bank(SurfaceType.Wood),
			Leaves = Bank(SurfaceType.Leaves),
			Concrete = Bank(SurfaceType.Concrete),
			Dirt = Bank(SurfaceType.Dirt),
			Gravel = Bank(SurfaceType.Gravel),
			Default = Bank(SurfaceType.Asphalt),
			LeafOverlay = Bank(SurfaceType.Leaves, offset: 100)
		};
	}

	private static Godot.Collections.Array<AudioStream> Bank(SurfaceType surface, int offset = 0)
	{
		var arr = new Godot.Collections.Array<AudioStream>();
		for (var i = 0; i < VariantsPerSurface; i++)
		{
			arr.Add(ProceduralAudio.Footstep(surface, i + offset));
		}

		return arr;
	}
}
