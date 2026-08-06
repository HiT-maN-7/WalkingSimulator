using System;
using Godot;

namespace SmolProject.Audio;

/// <summary>
/// The project ships no sound files, so every sound is synthesised into a
/// 16-bit PCM AudioStreamWAV at load and cached. Nothing here is a sample: the
/// footsteps are filtered noise bursts shaped per surface, the wind is layered
/// pink noise, the birds are frequency-swept sines, the chime is a struck bar
/// with a decaying partial stack.
/// </summary>
public static class ProceduralAudio
{
	private const int SampleRate = 44100;

	private static AudioStreamWav? _windLoop;
	private static AudioStreamWav? _doorChime;
	private static AudioStreamWav? _doorSlide;
	private static AudioStreamWav? _vendClunk;
	private static AudioStreamWav? _coinDrop;
	private static AudioStreamWav? _windChime;
	private static AudioStreamWav?[]? _birds;
	private static AudioStreamWav?[]? _crow;
	private static AudioStreamWav? _distantTrain;
	private static AudioStreamWav? _bicycleBell;
	private static AudioStreamWav? _waterLoop;

	// ---------------------------------------------------------------- helpers

	private sealed class Buffer
	{
		public readonly float[] Data;
		public readonly int Length;

		public Buffer(float seconds)
		{
			Length = Mathf.Max(1, (int)(seconds * SampleRate));
			Data = new float[Length];
		}

		public void Add(int i, float v)
		{
			if (i >= 0 && i < Length)
			{
				Data[i] += v;
			}
		}

		public float T(int i) => i / (float)SampleRate;

		/// <summary>Normalise to a target peak, then apply short fades to kill clicks.</summary>
		public void Finish(float peak = 0.85f, float fadeMs = 4f)
		{
			var max = 1e-6f;
			for (var i = 0; i < Length; i++)
			{
				max = Mathf.Max(max, Mathf.Abs(Data[i]));
			}

			var gain = peak / max;
			var fade = Mathf.Max(1, (int)(fadeMs * 0.001f * SampleRate));
			for (var i = 0; i < Length; i++)
			{
				var g = gain;
				if (i < fade)
				{
					g *= i / (float)fade;
				}

				if (i > Length - fade)
				{
					g *= (Length - i) / (float)fade;
				}

				Data[i] *= g;
			}
		}

		/// <summary>Cross-fade the tail into the head so the buffer loops seamlessly.</summary>
		public void MakeSeamless(float overlapSeconds)
		{
			var n = Mathf.Min((int)(overlapSeconds * SampleRate), Length / 3);
			for (var i = 0; i < n; i++)
			{
				var t = i / (float)n;
				var head = Data[i];
				var tail = Data[Length - n + i];
				Data[i] = head * t + tail * (1f - t);
			}

			// Trim the consumed tail by silencing it — the loop points sit before it.
			for (var i = Length - n; i < Length; i++)
			{
				Data[i] = 0f;
			}
		}

		public AudioStreamWav ToWav(bool loop = false, int loopEnd = -1)
		{
			var usable = loopEnd > 0 ? loopEnd : Length;
			var bytes = new byte[usable * 2];
			for (var i = 0; i < usable; i++)
			{
				var s = (short)Mathf.Clamp(Data[i] * 32000f, -32768f, 32767f);
				bytes[i * 2] = (byte)(s & 0xFF);
				bytes[i * 2 + 1] = (byte)((s >> 8) & 0xFF);
			}

			return new AudioStreamWav
			{
				Data = bytes,
				Format = AudioStreamWav.FormatEnum.Format16Bits,
				MixRate = SampleRate,
				Stereo = false,
				LoopMode = loop ? AudioStreamWav.LoopModeEnum.Forward : AudioStreamWav.LoopModeEnum.Disabled,
				LoopBegin = 0,
				LoopEnd = loop ? usable - 1 : 0
			};
		}
	}

	/// <summary>One-pole low-pass. Cutoff is normalised 0-1 (1 = no filtering).</summary>
	private static void LowPass(float[] data, float coefficient)
	{
		var y = 0f;
		for (var i = 0; i < data.Length; i++)
		{
			y += coefficient * (data[i] - y);
			data[i] = y;
		}
	}

	private static void HighPass(float[] data, float coefficient)
	{
		var y = 0f;
		var prev = 0f;
		for (var i = 0; i < data.Length; i++)
		{
			y = coefficient * (y + data[i] - prev);
			prev = data[i];
			data[i] = y;
		}
	}

