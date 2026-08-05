using System.Collections.Generic;
using Godot;

namespace SmolProject.World;

/// <summary>
/// The single source of truth for lighting. Holds a set of hand-graded keyframes
/// across the day and drives the sky shader, the sun, the environment, the ridge
/// impostors and every emissive material from one interpolated state — so the sky,
/// the fog, the shadows and the shop signs can never disagree with each other.
/// </summary>
public partial class TimeOfDay : Node
{
	public static TimeOfDay? Instance { get; private set; }

	/// <summary>Hour of day, 0-24.</summary>
	[Export(PropertyHint.Range, "0,24,0.01")] public float Hour { get; set; } = 17.15f;

	/// <summary>
	/// In-game hours per real second. The default is one in-game hour per ~2.5
	/// real minutes, so a walk across town spans a believable slice of evening
	/// rather than racing through a whole day.
	/// </summary>
	[Export] public float TimeScale { get; set; } = 0.0066f;

	[Export] public bool Paused { get; set; }

	/// <summary>Compass direction the sun tracks across (degrees).</summary>
	[Export] public float SunAzimuthBase { get; set; } = 152f;

	private WorldEnvironment _worldEnv = null!;
	private DirectionalLight3D _sun = null!;
	private DirectionalLight3D _moon = null!;
	private DirectionalLight3D _fill = null!;
	private ShaderMaterial _skyMaterial = null!;
	private float _lastAppliedHour = float.NaN;

	private static readonly List<ShaderMaterial> NightMaterials = new();
	private static readonly List<ShaderMaterial> RidgeMaterials = new();
	private static readonly List<ShaderMaterial> WaterMaterials = new();
	private static readonly List<(StandardMaterial3D mat, float baseEnergy)> LampMaterials = new();
	private static readonly List<Light3D> StreetLights = new();

	public float NightBlend { get; private set; }
	public Vector3 SunDirection { get; private set; } = Vector3.Up;

	public static void RegisterNightMaterial(ShaderMaterial m)
	{
		NightMaterials.Add(m);
		Instance?.PushMaterialState();
	}

	public static void RegisterRidgeMaterial(ShaderMaterial m)
	{
		RidgeMaterials.Add(m);
		Instance?.PushMaterialState();
	}

	public static void RegisterWaterMaterial(ShaderMaterial m)
	{
		WaterMaterials.Add(m);
		Instance?.PushMaterialState();
	}

	public static void RegisterLampMaterial(StandardMaterial3D m, float baseEnergy)
	{
		LampMaterials.Add((m, baseEnergy));
		Instance?.PushMaterialState();
	}

	public static void RegisterStreetLight(Light3D light)
	{
		StreetLights.Add(light);
		Instance?.PushMaterialState();
	}

	/// <summary>Clears registrations — call before rebuilding a world.</summary>
	public static void ResetRegistrations()
	{
		NightMaterials.Clear();
		RidgeMaterials.Clear();
		WaterMaterials.Clear();
		LampMaterials.Clear();
		StreetLights.Clear();
	}

	// ------------------------------------------------------------------ presets

	private struct Key
	{
		public float Hour;
		public float SunElevation;
		public float AzimuthOffset;
		public Color SunColor;
		public float SunEnergy;
		public float ShadowOpacity;
		public Color FillColor;
		public float FillEnergy;
		public float MoonEnergy;

		public Color Zenith;
		public Color Mid;
		public Color HorizonCol;
		public Color GroundCol;
		public Color CloudLit;
		public Color CloudShadow;
		public Color CloudRim;
		public float CloudCoverage;
		public float SkyExposure;

		public Color AmbientColor;
		public float AmbientEnergy;

		public Color FogColor;
		public float FogDensity;
		public float VolDensity;
		public Color VolAlbedo;
		public float VolEmissionEnergy;

		public float GlowIntensity;
		public float GlowBloom;
		public float Brightness;
		public float Contrast;
		public float Saturation;
		public float Stars;
		public float Night;
		public float RidgeHaze;
		public Color RidgeTint;
	}

