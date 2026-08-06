using Godot;
using SmolProject.World.Gen;

namespace SmolProject.World;

/// <summary>
/// Central material authoring. Every surface in town comes from here so the
/// look can be re-graded in one place, and so TimeOfDay can find and animate the
/// handful of materials that need to know whether it is day or night.
/// </summary>
public static class MaterialLibrary
{
	private static Shader? _asphalt;
	private static Shader? _concrete;
	private static Shader? _blossom;
	private static Shader? _bark;
	private static Shader? _facade;
	private static Shader? _window;
	private static Shader? _roof;
	private static Shader? _sign;
	private static Shader? _vending;
	private static Shader? _cloth;
	private static Shader? _water;
	private static Shader? _ridge;
	private static Shader? _petal;

	private static Shader Load(ref Shader? slot, string path)
	{
		slot ??= GD.Load<Shader>(path);
		if (slot == null)
		{
			GD.PushError($"MaterialLibrary: failed to load {path}");
			slot = new Shader { Code = "shader_type spatial;\nvoid fragment() { ALBEDO = vec3(1.0, 0.0, 1.0); }" };
		}

		return slot;
	}

	// ------------------------------------------------------------------ ground

	public static ShaderMaterial Asphalt(float roadHalfWidth = 2.6f, float wet = 0.18f)
	{
		var m = new ShaderMaterial { Shader = Load(ref _asphalt, "res://shaders/ground_asphalt.gdshader") };
		m.SetShaderParameter("road_half_width", roadHalfWidth);
		m.SetShaderParameter("wet_amount", wet);
		return m;
	}

	public static ShaderMaterial Sidewalk()
	{
		var m = new ShaderMaterial { Shader = Load(ref _concrete, "res://shaders/ground_concrete.gdshader") };
		m.SetShaderParameter("pattern_mode", 0);
		m.SetShaderParameter("slab_size", new Vector2(0.62f, 0.62f));
		m.SetShaderParameter("albedo_color", new Color(0.46f, 0.455f, 0.44f));
		m.SetShaderParameter("slab_variation", new Color(0.52f, 0.51f, 0.49f));
		return m;
	}

	public static ShaderMaterial Curb()
	{
		var m = Sidewalk();
		m.SetShaderParameter("slab_size", new Vector2(1.8f, 0.9f));
		m.SetShaderParameter("albedo_color", new Color(0.52f, 0.51f, 0.50f));
		m.SetShaderParameter("moss_amount", 0.5f);
		m.SetShaderParameter("stain_amount", 0.55f);
		return m;
	}

	/// <summary>The yellow 点字ブロック tactile paving strip.</summary>
	public static ShaderMaterial TactilePaving(bool bars, float axis = 0f)
	{
		var m = new ShaderMaterial { Shader = Load(ref _concrete, "res://shaders/ground_concrete.gdshader") };
		m.SetShaderParameter("pattern_mode", bars ? 2 : 1);
		m.SetShaderParameter("tactile_axis", axis);
		m.SetShaderParameter("albedo_color", new Color(0.44f, 0.43f, 0.42f));
		m.SetShaderParameter("bump_strength", 2.2f);
		m.SetShaderParameter("moss_amount", 0.15f);
		return m;
	}

	public static ShaderMaterial PackedEarth()
	{
		var m = new ShaderMaterial { Shader = Load(ref _concrete, "res://shaders/ground_concrete.gdshader") };
		m.SetShaderParameter("pattern_mode", 0);
		m.SetShaderParameter("slab_size", new Vector2(4f, 4f));
		m.SetShaderParameter("seam_width", 0.09f);
		m.SetShaderParameter("albedo_color", new Color(0.34f, 0.30f, 0.25f));
		m.SetShaderParameter("slab_variation", new Color(0.40f, 0.35f, 0.29f));
		m.SetShaderParameter("moss_color", new Color(0.22f, 0.27f, 0.16f));
		m.SetShaderParameter("moss_amount", 0.5f);
		m.SetShaderParameter("bump_strength", 1.6f);
		return m;
	}