	/// <summary>Resonant band emphasis — cheap way to give noise a "material".</summary>
	private static void Resonate(float[] data, float frequency, float q, float mix)
	{
		var w = Mathf.Tau * frequency / SampleRate;
		var r = Mathf.Exp(-w / Mathf.Max(q, 0.01f));
		var c1 = 2f * r * Mathf.Cos(w);
		var c2 = -r * r;
		float y1 = 0f, y2 = 0f;
		for (var i = 0; i < data.Length; i++)
		{
			var y = data[i] + c1 * y1 + c2 * y2;
			y2 = y1;
			y1 = y;
			data[i] = Mathf.Lerp(data[i], y * (1f - r), mix);
		}
	}

	private static float Noise(Random rng) => (float)(rng.NextDouble() * 2.0 - 1.0);

	// ---------------------------------------------------------------- filters

	/// <summary>
	/// RBJ biquad. The old one-pole filters could only dull a sound; a real
	/// footstep needs a resonant band around 1–3 kHz for the heel tick and a
	/// steep low cut underneath it, and that needs two poles.
	/// </summary>
	private sealed class Biquad
	{
		private float _b0, _b1, _b2, _a1, _a2;
		private float _x1, _x2, _y1, _y2;

		private enum Kind { Low, High, Band }

		public static Biquad LowPass(float freq, float q) => Make(freq, q, Kind.Low);

		public static Biquad HighPass(float freq, float q) => Make(freq, q, Kind.High);

		public static Biquad BandPass(float freq, float q) => Make(freq, q, Kind.Band);

		private static Biquad Make(float freq, float q, Kind kind)
		{
			var f = Mathf.Clamp(freq, 20f, SampleRate * 0.45f);
			var w = Mathf.Tau * f / SampleRate;
			var cos = Mathf.Cos(w);
			var sin = Mathf.Sin(w);
			var alpha = sin / (2f * Mathf.Max(q, 0.05f));

			float b0, b1, b2;
			var a0 = 1f + alpha;
			var a1 = -2f * cos;
			var a2 = 1f - alpha;

			switch (kind)
			{
				case Kind.High:
					b0 = (1f + cos) * 0.5f;
					b1 = -(1f + cos);
					b2 = b0;
					break;
				case Kind.Band:
					b0 = alpha;
					b1 = 0f;
					b2 = -alpha;
					break;
				default:
					b0 = (1f - cos) * 0.5f;
					b1 = 1f - cos;
					b2 = b0;
					break;
			}

			return new Biquad
			{
				_b0 = b0 / a0,
				_b1 = b1 / a0,
				_b2 = b2 / a0,
				_a1 = a1 / a0,
				_a2 = a2 / a0
			};
		}

		public float Process(float x)
		{
			var y = _b0 * x + _b1 * _x1 + _b2 * _x2 - _a1 * _y1 - _a2 * _y2;
			_x2 = _x1;
			_x1 = x;
			_y2 = _y1;
			_y1 = y;
			return y;
		}

		public void Process(float[] data)
		{
			for (var i = 0; i < data.Length; i++)
			{
				data[i] = Process(data[i]);
			}
		}
	}

	// -------------------------------------------------------------- footsteps

	/// <summary>Everything that distinguishes one surface underfoot from another.</summary>
	private sealed class StepProfile
	{
		/// <summary>Body weight arriving: a low damped thud.</summary>
		public float ThumpFreq = 95f;
		public float ThumpAmp = 0.7f;
		public float ThumpDecay = 34f;

		/// <summary>Heel tick: the short bright transient that says "hard shoe".</summary>
		public float ClickFreq = 2000f;
		public float ClickQ = 1.1f;
		public float ClickAmp = 0.55f;
		public float ClickDecay = 320f;
		public float ClickHighPass = 700f;

		/// <summary>The surface itself ringing, as damped modes.</summary>
		public (float freq, float amp, float decay)[] Modes = System.Array.Empty<(float, float, float)>();

		/// <summary>Sole rolling forward: broadband friction that swells and dies.</summary>
		public float ScuffAmp = 0.30f;
		public float ScuffDecay = 26f;
		public float ScuffLowPass = 3200f;
		public float ScuffHighPass = 260f;

		/// <summary>Loose material: grit, gravel, dry leaves.</summary>
		public int GrainCount;
		public float GrainAmp = 0.35f;
		public float GrainSpread = 0.10f;
		public float GrainFreqLow = 1800f;
		public float GrainFreqHigh = 6500f;
		public float GrainDecay = 900f;

		/// <summary>Weight rolling onto the toe, then leaving the ground.</summary>
		public float ToeDelay = 0.085f;
		public float ToeAmp = 0.34f;

		/// <summary>How much of the street comes back at you.</summary>
		public float Reflections = 0.30f;

		public float Peak = 0.72f;
	}

