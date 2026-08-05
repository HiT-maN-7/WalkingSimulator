using Godot;
using SmolProject.World.Gen;

namespace SmolProject.World;

/// <summary>
/// Falling sakura. Three layers working together:
///   1. a wide slow drift that always fills the air,
///   2. a gust burst that only fires when WindGlobals gusts,
///   3. petals already on the ground, accumulating and fading in a ring buffer.
/// The emitter follows the camera so density is where the player is looking,
/// which is much cheaper than blanketing the whole town.
/// </summary>
public partial class PetalSystem : Node3D
{
	[Export] public float AreaSize { get; set; } = 34f;
	[Export] public float Ceiling { get; set; } = 5.8f;
	[Export] public int DriftAmount { get; set; } = 520;
	[Export] public int GustAmount { get; set; } = 380;
	[Export] public int MaxGroundPetals { get; set; } = 900;
	[Export] public bool FollowCamera { get; set; } = true;

	private GpuParticles3D _drift = null!;
	private GpuParticles3D _gust = null!;
	private MultiMeshInstance3D _ground = null!;
	private ParticleProcessMaterial _driftProcess = null!;
	private ParticleProcessMaterial _gustProcess = null!;

	private Vector3[] _groundPos = null!;
	private float[] _groundAge = null!;
	private float[] _groundLife = null!;
	private float[] _groundRot = null!;
	private float[] _groundScale = null!;
	private int _groundCount;
	private int _groundWrite;
	private float _spawnAccum;
	private float _lastGust;
	private Camera3D? _camera;
	private readonly Rng _rng = new(0xC0FFEE);

	public override void _Ready()
	{
		var petalMesh = PetalMesh();
		var petalMat = MaterialLibrary.Petal();

		_driftProcess = MakeProcess(gust: false);
		_drift = new GpuParticles3D
		{
			Name = "Drift",
			Amount = DriftAmount,
			Lifetime = 7.5f,
			Randomness = 0.8f,
			FixedFps = 30,
			Interpolate = true,
			DrawPass1 = petalMesh,
			ProcessMaterial = _driftProcess,
			MaterialOverride = petalMat,
			TransformAlign = GpuParticles3D.TransformAlignEnum.ZBillboardYToVelocity,
			VisibilityAabb = new Aabb(new Vector3(-AreaSize, -Ceiling - 4f, -AreaSize), new Vector3(AreaSize * 2f, Ceiling + 8f, AreaSize * 2f)),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		};
		AddChild(_drift);

		_gustProcess = MakeProcess(gust: true);
		_gust = new GpuParticles3D
		{
			Name = "Gust",
			Amount = GustAmount,
			Lifetime = 4.5f,
			Randomness = 0.9f,
			Emitting = false,
			FixedFps = 30,
			Interpolate = true,
			DrawPass1 = petalMesh,
			ProcessMaterial = _gustProcess,
			MaterialOverride = petalMat,
			TransformAlign = GpuParticles3D.TransformAlignEnum.ZBillboardYToVelocity,
			VisibilityAabb = new Aabb(new Vector3(-AreaSize, -Ceiling - 4f, -AreaSize), new Vector3(AreaSize * 2f, Ceiling + 8f, AreaSize * 2f)),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		};
		AddChild(_gust);

		_groundPos = new Vector3[MaxGroundPetals];
		_groundAge = new float[MaxGroundPetals];
		_groundLife = new float[MaxGroundPetals];
		_groundRot = new float[MaxGroundPetals];
		_groundScale = new float[MaxGroundPetals];
		_ground = BuildGroundLayer();
		AddChild(_ground);

		// Pre-seed the ground so the street already has petals on it at load.
		for (var i = 0; i < MaxGroundPetals / 2; i++)
		{
			SpawnGroundPetal(RandomGroundPos(), _rng.Range(0f, 30f));
		}
	}

