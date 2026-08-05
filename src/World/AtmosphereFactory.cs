using Godot;

namespace SmolProject.World;

/// <summary>
/// Builds the lighting rig. Values here are the *static* parts of the look;
/// everything that changes over the day lives in <see cref="TimeOfDay"/>.
/// </summary>
public static class AtmosphereFactory
{
	public static ShaderMaterial CreateSkyMaterial()
	{
		var shader = GD.Load<Shader>("res://shaders/sky_town.gdshader");
		var mat = new ShaderMaterial { Shader = shader };
		mat.SetShaderParameter("cloud_scale", 0.42f);
		mat.SetShaderParameter("cloud_softness", 0.22f);
		mat.SetShaderParameter("cloud_speed", 0.004f);
		mat.SetShaderParameter("cirrus_amount", 0.28f);
		mat.SetShaderParameter("cloud_rim_energy", 1.35f);
		return mat;
	}

	public static Godot.Environment CreateEnvironment(ShaderMaterial skyMaterial)
	{
		var env = new Godot.Environment
		{
			BackgroundMode = Godot.Environment.BGMode.Sky,
			Sky = new Sky
			{
				SkyMaterial = skyMaterial,
				// Quality keeps radiance stable so the sky/fog grade does not
				// flicker or drift as Incremental refreshes lobes over time.
				ProcessMode = Sky.ProcessModeEnum.Quality,
				RadianceSize = Sky.RadianceSizeEnum.Size256
			},

			AmbientLightSource = Godot.Environment.AmbientSource.Sky,
			AmbientLightSkyContribution = 0.38f,
			ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,

			// AgX holds the highlights on the sun and the vending machines without
			// going chalky the way Filmic does at these exposures.
			TonemapMode = Godot.Environment.ToneMapper.Agx,
			TonemapExposure = 0.88f,
			TonemapWhite = 8.0f,

			GlowEnabled = true,
			GlowNormalized = false,
			GlowIntensity = 0.5f,
			GlowStrength = 1.0f,
			GlowBloom = 0.22f,
			GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Additive,
			GlowHdrThreshold = 3.20f,
			GlowHdrScale = 1.1f,
			GlowHdrLuminanceCap = 24f,

			FogEnabled = true,
			FogMode = Godot.Environment.FogModeEnum.Depth,
			FogDensity = 0.006f,
			FogAerialPerspective = 0.22f,
			FogSunScatter = 0.14f,
			FogDepthBegin = 55f,
			FogDepthEnd = 460f,
			FogDepthCurve = 0.85f,
			FogSkyAffect = 0.0f, // the sky shader already owns the horizon

			VolumetricFogEnabled = true,
			VolumetricFogDensity = 0.03f,
			VolumetricFogEmission = new Color(0.30f, 0.20f, 0.14f),
			VolumetricFogEmissionEnergy = 0.03f,
			VolumetricFogAnisotropy = 0.55f,
			VolumetricFogLength = 42f,
			VolumetricFogDetailSpread = 1.4f,
			VolumetricFogAmbientInject = 0.22f,
			VolumetricFogSkyAffect = 0.0f,
			VolumetricFogTemporalReprojectionEnabled = true,
			VolumetricFogTemporalReprojectionAmount = 0.92f,

			AdjustmentEnabled = true,
			AdjustmentBrightness = 1.0f,
			AdjustmentContrast = 1.06f,
			AdjustmentSaturation = 1.02f,
			// Split-tone grade: shadows drift cool, highlights stay warm. This is
			// what separates "golden hour" from "everything is orange".
			AdjustmentColorCorrection = SplitToneRamp(),

			SsaoEnabled = true,
			SsaoRadius = 1.1f,
			SsaoIntensity = 2.4f,
			SsaoPower = 1.6f,
			SsaoDetail = 0.6f,
			SsaoLightAffect = 0.15f,

			SsilEnabled = true,
			SsilRadius = 2.0f,
			SsilIntensity = 0.32f,
			SsilSharpness = 0.98f,
			SsilNormalRejection = 1.0f,

			SsrEnabled = true,
			SsrMaxSteps = 28,
			SsrFadeIn = 0.35f,
			SsrFadeOut = 2.5f,
			SsrDepthTolerance = 0.2f
		};

		// Wide, soft bloom lobes. Level index is 0-6.
		// Tight halo only. Wide lobes smear the canopy's pink across the whole
		// frame and flatten the sky, which is exactly what went wrong first pass.
		env.SetGlowLevel(1, 1.0f);
		env.SetGlowLevel(2, 0.75f);
		env.SetGlowLevel(3, 0.38f);
		env.SetGlowLevel(4, 0.14f);
		env.SetGlowLevel(5, 0.04f);
		env.SetGlowLevel(6, 0.0f);
		return env;
	}

