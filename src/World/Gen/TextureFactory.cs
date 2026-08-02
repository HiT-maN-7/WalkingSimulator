using Godot;

namespace SmolProject.World.Gen;

/// <summary>
/// Procedurally generated textures. The project ships no image assets, so the few
/// things that genuinely need a texture (blossom cluster cards, petal cutouts,
/// paper lantern washi) are painted into an Image at load and cached.
/// </summary>
public static class TextureFactory
{
	private static ImageTexture? _blossomCluster;
	private static ImageTexture? _blossomSparse;
	private static ImageTexture? _lanternPaper;

	/// <summary>
	/// A dense cluster of sakura blossoms on a transparent card.
	/// R = per-blossom hue offset, G = per-blossom shading, A = coverage.
	/// </summary>
	public static ImageTexture BlossomCluster() => _blossomCluster ??= BuildCluster(256, 30, 0.125f, 4211UL, 0.80f);

	/// <summary>A sparser card used at canopy silhouette edges so outlines break up.</summary>
	public static ImageTexture BlossomSparse() => _blossomSparse ??= BuildCluster(256, 14, 0.110f, 917UL, 0.78f);

	private static ImageTexture BuildCluster(int size, int count, float radius, ulong seed, float spread)
	{
		var rng = new Rng(seed);
		var img = Image.CreateEmpty(size, size, true, Image.Format.Rgba8);
		img.Fill(new Color(0f, 0f, 0f, 0f));

		var cx = new float[count];
		var cy = new float[count];
		var cr = new float[count];
		var rot = new float[count];
		var hue = new float[count];
		var shade = new float[count];
		var petals = new int[count];

		for (var i = 0; i < count; i++)
		{
			// Cluster toward the centre so the card silhouette is a soft blob,
			// not a square of evenly scattered flowers.
			var a = rng.Range(0f, Mathf.Tau);
			var r = Mathf.Sqrt(rng.Float()) * spread * 0.5f;
			cx[i] = 0.5f + Mathf.Cos(a) * r;
			cy[i] = 0.5f + Mathf.Sin(a) * r * 0.88f;
			cr[i] = radius * rng.Range(0.6f, 1.25f);
			rot[i] = rng.Range(0f, Mathf.Tau);
			hue[i] = rng.Float();
			shade[i] = rng.Float();
			petals[i] = rng.Chance(0.12f) ? 4 : 5; // a few buds read as 4-lobed
		}

		var inv = 1f / (size - 1);
		for (var y = 0; y < size; y++)
		{
			for (var x = 0; x < size; x++)
			{
				var px = x * inv;
				var py = y * inv;
				var bestA = 0f;
				var bestHue = 0.5f;
				var bestShade = 0.5f;

				for (var i = 0; i < count; i++)
				{
					var dx = px - cx[i];
					var dy = py - cy[i];
					var d2 = dx * dx + dy * dy;
					var rr = cr[i];
					if (d2 > rr * rr)
					{
						continue;
					}

					var d = Mathf.Sqrt(d2);
					var ang = Mathf.Atan2(dy, dx) + rot[i];
					// Five (or four) rounded petals plus a small dark centre.
					var lobe = 0.62f + 0.38f * Mathf.Abs(Mathf.Cos(ang * petals[i] * 0.5f));
					var edge = rr * lobe;
					if (d > edge)
					{
						continue;
					}

					// Soft alpha at the petal rim; solid toward the middle.
					var alpha = Mathf.Clamp((edge - d) / (rr * 0.22f), 0f, 1f);
					// Darker, warmer flower centre (the stamens).
					var core = 1f - Mathf.Clamp(d / (rr * 0.24f), 0f, 1f);
					var sh = Mathf.Clamp(shade[i] * 0.6f + 0.4f * (1f - d / edge) + core * 0.35f, 0f, 1f);

					if (alpha > bestA)
					{
						bestA = alpha;
						bestHue = Mathf.Clamp(hue[i] * 0.7f + core * 0.9f, 0f, 1f);
						bestShade = sh;
					}
				}

				if (bestA > 0.001f)
				{
					img.SetPixel(x, y, new Color(bestHue, bestShade, 0.5f, bestA));
				}
			}
		}

		img.GenerateMipmaps();
		return ImageTexture.CreateFromImage(img);
	}

	/// <summary>Washi paper for chochin lanterns: fibrous, warm, slightly blotchy.</summary>
	public static ImageTexture LanternPaper()
	{
		if (_lanternPaper != null)
		{
			return _lanternPaper;
		}

		const int size = 128;
		var rng = new Rng(70707UL);
		var img = Image.CreateEmpty(size, size, true, Image.Format.Rgba8);
		for (var y = 0; y < size; y++)
		{
			for (var x = 0; x < size; x++)
			{
				var v = 0.86f + rng.Jitter(0.06f);
				// Long fibres running horizontally.
				v += Mathf.Sin(y * 0.9f + Mathf.Sin(x * 0.13f) * 3f) * 0.025f;
				var c = new Color(v, v * 0.96f, v * 0.88f, 1f);
				img.SetPixel(x, y, c);
			}
		}

		img.GenerateMipmaps();
		_lanternPaper = ImageTexture.CreateFromImage(img);
		return _lanternPaper;
	}
}