	public override void _Process(double delta)
	{
		var dt = (float)delta;
		_camera ??= GetViewport().GetCamera3D();

		if (FollowCamera && _camera != null)
		{
			// Snap to a coarse grid so the emitter does not shimmer as you walk.
			var p = _camera.GlobalPosition;
			GlobalPosition = new Vector3(
				Mathf.Round(p.X / 4f) * 4f,
				Ceiling,
				Mathf.Round(p.Z / 4f) * 4f);
		}

		var wind = WindGlobals.Instance;
		if (wind != null)
		{
			var v = wind.WindVector;
			_driftProcess.Gravity = new Vector3(v.X * 1.1f, -1.55f, v.Z * 1.1f);
			_driftProcess.TurbulenceNoiseSpeed = new Vector3(v.X, 0.2f, v.Z) * 0.7f;
			_gustProcess.Gravity = new Vector3(v.X * 3.0f, -1.1f, v.Z * 3.0f);

			// Fire the burst layer on the rising edge of a gust.
			var g = wind.GustEnvelope;
			if (g > 0.55f && _lastGust <= 0.55f)
			{
				_gust.Restart();
				_gust.Emitting = true;
			}
			else if (g < 0.10f && _gust.Emitting)
			{
				_gust.Emitting = false;
			}

			_lastGust = g;

			// Gusts strip more petals off the trees.
			_spawnAccum += dt * Mathf.Lerp(14f, 55f, g);
		}
		else
		{
			_spawnAccum += dt * 14f;
		}

		while (_spawnAccum >= 1f)
		{
			_spawnAccum -= 1f;
			SpawnGroundPetal(RandomGroundPos(), 0f);
		}

		UpdateGround(dt);
	}

	private ParticleProcessMaterial MakeProcess(bool gust)
	{
		var m = new ParticleProcessMaterial
		{
			Direction = new Vector3(0.35f, -1f, -0.15f),
			Spread = gust ? 55f : 28f,
			InitialVelocityMin = gust ? 1.6f : 0.55f,
			InitialVelocityMax = gust ? 3.8f : 1.4f,
			Gravity = new Vector3(0.5f, gust ? -1.2f : -1.6f, -0.25f),
			AngularVelocityMin = gust ? -280f : -120f,
			AngularVelocityMax = gust ? 280f : 120f,
			AngleMin = 0f,
			AngleMax = 360f,
			DampingMin = 0.2f,
			DampingMax = 0.7f,
			ScaleMin = gust ? 0.7f : 0.85f,
			ScaleMax = gust ? 1.35f : 1.45f,
			EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
			EmissionBoxExtents = new Vector3(AreaSize * 0.45f, gust ? 2.2f : 1.1f, AreaSize * 0.45f),
			TurbulenceEnabled = true,
			TurbulenceNoiseStrength = gust ? 2.4f : 1.15f,
			TurbulenceNoiseScale = gust ? 1.6f : 2.2f,
			TurbulenceInfluenceMin = 0.3f,
			TurbulenceInfluenceMax = 0.8f,
			Color = Colors.White
		};

		// Fade in as they leave the canopy and out near the ground, so petals
		// never pop into or out of existence.
		var ramp = new Gradient
		{
			Offsets = new[] { 0f, 0.10f, 0.86f, 1f },
			Colors = new[]
			{
				new Color(1f, 1f, 1f, 0f),
				new Color(1f, 1f, 1f, 1f),
				new Color(1f, 1f, 1f, 1f),
				new Color(1f, 1f, 1f, 0f)
			}
		};
		m.ColorRamp = new GradientTexture1D { Gradient = ramp };
		return m;
	}

	private static QuadMesh? _petalMesh;

	private static QuadMesh PetalMesh()
	{
		return _petalMesh ??= new QuadMesh
		{
			Size = new Vector2(0.12f, 0.095f),
			Orientation = PlaneMesh.OrientationEnum.Z
		};
	}