	private static StepProfile ProfileFor(SurfaceType surface) => surface switch
	{
		SurfaceType.Concrete => new StepProfile
		{
			ThumpFreq = 118f, ThumpAmp = 0.55f, ThumpDecay = 42f,
			ClickFreq = 2600f, ClickQ = 1.3f, ClickAmp = 0.72f, ClickDecay = 420f, ClickHighPass = 900f,
			Modes = new[] { (430f, 0.20f, 90f), (1250f, 0.16f, 150f), (2950f, 0.09f, 240f) },
			ScuffAmp = 0.24f, ScuffDecay = 34f, ScuffLowPass = 5200f, ScuffHighPass = 500f,
			GrainCount = 10, GrainAmp = 0.18f, GrainSpread = 0.055f, GrainFreqLow = 2600f, GrainFreqHigh = 8000f,
			ToeDelay = 0.082f, ToeAmp = 0.36f, Reflections = 0.38f
		},
		SurfaceType.Asphalt => new StepProfile
		{
			ThumpFreq = 96f, ThumpAmp = 0.66f, ThumpDecay = 38f,
			ClickFreq = 1650f, ClickQ = 0.95f, ClickAmp = 0.50f, ClickDecay = 300f, ClickHighPass = 620f,
			Modes = new[] { (250f, 0.22f, 70f), (780f, 0.13f, 120f) },
			ScuffAmp = 0.32f, ScuffDecay = 24f, ScuffLowPass = 3800f, ScuffHighPass = 320f,
			GrainCount = 16, GrainAmp = 0.24f, GrainSpread = 0.075f, GrainFreqLow = 1600f, GrainFreqHigh = 6200f,
			ToeDelay = 0.088f, ToeAmp = 0.34f, Reflections = 0.26f
		},
		SurfaceType.Wood => new StepProfile
		{
			// A boarded veranda is a drum: the board rings under you.
			ThumpFreq = 132f, ThumpAmp = 0.78f, ThumpDecay = 26f,
			ClickFreq = 1900f, ClickQ = 1.0f, ClickAmp = 0.42f, ClickDecay = 380f, ClickHighPass = 700f,
			Modes = new[] { (176f, 0.42f, 15f), (338f, 0.30f, 21f), (592f, 0.17f, 30f), (985f, 0.09f, 46f) },
			ScuffAmp = 0.18f, ScuffDecay = 30f, ScuffLowPass = 3000f, ScuffHighPass = 280f,
			GrainCount = 5, GrainAmp = 0.10f, GrainSpread = 0.04f, GrainFreqLow = 1800f, GrainFreqHigh = 5000f,
			ToeDelay = 0.092f, ToeAmp = 0.40f, Reflections = 0.18f
		},
		SurfaceType.Dirt => new StepProfile
		{
			// Packed earth absorbs nearly everything: a dull press, no ring.
			ThumpFreq = 74f, ThumpAmp = 0.85f, ThumpDecay = 30f,
			ClickFreq = 900f, ClickQ = 0.7f, ClickAmp = 0.16f, ClickDecay = 240f, ClickHighPass = 320f,
			Modes = new[] { (150f, 0.14f, 60f) },
			ScuffAmp = 0.36f, ScuffDecay = 18f, ScuffLowPass = 1700f, ScuffHighPass = 160f,
			GrainCount = 22, GrainAmp = 0.20f, GrainSpread = 0.11f, GrainFreqLow = 700f, GrainFreqHigh = 3200f,
			GrainDecay = 620f,
			ToeDelay = 0.098f, ToeAmp = 0.30f, Reflections = 0.10f, Peak = 0.62f
		},
		SurfaceType.Gravel => new StepProfile
		{
			// Shrine gravel is nearly all grain: a hundred stones moving at once.
			ThumpFreq = 84f, ThumpAmp = 0.42f, ThumpDecay = 34f,
			ClickFreq = 3100f, ClickQ = 0.8f, ClickAmp = 0.22f, ClickDecay = 500f, ClickHighPass = 1200f,
			ScuffAmp = 0.30f, ScuffDecay = 15f, ScuffLowPass = 7000f, ScuffHighPass = 900f,
			GrainCount = 54, GrainAmp = 0.42f, GrainSpread = 0.145f, GrainFreqLow = 1400f, GrainFreqHigh = 9000f,
			GrainDecay = 1500f,
			ToeDelay = 0.105f, ToeAmp = 0.42f, Reflections = 0.16f, Peak = 0.66f
		},
		SurfaceType.Leaves => new StepProfile
		{
			ThumpFreq = 88f, ThumpAmp = 0.26f, ThumpDecay = 40f,
			ClickFreq = 3400f, ClickQ = 0.7f, ClickAmp = 0.14f, ClickDecay = 400f, ClickHighPass = 1500f,
			ScuffAmp = 0.44f, ScuffDecay = 11f, ScuffLowPass = 9000f, ScuffHighPass = 1400f,
			GrainCount = 46, GrainAmp = 0.38f, GrainSpread = 0.19f, GrainFreqLow = 2400f, GrainFreqHigh = 11000f,
			GrainDecay = 1900f,
			ToeDelay = 0.11f, ToeAmp = 0.34f, Reflections = 0.08f, Peak = 0.60f
		},
		_ => new StepProfile()
	};

