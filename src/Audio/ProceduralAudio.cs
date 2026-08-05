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

	// -------------------------------------------------------------- footsteps

	/// <summary>
	/// A footstep is an impact transient plus a scuff tail. Surfaces differ in
	/// their resonant frequency, brightness and how long the scuff rings.
	/// </summary>
	public static AudioStreamWav Footstep(SurfaceType surface, int variant)
	{
		var rng = new Random(unchecked((int)surface * 7919 + variant * 104729));
		var buf = new Buffer(0.42f);

		float heelFreq, toeFreq, decay, scuff, bright, body, thump;
		switch (surface)
		{
			case SurfaceType.Wood:
				heelFreq = 175f; toeFreq = 420f; decay = 22f; scuff = 0.28f; bright = 0.34f; body = 1.0f; thump = 0.55f;
				break;
			case SurfaceType.Leaves:
				heelFreq = 780f; toeFreq = 1400f; decay = 10f; scuff = 1.05f; bright = 0.78f; body = 0.4f; thump = 0.15f;
				break;
			case SurfaceType.Dirt:
				heelFreq = 110f; toeFreq = 260f; decay = 28f; scuff = 0.62f; bright = 0.16f; body = 0.85f; thump = 0.7f;
				break;
			case SurfaceType.Concrete:
				heelFreq = 300f; toeFreq = 780f; decay = 38f; scuff = 0.32f; bright = 0.58f; body = 0.9f; thump = 0.45f;
				break;
			default: // Asphalt
				heelFreq = 230f; toeFreq = 620f; decay = 34f; scuff = 0.40f; bright = 0.46f; body = 0.95f; thump = 0.5f;
				break;
		}

		// Low thump — the weight of the foot hitting the ground.
		for (var i = 0; i < buf.Length; i++)
		{
			var t = buf.T(i);
			var env = Mathf.Exp(-t * (decay * 0.55f));
			var th = Mathf.Sin(t * Mathf.Tau * (55f + (float)rng.NextDouble() * 18f)) * env * thump;
			buf.Add(i, th);
		}

		// Heel strike: short noise burst.
		for (var i = 0; i < buf.Length; i++)
		{
			var t = buf.T(i);
			var env = Mathf.Exp(-t * decay);
			buf.Add(i, Noise(rng) * env * body);
		}

		Resonate(buf.Data, heelFreq * (0.92f + (float)rng.NextDouble() * 0.16f), 4.2f, 0.78f);
		LowPass(buf.Data, Mathf.Lerp(0.05f, 0.42f, bright));

		// Toe / mid-foot click a few ms later — this is what sells a real step.
		var toeAt = (int)((0.018f + (float)rng.NextDouble() * 0.012f) * SampleRate);
		for (var i = 0; i < 900 && toeAt + i < buf.Length; i++)
		{
			var t = i / (float)SampleRate;
			var env = Mathf.Exp(-t * (decay * 1.35f));
			buf.Add(toeAt + i, Noise(rng) * env * body * 0.55f);
			buf.Add(toeAt + i, Mathf.Sin(t * Mathf.Tau * toeFreq) * env * 0.22f * bright);
		}

		// Scuff: slower brighter noise after the strike.
		var scuffStart = (int)(0.025f * SampleRate);
		for (var i = scuffStart; i < buf.Length; i++)
		{
			var t = buf.T(i - scuffStart);
			var env = Mathf.Exp(-t * (surface == SurfaceType.Leaves ? 8f : 18f)) * (1f - Mathf.Exp(-t * 100f));
			buf.Add(i, Noise(rng) * env * scuff * 0.6f);
		}

		if (surface == SurfaceType.Leaves)
		{
			for (var c = 0; c < 18; c++)
			{
				var at = (int)((0.004f + (float)rng.NextDouble() * 0.2f) * SampleRate);
				var amp = 0.22f + (float)rng.NextDouble() * 0.55f;
				for (var i = 0; i < 260; i++)
				{
					buf.Add(at + i, Noise(rng) * amp * Mathf.Exp(-i / 40f));
				}
			}

			HighPass(buf.Data, 0.90f);
		}

		buf.Finish(0.78f);
		return buf.ToWav();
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
