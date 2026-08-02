using System.Collections.Generic;
using Godot;

namespace SmolProject.World;

/// <summary>
/// Pushes the shared wind vector into every wind-aware ShaderMaterial once per
/// frame. Materials register themselves at creation time — the previous version
/// walked the entire scene tree every frame, which does not scale past a few props.
/// </summary>
public partial class WindMaterialSync : Node
{
	private static readonly List<ShaderMaterial> Registered = new();
	private static readonly StringName ParamDir = "wind_dir";
	private static readonly StringName ParamStrength = "wind_strength";

	public static void Register(ShaderMaterial material)
	{
		if (material != null && !Registered.Contains(material))
		{
			Registered.Add(material);
		}
	}

	public static void Reset() => Registered.Clear();

	public override void _Ready()
	{
		ProcessPriority = -40;
	}

	public override void _Process(double delta)
	{
		var wind = WindGlobals.Instance;
		if (wind == null)
		{
			return;
		}

		var dir = wind.WindDirection;
		var strength = wind.EffectiveStrength;
		for (var i = Registered.Count - 1; i >= 0; i--)
		{
			var m = Registered[i];
			if (m == null || !GodotObject.IsInstanceValid(m))
			{
				Registered.RemoveAt(i);
				continue;
			}

			m.SetShaderParameter(ParamDir, dir);
			m.SetShaderParameter(ParamStrength, strength);
		}
	}
}