	/// <summary>
	/// One footstep. A real step is not a single impact: the heel lands, the shoe
	/// and the ground ring together, the sole rolls forward through whatever is
	/// loose on the surface, and the toe pushes off a tenth of a second later. All
	/// four events are synthesised here, then placed in the street with a short
	/// set of early reflections.
	/// </summary>
	public static AudioStreamWav Footstep(SurfaceType surface, int variant)
	{
		var p = ProfileFor(surface);
		var rng = new Random(unchecked((int)surface * 7919 + variant * 104729 + 17));
		var buf = new Buffer(0.62f);

		// Per-variant character: weight, shoe hardness, how much grit is underfoot.
		var weight = 0.82f + (float)rng.NextDouble() * 0.36f;
		var hardness = 0.80f + (float)rng.NextDouble() * 0.42f;
		var pitch = 0.92f + (float)rng.NextDouble() * 0.18f;

		Heel(buf, rng, p, 0f, weight, hardness, pitch);

		// Toe-off: the same anatomy, quieter and brighter, with no weight behind it.
		var toeAt = p.ToeDelay * (0.85f + (float)rng.NextDouble() * 0.3f);
		Heel(buf, rng, p, toeAt, weight * p.ToeAmp, hardness * 1.15f, pitch * 1.08f, toe: true);

		// Trousers and a coat move too. Very quiet, but its absence is audible.
		Cloth(buf, rng, 0.012f, 0.10f + (float)rng.NextDouble() * 0.05f);

		if (p.Reflections > 0.01f)
		{
			Reflect(buf.Data, p.Reflections, rng);
		}

		buf.Finish(p.Peak, 2.5f);
		return buf.ToWav();
	}

	/// <summary>One impact: thump, tick, surface modes, sole scuff and loose grain.</summary>
	private static void Heel(Buffer buf, Random rng, StepProfile p, float at, float amp, float hardness, float pitch, bool toe = false)
	{
		var start = (int)(at * SampleRate);
		if (start >= buf.Length)
		{
			return;
		}

		var len = buf.Length - start;

		// --- body weight: a low damped sine with a very fast attack.
		var thumpF = p.ThumpFreq * pitch * (toe ? 1.18f : 1f);
		for (var i = 0; i < len; i++)
		{
			var t = i / (float)SampleRate;
			var env = Mathf.Exp(-t * p.ThumpDecay) * (1f - Mathf.Exp(-t * 2600f));
			// Pitch falls as the impact settles — real impacts always do.
			var f = thumpF * (1f + Mathf.Exp(-t * 90f) * 0.45f);
			buf.Add(start + i, Mathf.Sin(Mathf.Tau * f * t) * env * p.ThumpAmp * amp);
		}

		// --- heel tick: a very short noise burst through a resonant band.
		var click = new float[Mathf.Min(len, (int)(0.05f * SampleRate))];
		for (var i = 0; i < click.Length; i++)
		{
			var t = i / (float)SampleRate;
			click[i] = Noise(rng) * Mathf.Exp(-t * p.ClickDecay);
		}

		Biquad.HighPass(p.ClickHighPass, 0.8f).Process(click);
		var band = new float[click.Length];
		System.Array.Copy(click, band, click.Length);
		Biquad.BandPass(p.ClickFreq * pitch, p.ClickQ).Process(band);
		for (var i = 0; i < click.Length; i++)
		{
			buf.Add(start + i, (click[i] * 0.45f + band[i] * 1.55f) * p.ClickAmp * amp * hardness);
		}

		// --- the surface ringing.
		foreach (var (freq, mAmp, decay) in p.Modes)
		{
			var f = freq * pitch * (0.98f + (float)rng.NextDouble() * 0.04f);
			var phase = (float)rng.NextDouble() * Mathf.Tau;
			for (var i = 0; i < len; i++)
			{
				var t = i / (float)SampleRate;
				var env = Mathf.Exp(-t * decay) * (1f - Mathf.Exp(-t * 1400f));
				buf.Add(start + i, Mathf.Sin(Mathf.Tau * f * t + phase) * env * mAmp * amp * (toe ? 0.7f : 1f));
			}
		}

		// --- sole scuff: friction, so a slower attack than the impact.
		var scuffLen = Mathf.Min(len, (int)(0.30f * SampleRate));
		var scuff = new float[scuffLen];
		for (var i = 0; i < scuffLen; i++)
		{
			var t = i / (float)SampleRate;
			var env = (1f - Mathf.Exp(-t * 220f)) * Mathf.Exp(-t * p.ScuffDecay);
			scuff[i] = Noise(rng) * env;
		}

		Biquad.HighPass(p.ScuffHighPass, 0.7f).Process(scuff);
		Biquad.LowPass(p.ScuffLowPass, 0.8f).Process(scuff);
		for (var i = 0; i < scuffLen; i++)
		{
			buf.Add(start + i, scuff[i] * p.ScuffAmp * amp);
		}

		// --- loose material: individual stones, grit or leaf fragments.
		var grains = toe ? p.GrainCount / 2 : p.GrainCount;
		for (var g = 0; g < grains; g++)
		{
			// Grains cluster just after the impact and thin out afterwards.
			var frac = (float)rng.NextDouble();
			var offset = frac * frac * p.GrainSpread;
			var gStart = start + (int)(offset * SampleRate);
			var gAmp = p.GrainAmp * amp * (0.25f + (float)rng.NextDouble() * 0.95f) * (1f - frac * 0.55f);
			var gFreq = Mathf.Lerp(p.GrainFreqLow, p.GrainFreqHigh, (float)rng.NextDouble());
			var gLen = Mathf.Min(1400, buf.Length - gStart);
			if (gLen <= 8)
			{
				continue;
			}

			var grain = new float[gLen];
			for (var i = 0; i < gLen; i++)
			{
				var t = i / (float)SampleRate;
				grain[i] = Noise(rng) * Mathf.Exp(-t * p.GrainDecay);
			}

			Biquad.BandPass(gFreq, 1.6f).Process(grain);
			for (var i = 0; i < gLen; i++)
			{
				buf.Add(gStart + i, grain[i] * gAmp * 2.2f);
			}
		}
	}

