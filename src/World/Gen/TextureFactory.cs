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

	// ------------------------------------------------------------------ foliage

	public enum LeafKind
	{
		/// <summary>Ovate broadleaf mass — camphor, generic street tree.</summary>
		Broad,
		/// <summary>Palmate five-lobed momiji.</summary>
		Maple,
		/// <summary>Ginkgo fans, notched on the outer edge.</summary>
		Fan,
		/// <summary>Pine needle tufts radiating from a point.</summary>
		Needle,
		/// <summary>Long lance-shaped bamboo leaves.</summary>
		Lance
	}

	private static readonly System.Collections.Generic.Dictionary<LeafKind, ImageTexture> LeafCache = new();

	/// <summary>
	/// A card of leaves on transparent background, using the same channel layout as
	/// the blossom cards (R = hue break-up, G = shading, A = coverage) so the same
	/// shader draws every canopy in town.
	/// </summary>
	public static ImageTexture LeafCluster(LeafKind kind)
	{
		if (LeafCache.TryGetValue(kind, out var cached))
		{
			return cached;
		}

		const int size = 256;
		var rng = new Rng(9001UL + (ulong)kind * 7717UL);
		var img = Image.CreateEmpty(size, size, true, Image.Format.Rgba8);
		img.Fill(new Color(0f, 0f, 0f, 0f));

		var count = kind switch
		{
			LeafKind.Needle => 26,
			LeafKind.Lance => 16,
			LeafKind.Maple => 13,
			LeafKind.Fan => 20,
			_ => 26
		};

		var leaves = new (Vector2 c, float len, float wid, float rot, float hue, float shade)[count];
		for (var i = 0; i < count; i++)
		{
			var a = rng.Range(0f, Mathf.Tau);
			var r = Mathf.Sqrt(rng.Float()) * 0.40f;
			leaves[i] = (
				new Vector2(0.5f + Mathf.Cos(a) * r, 0.5f + Mathf.Sin(a) * r * 0.92f),
				kind switch
				{
					LeafKind.Needle => rng.Range(0.20f, 0.30f),
					LeafKind.Lance => rng.Range(0.24f, 0.36f),
					LeafKind.Maple => rng.Range(0.13f, 0.19f),
					LeafKind.Fan => rng.Range(0.10f, 0.15f),
					_ => rng.Range(0.13f, 0.20f)
				},
				kind switch
				{
					LeafKind.Needle => 0.012f,
					LeafKind.Lance => rng.Range(0.020f, 0.030f),
					LeafKind.Maple => 1f,
					LeafKind.Fan => 1f,
					_ => rng.Range(0.055f, 0.085f)
				},
				rng.Range(0f, Mathf.Tau),
				rng.Float(),
				rng.Float());
		}

		var inv = 1f / (size - 1);
		for (var y = 0; y < size; y++)
		{
			for (var x = 0; x < size; x++)
			{
				var p = new Vector2(x * inv, y * inv);
				var bestA = 0f;
				var bestHue = 0.5f;
				var bestShade = 0.5f;

				for (var i = 0; i < count; i++)
				{
					var (c, len, wid, rot, hue, shade) = leaves[i];
					var d = p - c;
					// Into leaf-local space: +u along the leaf, v across it.
					var u = d.X * Mathf.Cos(-rot) - d.Y * Mathf.Sin(-rot);
					var v = d.X * Mathf.Sin(-rot) + d.Y * Mathf.Cos(-rot);

					float cover;
					float rib;
					switch (kind)
					{
						case LeafKind.Maple:
						{
							// Five lobes with deep sinuses, on a short stalk.
							var rad = Mathf.Sqrt(u * u + v * v);
							var ang = Mathf.Atan2(v, u);
							var lobe = Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 2.5f)), 0.55f);
							var edge = len * (0.34f + 0.66f * lobe);
							cover = rad < edge ? Mathf.Clamp((edge - rad) / (len * 0.12f), 0f, 1f) : 0f;
							rib = 1f - Mathf.Clamp(Mathf.Abs(Mathf.Sin(ang * 2.5f)) * 3.2f, 0f, 1f);
							break;
						}

						case LeafKind.Fan:
						{
							// Ginkgo: a wedge with a notch cut into the outer edge.
							var rad = Mathf.Sqrt(u * u + v * v);
							var ang = Mathf.Atan2(v, u);
							var inWedge = Mathf.Abs(ang) < 0.62f;
							var notch = Mathf.Abs(ang) < 0.08f ? len * 0.22f : 0f;
							var edge = len - notch;
							cover = inWedge && rad < edge && rad > len * 0.06f
								? Mathf.Clamp((edge - rad) / (len * 0.16f), 0f, 1f) * Mathf.Clamp((0.62f - Mathf.Abs(ang)) / 0.10f, 0f, 1f)
								: 0f;
							rib = Mathf.Clamp(1f - Mathf.Abs(Mathf.Sin(ang * 14f)), 0f, 1f) * 0.5f;
							break;
						}

						case LeafKind.Needle:
						{
							// A tuft: several needles fanning out from the leaf origin.
							cover = 0f;
							rib = 0f;
							for (var n = -2; n <= 2; n++)
							{
								var na = n * 0.18f;
								var nu = u * Mathf.Cos(-na) - v * Mathf.Sin(-na);
								var nv = u * Mathf.Sin(-na) + v * Mathf.Cos(-na);
								if (nu < 0f || nu > len)
								{
									continue;
								}

								var w = wid * (1f - nu / len * 0.5f);
								var a2 = Mathf.Clamp((w - Mathf.Abs(nv)) / (w * 0.9f), 0f, 1f);
								cover = Mathf.Max(cover, a2);
							}

							break;
						}

						default:
						{
							// Ovate / lance blade: widest a third of the way along.
							if (u < 0f || u > len)
							{
								cover = 0f;
								rib = 0f;
								break;
							}

							var s = u / len;
							var profile = Mathf.Pow(Mathf.Sin(s * Mathf.Pi), kind == LeafKind.Lance ? 0.55f : 0.75f);
							var w = wid * profile;
							cover = w > 1e-5f ? Mathf.Clamp((w - Mathf.Abs(v)) / (w * 0.55f), 0f, 1f) : 0f;
							rib = 1f - Mathf.Clamp(Mathf.Abs(v) / (wid * 0.16f), 0f, 1f);
							break;
						}
					}

					if (cover <= bestA)
					{
						continue;
					}

					bestA = cover;
					bestHue = Mathf.Clamp(hue * 0.85f + rib * 0.2f, 0f, 1f);
					// Midrib and leaf tips catch light; the blade interior is darker.
					bestShade = Mathf.Clamp(shade * 0.55f + rib * 0.30f + cover * 0.25f, 0f, 1f);
				}

				if (bestA > 0.001f)
				{
					img.SetPixel(x, y, new Color(bestHue, bestShade, 0.5f, bestA));
				}
			}
		}

		img.GenerateMipmaps();
		var tex = ImageTexture.CreateFromImage(img);
		LeafCache[kind] = tex;
		return tex;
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