	/// <summary>Raked shrine gravel (玉砂利): pale, loose, faintly mossy at the edges.</summary>
	public static ShaderMaterial Gravel()
	{
		var m = new ShaderMaterial { Shader = Load(ref _concrete, "res://shaders/ground_concrete.gdshader") };
		m.SetShaderParameter("pattern_mode", 0);
		// Small slabs with a hairline seam: at eye height this reads as loose
		// stones, where a heavy seam read as perforated metal.
		m.SetShaderParameter("slab_size", new Vector2(0.085f, 0.075f));
		m.SetShaderParameter("seam_width", 0.006f);
		m.SetShaderParameter("albedo_color", new Color(0.60f, 0.58f, 0.53f));
		m.SetShaderParameter("slab_variation", new Color(0.68f, 0.66f, 0.60f));
		m.SetShaderParameter("seam_color", new Color(0.50f, 0.48f, 0.44f));
		m.SetShaderParameter("moss_amount", 0.18f);
		m.SetShaderParameter("stain_amount", 0.14f);
		m.SetShaderParameter("bump_strength", 1.5f);
		return m;
	}

	/// <summary>Cut granite: shrine steps, lantern bodies, komainu pedestals.</summary>
	public static ShaderMaterial Stone(float seed = 0f, float groundY = 0f)
	{
		var m = Facade(Wall.Concrete, new Color(0.50f, 0.49f, 0.46f), new Color(0.41f, 0.42f, 0.38f), seed, groundY);
		m.SetShaderParameter("pattern_size", new Vector2(0.55f, 0.32f));
		m.SetShaderParameter("grime_amount", 0.55f);
		m.SetShaderParameter("roughness_base", 0.86f);
		return m;
	}

	/// <summary>朱 — the lacquered vermilion of shrine timber. Slightly glossy.</summary>
	public static ShaderMaterial Vermilion(float seed = 0f, float groundY = 0f)
	{
		var m = Facade(Wall.PaintedPanel, new Color(0.66f, 0.17f, 0.11f), new Color(0.48f, 0.11f, 0.08f), seed, groundY);
		m.SetShaderParameter("grime_amount", 0.22f);
		m.SetShaderParameter("streak_amount", 0.25f);
		m.SetShaderParameter("roughness_base", 0.44f);
		return m;
	}

	/// <summary>Weathered copper sheet — honden roofs and finials.</summary>
	public static StandardMaterial3D CopperPatina()
	{
		return new StandardMaterial3D
		{
			AlbedoColor = new Color(0.30f, 0.46f, 0.40f),
			Roughness = 0.62f,
			Metallic = 0.45f,
			MetallicSpecular = 0.5f
		};
	}

	/// <summary>Unpainted, weathered shrine timber — hinoki gone silver-grey.</summary>
	public static ShaderMaterial AgedTimber(float seed = 0f, float groundY = 0f)
	{
		var m = Facade(Wall.WoodSiding, new Color(0.42f, 0.36f, 0.30f), new Color(0.26f, 0.21f, 0.17f), seed, groundY);
		m.SetShaderParameter("pattern_size", new Vector2(0.22f, 0.22f));
		m.SetShaderParameter("grime_amount", 0.6f);
		return m;
	}

	// -------------------------------------------------------------------- trees

	public static ShaderMaterial Bark(float baseY = 0f)
	{
		var m = new ShaderMaterial { Shader = Load(ref _bark, "res://shaders/bark.gdshader") };
		m.SetShaderParameter("base_y", baseY);
		return m;
	}

	public static ShaderMaterial Blossom()
	{
		var m = new ShaderMaterial { Shader = Load(ref _blossom, "res://shaders/sakura_blossom.gdshader") };
		m.SetShaderParameter("cluster_tex", TextureFactory.BlossomCluster());
		return m;
	}

	public static ShaderMaterial Foliage(Color light, Color deep)
	{
		var m = Blossom();
		m.SetShaderParameter("albedo_light", light);
		m.SetShaderParameter("albedo_deep", deep);
		m.SetShaderParameter("sss_color", deep.Lerp(new Color(1f, 1f, 0.8f), 0.35f));
		m.SetShaderParameter("soft_emission", 0.02f);
		return m;
	}

	public static ShaderMaterial Petal()
	{
		return new ShaderMaterial { Shader = Load(ref _petal, "res://shaders/petal.gdshader") };
	}

	// ---------------------------------------------------------------- buildings

	public enum Wall
	{
		Plaster = 0,
		Tile = 1,
		WoodSiding = 2,
		Corrugated = 3,
		Concrete = 4,
		PaintedPanel = 5
	}