	/// <summary>
	/// 1D colour-correction ramp used as the grade LUT: cool-shifted shadows,
	/// neutral mids, warm highlights, with a slight toe lift so blacks are never
	/// dead. Sampled by luminance, so it tones rather than recolours.
	/// </summary>
	private static GradientTexture1D SplitToneRamp()
	{
		var g = new Gradient
		{
			Offsets = new[] { 0f, 0.22f, 0.5f, 0.78f, 1f },
			Colors = new[]
			{
				new Color(0.045f, 0.062f, 0.098f),
				new Color(0.205f, 0.222f, 0.262f),
				new Color(0.500f, 0.500f, 0.500f),
				new Color(0.795f, 0.780f, 0.748f),
				new Color(1.000f, 0.975f, 0.930f)
			}
		};

		return new GradientTexture1D { Gradient = g, Width = 256 };
	}

	public static DirectionalLight3D CreateSun()
	{
		return new DirectionalLight3D
		{
			Name = "Sun",
			LightColor = new Color(1.0f, 0.78f, 0.52f),
			LightEnergy = 2.4f,
			LightIndirectEnergy = 1.15f,
			LightVolumetricFogEnergy = 1.4f,
			LightSpecular = 0.6f,
			LightAngularDistance = 1.4f,
			ShadowEnabled = true,
			ShadowBlur = 1.15f,
			ShadowOpacity = 0.85f,
			ShadowNormalBias = 1.4f,
			ShadowBias = 0.035f,
			DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits,
			DirectionalShadowMaxDistance = 140f,
			DirectionalShadowSplit1 = 0.045f,
			DirectionalShadowSplit2 = 0.14f,
			DirectionalShadowSplit3 = 0.42f,
			DirectionalShadowBlendSplits = true,
			DirectionalShadowFadeStart = 0.9f,
			DirectionalShadowPancakeSize = 6f,
			RotationDegrees = new Vector3(-8f, 198f, 0f)
		};
	}

	/// <summary>Moonlight: cool, dim, casts its own soft shadows at night.</summary>
	public static DirectionalLight3D CreateMoon()
	{
		return new DirectionalLight3D
		{
			Name = "Moon",
			LightColor = new Color(0.62f, 0.72f, 1.0f),
			LightEnergy = 0.0f,
			LightIndirectEnergy = 1.0f,
			LightSpecular = 0.25f,
			LightAngularDistance = 1.0f,
			ShadowEnabled = true,
			ShadowBlur = 2.0f,
			ShadowOpacity = 0.55f,
			DirectionalShadowMaxDistance = 60f,
			Visible = false
		};
	}

	/// <summary>
	/// Sky bounce fill. Real skylight is a hemisphere; one cool shadowless
	/// directional from above stops undersides going to mud without flattening.
	/// </summary>
	public static DirectionalLight3D CreateSkyFill()
	{
		return new DirectionalLight3D
		{
			Name = "SkyFill",
			LightColor = new Color(0.50f, 0.64f, 0.95f),
			LightEnergy = 0.28f,
			LightSpecular = 0.0f,
			LightVolumetricFogEnergy = 0.0f,
			ShadowEnabled = false,
			RotationDegrees = new Vector3(-62f, -40f, 0f)
		};
	}

	public static CameraAttributesPractical CreateCameraAttributes()
	{
		return new CameraAttributesPractical
		{
			// Just enough far blur to soften the end of the street. Near blur is
			// off: in first person it mostly just smears the pavement at your feet.
			DofBlurFarEnabled = true,
			DofBlurFarDistance = 65f,
			DofBlurFarTransition = 55f,
			DofBlurNearEnabled = false,
			DofBlurNearDistance = 0.2f,
			DofBlurNearTransition = 0.2f,
			DofBlurAmount = 0.035f,
			ExposureMultiplier = 1.0f
		};
	}
}