	/// <summary>A quiet band of noise: fabric moving with the leg.</summary>
	private static void Cloth(Buffer buf, Random rng, float at, float amp)
	{
		var start = (int)(at * SampleRate);
		var len = Mathf.Min(buf.Length - start, (int)(0.22f * SampleRate));
		if (len <= 0)
		{
			return;
		}

		var cloth = new float[len];
		for (var i = 0; i < len; i++)
		{
			var t = i / (float)SampleRate;
			cloth[i] = Noise(rng) * (1f - Mathf.Exp(-t * 90f)) * Mathf.Exp(-t * 14f);
		}

		Biquad.BandPass(1900f, 0.7f).Process(cloth);
		for (var i = 0; i < len; i++)
		{
			buf.Add(start + i, cloth[i] * amp);
		}
	}

	/// <summary>
	/// Early reflections off the shopfronts and the road, plus a very short
	/// diffuse tail. Without it a footstep sounds like it was made in a padded
	/// box rather than outdoors between two buildings.
	/// </summary>
	private static void Reflect(float[] data, float amount, Random rng)
	{
		var taps = new[]
		{
			(delay: 0.0062f, gain: 0.42f),
			(delay: 0.0131f, gain: 0.31f),
			(delay: 0.0224f, gain: 0.22f),
			(delay: 0.0387f, gain: 0.15f),
			(delay: 0.0631f, gain: 0.10f)
		};

		var dry = new float[data.Length];
		System.Array.Copy(data, dry, data.Length);

		foreach (var (delay, gain) in taps)
		{
			var d = (int)(delay * (0.85f + (float)rng.NextDouble() * 0.3f) * SampleRate);
			var wet = new float[data.Length];
			for (var i = d; i < data.Length; i++)
			{
				wet[i] = dry[i - d];
			}

			// Reflections lose their top end on every bounce.
			Biquad.LowPass(4200f, 0.7f).Process(wet);
			for (var i = 0; i < data.Length; i++)
			{
				data[i] += wet[i] * gain * amount;
			}
		}

		// Two feedback combs give a short, cheap diffuse tail.
		foreach (var (d, g) in new[] { (0.0291f, 0.32f), (0.0417f, 0.26f) })
		{
			var n = (int)(d * SampleRate);
			var lp = Biquad.LowPass(2600f, 0.7f);
			for (var i = n; i < data.Length; i++)
			{
				data[i] += lp.Process(data[i - n]) * g * amount;
			}
		}
	}

	// --------------------------------------------------------------- ambience