	private static readonly Key[] Keys =
	{
		// ---- 04:40 first light ------------------------------------------
		new()
		{
			Hour = 4.7f, SunElevation = -6f, AzimuthOffset = -62f,
			SunColor = new Color(0.72f, 0.52f, 0.55f), SunEnergy = 0.25f, ShadowOpacity = 0.5f,
			FillColor = new Color(0.42f, 0.52f, 0.78f), FillEnergy = 0.35f, MoonEnergy = 0.12f,
			Zenith = new Color(0.10f, 0.16f, 0.36f), Mid = new Color(0.28f, 0.32f, 0.52f),
			HorizonCol = new Color(0.72f, 0.52f, 0.52f), GroundCol = new Color(0.20f, 0.20f, 0.26f),
			CloudLit = new Color(0.70f, 0.62f, 0.70f), CloudShadow = new Color(0.26f, 0.28f, 0.42f),
			CloudRim = new Color(0.95f, 0.62f, 0.55f), CloudCoverage = 0.5f, SkyExposure = 0.9f,
			AmbientColor = new Color(0.48f, 0.54f, 0.72f), AmbientEnergy = 0.42f,
			FogColor = new Color(0.55f, 0.55f, 0.68f), FogDensity = 0.00300f,
			VolDensity = 0.00918f, VolAlbedo = new Color(0.72f, 0.72f, 0.86f), VolEmissionEnergy = 0.02f,
			GlowIntensity = 0.212f, GlowBloom = 0.099f,
			Brightness = 1.0f, Contrast = 1.06f, Saturation = 0.92f,
			Stars = 0.55f, Night = 0.75f, RidgeHaze = 0.7f, RidgeTint = new Color(0.30f, 0.34f, 0.48f)
		},
		// ---- 06:20 sunrise ----------------------------------------------
		new()
		{
			Hour = 6.35f, SunElevation = 7f, AzimuthOffset = -52f,
			SunColor = new Color(1.0f, 0.66f, 0.44f), SunEnergy = 1.35f, ShadowOpacity = 0.78f,
			FillColor = new Color(0.46f, 0.58f, 0.86f), FillEnergy = 0.30f, MoonEnergy = 0f,
			Zenith = new Color(0.16f, 0.36f, 0.68f), Mid = new Color(0.48f, 0.62f, 0.86f),
			HorizonCol = new Color(1.0f, 0.76f, 0.60f), GroundCol = new Color(0.44f, 0.40f, 0.38f),
			CloudLit = new Color(1.0f, 0.90f, 0.86f), CloudShadow = new Color(0.52f, 0.52f, 0.66f),
			CloudRim = new Color(1.0f, 0.72f, 0.50f), CloudCoverage = 0.48f, SkyExposure = 1.0f,
			AmbientColor = new Color(0.62f, 0.70f, 0.88f), AmbientEnergy = 0.52f,
			FogColor = new Color(0.95f, 0.80f, 0.72f), FogDensity = 0.00225f,
			VolDensity = 0.00775f, VolAlbedo = new Color(1.0f, 0.88f, 0.80f), VolEmissionEnergy = 0.03f,
			GlowIntensity = 0.194f, GlowBloom = 0.108f,
			Brightness = 1.01f, Contrast = 1.05f, Saturation = 1.0f,
			Stars = 0f, Night = 0.18f, RidgeHaze = 0.62f, RidgeTint = new Color(0.44f, 0.46f, 0.54f)
		},
		// ---- 10:00 mid morning ------------------------------------------
		new()
		{
			Hour = 10f, SunElevation = 44f, AzimuthOffset = -28f,
			SunColor = new Color(1.0f, 0.95f, 0.88f), SunEnergy = 2.15f, ShadowOpacity = 0.88f,
			FillColor = new Color(0.55f, 0.68f, 0.95f), FillEnergy = 0.28f, MoonEnergy = 0f,
			Zenith = new Color(0.14f, 0.34f, 0.72f), Mid = new Color(0.44f, 0.64f, 0.92f),
			HorizonCol = new Color(0.86f, 0.90f, 0.94f), GroundCol = new Color(0.50f, 0.48f, 0.46f),
			CloudLit = new Color(1.0f, 1.0f, 0.99f), CloudShadow = new Color(0.60f, 0.63f, 0.75f),
			CloudRim = new Color(1.0f, 0.96f, 0.88f), CloudCoverage = 0.42f, SkyExposure = 1.0f,
			AmbientColor = new Color(0.84f, 0.88f, 0.96f), AmbientEnergy = 0.70f,
			FogColor = new Color(0.86f, 0.90f, 0.96f), FogDensity = 0.00150f,
			VolDensity = 0.00408f, VolAlbedo = new Color(0.92f, 0.94f, 1.0f), VolEmissionEnergy = 0.01f,
			GlowIntensity = 0.141f, GlowBloom = 0.072f,
			Brightness = 1.0f, Contrast = 1.04f, Saturation = 1.02f,
			Stars = 0f, Night = 0f, RidgeHaze = 0.5f, RidgeTint = new Color(0.48f, 0.54f, 0.60f)
		},
		// ---- 13:00 noon -------------------------------------------------
		new()
		{
			Hour = 13f, SunElevation = 58f, AzimuthOffset = 0f,
			SunColor = new Color(1.0f, 0.98f, 0.94f), SunEnergy = 2.35f, ShadowOpacity = 0.9f,
			FillColor = new Color(0.58f, 0.72f, 0.98f), FillEnergy = 0.26f, MoonEnergy = 0f,
			Zenith = new Color(0.12f, 0.32f, 0.74f), Mid = new Color(0.40f, 0.62f, 0.94f),
			HorizonCol = new Color(0.82f, 0.88f, 0.96f), GroundCol = new Color(0.52f, 0.50f, 0.46f),
			CloudLit = new Color(1.0f, 1.0f, 1.0f), CloudShadow = new Color(0.58f, 0.62f, 0.74f),
			CloudRim = new Color(1.0f, 0.98f, 0.92f), CloudCoverage = 0.32f, SkyExposure = 1.02f,
			AmbientColor = new Color(0.88f, 0.90f, 0.98f), AmbientEnergy = 0.78f,
			FogColor = new Color(0.84f, 0.88f, 0.96f), FogDensity = 0.00120f,
			VolDensity = 0.00320f, VolAlbedo = new Color(0.94f, 0.96f, 1.0f), VolEmissionEnergy = 0.008f,
			GlowIntensity = 0.120f, GlowBloom = 0.060f,
			Brightness = 1.01f, Contrast = 1.03f, Saturation = 1.0f,
			Stars = 0f, Night = 0f, RidgeHaze = 0.42f, RidgeTint = new Color(0.50f, 0.56f, 0.62f)
		},
		// ---- 16:40 late afternoon ---------------------------------------
		new()
		{
			Hour = 16.7f, SunElevation = 20f, AzimuthOffset = 30f,
			SunColor = new Color(1.0f, 0.88f, 0.72f), SunEnergy = 2.05f, ShadowOpacity = 0.86f,
			FillColor = new Color(0.48f, 0.62f, 0.95f), FillEnergy = 0.65f, MoonEnergy = 0f,
			Zenith = new Color(0.15f, 0.35f, 0.72f), Mid = new Color(0.48f, 0.66f, 0.92f),
			HorizonCol = new Color(0.96f, 0.86f, 0.76f), GroundCol = new Color(0.50f, 0.46f, 0.42f),
			CloudLit = new Color(1.0f, 0.98f, 0.94f), CloudShadow = new Color(0.58f, 0.60f, 0.72f),
			CloudRim = new Color(1.0f, 0.88f, 0.70f), CloudCoverage = 0.34f, SkyExposure = 1.0f,
			AmbientColor = new Color(0.74f, 0.80f, 0.94f), AmbientEnergy = 0.56f,
			FogColor = new Color(0.96f, 0.88f, 0.80f), FogDensity = 0.00165f,
			VolDensity = 0.00530f, VolAlbedo = new Color(1.0f, 0.94f, 0.86f), VolEmissionEnergy = 0.02f,
			GlowIntensity = 0.162f, GlowBloom = 0.090f,
			Brightness = 1.0f, Contrast = 1.05f, Saturation = 1.02f,
			Stars = 0f, Night = 0f, RidgeHaze = 0.52f, RidgeTint = new Color(0.46f, 0.52f, 0.60f)
		},
		// ---- 18:10 golden hour (the hero look) ---------------------------
		new()
		{
			Hour = 18.15f, SunElevation = 9.5f, AzimuthOffset = 46f,
			SunColor = new Color(1.0f, 0.85f, 0.70f), SunEnergy = 2.25f, ShadowOpacity = 0.82f,
			FillColor = new Color(0.40f, 0.56f, 0.95f), FillEnergy = 0.80f, MoonEnergy = 0f,
			Zenith = new Color(0.16f, 0.32f, 0.64f), Mid = new Color(0.52f, 0.64f, 0.86f),
			HorizonCol = new Color(1.0f, 0.74f, 0.55f), GroundCol = new Color(0.46f, 0.38f, 0.34f),
			CloudLit = new Color(1.0f, 0.93f, 0.86f), CloudShadow = new Color(0.52f, 0.50f, 0.62f),
			CloudRim = new Color(1.0f, 0.72f, 0.44f), CloudCoverage = 0.36f, SkyExposure = 1.02f,
			AmbientColor = new Color(0.68f, 0.75f, 0.92f), AmbientEnergy = 0.50f,
			FogColor = new Color(1.0f, 0.80f, 0.64f), FogDensity = 0.00216f,
			VolDensity = 0.00816f, VolAlbedo = new Color(0.94f, 0.88f, 0.86f), VolEmissionEnergy = 0.03f,
			GlowIntensity = 0.218f, GlowBloom = 0.117f,
			Brightness = 1.0f, Contrast = 1.08f, Saturation = 0.98f,
			Stars = 0f, Night = 0.10f, RidgeHaze = 0.60f, RidgeTint = new Color(0.44f, 0.44f, 0.54f)
		},
		// ---- 19:05 sunset ------------------------------------------------
		new()
		{
			Hour = 19.1f, SunElevation = -1.5f, AzimuthOffset = 56f,
			SunColor = new Color(1.0f, 0.46f, 0.30f), SunEnergy = 1.15f, ShadowOpacity = 0.6f,
			FillColor = new Color(0.40f, 0.52f, 0.88f), FillEnergy = 0.34f, MoonEnergy = 0.05f,
			Zenith = new Color(0.14f, 0.24f, 0.52f), Mid = new Color(0.48f, 0.48f, 0.72f),
			HorizonCol = new Color(1.0f, 0.56f, 0.44f), GroundCol = new Color(0.32f, 0.26f, 0.28f),
			CloudLit = new Color(1.0f, 0.80f, 0.76f), CloudShadow = new Color(0.40f, 0.38f, 0.52f),
			CloudRim = new Color(1.0f, 0.55f, 0.36f), CloudCoverage = 0.54f, SkyExposure = 1.0f,
			AmbientColor = new Color(0.58f, 0.62f, 0.80f), AmbientEnergy = 0.44f,
			FogColor = new Color(0.94f, 0.62f, 0.54f), FogDensity = 0.00285f,
			VolDensity = 0.01020f, VolAlbedo = new Color(1.0f, 0.72f, 0.62f), VolEmissionEnergy = 0.06f,
			GlowIntensity = 0.254f, GlowBloom = 0.135f,
			Brightness = 1.0f, Contrast = 1.08f, Saturation = 1.06f,
			Stars = 0.10f, Night = 0.45f, RidgeHaze = 0.66f, RidgeTint = new Color(0.34f, 0.32f, 0.44f)
		},
		// ---- 20:00 blue hour --------------------------------------------
		new()
		{
			Hour = 20.0f, SunElevation = -10f, AzimuthOffset = 66f,
			SunColor = new Color(0.55f, 0.42f, 0.52f), SunEnergy = 0.18f, ShadowOpacity = 0.35f,
			FillColor = new Color(0.36f, 0.48f, 0.86f), FillEnergy = 0.40f, MoonEnergy = 0.16f,
			Zenith = new Color(0.06f, 0.10f, 0.26f), Mid = new Color(0.16f, 0.24f, 0.46f),
			HorizonCol = new Color(0.50f, 0.40f, 0.50f), GroundCol = new Color(0.16f, 0.16f, 0.22f),
			CloudLit = new Color(0.46f, 0.46f, 0.60f), CloudShadow = new Color(0.18f, 0.20f, 0.32f),
			CloudRim = new Color(0.72f, 0.48f, 0.46f), CloudCoverage = 0.52f, SkyExposure = 0.95f,
			AmbientColor = new Color(0.42f, 0.50f, 0.72f), AmbientEnergy = 0.36f,
			FogColor = new Color(0.34f, 0.38f, 0.54f), FogDensity = 0.00330f,
			VolDensity = 0.01061f, VolAlbedo = new Color(0.60f, 0.66f, 0.86f), VolEmissionEnergy = 0.03f,
			GlowIntensity = 0.300f, GlowBloom = 0.144f,
			Brightness = 1.0f, Contrast = 1.06f, Saturation = 0.98f,
			Stars = 0.70f, Night = 0.92f, RidgeHaze = 0.72f, RidgeTint = new Color(0.20f, 0.22f, 0.34f)
		},
		// ---- 22:30 night -------------------------------------------------
		new()
		{
			Hour = 22.5f, SunElevation = -30f, AzimuthOffset = 80f,
			SunColor = new Color(0.4f, 0.4f, 0.5f), SunEnergy = 0.0f, ShadowOpacity = 0.3f,
			FillColor = new Color(0.32f, 0.44f, 0.82f), FillEnergy = 0.16f, MoonEnergy = 0.28f,
			Zenith = new Color(0.020f, 0.035f, 0.10f), Mid = new Color(0.05f, 0.08f, 0.18f),
			HorizonCol = new Color(0.14f, 0.16f, 0.26f), GroundCol = new Color(0.06f, 0.06f, 0.10f),
			CloudLit = new Color(0.20f, 0.22f, 0.32f), CloudShadow = new Color(0.06f, 0.07f, 0.13f),
			CloudRim = new Color(0.30f, 0.30f, 0.40f), CloudCoverage = 0.44f, SkyExposure = 0.95f,
			AmbientColor = new Color(0.28f, 0.36f, 0.58f), AmbientEnergy = 0.22f,
			FogColor = new Color(0.14f, 0.17f, 0.28f), FogDensity = 0.00375f,
			VolDensity = 0.01122f, VolAlbedo = new Color(0.34f, 0.42f, 0.62f), VolEmissionEnergy = 0.02f,
			GlowIntensity = 0.370f, GlowBloom = 0.162f,
			Brightness = 1.02f, Contrast = 1.05f, Saturation = 0.92f,
			Stars = 1.0f, Night = 1.0f, RidgeHaze = 0.55f, RidgeTint = new Color(0.10f, 0.12f, 0.20f)
		}
	};