	public static ShaderMaterial Facade(Wall mode, Color baseColor, Color accent, float seed, float groundY = 0f)
	{
		var m = new ShaderMaterial { Shader = Load(ref _facade, "res://shaders/facade.gdshader") };
		m.SetShaderParameter("mode", (int)mode);
		m.SetShaderParameter("base_color", baseColor);
		m.SetShaderParameter("accent_color", accent);
		m.SetShaderParameter("variation_seed", seed);
		m.SetShaderParameter("ground_y", groundY);
		switch (mode)
		{
			case Wall.Tile:
				m.SetShaderParameter("pattern_size", new Vector2(0.115f, 0.058f));
				m.SetShaderParameter("joint_color", new Color(0.52f, 0.50f, 0.47f));
				m.SetShaderParameter("roughness_base", 0.42f);
				break;
			case Wall.WoodSiding:
				m.SetShaderParameter("pattern_size", new Vector2(0.185f, 0.185f));
				m.SetShaderParameter("joint_color", baseColor.Darkened(0.55f));
				m.SetShaderParameter("roughness_base", 0.88f);
				break;
			case Wall.Corrugated:
				m.SetShaderParameter("pattern_size", new Vector2(0.075f, 0.075f));
				m.SetShaderParameter("grime_amount", 0.8f);
				break;
			case Wall.Concrete:
				m.SetShaderParameter("pattern_size", new Vector2(0.18f, 0.18f));
				m.SetShaderParameter("grime_amount", 0.7f);
				break;
			case Wall.PaintedPanel:
				m.SetShaderParameter("grime_amount", 0.3f);
				m.SetShaderParameter("streak_amount", 0.35f);
				break;
		}

		return m;
	}

	public static ShaderMaterial Window(float roomDepth = 1.15f)
	{
		var m = new ShaderMaterial { Shader = Load(ref _window, "res://shaders/window_interior.gdshader") };
		m.SetShaderParameter("room_depth", roomDepth);
		TimeOfDay.RegisterNightMaterial(m);
		return m;
	}

	public static ShaderMaterial Shopfront()
	{
		var m = Window(2.8f);
		m.SetShaderParameter("pane_grid", new Vector2(1f, 1f));
		m.SetShaderParameter("mullion_width", 0.018f);
		m.SetShaderParameter("interior_energy", 3.4f);
		m.SetShaderParameter("wall_color", new Color(0.62f, 0.56f, 0.48f));
		m.SetShaderParameter("back_color", new Color(0.55f, 0.48f, 0.40f));
		m.SetShaderParameter("floor_color", new Color(0.38f, 0.30f, 0.22f));
		m.SetShaderParameter("ceiling_color", new Color(0.72f, 0.68f, 0.60f));
		m.SetShaderParameter("lamp_color", new Color(1.0f, 0.90f, 0.68f));
		m.SetShaderParameter("curtain_color", new Color(0.78f, 0.22f, 0.20f));
		m.SetShaderParameter("reflect_strength", 0.45f);
		m.SetShaderParameter("dirt_amount", 0.22f);
		return m;
	}

	public static ShaderMaterial KawaraRoof(bool alongX = true)
	{
		var m = new ShaderMaterial { Shader = Load(ref _roof, "res://shaders/kawara_roof.gdshader") };
		m.SetShaderParameter("slope_axis", alongX ? 0f : 1f);
		return m;
	}

	public static ShaderMaterial MetalRoof(Color tint)
	{
		var m = Facade(Wall.Corrugated, tint, tint.Darkened(0.2f), 4f);
		m.SetShaderParameter("pattern_size", new Vector2(0.095f, 0.095f));
		return m;
	}

	public static ShaderMaterial Sign(Color panel, Color border, Color glyph, float seed, int rows = 4, bool vertical = true, float energy = 1.4f)
	{
		var m = new ShaderMaterial { Shader = Load(ref _sign, "res://shaders/sign_panel.gdshader") };
		m.SetShaderParameter("panel_color", panel);
		m.SetShaderParameter("border_color", border);
		m.SetShaderParameter("glyph_color", glyph);
		m.SetShaderParameter("glyph_rows", rows);
		m.SetShaderParameter("glyph_columns", vertical ? 1f : Mathf.Max(3f, rows * 0.75f));
		m.SetShaderParameter("glyph_weight", 0.145f);
		m.SetShaderParameter("vertical_layout", vertical);
		m.SetShaderParameter("seed", seed);
		m.SetShaderParameter("emission_energy", energy);
		TimeOfDay.RegisterNightMaterial(m);
		return m;
	}