	/// <summary>Looping wind bed: layered pink-ish noise with a slow swell.</summary>
	public static AudioStreamWav WindLoop()
	{
		if (_windLoop != null)
		{
			return _windLoop;
		}

		var rng = new Random(4242);
		var buf = new Buffer(12f);
		for (var i = 0; i < buf.Length; i++)
		{
			buf.Add(i, Noise(rng));
		}

		LowPass(buf.Data, 0.02f);

		// A second, brighter layer for the hiss through the branches.
		var hiss = new float[buf.Length];
		for (var i = 0; i < buf.Length; i++)
		{
			hiss[i] = Noise(rng);
		}

		LowPass(hiss, 0.22f);
		HighPass(hiss, 0.7f);

		// Slow gust envelope, built from incommensurate sines so it never repeats
		// audibly inside the loop.
		for (var i = 0; i < buf.Length; i++)
		{
			var t = buf.T(i);
			var swell = 0.55f
				+ 0.28f * Mathf.Sin(t * 0.42f)
				+ 0.17f * Mathf.Sin(t * 0.171f + 1.7f)
				+ 0.10f * Mathf.Sin(t * 0.83f + 3.1f);
			buf.Data[i] = buf.Data[i] * swell * 1.4f + hiss[i] * swell * swell * 0.30f;
		}

		buf.MakeSeamless(1.5f);
		buf.Finish(0.55f, 1f);
		_windLoop = buf.ToWav(loop: true, loopEnd: buf.Length - (int)(1.5f * SampleRate));
		return _windLoop;
	}

	/// <summary>Looping water: a shallow channel running over concrete.</summary>
	public static AudioStreamWav WaterLoop()
	{
		if (_waterLoop != null)
		{
			return _waterLoop;
		}

		var rng = new Random(909);
		var buf = new Buffer(8f);
		for (var i = 0; i < buf.Length; i++)
		{
			buf.Add(i, Noise(rng));
		}

		LowPass(buf.Data, 0.35f);
		HighPass(buf.Data, 0.55f);

		// Occasional gurgles: short resonant blips.
		for (var g = 0; g < 90; g++)
		{
			var at = rng.Next(0, buf.Length - 3000);
			var f = 320f + (float)rng.NextDouble() * 900f;
			var amp = 0.10f + (float)rng.NextDouble() * 0.2f;
			for (var i = 0; i < 2400; i++)
			{
				var t = i / (float)SampleRate;
				buf.Add(at + i, Mathf.Sin(Mathf.Tau * f * t * (1f + t * 3f)) * amp * Mathf.Exp(-t * 40f));
			}
		}

		buf.MakeSeamless(1.0f);
		buf.Finish(0.45f, 1f);
		_waterLoop = buf.ToWav(loop: true, loopEnd: buf.Length - (int)(1.0f * SampleRate));
		return _waterLoop;
	}

	/// <summary>Small songbird: a short chirp made of swept sine partials.</summary>
	public static AudioStreamWav Bird(int variant)
	{
		_birds ??= new AudioStreamWav?[6];
		var idx = Mathf.Abs(variant) % _birds.Length;
		if (_birds[idx] != null)
		{
			return _birds[idx]!;
		}

		var rng = new Random(1000 + idx);
		var buf = new Buffer(0.9f);
		var notes = rng.Next(2, 6);
		var cursor = 0.02f;

		for (var n = 0; n < notes; n++)
		{
			var dur = 0.04f + (float)rng.NextDouble() * 0.09f;
			var f0 = 2400f + (float)rng.NextDouble() * 2200f;
			var f1 = f0 * (0.55f + (float)rng.NextDouble() * 1.1f);
			var start = (int)(cursor * SampleRate);
			var len = (int)(dur * SampleRate);
			for (var i = 0; i < len; i++)
			{
				var t = i / (float)len;
				var f = Mathf.Lerp(f0, f1, t);
				var env = Mathf.Sin(t * Mathf.Pi);
				var phase = Mathf.Tau * f * (i / (float)SampleRate);
				buf.Add(start + i, (Mathf.Sin(phase) + 0.3f * Mathf.Sin(phase * 2f)) * env * 0.5f);
			}

			cursor += dur + 0.02f + (float)rng.NextDouble() * 0.10f;
		}

		buf.Finish(0.55f);
		_birds[idx] = buf.ToWav();
		return _birds[idx]!;
	}