	public void Initialize(WorldEnvironment worldEnv, DirectionalLight3D sun, DirectionalLight3D moon, DirectionalLight3D fill, ShaderMaterial skyMaterial)
	{
		_worldEnv = worldEnv;
		_sun = sun;
		_moon = moon;
		_fill = fill;
		_skyMaterial = skyMaterial;
	}

	public override void _Ready()
	{
		Instance = this;
		ProcessPriority = -50;
		Apply();
	}

	public override void _ExitTree()
	{
		if (Instance == this)
		{
			Instance = null;
		}
	}

	public override void _Process(double delta)
	{
		if (!Paused && TimeScale > 0f)
		{
			Hour = Mathf.PosMod(Hour + TimeScale * (float)delta, 24f);
			// Sky radiance is expensive; only re-grade when the clock moved enough
			// to matter. Stops the horizon from shimmering as uniforms thrash.
			if (float.IsNaN(_lastAppliedHour) || Mathf.Abs(Hour - _lastAppliedHour) >= 0.012f
				|| (Hour < _lastAppliedHour && _lastAppliedHour - Hour > 12f))
			{
				Apply();
			}
		}
	}

	/// <summary>Jump to an hour immediately (used by the sky scrub controls).</summary>
	public void SetHour(float hour)
	{
		Hour = Mathf.PosMod(hour, 24f);
		_lastAppliedHour = float.NaN;
		Apply();
	}

