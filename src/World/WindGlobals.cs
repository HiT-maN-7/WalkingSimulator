using Godot;

namespace SmolProject.World;

/// <summary>
/// Shared wind state for blossoms, banners, petals and the canal.
/// Gusts ramp in and out on a smooth envelope so the whole street breathes
/// together instead of snapping between two strengths.
/// </summary>
public partial class WindGlobals : Node
{
	public static WindGlobals Instance { get; private set; } = null!;

	[Export] public Vector3 BaseDirection { get; set; } = new(0.86f, 0.02f, -0.5f);
	[Export] public float BaseStrength { get; set; } = 0.42f;
	[Export] public float GustIntervalMin { get; set; } = 5f;
	[Export] public float GustIntervalMax { get; set; } = 13f;
	[Export] public float GustAttack { get; set; } = 0.9f;
	[Export] public float GustHold { get; set; } = 1.4f;
	[Export] public float GustRelease { get; set; } = 2.6f;
	[Export] public float GustMultiplier { get; set; } = 2.2f;
	/// <summary>How far the wind direction wanders, in degrees.</summary>
	[Export] public float DirectionWander { get; set; } = 22f;

	private float _timer;
	private float _gustTime = -1f;
	private float _envelope;
	private float _wanderPhase;

	/// <summary>Current wind direction including wander.</summary>
	public Vector3 WindDirection { get; private set; } = new(0.86f, 0.02f, -0.5f);

	public float EffectiveStrength => BaseStrength * Mathf.Lerp(1f, GustMultiplier, _envelope);

	public Vector3 WindVector => WindDirection * EffectiveStrength;

	/// <summary>0-1 gust envelope — useful for triggering petal bursts and audio.</summary>
	public float GustEnvelope => _envelope;

	public override void _Ready()
	{
		Instance = this;
		ProcessPriority = -60;
		BaseDirection = BaseDirection.Normalized();
		WindDirection = BaseDirection;
		_timer = (float)GD.RandRange(GustIntervalMin, GustIntervalMax);
		_wanderPhase = (float)GD.RandRange(0.0, 10.0);
	}

	public override void _Process(double delta)
	{
		var dt = (float)delta;

		if (_gustTime >= 0f)
		{
			_gustTime += dt;
			var attackEnd = GustAttack;
			var holdEnd = attackEnd + GustHold;
			var releaseEnd = holdEnd + GustRelease;

			if (_gustTime < attackEnd)
			{
				_envelope = Mathf.SmoothStep(0f, 1f, _gustTime / Mathf.Max(attackEnd, 1e-3f));
			}
			else if (_gustTime < holdEnd)
			{
				_envelope = 1f;
			}
			else if (_gustTime < releaseEnd)
			{
				_envelope = 1f - Mathf.SmoothStep(0f, 1f, (_gustTime - holdEnd) / Mathf.Max(GustRelease, 1e-3f));
			}
			else
			{
				_envelope = 0f;
				_gustTime = -1f;
				_timer = (float)GD.RandRange(GustIntervalMin, GustIntervalMax);
			}
		}
		else
		{
			_timer -= dt;
			if (_timer <= 0f)
			{
				_gustTime = 0f;
			}
		}

		// Slow directional wander, stronger during a gust.
		_wanderPhase += dt * 0.12f;
		var wander = Mathf.DegToRad(DirectionWander) *
			(Mathf.Sin(_wanderPhase) * 0.6f + Mathf.Sin(_wanderPhase * 2.7f) * 0.4f) *
			Mathf.Lerp(0.5f, 1f, _envelope);
		WindDirection = BaseDirection.Rotated(Vector3.Up, wander).Normalized();
	}
}
