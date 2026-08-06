using Godot;
using SmolProject.World.Gen;

namespace SmolProject.World;

/// <summary>
/// One person walking a route. The walk is a hand-built cycle rather than an
/// animation clip: hip and knee angles come from two bumps per stride, the
/// pelvis drops at each double-support phase, the shoulders counter-rotate, and
/// the arms swing opposite the legs. That is most of what makes a walk read as a
/// walk rather than as a sliding mannequin.
/// </summary>
public partial class Pedestrian : Node3D
{
	private PedestrianKit.Rig _rig = null!;
	private Vector3[] _route = System.Array.Empty<Vector3>();
	private bool _pingPong;
	private int _target;
	private int _step = 1;

	private float _speed = 1.25f;
	private float _phase;
	private float _yaw;
	private float _pauseTimer;
	private float _lookTimer;
	private float _lookYaw;
	private float _idleSeed;
	private float _poseAccum;

	/// <summary>Raised when a foot lands, so the director can place a footstep.</summary>
	public System.Action<Vector3>? FootPlanted;

	public bool Idle { get; private set; }
	public float Height => _rig.Height;

	public void Setup(ulong seed, Vector3[] route, bool pingPong)
	{
		var rng = new Rng(seed);
		_rig = PedestrianKit.Build(seed);
		AddChild(_rig.Root);

		_route = route;
		_pingPong = pingPong;
		_idleSeed = rng.Range(0f, 100f);
		_speed = rng.Range(0.95f, 1.55f) * Mathf.Lerp(0.85f, 1.05f, _rig.StrideScale);
		Idle = route.Length < 2;

		if (route.Length > 0)
		{
			var start = rng.RangeInt(0, route.Length);
			Position = route[start];
			_target = route.Length > 1 ? (start + 1) % route.Length : start;
			_phase = rng.Range(0f, Mathf.Tau);
			var dir = route.Length > 1 ? (route[_target] - Position) : Vector3.Forward;
			_yaw = Mathf.Atan2(-dir.X, -dir.Z);
			Rotation = new Vector3(0f, _yaw, 0f);
		}

		_lookTimer = rng.Range(1f, 6f);
	}

	/// <summary>Advance the walk. <paramref name="poseDelta"/> is 0 to skip posing.</summary>
	public void Tick(float delta, float poseDelta, Vector3 cameraPos)
	{
		if (!Idle)
		{
			Advance(delta, cameraPos);
		}
		else
		{
			_phase = Mathf.PosMod(_phase + delta * 0.35f, Mathf.Tau);
		}

		_poseAccum += poseDelta;
		if (poseDelta > 0f)
		{
			Pose(_poseAccum);
			_poseAccum = 0f;
		}
	}

	private void Advance(float delta, Vector3 cameraPos)
	{
		if (_pauseTimer > 0f)
		{
			_pauseTimer -= delta;
			// Still breathing, just not going anywhere.
			_phase = Mathf.PosMod(_phase + delta * 0.4f, Mathf.Tau);
			return;
		}

		var goal = _route[_target];
		var to = goal - Position;
		to.Y = 0f;
		var dist = to.Length();

		if (dist < 0.35f)
		{
			NextWaypoint();
			return;
		}

		var dir = to / dist;

		// Give way: nobody walks straight through the player, they edge around.
		var away = Position - cameraPos;
		away.Y = 0f;
		var near = away.Length();
		var speed = _speed;
		if (near < 1.6f && near > 0.01f)
		{
			var side = new Vector3(-dir.Z, 0f, dir.X);
			var push = Mathf.Clamp((1.6f - near) / 1.6f, 0f, 1f);
			var sign = side.Dot(away) >= 0f ? 1f : -1f;
			dir = (dir + side * sign * push * 1.4f).Normalized();
			speed *= Mathf.Lerp(1f, 0.45f, push);
		}

		var targetYaw = Mathf.Atan2(-dir.X, -dir.Z);
		_yaw = Mathf.LerpAngle(_yaw, targetYaw, 1f - Mathf.Exp(-6f * delta));
		Rotation = new Vector3(0f, _yaw, 0f);

		var forward = new Vector3(-Mathf.Sin(_yaw), 0f, -Mathf.Cos(_yaw));
		var travel = speed * delta;
		Position += forward * travel;
		Position = new Vector3(Position.X, Mathf.Lerp(Position.Y, goal.Y, 1f - Mathf.Exp(-4f * delta)), Position.Z);

		// Stride length scales with leg length, so tall people take longer steps.
		var stride = 0.78f * _rig.StrideScale;
		var before = _phase;
		_phase = Mathf.PosMod(_phase + travel / stride * Mathf.Pi, Mathf.Tau);

		// Foot plants at phase 0 and π.
		if (Crossed(before, _phase, 0f) || Crossed(before, _phase, Mathf.Pi))
		{
			FootPlanted?.Invoke(GlobalPosition);
		}
	}

	private static bool Crossed(float from, float to, float mark)
	{
		if (to >= from)
		{
			return from < mark && to >= mark;
		}

		// Wrapped past 2π.
		return from < mark || to >= mark;
	}