	public void Nudge(float hours)
	{
		SetHour(Hour + hours);
	}

	private static Key Sample(float hour)
	{
		// Keys are sorted; wrap around midnight.
		var last = Keys.Length - 1;
		if (hour <= Keys[0].Hour)
		{
			var span = Keys[0].Hour + (24f - Keys[last].Hour);
			var t = span < 1e-4f ? 0f : (hour + (24f - Keys[last].Hour)) / span;
			return Lerp(Keys[last], Keys[0], t);
		}

		if (hour >= Keys[last].Hour)
		{
			var span = Keys[0].Hour + (24f - Keys[last].Hour);
			var t = span < 1e-4f ? 0f : (hour - Keys[last].Hour) / span;
			return Lerp(Keys[last], Keys[0], t);
		}

		for (var i = 0; i < last; i++)
		{
			if (hour >= Keys[i].Hour && hour <= Keys[i + 1].Hour)
			{
				var t = (hour - Keys[i].Hour) / Mathf.Max(Keys[i + 1].Hour - Keys[i].Hour, 1e-4f);
				// Smoothstep so transitions ease rather than tick linearly.
				t = t * t * (3f - 2f * t);
				return Lerp(Keys[i], Keys[i + 1], t);
			}
		}

		return Keys[0];
	}

