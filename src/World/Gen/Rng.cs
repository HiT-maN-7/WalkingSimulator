using Godot;

namespace SmolProject.World.Gen;

/// <summary>
/// Small deterministic PRNG. The town is generated at load, so every prop needs a
/// stable seed: change the seed and you get a different street, reload and you get
/// the same one back.
/// </summary>
public sealed class Rng
{
	private ulong _state;

	public Rng(ulong seed)
	{
		_state = seed == 0 ? 0x9E3779B97F4A7C15UL : seed;
	}

	public ulong NextRaw()
	{
		// SplitMix64
		_state += 0x9E3779B97F4A7C15UL;
		var z = _state;
		z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
		z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
		return z ^ (z >> 31);
	}

	/// <summary>Uniform in [0,1).</summary>
	public float Float() => (NextRaw() >> 11) * (1.0f / 9007199254740992.0f);

	public float Range(float min, float max) => min + (max - min) * Float();

	public int RangeInt(int minInclusive, int maxExclusive)
	{
		if (maxExclusive <= minInclusive)
		{
			return minInclusive;
		}

		return minInclusive + (int)(NextRaw() % (ulong)(maxExclusive - minInclusive));
	}

	public bool Chance(float probability) => Float() < probability;

	/// <summary>Signed value biased toward zero — good for jitter.</summary>
	public float Jitter(float magnitude) => (Float() + Float() - 1f) * magnitude;

	public Vector3 InsideUnitSphere()
	{
		for (var i = 0; i < 8; i++)
		{
			var v = new Vector3(Range(-1f, 1f), Range(-1f, 1f), Range(-1f, 1f));
			if (v.LengthSquared() <= 1f)
			{
				return v;
			}
		}

		return Vector3.Zero;
	}

	public Vector3 OnUnitSphere()
	{
		var z = Range(-1f, 1f);
		var a = Range(0f, Mathf.Tau);
		var r = Mathf.Sqrt(Mathf.Max(0f, 1f - z * z));
		return new Vector3(r * Mathf.Cos(a), z, r * Mathf.Sin(a));
	}

	public T Pick<T>(T[] items) => items[RangeInt(0, items.Length)];

	public Color TintAround(Color c, float hueJitter, float satJitter, float valJitter)
	{
		var h = c.H + Jitter(hueJitter);
		var s = Mathf.Clamp(c.S + Jitter(satJitter), 0f, 1f);
		var v = Mathf.Clamp(c.V + Jitter(valJitter), 0f, 1f);
		return Color.FromHsv(Mathf.PosMod(h, 1f), s, v, c.A);
	}

	/// <summary>Derive a stable child seed from a position — same spot, same prop.</summary>
	public static ulong SeedFrom(Vector3 p, int salt = 0)
	{
		unchecked
		{
			var x = (ulong)(long)Mathf.RoundToInt(p.X * 97f);
			var y = (ulong)(long)Mathf.RoundToInt(p.Y * 89f);
			var z = (ulong)(long)Mathf.RoundToInt(p.Z * 83f);
			var s = (ulong)(long)salt;
			return (x * 0x9E3779B1UL) ^ (y * 0x85EBCA77UL) ^ (z * 0xC2B2AE3DUL) ^ (s * 0x27D4EB2FUL) ^ 0xA0761D65UL;
		}
	}
}