	private void NextWaypoint()
	{
		if (_route.Length < 2)
		{
			return;
		}

		if (_pingPong)
		{
			if (_target + _step >= _route.Length || _target + _step < 0)
			{
				_step = -_step;
			}

			_target += _step;
		}
		else
		{
			_target = (_target + 1) % _route.Length;
		}

		// Occasionally somebody stops to look at something.
		if (GD.Randf() < 0.16f)
		{
			_pauseTimer = (float)GD.RandRange(1.2, 5.0);
		}
	}

	// ------------------------------------------------------------------ pose

	private static float Bump(float phase, float centre, float width)
	{
		var d = Mathf.Abs(Mathf.AngleDifference(centre, phase));
		return Mathf.Exp(-(d * d) / (width * width));
	}

	private void Pose(float delta)
	{
		var moving = !Idle && _pauseTimer <= 0f;
		var amp = moving ? 1f : 0.14f;
		var t = Time.GetTicksMsec() * 0.001f + _idleSeed;

		// --- legs ---------------------------------------------------------
		PoseLeg(_rig.HipL, _rig.KneeL, _rig.AnkleL, _phase, amp);
		PoseLeg(_rig.HipR, _rig.KneeR, _rig.AnkleR, Mathf.PosMod(_phase + Mathf.Pi, Mathf.Tau), amp);

		// --- arms (opposite the legs) --------------------------------------
		PoseArm(_rig.ShoulderL, _rig.ElbowL, Mathf.PosMod(_phase + Mathf.Pi, Mathf.Tau), amp, -1f);
		PoseArm(_rig.ShoulderR, _rig.ElbowR, _phase, amp, 1f);

		// --- pelvis --------------------------------------------------------
		// Lowest at each double-support, plus a list toward the swing side.
		var bob = -(0.010f + 0.014f * amp) * (0.5f + 0.5f * Mathf.Cos(_phase * 2f)) * _rig.Height;
		var breathe = Mathf.Sin(t * 1.6f) * 0.004f * _rig.Height;
		_rig.Hips.Position = new Vector3(0f, _rig.HipY + bob + breathe, 0f);
		_rig.Hips.Rotation = new Vector3(
			0f,
			Mathf.DegToRad(5.5f * amp) * Mathf.Cos(_phase),
			Mathf.DegToRad(3.2f * amp) * Mathf.Cos(_phase));

		// --- chest: counter-rotates, leans a little into the walk ----------
		var lean = Mathf.DegToRad(moving ? 3.5f : 1.2f);
		_rig.Chest.Rotation = new Vector3(
			lean,
			Mathf.DegToRad(-4.5f * amp) * Mathf.Cos(_phase),
			Mathf.DegToRad(-1.8f * amp) * Mathf.Cos(_phase));

		// --- head: holds level, drifts to look around -----------------------
		_lookTimer -= delta;
		if (_lookTimer <= 0f)
		{
			_lookTimer = (float)GD.RandRange(2.5, 8.0);
			_lookYaw = (float)GD.RandRange(-0.55, 0.55);
		}

		var headYaw = Mathf.LerpAngle(_rig.Head.Rotation.Y, _lookYaw + Mathf.DegToRad(3f) * Mathf.Cos(_phase), 1f - Mathf.Exp(-3f * delta));
		_rig.Head.Rotation = new Vector3(-lean + Mathf.Sin(t * 0.9f) * 0.02f, headYaw, 0f);
	}

	private void PoseLeg(Node3D hip, Node3D knee, Node3D ankle, float phase, float amp)
	{
		// φ = 0 is heel contact with the leg reaching forward.
		var thigh = Mathf.DegToRad(23f * amp) * Mathf.Cos(phase);
		// Knee only bends one way: a small stance flex and a big swing flex.
		var bend = Mathf.DegToRad(13f) * Bump(phase, 0.55f, 0.85f)
			+ Mathf.DegToRad(62f) * Bump(phase, 4.35f, 1.05f);
		var kneeAngle = -bend * amp;
		// Foot stays roughly level, then pushes off at the end of stance.
		var foot = -(thigh + kneeAngle) * 0.55f
			+ Mathf.DegToRad(20f * amp) * Bump(phase, 2.95f, 0.55f)
			- Mathf.DegToRad(9f * amp) * Bump(phase, 4.4f, 0.9f);

		hip.Rotation = new Vector3(thigh, 0f, 0f);
		knee.Rotation = new Vector3(kneeAngle, 0f, 0f);
		ankle.Rotation = new Vector3(foot, 0f, 0f);
	}

	private void PoseArm(Node3D shoulder, Node3D elbow, float phase, float amp, float side)
	{
		var swing = Mathf.DegToRad(17f * amp) * Mathf.Cos(phase);
		// Arms hang slightly out from the body and are never quite straight.
		shoulder.Rotation = new Vector3(swing, 0f, side * Mathf.DegToRad(4.5f));
		elbow.Rotation = new Vector3(Mathf.DegToRad(14f + 14f * amp * (0.5f + 0.5f * Mathf.Cos(phase))), 0f, 0f);
	}
}