	private static Key Lerp(Key a, Key b, float t)
	{
		return new Key
		{
			Hour = Mathf.Lerp(a.Hour, b.Hour, t),
			SunElevation = Mathf.Lerp(a.SunElevation, b.SunElevation, t),
			AzimuthOffset = Mathf.Lerp(a.AzimuthOffset, b.AzimuthOffset, t),
			SunColor = a.SunColor.Lerp(b.SunColor, t),
			SunEnergy = Mathf.Lerp(a.SunEnergy, b.SunEnergy, t),
			ShadowOpacity = Mathf.Lerp(a.ShadowOpacity, b.ShadowOpacity, t),
			FillColor = a.FillColor.Lerp(b.FillColor, t),
			FillEnergy = Mathf.Lerp(a.FillEnergy, b.FillEnergy, t),
			MoonEnergy = Mathf.Lerp(a.MoonEnergy, b.MoonEnergy, t),
			Zenith = a.Zenith.Lerp(b.Zenith, t),
			Mid = a.Mid.Lerp(b.Mid, t),
			HorizonCol = a.HorizonCol.Lerp(b.HorizonCol, t),
			GroundCol = a.GroundCol.Lerp(b.GroundCol, t),
			CloudLit = a.CloudLit.Lerp(b.CloudLit, t),
			CloudShadow = a.CloudShadow.Lerp(b.CloudShadow, t),
			CloudRim = a.CloudRim.Lerp(b.CloudRim, t),
			CloudCoverage = Mathf.Lerp(a.CloudCoverage, b.CloudCoverage, t),
			SkyExposure = Mathf.Lerp(a.SkyExposure, b.SkyExposure, t),
			AmbientColor = a.AmbientColor.Lerp(b.AmbientColor, t),
			AmbientEnergy = Mathf.Lerp(a.AmbientEnergy, b.AmbientEnergy, t),
			FogColor = a.FogColor.Lerp(b.FogColor, t),
			FogDensity = Mathf.Lerp(a.FogDensity, b.FogDensity, t),
			VolDensity = Mathf.Lerp(a.VolDensity, b.VolDensity, t),
			VolAlbedo = a.VolAlbedo.Lerp(b.VolAlbedo, t),
			VolEmissionEnergy = Mathf.Lerp(a.VolEmissionEnergy, b.VolEmissionEnergy, t),
			GlowIntensity = Mathf.Lerp(a.GlowIntensity, b.GlowIntensity, t),
			GlowBloom = Mathf.Lerp(a.GlowBloom, b.GlowBloom, t),
			Brightness = Mathf.Lerp(a.Brightness, b.Brightness, t),
			Contrast = Mathf.Lerp(a.Contrast, b.Contrast, t),
			Saturation = Mathf.Lerp(a.Saturation, b.Saturation, t),
			Stars = Mathf.Lerp(a.Stars, b.Stars, t),
			Night = Mathf.Lerp(a.Night, b.Night, t),
			RidgeHaze = Mathf.Lerp(a.RidgeHaze, b.RidgeHaze, t),
			RidgeTint = a.RidgeTint.Lerp(b.RidgeTint, t)
		};
	}