	/// <summary>Crow: the sound of a Japanese evening.</summary>
	public static AudioStreamWav Crow(int variant)
	{
		_crow ??= new AudioStreamWav?[3];
		var idx = Mathf.Abs(variant) % _crow.Length;
		if (_crow[idx] != null)
		{
			return _crow[idx]!;
		}

		var rng = new Random(50 + idx);
		var buf = new Buffer(1.8f);
		var caws = rng.Next(2, 4);
		var cursor = 0.05f;

		for (var c = 0; c < caws; c++)
		{
			var dur = 0.22f + (float)rng.NextDouble() * 0.12f;
			var start = (int)(cursor * SampleRate);
			var len = (int)(dur * SampleRate);
			var f0 = 420f + (float)rng.NextDouble() * 90f;
			for (var i = 0; i < len; i++)
			{
				var t = i / (float)len;
				var env = Mathf.Sin(Mathf.Pow(t, 0.6f) * Mathf.Pi);
				var f = f0 * (1f - t * 0.30f);
				var phase = Mathf.Tau * f * (i / (float)SampleRate);
				// Harsh: a stack of harmonics plus a little noise in the throat.
				var s = Mathf.Sin(phase) + 0.7f * Mathf.Sin(phase * 2f) + 0.5f * Mathf.Sin(phase * 3f)
					+ 0.3f * Mathf.Sin(phase * 5f) + Noise(rng) * 0.25f;
				buf.Add(start + i, s * env * 0.35f);
			}

			cursor += dur + 0.18f + (float)rng.NextDouble() * 0.2f;
		}

		LowPass(buf.Data, 0.4f);
		buf.Finish(0.6f);
		_crow[idx] = buf.ToWav();
		return _crow[idx]!;
	}

	/// <summary>Furin wind chime: a struck metal bar, inharmonic partials.</summary>
	public static AudioStreamWav WindChime()
	{
		if (_windChime != null)
		{
			return _windChime;
		}

		var rng = new Random(31337);
		var buf = new Buffer(3.2f);
		var f0 = 1180f + (float)rng.NextDouble() * 420f;
		// Bar modes are inharmonic — this ratio set is what makes it sound metallic
		// rather than like a tuned pitch.
		var ratios = new[] { 1f, 2.756f, 5.404f, 8.933f, 13.35f };
		var amps = new[] { 1f, 0.62f, 0.34f, 0.18f, 0.09f };
		var decays = new[] { 1.2f, 2.4f, 4.0f, 6.5f, 10f };

		for (var m = 0; m < ratios.Length; m++)
		{
			var f = f0 * ratios[m];
			for (var i = 0; i < buf.Length; i++)
			{
				var t = buf.T(i);
				buf.Add(i, Mathf.Sin(Mathf.Tau * f * t) * amps[m] * Mathf.Exp(-t * decays[m]));
			}
		}

		// Strike transient.
		for (var i = 0; i < 400; i++)
		{
			buf.Add(i, Noise(rng) * Mathf.Exp(-i / 90f) * 0.5f);
		}

		buf.Finish(0.5f);
		_windChime = buf.ToWav();
		return _windChime;
	}

	/// <summary>A train passing somewhere out of sight.</summary>
	public static AudioStreamWav DistantTrain()
	{
		if (_distantTrain != null)
		{
			return _distantTrain;
		}

		var rng = new Random(777);
		var buf = new Buffer(9f);
		for (var i = 0; i < buf.Length; i++)
		{
			var t = buf.T(i);
			// Doppler-ish approach and recede.
			var env = Mathf.Exp(-Mathf.Pow((t - 4.2f) / 2.4f, 2f));
			var rumble = Noise(rng) * env;
			// Rail clack at the bogie rate, speeding slightly as it passes.
			var rate = 5.5f + env * 3.5f;
			var clack = Mathf.Sin(Mathf.Tau * rate * t) > 0.86f ? 1f : 0f;
			buf.Add(i, rumble * 0.8f + Noise(rng) * clack * env * 0.5f);
		}

		LowPass(buf.Data, 0.035f);
		buf.Finish(0.42f);
		_distantTrain = buf.ToWav();
		return _distantTrain;
	}

	// ---------------------------------------------------------------- objects

	public static AudioStreamWav DoorChime()
	{
		if (_doorChime != null)
		{
			return _doorChime;
		}

		// The two-tone konbini entry chime: a falling major third.
		var buf = new Buffer(1.6f);
		var freqs = new[] { 1046.5f, 830.6f };
		for (var n = 0; n < 2; n++)
		{
			var start = (int)(n * 0.24f * SampleRate);
			for (var i = 0; i < buf.Length - start; i++)
			{
				var t = i / (float)SampleRate;
				var env = Mathf.Exp(-t * 4.2f) * (1f - Mathf.Exp(-t * 300f));
				var phase = Mathf.Tau * freqs[n] * t;
				buf.Add(start + i, (Mathf.Sin(phase) + 0.30f * Mathf.Sin(phase * 2f) + 0.12f * Mathf.Sin(phase * 3f)) * env * 0.45f);
			}
		}

		buf.Finish(0.55f);
		_doorChime = buf.ToWav();
		return _doorChime;
	}