	private MultiMeshInstance3D BuildGroundLayer()
	{
		// A single quad per settled petal, laid flat and slightly above the surface.
		var k = new MeshKit();
		k.QuadUnit(
			new Vector3(-0.5f, 0f, -0.5f),
			new Vector3(0.5f, 0f, -0.5f),
			new Vector3(0.5f, 0f, 0.5f),
			new Vector3(-0.5f, 0f, 0.5f));

		var mm = new MultiMesh
		{
			TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
			UseColors = true,
			Mesh = k.Build(),
			InstanceCount = MaxGroundPetals,
			VisibleInstanceCount = 0
		};

		var mat = MaterialLibrary.Petal();
		mat.SetShaderParameter("ambient_lift", 0.30f);
		mat.SetShaderParameter("translucency", 0.5f);

		return new MultiMeshInstance3D
		{
			Name = "SettledPetals",
			Multimesh = mm,
			MaterialOverride = mat,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			TopLevel = true,
			ExtraCullMargin = AreaSize
		};
	}

	private Vector3 RandomGroundPos()
	{
		var wind = WindGlobals.Instance;
		var dir = wind?.WindDirection ?? new Vector3(0.86f, 0f, -0.5f);
		var centre = _camera?.GlobalPosition ?? GlobalPosition;
		var x = centre.X + _rng.Range(-AreaSize * 0.55f, AreaSize * 0.55f);
		var z = centre.Z + _rng.Range(-AreaSize * 0.55f, AreaSize * 0.55f);
		// Drift downwind so piles form on the lee side of things.
		x += dir.X * _rng.Range(0f, 2.5f);
		z += dir.Z * _rng.Range(0f, 2.5f);
		return new Vector3(x, 0f, z);
	}

	private void SpawnGroundPetal(Vector3 pos, float initialAge)
	{
		// Drop onto whatever surface is actually there, so petals sit on the kerb
		// and the pavement rather than sinking through them.
		var space = GetWorld3D().DirectSpaceState;
		var query = PhysicsRayQueryParameters3D.Create(
			pos + new Vector3(0f, 3f, 0f), pos + new Vector3(0f, -1.5f, 0f), 1);
		var hit = space.IntersectRay(query);
		if (hit.Count == 0)
		{
			return;
		}

		var point = hit["position"].AsVector3();
		var normal = hit["normal"].AsVector3();
		if (normal.Y < 0.7f)
		{
			return; // do not stick to walls
		}

		var idx = _groundWrite % MaxGroundPetals;
		_groundWrite++;
		_groundPos[idx] = point + new Vector3(0f, 0.006f, 0f);
		_groundAge[idx] = initialAge;
		_groundLife[idx] = _rng.Range(45f, 110f);
		_groundRot[idx] = _rng.Range(0f, Mathf.Tau);
		_groundScale[idx] = _rng.Range(0.055f, 0.085f);
		_groundCount = Mathf.Min(_groundCount + 1, MaxGroundPetals);
	}

	private void UpdateGround(float dt)
	{
		var mm = _ground.Multimesh;
		var visible = 0;
		for (var i = 0; i < _groundCount; i++)
		{
			_groundAge[i] += dt;
			var life = _groundLife[i];
			if (_groundAge[i] >= life)
			{
				continue;
			}

			// Fade in on landing, fade out as they get swept away.
			var alpha = Mathf.Min(_groundAge[i] / 0.6f, 1f);
			alpha *= Mathf.Clamp((life - _groundAge[i]) / 6f, 0f, 1f);
			if (alpha <= 0.02f)
			{
				continue;
			}

			var s = _groundScale[i];
			var basis = Basis.Identity.Rotated(Vector3.Up, _groundRot[i]).Scaled(new Vector3(s, s, s * 0.78f));
			mm.SetInstanceTransform(visible, new Transform3D(basis, _groundPos[i]));
			mm.SetInstanceColor(visible, new Color(1f, 1f, 1f, alpha));
			visible++;
		}

		mm.VisibleInstanceCount = visible;
	}
}