	public void Apply()
	{
		if (_worldEnv == null || _sun == null)
		{
			return;
		}

		_lastAppliedHour = Hour;
		var k = Sample(Hour);
		NightBlend = k.Night;

		// ---- sun / moon -------------------------------------------------
		var azimuth = SunAzimuthBase + k.AzimuthOffset;
		_sun.RotationDegrees = new Vector3(-k.SunElevation, azimuth, 0f);
		_sun.LightColor = k.SunColor;
		_sun.LightEnergy = k.SunEnergy;
		_sun.ShadowOpacity = k.ShadowOpacity;
		_sun.Visible = k.SunEnergy > 0.01f;
		// Wider sun disc near the horizon = softer, longer shadow penumbra.
		_sun.LightAngularDistance = Mathf.Lerp(1.9f, 0.7f, Mathf.Clamp(k.SunElevation / 45f, 0f, 1f));

		SunDirection = -_sun.GlobalTransform.Basis.Z;

		if (_moon != null)
		{
			_moon.RotationDegrees = new Vector3(-Mathf.Max(12f, -k.SunElevation), azimuth + 180f, 0f);
			_moon.LightEnergy = k.MoonEnergy;
			_moon.Visible = k.MoonEnergy > 0.005f;
		}

		if (_fill != null)
		{
			_fill.LightColor = k.FillColor;
			_fill.LightEnergy = k.FillEnergy;
		}

		// ---- sky --------------------------------------------------------
		if (_skyMaterial != null)
		{
			_skyMaterial.SetShaderParameter("sun_direction", SunDirection);
			_skyMaterial.SetShaderParameter("sun_color", k.SunColor.Lerp(new Color(1f, 1f, 1f), 0.25f));
			_skyMaterial.SetShaderParameter("zenith_color", k.Zenith);
			_skyMaterial.SetShaderParameter("mid_color", k.Mid);
			_skyMaterial.SetShaderParameter("horizon_color", k.HorizonCol);
			_skyMaterial.SetShaderParameter("ground_color", k.GroundCol);
			_skyMaterial.SetShaderParameter("cloud_lit_color", k.CloudLit);
			_skyMaterial.SetShaderParameter("cloud_shadow_color", k.CloudShadow);
			_skyMaterial.SetShaderParameter("cloud_rim_color", k.CloudRim);
			_skyMaterial.SetShaderParameter("cloud_coverage", k.CloudCoverage);
			_skyMaterial.SetShaderParameter("exposure", k.SkyExposure);
			_skyMaterial.SetShaderParameter("star_amount", k.Stars);
			_skyMaterial.SetShaderParameter("night_blend", k.Night);
			// The disc gets huge and dim at the horizon, tiny and fierce at noon.
			var elev01 = Mathf.Clamp(k.SunElevation / 40f, 0f, 1f);
			_skyMaterial.SetShaderParameter("sun_disc_size", Mathf.Lerp(0.034f, 0.014f, elev01));
			_skyMaterial.SetShaderParameter("sun_disc_energy", Mathf.Lerp(9f, 26f, elev01));
			_skyMaterial.SetShaderParameter("sun_glow_energy", Mathf.Lerp(2.1f, 0.7f, elev01));
			_skyMaterial.SetShaderParameter("sun_glow_size", Mathf.Lerp(14f, 60f, elev01));
		}

		// ---- environment ------------------------------------------------
		var env = _worldEnv.Environment;
		env.AmbientLightColor = k.AmbientColor;
		env.AmbientLightEnergy = k.AmbientEnergy;
		env.FogLightColor = k.FogColor;
		env.FogDensity = k.FogDensity;
		env.VolumetricFogDensity = k.VolDensity;
		env.VolumetricFogAlbedo = k.VolAlbedo;
		env.VolumetricFogEmissionEnergy = k.VolEmissionEnergy;
		env.GlowIntensity = k.GlowIntensity;
		env.GlowBloom = k.GlowBloom;
		env.AdjustmentBrightness = k.Brightness;
		env.AdjustmentContrast = k.Contrast;
		env.AdjustmentSaturation = k.Saturation;

		PushMaterialState(k);
	}