	public static AudioStreamWav DoorSlide()
	{
		if (_doorSlide != null)
		{
			return _doorSlide;
		}

		var rng = new Random(6161);
		var buf = new Buffer(0.75f);
		for (var i = 0; i < buf.Length; i++)
		{
			var t = buf.T(i);
			// Rolling rumble that starts, sustains, then thuds at the stop.
			var env = Mathf.Min(t * 8f, 1f) * Mathf.Clamp((0.6f - t) * 6f, 0f, 1f);
			buf.Add(i, Noise(rng) * env * 0.5f);
		}

		LowPass(buf.Data, 0.09f);
		Resonate(buf.Data, 220f, 4f, 0.5f);

		var thud = (int)(0.58f * SampleRate);
		for (var i = 0; i < 4000; i++)
		{
			var t = i / (float)SampleRate;
			buf.Add(thud + i, (Mathf.Sin(Mathf.Tau * 120f * t) + Noise(rng) * 0.6f) * Mathf.Exp(-t * 28f) * 0.5f);
		}

		buf.Finish(0.55f);
		_doorSlide = buf.ToWav();
		return _doorSlide;
	}

	public static AudioStreamWav VendClunk()
	{
		if (_vendClunk != null)
		{
			return _vendClunk;
		}

		var rng = new Random(2024);
		var buf = new Buffer(1.1f);

		// Motor whirr, then the can dropping and rolling into the tray.
		for (var i = 0; i < (int)(0.30f * SampleRate); i++)
		{
			var t = i / (float)SampleRate;
			buf.Add(i, (Mathf.Sin(Mathf.Tau * 92f * t) * 0.4f + Noise(rng) * 0.25f) * Mathf.Min(t * 20f, 1f));
		}

		var drop = (int)(0.34f * SampleRate);
		for (var b = 0; b < 3; b++)
		{
			var at = drop + (int)(b * 0.085f * SampleRate);
			var amp = 0.9f - b * 0.28f;
			for (var i = 0; i < 6000; i++)
			{
				var t = i / (float)SampleRate;
				var s = Mathf.Sin(Mathf.Tau * (760f - b * 90f) * t) * 0.6f + Noise(rng) * 0.5f;
				buf.Add(at + i, s * Mathf.Exp(-t * 42f) * amp);
			}
		}

		Resonate(buf.Data, 480f, 6f, 0.4f);
		buf.Finish(0.65f);
		_vendClunk = buf.ToWav();
		return _vendClunk;
	}

	public static AudioStreamWav CoinDrop()
	{
		if (_coinDrop != null)
		{
			return _coinDrop;
		}

		var rng = new Random(555);
		var buf = new Buffer(0.9f);
		for (var b = 0; b < 5; b++)
		{
			var at = (int)((0.01f + b * 0.055f * (1f + b * 0.35f)) * SampleRate);
			var amp = 0.9f * Mathf.Pow(0.62f, b);
			var f = 2400f + (float)rng.NextDouble() * 900f;
			for (var i = 0; i < 4000; i++)
			{
				var t = i / (float)SampleRate;
				buf.Add(at + i, (Mathf.Sin(Mathf.Tau * f * t) + 0.5f * Mathf.Sin(Mathf.Tau * f * 1.61f * t)) * Mathf.Exp(-t * 30f) * amp);
			}
		}

		buf.Finish(0.45f);
		_coinDrop = buf.ToWav();
		return _coinDrop;
	}

	public static AudioStreamWav BicycleBell()
	{
		if (_bicycleBell != null)
		{
			return _bicycleBell;
		}

		var buf = new Buffer(1.4f);
		var f0 = 2050f;
		var ratios = new[] { 1f, 1.51f, 2.44f, 3.72f };
		var amps = new[] { 1f, 0.5f, 0.28f, 0.14f };
		for (var m = 0; m < ratios.Length; m++)
		{
			for (var i = 0; i < buf.Length; i++)
			{
				var t = buf.T(i);
				// Slight beating between two close partials — real bells shimmer.
				var beat = 1f + 0.004f * m;
				buf.Add(i, (Mathf.Sin(Mathf.Tau * f0 * ratios[m] * t) + Mathf.Sin(Mathf.Tau * f0 * ratios[m] * beat * t))
					* amps[m] * Mathf.Exp(-t * (2.5f + m * 2.2f)) * 0.5f);
			}
		}

		buf.Finish(0.5f);
		_bicycleBell = buf.ToWav();
		return _bicycleBell;
	}
}