	public static ShaderMaterial VendingFront(float seed)
	{
		var m = new ShaderMaterial { Shader = Load(ref _vending, "res://shaders/vending_front.gdshader") };
		m.SetShaderParameter("seed", seed);
		TimeOfDay.RegisterNightMaterial(m);
		return m;
	}

	public static ShaderMaterial Cloth(Color color, float seed, int slits = 3, float slitStart = 0.32f, int markRows = 3)
	{
		var m = new ShaderMaterial { Shader = Load(ref _cloth, "res://shaders/cloth_banner.gdshader") };
		m.SetShaderParameter("cloth_color", color);
		m.SetShaderParameter("seed", seed);
		m.SetShaderParameter("slit_count", slits);
		m.SetShaderParameter("slit_start", slitStart);
		m.SetShaderParameter("mark_rows", markRows);
		WindMaterialSync.Register(m);
		return m;
	}

	public static ShaderMaterial CanalWater()
	{
		var m = new ShaderMaterial { Shader = Load(ref _water, "res://shaders/canal_water.gdshader") };
		TimeOfDay.RegisterWaterMaterial(m);
		return m;
	}

	public static ShaderMaterial Ridge(int layer, float seed)
	{
		var m = new ShaderMaterial { Shader = Load(ref _ridge, "res://shaders/distant_ridge.gdshader") };
		m.SetShaderParameter("seed", seed);
		m.SetShaderParameter("haze_amount", Mathf.Lerp(0.32f, 0.86f, layer / 3f));
		m.SetShaderParameter("detail", Mathf.Lerp(0.75f, 0.15f, layer / 3f));
		m.SetShaderParameter("ridge_roughness", Mathf.Lerp(3.2f, 1.4f, layer / 3f));
		TimeOfDay.RegisterRidgeMaterial(m);
		return m;
	}

	// ------------------------------------------------------------------ simple

	public static StandardMaterial3D Solid(Color albedo, float roughness = 0.7f, float metallic = 0f)
	{
		return new StandardMaterial3D
		{
			AlbedoColor = albedo,
			Roughness = roughness,
			Metallic = metallic
		};
	}

	public static StandardMaterial3D Metal(Color albedo, float roughness = 0.42f)
	{
		return new StandardMaterial3D
		{
			AlbedoColor = albedo,
			Roughness = roughness,
			Metallic = 0.85f,
			MetallicSpecular = 0.6f
		};
	}

	public static StandardMaterial3D PaintedMetal(Color albedo, float roughness = 0.35f)
	{
		return new StandardMaterial3D
		{
			AlbedoColor = albedo,
			Roughness = roughness,
			Metallic = 0.25f,
			MetallicSpecular = 0.55f
		};
	}

	public static StandardMaterial3D Emissive(Color albedo, Color emission, float energy)
	{
		var m = new StandardMaterial3D
		{
			AlbedoColor = albedo,
			Roughness = 0.4f,
			EmissionEnabled = true,
			Emission = emission,
			EmissionEnergyMultiplier = energy
		};
		TimeOfDay.RegisterLampMaterial(m, energy);
		return m;
	}

	public static StandardMaterial3D Glass(Color tint, float roughness = 0.06f)
	{
		// Opaque-leaning fake glass: real alpha-0.22 sheets read as broken voids.
		var c = tint;
		if (c.A < 0.55f)
		{
			c.A = 0.62f;
		}

		return new StandardMaterial3D
		{
			AlbedoColor = c,
			Transparency = BaseMaterial3D.TransparencyEnum.AlphaDepthPrePass,
			Roughness = roughness,
			Metallic = 0.15f,
			MetallicSpecular = 0.85f,
			CullMode = BaseMaterial3D.CullModeEnum.Disabled,
			RefractionEnabled = false
		};
	}

	public static StandardMaterial3D Wood(Color albedo) => Solid(albedo, 0.82f);

	public static StandardMaterial3D Leaves(Color albedo)
	{
		return new StandardMaterial3D
		{
			AlbedoColor = albedo,
			Roughness = 0.92f,
			Backlight = new Color(0.25f, 0.22f, 0.18f),
			BacklightEnabled = true
		};
	}
}