	private void PushMaterialState()
	{
		PushMaterialState(Sample(Hour));
	}

	private void PushMaterialState(Key k)
	{
		foreach (var m in NightMaterials)
		{
			m.SetShaderParameter("night_blend", k.Night);
		}

		foreach (var m in RidgeMaterials)
		{
			m.SetShaderParameter("haze_amount", k.RidgeHaze);
			m.SetShaderParameter("ridge_color", k.RidgeTint);
			m.SetShaderParameter("haze_color", k.FogColor.Lerp(k.HorizonCol, 0.5f));
			m.SetShaderParameter("sun_wash", k.SunColor);
			m.SetShaderParameter("sun_wash_amount", Mathf.Lerp(0.05f, 0.45f, k.Night < 0.5f ? 1f - Mathf.Abs(k.SunElevation) / 25f : 0f));
			m.SetShaderParameter("tree_color", k.RidgeTint.Darkened(0.25f));
		}

		foreach (var m in WaterMaterials)
		{
			m.SetShaderParameter("sky_color", k.HorizonCol.Lerp(k.Mid, 0.35f));
			m.SetShaderParameter("shallow_color", k.HorizonCol.Darkened(0.45f).Lerp(new Color(0.22f, 0.34f, 0.36f), 0.55f));
			m.SetShaderParameter("deep_color", k.Zenith.Darkened(0.35f).Lerp(new Color(0.08f, 0.16f, 0.20f), 0.65f));
		}

		// Street lamps and vending glow fade in as the sky goes down.
		var lampLevel = Mathf.SmoothStep(0.10f, 0.55f, k.Night);
		foreach (var (mat, baseEnergy) in LampMaterials)
		{
			mat.EmissionEnergyMultiplier = baseEnergy * Mathf.Lerp(0.25f, 1f, lampLevel);
		}

		foreach (var light in StreetLights)
		{
			light.Visible = lampLevel > 0.02f;
			light.LightEnergy = light.GetMeta("base_energy", 1f).AsSingle() * lampLevel;
		}
	}
}
