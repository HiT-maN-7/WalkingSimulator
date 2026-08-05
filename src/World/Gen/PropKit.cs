using System.Collections.Generic;
using Godot;
using SmolProject.Audio;
using SmolProject.Interaction;

namespace SmolProject.World.Gen;

/// <summary>
/// Street furniture. A Japanese street is defined almost entirely by its clutter:
/// the pole and its cable web, the drinks machine, the mirror on the corner, the
/// bicycles, the guard rail, the yellow-and-black bollards. This is that clutter.
/// </summary>
public static class PropKit
{
	// ------------------------------------------------------------- utility pole

	/// <summary>
	/// Concrete pole with transformer drum, crossarms, insulators and a wall of
	/// junction boxes. Returns the pole node; use <see cref="CableRun"/> to string
	/// cables between them.
	/// </summary>
	public static Node3D UtilityPole(Node3D parent, Vector3 position, float yawDegrees, ulong seed)
	{
		var rng = new Rng(seed);
		var root = new Node3D
		{
			Name = "UtilityPole",
			Position = position,
			RotationDegrees = new Vector3(0f, yawDegrees, 0f)
		};
		parent.AddChild(root);

		var concrete = new MeshKit();
		var metal = new MeshKit();
		var height = rng.Range(8.2f, 9.4f);

		// Slightly tapered concrete pole with cast seams.
		concrete.Cylinder(Vector3.Zero, new Vector3(0f, height, 0f), 0.145f, 0.095f, 12);
		concrete.Box(new Vector3(0f, 0.06f, 0f), new Vector3(0.42f, 0.12f, 0.42f), new Vector2(3f, 3f));

		// Crossarms with insulators.
		var armYs = new[] { height - 0.55f, height - 1.35f };
		for (var a = 0; a < armYs.Length; a++)
		{
			var y = armYs[a];
			var len = a == 0 ? 1.75f : 1.45f;
			metal.Box(new Vector3(0f, y, 0f), new Vector3(len, 0.075f, 0.075f), new Vector2(3f, 3f));
			metal.Box(new Vector3(0f, y - 0.20f, 0f), new Vector3(0.5f, 0.05f, 0.05f), new Vector2(3f, 3f));
			for (var i = 0; i < 3; i++)
			{
				var x = Mathf.Lerp(-len * 0.45f, len * 0.45f, i / 2f);
				// Insulator: stacked discs.
				for (var d = 0; d < 3; d++)
				{
					metal.Cylinder(new Vector3(x, y + 0.05f + d * 0.055f, 0f),
						new Vector3(x, y + 0.09f + d * 0.055f, 0f), 0.055f - d * 0.008f, 0.042f, 8);
				}
			}
		}

		// Transformer drum — the silhouette everyone recognises.
		if (rng.Chance(0.55f))
		{
			var ty = height - 2.6f;
			metal.Cylinder(new Vector3(0.30f, ty, 0f), new Vector3(0.30f, ty + 0.85f, 0f), 0.24f, 0.24f, 12);
			metal.Cylinder(new Vector3(0.30f, ty + 0.85f, 0f), new Vector3(0.30f, ty + 0.94f, 0f), 0.26f, 0.20f, 12);
			metal.Box(new Vector3(0.06f, ty + 0.42f, 0f), new Vector3(0.24f, 0.10f, 0.10f));
		}

		// Junction boxes and a coiled slack loop lower down.
		for (var i = 0; i < rng.RangeInt(1, 4); i++)
		{
			var y = rng.Range(3.0f, 5.6f);
			metal.Box(new Vector3(0.16f, y, 0f), new Vector3(0.20f, rng.Range(0.28f, 0.5f), 0.16f), new Vector2(3f, 3f));
		}

		// Cable bundle running down the pole into the ground.
		metal.Cylinder(new Vector3(-0.14f, 0.0f, 0.06f), new Vector3(-0.14f, height - 1.9f, 0.06f), 0.035f, 0.03f, 6);

		// Warning band near the base.
		var band = new MeshKit();
		band.Cylinder(new Vector3(0f, 0.9f, 0f), new Vector3(0f, 1.35f, 0f), 0.152f, 0.150f, 12, capStart: false, capEnd: false);

		AddMesh(root, concrete, MaterialLibrary.Facade(MaterialLibrary.Wall.Concrete,
			new Color(0.56f, 0.55f, 0.52f), new Color(0.48f, 0.47f, 0.45f), rng.Range(0f, 100f), position.Y), "Pole");
		AddMesh(root, metal, MaterialLibrary.PaintedMetal(new Color(0.30f, 0.30f, 0.30f), 0.55f), "Hardware");
		AddMesh(root, band, MaterialLibrary.Solid(new Color(0.70f, 0.58f, 0.16f), 0.7f), "Band");

		// Small vertical advertising panel strapped to the pole — very common.
		if (rng.Chance(0.5f))
		{
			ProjectingSign(root, new Vector3(0f, 2.4f, -0.16f), 0.32f, 1.25f,
				new Color(0.66f, 0.18f, 0.16f), rng.Range(0f, 100f), energy: 0.8f);
		}

		root.AddChild(new CollisionShape3DHolder(0.20f, height).Body);
		return root;
	}

	/// <summary>Cables slung between two points, with a little slack and sag.</summary>
	public static void CableRun(Node3D parent, Vector3 a, Vector3 b, int count, float sag)
	{
		var k = new MeshKit();
		var rng = new Rng(Rng.SeedFrom(a + b, 13));
		var side = (b - a).Cross(Vector3.Up).Normalized();
		if (!side.IsFinite() || side.LengthSquared() < 1e-6f)
		{
			side = Vector3.Right;
		}

		for (var i = 0; i < count; i++)
		{
			var lateral = (i - (count - 1) * 0.5f) * 0.16f;
			var drop = rng.Range(0f, 0.28f);
			k.Catenary(
				a + side * lateral + Vector3.Down * drop,
				b + side * lateral + Vector3.Down * drop,
				sag * rng.Range(0.8f, 1.25f), 0.022f, 14, 5);
		}

		parent.AddChild(new MeshInstance3D
		{
			Name = "Cables",
			Mesh = k.Build(),
			MaterialOverride = MaterialLibrary.Solid(new Color(0.07f, 0.07f, 0.08f), 0.55f),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.On
		});
	}

	// ---------------------------------------------------------------- vending

	public static Node3D VendingBank(Node3D parent, Vector3 position, float yawDegrees, int count, ulong seed)
	{
		var rng = new Rng(seed);
		var root = new Node3D
		{
			Name = "VendingBank",
			Position = position,
			RotationDegrees = new Vector3(0f, yawDegrees, 0f)
		};
		parent.AddChild(root);

		const float w = 1.06f;
		const float h = 1.90f;
		const float d = 0.72f;

		for (var i = 0; i < count; i++)
		{
			var x = (i - (count - 1) * 0.5f) * (w + 0.03f);
			var machine = new VendingInteractable
			{
				Name = $"Vending{i}",
				Position = new Vector3(x, 0f, 0f),
				ItemName = rng.Pick(new[] { "Melon soda", "Iced barley tea", "Hot corn potage", "Ramune", "Black coffee", "Peach water" })
			};
			root.AddChild(machine);

			var body = new MeshKit();
			var trim = new MeshKit();
			// Solid carcass — keep the front face so the shell is never a hollow void
			// if the drink panel is briefly culled during compile.
			body.Box(new Vector3(0f, h * 0.5f, 0.02f), new Vector3(w, h, d), new Vector2(2f, 2f), BoxFace.Bottom);
			// Recess the front slightly so the panel sits proud.
			trim.Box(new Vector3(0f, h * 0.5f - 0.05f, -d * 0.5f + 0.04f), new Vector3(w - 0.08f, h - 0.28f, 0.04f), new Vector2(2f, 2f));
			// Plinth and levelling feet.
			trim.Box(new Vector3(0f, 0.035f, 0.02f), new Vector3(w - 0.05f, 0.07f, d - 0.05f), new Vector2(3f, 3f));
			// Brand band along the top.
			trim.Box(new Vector3(0f, h - 0.10f, -d * 0.5f + 0.03f), new Vector3(w, 0.20f, 0.05f), new Vector2(3f, 3f));

			var face = new MeshKit();
			face.SetColor(new Color(rng.Float(), 1f, 0f, 1f));
			// Face −Z so the drink panel is visible from the street.
			face.QuadUnit(
				new Vector3(w * 0.5f - 0.03f, 0.10f, -d * 0.5f - 0.005f),
				new Vector3(-w * 0.5f + 0.03f, 0.10f, -d * 0.5f - 0.005f),
				new Vector3(-w * 0.5f + 0.03f, h - 0.22f, -d * 0.5f - 0.005f),
				new Vector3(w * 0.5f - 0.03f, h - 0.22f, -d * 0.5f - 0.005f));

			var carcassColor = rng.Pick(new[]
			{
				new Color(0.72f, 0.16f, 0.16f), new Color(0.11f, 0.32f, 0.55f),
				new Color(0.92f, 0.90f, 0.86f), new Color(0.14f, 0.42f, 0.28f)
			});

			machine.AddChild(new MeshInstance3D
			{
				Name = "Body",
				Mesh = body.Build(),
				MaterialOverride = MaterialLibrary.Facade(MaterialLibrary.Wall.PaintedPanel,
					carcassColor, carcassColor.Darkened(0.2f), rng.Range(0f, 100f), position.Y)
			});
			machine.AddChild(new MeshInstance3D
			{
				Name = "Trim",
				Mesh = trim.Build(),
				MaterialOverride = MaterialLibrary.PaintedMetal(new Color(0.20f, 0.20f, 0.21f), 0.45f)
			});

			var panel = new MeshInstance3D
			{
				Name = "Face",
				Mesh = face.Build(),
				MaterialOverride = MaterialLibrary.VendingFront(rng.Range(0f, 100f)),
				CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
			};
			machine.AddChild(panel);
			machine.ButtonMesh = panel;

			machine.AddChild(new CollisionShape3D
			{
				Position = new Vector3(0f, h * 0.5f, 0.02f),
				Shape = new BoxShape3D { Size = new Vector3(w, h, d) }
			});

			// Soft glow on the bank, not one OmniLight per machine (that stutters).
			if (i == count / 2)
			{
				var light = new OmniLight3D
				{
					Name = "Glow",
					Position = new Vector3(0f, 1.15f, -d * 0.5f - 0.55f),
					LightColor = new Color(0.92f, 0.96f, 1.0f),
					LightEnergy = 1.6f,
					OmniRange = 4.2f,
					OmniAttenuation = 1.6f,
					ShadowEnabled = false,
					LightVolumetricFogEnergy = 1.0f
				};
				light.SetMeta("base_energy", 1.6f);
				machine.AddChild(light);
				TimeOfDay.RegisterStreetLight(light);
			}
		}

		return root;
	}

	// ------------------------------------------------------------------- seats

	public static Node3D Bench(Node3D parent, Vector3 position, float yawDegrees)
	{
		var rng = new Rng(Rng.SeedFrom(position, 2));
		var bench = new BenchInteractable
		{
			Name = "Bench",
			Position = position,
			RotationDegrees = new Vector3(0f, yawDegrees, 0f)
		};
		parent.AddChild(bench);

		var wood = new MeshKit();
		var frame = new MeshKit();
		const float len = 1.65f;
		const float seatY = 0.44f;

		// Slatted seat and back.
		for (var i = 0; i < 4; i++)
		{
			var z = -0.20f + i * 0.115f;
			wood.Box(new Vector3(0f, seatY, z), new Vector3(len, 0.035f, 0.095f), new Vector2(3f, 3f));
		}

		for (var i = 0; i < 3; i++)
		{
			var y = seatY + 0.22f + i * 0.135f;
			wood.Box(new Vector3(0f, y, -0.26f), new Vector3(len, 0.10f, 0.032f), new Vector2(3f, 3f));
		}

		// Cast frame legs and armrests.
		foreach (var s in new[] { -1f, 1f })
		{
			var x = s * (len * 0.5f - 0.07f);
			frame.Box(new Vector3(x, seatY * 0.5f, 0.14f), new Vector3(0.045f, seatY, 0.045f));
			frame.Box(new Vector3(x, seatY * 0.5f, -0.24f), new Vector3(0.045f, seatY + 0.42f, 0.045f));
			frame.Box(new Vector3(x, seatY - 0.03f, -0.05f), new Vector3(0.05f, 0.05f, 0.44f));
			frame.Box(new Vector3(x, seatY + 0.24f, -0.05f), new Vector3(0.038f, 0.038f, 0.42f));
		}

		bench.AddChild(new MeshInstance3D
		{
			Name = "Slats",
			Mesh = wood.Build(),
			MaterialOverride = MaterialLibrary.Wood(new Color(0.30f, 0.19f, 0.12f).Lightened(rng.Range(0f, 0.12f)))
		});
		bench.AddChild(new MeshInstance3D
		{
			Name = "Frame",
			Mesh = frame.Build(),
			MaterialOverride = MaterialLibrary.PaintedMetal(new Color(0.18f, 0.19f, 0.19f), 0.55f)
		});

		var sit = new Marker3D { Name = "SitPoint", Position = new Vector3(0f, 0.50f, 0.02f) };
		bench.AddChild(sit);
		bench.SitPoint = sit;

		bench.AddChild(new CollisionShape3D
		{
			Position = new Vector3(0f, 0.40f, -0.05f),
			Shape = new BoxShape3D { Size = new Vector3(len, 0.85f, 0.62f) }
		});
		return bench;
	}

	// ------------------------------------------------------------------ signage

	public static Node3D SignBoard(Node3D parent, Vector3 position, float yawDegrees, float width, float height,
		Color borderColor, float seed, bool vertical = false, int rows = 4, float energy = 1.4f)
	{
		var root = new Node3D
		{
			Name = "SignBoard",
			Position = position,
			RotationDegrees = new Vector3(0f, yawDegrees, 0f)
		};
		parent.AddChild(root);

		var box = new MeshKit();
		box.Box(new Vector3(0f, 0f, 0.045f), new Vector3(width, height, 0.09f), new Vector2(3f, 3f), BoxFace.NegZ);

		var face = new MeshKit();
		face.QuadUnit(
			new Vector3(-width * 0.5f, -height * 0.5f, -0.001f),
			new Vector3(width * 0.5f, -height * 0.5f, -0.001f),
			new Vector3(width * 0.5f, height * 0.5f, -0.001f),
			new Vector3(-width * 0.5f, height * 0.5f, -0.001f));

		root.AddChild(new MeshInstance3D
		{
			Name = "Box",
			Mesh = box.Build(),
			MaterialOverride = MaterialLibrary.PaintedMetal(borderColor.Darkened(0.5f), 0.5f)
		});
		root.AddChild(new MeshInstance3D
		{
			Name = "Face",
			Mesh = face.Build(),
			MaterialOverride = MaterialLibrary.Sign(new Color(0.93f, 0.92f, 0.88f), borderColor,
				new Color(0.12f, 0.12f, 0.14f), seed, rows, vertical, energy),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		});

		return root;
	}

	/// <summary>袖看板 — the vertical sign that sticks out perpendicular to the shopfront.</summary>
	public static Node3D ProjectingSign(Node3D parent, Vector3 position, float width, float height,
		Color color, float seed, float energy = 1.6f)
	{
		var root = new Node3D { Name = "ProjectingSign", Position = position };
		parent.AddChild(root);

		var arm = new MeshKit();
		arm.Box(new Vector3(0f, height * 0.5f, 0.10f), new Vector3(0.05f, 0.05f, 0.22f));
		arm.Box(new Vector3(0f, height - 0.05f, 0.10f), new Vector3(0.05f, 0.05f, 0.22f));

		var box = new MeshKit();
		box.Box(new Vector3(0f, height * 0.5f, -0.12f), new Vector3(0.07f, height, width),
			new Vector2(3f, 3f), BoxFace.PosX | BoxFace.NegX);

		// Both faces glow.
		var face = new MeshKit();
		foreach (var s in new[] { -1f, 1f })
		{
			var x = s * 0.037f;
			if (s > 0)
			{
				face.QuadUnit(
					new Vector3(x, 0.02f, -0.12f - width * 0.5f),
					new Vector3(x, 0.02f, -0.12f + width * 0.5f),
					new Vector3(x, height - 0.02f, -0.12f + width * 0.5f),
					new Vector3(x, height - 0.02f, -0.12f - width * 0.5f));
			}
			else
			{
				face.QuadUnit(
					new Vector3(x, 0.02f, -0.12f + width * 0.5f),
					new Vector3(x, 0.02f, -0.12f - width * 0.5f),
					new Vector3(x, height - 0.02f, -0.12f - width * 0.5f),
					new Vector3(x, height - 0.02f, -0.12f + width * 0.5f));
			}
		}

		root.AddChild(new MeshInstance3D
		{
			Name = "Arm",
			Mesh = arm.Build(),
			MaterialOverride = MaterialLibrary.PaintedMetal(new Color(0.22f, 0.22f, 0.22f), 0.5f)
		});
		root.AddChild(new MeshInstance3D
		{
			Name = "Box",
			Mesh = box.Build(),
			MaterialOverride = MaterialLibrary.PaintedMetal(color.Darkened(0.45f), 0.5f)
		});
		root.AddChild(new MeshInstance3D
		{
			Name = "Face",
			Mesh = face.Build(),
			MaterialOverride = MaterialLibrary.Sign(new Color(0.94f, 0.93f, 0.90f), color,
				new Color(0.10f, 0.10f, 0.12f), seed, Mathf.Max(2, Mathf.RoundToInt(height / 0.5f)), true, energy),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		});

		var light = new OmniLight3D
		{
			Name = "Glow",
			Position = new Vector3(0f, height * 0.5f, -0.35f),
			LightColor = color.Lerp(new Color(1f, 0.95f, 0.85f), 0.65f),
			LightEnergy = 0.85f,
			OmniRange = 2.4f,
			ShadowEnabled = false
		};
		light.SetMeta("base_energy", 0.85f);
		root.AddChild(light);
		TimeOfDay.RegisterStreetLight(light);
		return root;
	}

	/// <summary>The illuminated stripe along a konbini fascia.</summary>
	public static Node3D FasciaBand(Node3D parent, Vector3 position, float width, float height,
		Color panel, Color accent, float seed)
	{
		var root = new Node3D { Name = "Fascia", Position = position };
		parent.AddChild(root);

		var k = new MeshKit();
		k.QuadUnit(
			new Vector3(-width * 0.5f, -height * 0.5f, 0f),
			new Vector3(width * 0.5f, -height * 0.5f, 0f),
			new Vector3(width * 0.5f, height * 0.5f, 0f),
			new Vector3(-width * 0.5f, height * 0.5f, 0f));

		var mat = MaterialLibrary.Sign(panel, accent, new Color(0.14f, 0.16f, 0.18f), seed, 1, false, 2.6f);
		mat.SetShaderParameter("glyph_columns", 5f);
		mat.SetShaderParameter("border_width", 0.10f);
		mat.SetShaderParameter("flicker_amount", 0.02f);

		root.AddChild(new MeshInstance3D
		{
			Name = "Band",
			Mesh = k.Build(),
			MaterialOverride = mat,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		});
		return root;
	}

	public static Node3D NoticeBoard(Node3D parent, Vector3 position, float yawDegrees, ulong seed)
	{
		var rng = new Rng(seed);
		var root = new Node3D
		{
			Name = "NoticeBoard",
			Position = position,
			RotationDegrees = new Vector3(0f, yawDegrees, 0f)
		};
		parent.AddChild(root);

		var frame = new MeshKit();
		frame.Box(new Vector3(-0.7f, 0.75f, 0f), new Vector3(0.07f, 1.5f, 0.07f));
		frame.Box(new Vector3(0.7f, 0.75f, 0f), new Vector3(0.07f, 1.5f, 0.07f));
		frame.Box(new Vector3(0f, 1.75f, 0f), new Vector3(1.55f, 0.95f, 0.09f), new Vector2(3f, 3f), BoxFace.NegZ);
		// Little roof over the board so the paper stays dry.
		frame.Box(new Vector3(0f, 2.28f, -0.09f), new Vector3(1.7f, 0.05f, 0.32f), new Vector2(3f, 3f));

		var paper = new MeshKit();
		for (var i = 0; i < 5; i++)
		{
			var w = rng.Range(0.22f, 0.4f);
			var h = rng.Range(0.28f, 0.5f);
			var x = rng.Range(-0.62f, 0.62f - w);
			var y = 1.75f + rng.Range(-0.36f, 0.36f - h * 0.5f);
			paper.SetColor(new Color(rng.Range(0.82f, 0.98f), rng.Range(0.80f, 0.96f), rng.Range(0.74f, 0.92f)));
			paper.Quad(
				new Vector3(x, y, -0.05f), new Vector3(x + w, y, -0.05f),
				new Vector3(x + w, y + h, -0.05f), new Vector3(x, y + h, -0.05f));
		}

		var paperMat = MaterialLibrary.Solid(Colors.White, 0.92f);
		paperMat.VertexColorUseAsAlbedo = true;

		root.AddChild(new MeshInstance3D { Name = "Frame", Mesh = frame.Build(), MaterialOverride = MaterialLibrary.Wood(new Color(0.28f, 0.19f, 0.13f)) });
		root.AddChild(new MeshInstance3D { Name = "Notices", Mesh = paper.Build(), MaterialOverride = paperMat });

		var inspect = new InspectInteractable
		{
			Name = "Notices",
			Position = new Vector3(0f, 1.75f, -0.1f),
			Title = "Neighbourhood board",
			Description = "Bin collection days, a lost-cat notice, and a flyer for the blossom festival — this weekend, at the shrine."
		};
		inspect.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.5f, 0.9f, 0.2f) } });
		root.AddChild(inspect);
		return root;
	}

	// ------------------------------------------------------------------- cloth

	public static Node3D Noren(Node3D parent, Vector3 position, float yawDegrees, float width, float height,
		Color color, float seed)
	{
		var root = new Node3D
		{
			Name = "Noren",
			Position = position,
			RotationDegrees = new Vector3(0f, yawDegrees, 0f)
		};
		parent.AddChild(root);

		// Subdivide so the wind vertex animation has something to bend.
		var k = new MeshKit();
		const int cols = 12;
		const int rowsN = 8;
		for (var i = 0; i < cols; i++)
		{
			for (var j = 0; j < rowsN; j++)
			{
				var u0 = i / (float)cols;
				var u1 = (i + 1) / (float)cols;
				var v0 = j / (float)rowsN;
				var v1 = (j + 1) / (float)rowsN;
				k.Quad(
					new Vector3(Mathf.Lerp(-width * 0.5f, width * 0.5f, u0), -v0 * height, 0f),
					new Vector3(Mathf.Lerp(-width * 0.5f, width * 0.5f, u1), -v0 * height, 0f),
					new Vector3(Mathf.Lerp(-width * 0.5f, width * 0.5f, u1), -v1 * height, 0f),
					new Vector3(Mathf.Lerp(-width * 0.5f, width * 0.5f, u0), -v1 * height, 0f),
					explicitUv: true,
					uvA: new Vector2(u0, v0), uvB: new Vector2(u1, v0),
					uvC: new Vector2(u1, v1), uvD: new Vector2(u0, v1));
			}
		}

		var rail = new MeshKit();
		rail.Cylinder(new Vector3(-width * 0.5f - 0.06f, 0.02f, 0f), new Vector3(width * 0.5f + 0.06f, 0.02f, 0f), 0.022f, 0.022f, 8);

		root.AddChild(new MeshInstance3D
		{
			Name = "Cloth",
			Mesh = k.Build(),
			MaterialOverride = MaterialLibrary.Cloth(color, seed, 3, 0.34f, 2),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.On
		});
		root.AddChild(new MeshInstance3D { Name = "Rail", Mesh = rail.Build(), MaterialOverride = MaterialLibrary.Wood(new Color(0.22f, 0.15f, 0.10f)) });
		return root;
	}

	public static Node3D LaundryLine(Node3D parent, Vector3 position, float width, ulong seed)
	{
		var rng = new Rng(seed);
		var root = new Node3D { Name = "Laundry", Position = position };
		parent.AddChild(root);

		var pole = new MeshKit();
		pole.Cylinder(new Vector3(-width * 0.5f, 0f, 0f), new Vector3(width * 0.5f, 0f, 0f), 0.018f, 0.018f, 6);

		var cloth = new MeshKit();
		var n = rng.RangeInt(2, 5);
		for (var i = 0; i < n; i++)
		{
			var x = Mathf.Lerp(-width * 0.42f, width * 0.42f, n == 1 ? 0.5f : i / (float)(n - 1));
			var w = rng.Range(0.28f, 0.5f);
			var h = rng.Range(0.4f, 0.85f);
			const int cols = 5;
			const int rowsN = 5;
			for (var a = 0; a < cols; a++)
			{
				for (var b = 0; b < rowsN; b++)
				{
					var u0 = a / (float)cols;
					var u1 = (a + 1) / (float)cols;
					var v0 = b / (float)rowsN;
					var v1 = (b + 1) / (float)rowsN;
					cloth.Quad(
						new Vector3(x + Mathf.Lerp(-w * 0.5f, w * 0.5f, u0), -v0 * h, 0f),
						new Vector3(x + Mathf.Lerp(-w * 0.5f, w * 0.5f, u1), -v0 * h, 0f),
						new Vector3(x + Mathf.Lerp(-w * 0.5f, w * 0.5f, u1), -v1 * h, 0f),
						new Vector3(x + Mathf.Lerp(-w * 0.5f, w * 0.5f, u0), -v1 * h, 0f),
						explicitUv: true,
						uvA: new Vector2(u0, v0), uvB: new Vector2(u1, v0),
						uvC: new Vector2(u1, v1), uvD: new Vector2(u0, v1));
				}
			}
		}

		var mat = MaterialLibrary.Cloth(
			rng.Pick(new[] { new Color(0.88f, 0.88f, 0.86f), new Color(0.52f, 0.66f, 0.80f), new Color(0.86f, 0.74f, 0.62f) }),
			rng.Range(0f, 100f), 0, 1f, 1);
		mat.SetShaderParameter("mark_rows", 1f);
		mat.SetShaderParameter("mark_weight", 0.02f);
		mat.SetShaderParameter("wind_amount", 0.24f);

		root.AddChild(new MeshInstance3D { Name = "Pole", Mesh = pole.Build(), MaterialOverride = MaterialLibrary.Metal(new Color(0.6f, 0.62f, 0.64f)) });
		root.AddChild(new MeshInstance3D { Name = "Washing", Mesh = cloth.Build(), MaterialOverride = mat });
		return root;
	}

	// --------------------------------------------------------------- lighting

	public static Node3D StreetLamp(Node3D parent, Vector3 position, float yawDegrees, bool wallMounted = false)
	{
		var root = new Node3D
		{
			Name = "StreetLamp",
			Position = position,
			RotationDegrees = new Vector3(0f, yawDegrees, 0f)
		};
		parent.AddChild(root);

		var k = new MeshKit();
		var height = wallMounted ? 3.4f : 4.6f;
		Vector3 headPos;

		if (wallMounted)
		{
			k.Box(new Vector3(0f, height, 0.06f), new Vector3(0.12f, 0.12f, 0.12f));
			k.Cylinder(new Vector3(0f, height, 0f), new Vector3(0f, height + 0.05f, -0.55f), 0.032f, 0.028f, 8);
			headPos = new Vector3(0f, height + 0.05f, -0.62f);
		}
		else
		{
			k.Cylinder(new Vector3(0f, 0f, 0f), new Vector3(0f, 0.18f, 0f), 0.13f, 0.10f, 10);
			k.Cylinder(new Vector3(0f, 0.16f, 0f), new Vector3(0f, height, 0f), 0.062f, 0.048f, 10);
			// Gentle gooseneck.
			k.Tube(
				new List<Vector3>
				{
					new(0f, height - 0.05f, 0f),
					new(0f, height + 0.28f, -0.10f),
					new(0f, height + 0.38f, -0.45f),
					new(0f, height + 0.36f, -0.72f)
				},
				new List<float> { 0.048f, 0.044f, 0.040f, 0.036f }, 8);
			headPos = new Vector3(0f, height + 0.30f, -0.78f);
		}

		// Lamp head: a shallow cone shade with a diffuser underneath.
		k.Cylinder(headPos + new Vector3(0f, 0.10f, 0f), headPos + new Vector3(0f, -0.02f, 0f), 0.08f, 0.24f, 14);

		var glass = new MeshKit();
		glass.Cylinder(headPos + new Vector3(0f, -0.02f, 0f), headPos + new Vector3(0f, -0.09f, 0f), 0.22f, 0.16f, 14);

		root.AddChild(new MeshInstance3D
		{
			Name = "Post",
			Mesh = k.Build(),
			MaterialOverride = MaterialLibrary.PaintedMetal(new Color(0.24f, 0.25f, 0.25f), 0.5f)
		});
		root.AddChild(new MeshInstance3D
		{
			Name = "Diffuser",
			Mesh = glass.Build(),
			MaterialOverride = MaterialLibrary.Emissive(new Color(0.95f, 0.92f, 0.85f), new Color(1.0f, 0.90f, 0.72f), 6f),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		});

		var light = new SpotLight3D
		{
			Name = "Light",
			Position = headPos + new Vector3(0f, -0.12f, 0f),
			RotationDegrees = new Vector3(-90f, 0f, 0f),
			LightColor = new Color(1.0f, 0.88f, 0.70f),
			LightEnergy = 6f,
			SpotRange = 12f,
			SpotAngle = 62f,
			SpotAngleAttenuation = 0.9f,
			SpotAttenuation = 1.4f,
			ShadowEnabled = true,
			ShadowBias = 0.05f,
			LightVolumetricFogEnergy = 2.2f
		};
		light.SetMeta("base_energy", 6f);
		root.AddChild(light);
		TimeOfDay.RegisterStreetLight(light);

		if (!wallMounted)
		{
			root.AddChild(new CollisionShape3DHolder(0.10f, height).Body);
		}

		return root;
	}

	/// <summary>Recessed downlight under a canopy or walkway soffit.</summary>
	public static Node3D CanopyLight(Node3D parent, Vector3 position)
	{
		var root = new Node3D { Name = "CanopyLight", Position = position };
		parent.AddChild(root);

		var k = new MeshKit();
		k.Box(new Vector3(0f, 0f, 0f), new Vector3(0.42f, 0.06f, 0.22f), new Vector2(4f, 4f));
		root.AddChild(new MeshInstance3D
		{
			Name = "Panel",
			Mesh = k.Build(),
			MaterialOverride = MaterialLibrary.Emissive(new Color(0.96f, 0.96f, 0.94f), new Color(0.98f, 0.97f, 0.92f), 7f),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		});

		var light = new SpotLight3D
		{
			Name = "Light",
			Position = new Vector3(0f, -0.06f, 0f),
			RotationDegrees = new Vector3(-90f, 0f, 0f),
			LightColor = new Color(0.96f, 0.96f, 0.98f),
			LightEnergy = 4.5f,
			SpotRange = 8f,
			SpotAngle = 68f,
			SpotAngleAttenuation = 1.1f,
			ShadowEnabled = false,
			LightVolumetricFogEnergy = 1.6f
		};
		light.SetMeta("base_energy", 4.5f);
		root.AddChild(light);
		TimeOfDay.RegisterStreetLight(light);
		return root;
	}

	public static Node3D SoffitLamp(Node3D parent, Vector3 position)
	{
		var root = new Node3D { Name = "SoffitLamp", Position = position };
		parent.AddChild(root);

		var k = new MeshKit();
		k.Cylinder(new Vector3(0f, 0.02f, 0f), new Vector3(0f, -0.05f, 0f), 0.10f, 0.09f, 10);
		root.AddChild(new MeshInstance3D
		{
			Name = "Bulb",
			Mesh = k.Build(),
			MaterialOverride = MaterialLibrary.Emissive(new Color(0.95f, 0.92f, 0.86f), new Color(1.0f, 0.88f, 0.66f), 5f),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		});

		var light = new OmniLight3D
		{
			Name = "Light",
			LightColor = new Color(1.0f, 0.86f, 0.64f),
			LightEnergy = 2.2f,
			OmniRange = 5f,
			ShadowEnabled = false,
			LightVolumetricFogEnergy = 1.2f
		};
		light.SetMeta("base_energy", 2.2f);
		root.AddChild(light);
		TimeOfDay.RegisterStreetLight(light);
		return root;
	}

	/// <summary>Paper chochin lantern.</summary>
	public static Node3D HangingLantern(Node3D parent, Vector3 position, float radius)
	{
		var root = new Node3D { Name = "Lantern", Position = position };
		parent.AddChild(root);

		var k = new MeshKit();
		// Barrel of horizontal ribs.
		const int rings = 7;
		var h = radius * 2.6f;
		for (var i = 0; i < rings; i++)
		{
			var t0 = i / (float)rings;
			var t1 = (i + 1) / (float)rings;
			var y0 = -t0 * h;
			var y1 = -t1 * h;
			var r0 = radius * Mathf.Sin(Mathf.Pi * (0.12f + t0 * 0.76f));
			var r1 = radius * Mathf.Sin(Mathf.Pi * (0.12f + t1 * 0.76f));
			k.Cylinder(new Vector3(0f, y0, 0f), new Vector3(0f, y1, 0f), r0, r1, 12, capStart: false, capEnd: false);
		}

		var caps = new MeshKit();
		caps.Cylinder(new Vector3(0f, 0.02f, 0f), new Vector3(0f, -0.03f, 0f), radius * 0.42f, radius * 0.44f, 10);
		caps.Cylinder(new Vector3(0f, -h + 0.03f, 0f), new Vector3(0f, -h - 0.02f, 0f), radius * 0.44f, radius * 0.42f, 10);
		caps.Cylinder(new Vector3(0f, 0.02f, 0f), new Vector3(0f, 0.22f, 0f), 0.006f, 0.006f, 5);

		var paper = MaterialLibrary.Emissive(new Color(0.94f, 0.88f, 0.76f), new Color(1.0f, 0.72f, 0.42f), 3.2f);
		paper.AlbedoTexture = TextureFactory.LanternPaper();
		paper.Backlight = new Color(0.6f, 0.4f, 0.25f);
		paper.BacklightEnabled = true;

		root.AddChild(new MeshInstance3D { Name = "Paper", Mesh = k.Build(), MaterialOverride = paper, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
		root.AddChild(new MeshInstance3D { Name = "Caps", Mesh = caps.Build(), MaterialOverride = MaterialLibrary.Wood(new Color(0.14f, 0.10f, 0.08f)) });

		var light = new OmniLight3D
		{
			Name = "Light",
			Position = new Vector3(0f, -h * 0.5f, 0f),
			LightColor = new Color(1.0f, 0.74f, 0.44f),
			LightEnergy = 1.8f,
			OmniRange = 4.5f,
			ShadowEnabled = false,
			LightVolumetricFogEnergy = 2.0f
		};
		light.SetMeta("base_energy", 1.8f);
		root.AddChild(light);
		TimeOfDay.RegisterStreetLight(light);
		return root;
	}

	public static Node3D StoneLantern(Node3D parent, Vector3 position, float yawDegrees)
	{
		var root = new Node3D
		{
			Name = "StoneLantern",
			Position = position,
			RotationDegrees = new Vector3(0f, yawDegrees, 0f)
		};
		parent.AddChild(root);

		var k = new MeshKit();
		// 春日灯籠 proportions: base, shaft, platform, fire box, roof, jewel.
		k.Cylinder(new Vector3(0f, 0f, 0f), new Vector3(0f, 0.16f, 0f), 0.30f, 0.26f, 8);
		k.Cylinder(new Vector3(0f, 0.16f, 0f), new Vector3(0f, 0.92f, 0f), 0.105f, 0.09f, 8);
		k.Cylinder(new Vector3(0f, 0.92f, 0f), new Vector3(0f, 1.06f, 0f), 0.24f, 0.22f, 8);
		k.Box(new Vector3(0f, 1.28f, 0f), new Vector3(0.34f, 0.42f, 0.34f), new Vector2(3f, 3f));
		// Pyramidal roof.
		k.Cylinder(new Vector3(0f, 1.49f, 0f), new Vector3(0f, 1.78f, 0f), 0.40f, 0.10f, 6);
		k.Cylinder(new Vector3(0f, 1.78f, 0f), new Vector3(0f, 1.92f, 0f), 0.06f, 0.045f, 8);

		var fire = new MeshKit();
		fire.Box(new Vector3(0f, 1.28f, 0f), new Vector3(0.20f, 0.24f, 0.36f));
		fire.Box(new Vector3(0f, 1.28f, 0f), new Vector3(0.36f, 0.24f, 0.20f));

		root.AddChild(new MeshInstance3D
		{
			Name = "Stone",
			Mesh = k.Build(),
			MaterialOverride = MaterialLibrary.Facade(MaterialLibrary.Wall.Concrete,
				new Color(0.50f, 0.50f, 0.46f), new Color(0.40f, 0.43f, 0.37f), position.Z, position.Y)
		});
		root.AddChild(new MeshInstance3D
		{
			Name = "Flame",
			Mesh = fire.Build(),
			MaterialOverride = MaterialLibrary.Emissive(new Color(1.0f, 0.80f, 0.50f), new Color(1.0f, 0.62f, 0.28f), 3.5f),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		});

		var light = new OmniLight3D
		{
			Name = "Light",
			Position = new Vector3(0f, 1.28f, 0f),
			LightColor = new Color(1.0f, 0.68f, 0.36f),
			LightEnergy = 1.6f,
			OmniRange = 4.2f,
			ShadowEnabled = false,
			LightVolumetricFogEnergy = 2.5f
		};
		light.SetMeta("base_energy", 1.6f);
		root.AddChild(light);
		TimeOfDay.RegisterStreetLight(light);

		root.AddChild(new CollisionShape3DHolder(0.30f, 1.9f).Body);
		return root;
	}

	// ---------------------------------------------------------------- clutter

	public static Node3D TrafficMirror(Node3D parent, Vector3 position, float yawDegrees)
	{
		var root = new Node3D
		{
			Name = "TrafficMirror",
			Position = position,
			RotationDegrees = new Vector3(0f, yawDegrees, 0f)
		};
		parent.AddChild(root);

		var post = new MeshKit();
		post.Cylinder(Vector3.Zero, new Vector3(0f, 2.55f, 0f), 0.045f, 0.04f, 9);
		post.Box(new Vector3(0f, 2.42f, -0.10f), new Vector3(0.08f, 0.08f, 0.20f));

		var rim = new MeshKit();
		rim.Cylinder(new Vector3(0f, 2.55f, -0.20f), new Vector3(0f, 2.55f, -0.13f), 0.46f, 0.44f, 20);

		var face = new MeshKit();
		face.Cylinder(new Vector3(0f, 2.55f, -0.15f), new Vector3(0f, 2.55f, -0.20f), 0.42f, 0.40f, 20);

		root.AddChild(new MeshInstance3D { Name = "Post", Mesh = post.Build(), MaterialOverride = MaterialLibrary.PaintedMetal(new Color(0.62f, 0.44f, 0.14f), 0.5f) });
		root.AddChild(new MeshInstance3D { Name = "Rim", Mesh = rim.Build(), MaterialOverride = MaterialLibrary.PaintedMetal(new Color(0.72f, 0.52f, 0.16f), 0.45f) });
		root.AddChild(new MeshInstance3D
		{
			Name = "Mirror",
			Mesh = face.Build(),
			MaterialOverride = new StandardMaterial3D
			{
				AlbedoColor = new Color(0.80f, 0.84f, 0.88f),
				Metallic = 1f,
				Roughness = 0.06f,
				MetallicSpecular = 1f
			}
		});

		root.AddChild(new CollisionShape3DHolder(0.09f, 2.5f).Body);
		return root;
	}

	public static Node3D GuardRail(Node3D parent, Vector3 position, float yawDegrees, float length)
	{
		var root = new Node3D
		{
			Name = "GuardRail",
			Position = position,
			RotationDegrees = new Vector3(0f, yawDegrees, 0f)
		};
		parent.AddChild(root);

		var k = new MeshKit();
		var posts = Mathf.Max(2, Mathf.RoundToInt(length / 2.0f));
		for (var i = 0; i < posts; i++)
		{
			var z = Mathf.Lerp(-length * 0.5f, length * 0.5f, i / (float)(posts - 1));
			k.Cylinder(new Vector3(0f, 0f, z), new Vector3(0f, 0.82f, z), 0.038f, 0.036f, 8);
			// Little decorative loop between posts.
			if (i < posts - 1)
			{
				var z2 = Mathf.Lerp(-length * 0.5f, length * 0.5f, (i + 1) / (float)(posts - 1));
				var mid = (z + z2) * 0.5f;
				k.Tube(
					new List<Vector3>
					{
						new(0f, 0.30f, z),
						new(0f, 0.52f, mid),
						new(0f, 0.30f, z2)
					},
					new List<float> { 0.020f, 0.020f, 0.020f }, 6, capEnds: false);
			}
		}

		k.Cylinder(new Vector3(0f, 0.82f, -length * 0.5f), new Vector3(0f, 0.82f, length * 0.5f), 0.032f, 0.032f, 8);
		k.Cylinder(new Vector3(0f, 0.30f, -length * 0.5f), new Vector3(0f, 0.30f, length * 0.5f), 0.024f, 0.024f, 6);

		root.AddChild(new MeshInstance3D
		{
			Name = "Rail",
			Mesh = k.Build(),
			MaterialOverride = MaterialLibrary.PaintedMetal(new Color(0.66f, 0.64f, 0.58f), 0.45f)
		});

		var body = new StaticBody3D { Name = "Collision", CollisionLayer = 1, CollisionMask = 0 };
		body.AddChild(new CollisionShape3D
		{
			Position = new Vector3(0f, 0.45f, 0f),
			Shape = new BoxShape3D { Size = new Vector3(0.12f, 0.9f, length) }
		});
		root.AddChild(body);
		return root;
	}

	public static Node3D Bollard(Node3D parent, Vector3 position)
	{
		var root = new Node3D { Name = "Bollard", Position = position };
		parent.AddChild(root);

		var k = new MeshKit();
		k.Cylinder(Vector3.Zero, new Vector3(0f, 0.78f, 0f), 0.055f, 0.05f, 10);
		k.Cylinder(new Vector3(0f, 0.78f, 0f), new Vector3(0f, 0.83f, 0f), 0.055f, 0.03f, 10);

		var band = new MeshKit();
		band.Cylinder(new Vector3(0f, 0.55f, 0f), new Vector3(0f, 0.65f, 0f), 0.056f, 0.055f, 10, capStart: false, capEnd: false);

		root.AddChild(new MeshInstance3D { Name = "Post", Mesh = k.Build(), MaterialOverride = MaterialLibrary.PaintedMetal(new Color(0.80f, 0.62f, 0.10f), 0.42f) });
		root.AddChild(new MeshInstance3D
		{
			Name = "Band",
			Mesh = band.Build(),
			MaterialOverride = MaterialLibrary.Emissive(new Color(0.92f, 0.92f, 0.90f), new Color(0.9f, 0.9f, 0.88f), 0.6f)
		});
		root.AddChild(new CollisionShape3DHolder(0.08f, 0.8f).Body);
		return root;
	}

	public static Node3D TrashPair(Node3D parent, Vector3 position, float yawDegrees)
	{
		var rng = new Rng(Rng.SeedFrom(position, 6));
		var root = new Node3D
		{
			Name = "Bins",
			Position = position,
			RotationDegrees = new Vector3(0f, yawDegrees, 0f)
		};
		parent.AddChild(root);

		var k = new MeshKit();
		var lids = new MeshKit();
		var liner = new MeshKit();
		for (var i = 0; i < 2; i++)
		{
			var x = (i - 0.5f) * 0.62f;
			// Closed cylinder with bottom so the bin never reads as a hollow void.
			k.Cylinder(new Vector3(x, 0.02f, 0f), new Vector3(x, 0.86f, 0f), 0.25f, 0.27f, 14, capStart: true, capEnd: false);
			// Dark inner floor so looking into the mouth is not the sidewalk.
			liner.Cylinder(new Vector3(x, 0.04f, 0f), new Vector3(x, 0.06f, 0f), 0.22f, 0.22f, 12, capStart: true, capEnd: true);
			lids.Cylinder(new Vector3(x, 0.86f, 0f), new Vector3(x, 0.94f, 0f), 0.28f, 0.24f, 14);
			lids.Cylinder(new Vector3(x, 0.90f, 0f), new Vector3(x, 0.95f, 0f), 0.11f, 0.10f, 10);
		}

		var colors = new[] { new Color(0.18f, 0.40f, 0.58f), new Color(0.72f, 0.66f, 0.16f) };
		var bodyColor = colors[rng.RangeInt(0, 2)];
		root.AddChild(new MeshInstance3D
		{
			Name = "Bodies",
			Mesh = k.Build(),
			MaterialOverride = MaterialLibrary.PaintedMetal(bodyColor, 0.48f)
		});
		root.AddChild(new MeshInstance3D
		{
			Name = "Liner",
			Mesh = liner.Build(),
			MaterialOverride = MaterialLibrary.Solid(new Color(0.12f, 0.12f, 0.13f), 0.9f),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		});
		root.AddChild(new MeshInstance3D
		{
			Name = "Lids",
			Mesh = lids.Build(),
			MaterialOverride = MaterialLibrary.PaintedMetal(new Color(0.22f, 0.22f, 0.23f), 0.5f)
		});

		var body = new StaticBody3D { Name = "Collision", CollisionLayer = 1, CollisionMask = 0 };
		body.AddChild(new CollisionShape3D { Position = new Vector3(0f, 0.45f, 0f), Shape = new BoxShape3D { Size = new Vector3(1.1f, 0.9f, 0.56f) } });
		root.AddChild(body);
		return root;
	}

	public static Node3D PlanterBox(Node3D parent, Vector3 position, ulong seed)
	{
		var rng = new Rng(seed);
		var root = new Node3D { Name = "Planter", Position = position, RotationDegrees = new Vector3(0f, rng.Range(0f, 360f), 0f) };
		parent.AddChild(root);

		var box = new MeshKit();
		var w = rng.Range(0.55f, 0.85f);
		var h = rng.Range(0.35f, 0.5f);
		box.Box(new Vector3(0f, h * 0.5f, 0f), new Vector3(w, h, w * 0.8f), new Vector2(3f, 3f), BoxFace.Bottom | BoxFace.Top);
		box.Box(new Vector3(0f, h - 0.03f, 0f), new Vector3(w + 0.06f, 0.06f, w * 0.8f + 0.06f), new Vector2(3f, 3f));

		// Soil and a scrubby plant made of crossed cards.
		var soil = new MeshKit();
		soil.Quad(
			new Vector3(-w * 0.45f, h - 0.06f, -w * 0.36f), new Vector3(w * 0.45f, h - 0.06f, -w * 0.36f),
			new Vector3(w * 0.45f, h - 0.06f, w * 0.36f), new Vector3(-w * 0.45f, h - 0.06f, w * 0.36f));

		var leaves = new MeshKit();
		var clumps = rng.RangeInt(3, 7);
		for (var i = 0; i < clumps; i++)
		{
			var p = new Vector3(rng.Range(-w * 0.35f, w * 0.35f), h - 0.05f, rng.Range(-w * 0.28f, w * 0.28f));
			var height = rng.Range(0.18f, 0.42f);
			var wide = rng.Range(0.10f, 0.22f);
			var ang = rng.Range(0f, Mathf.Pi);
			for (var c = 0; c < 2; c++)
			{
				var a = ang + c * Mathf.Pi * 0.5f;
				var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * wide;
				leaves.Quad(p - dir, p + dir, p + dir + Vector3.Up * height, p - dir + Vector3.Up * height,
					new Vector2(2f, 2f));
			}
		}

		root.AddChild(new MeshInstance3D
		{
			Name = "Box",
			Mesh = box.Build(),
			MaterialOverride = MaterialLibrary.Facade(MaterialLibrary.Wall.Concrete,
				new Color(0.48f, 0.46f, 0.43f), new Color(0.40f, 0.40f, 0.36f), rng.Range(0f, 100f), position.Y)
		});
		root.AddChild(new MeshInstance3D { Name = "Soil", Mesh = soil.Build(), MaterialOverride = MaterialLibrary.Solid(new Color(0.16f, 0.12f, 0.09f), 0.95f) });
		root.AddChild(new MeshInstance3D
		{
			Name = "Plants",
			Mesh = leaves.Build(),
			MaterialOverride = MaterialLibrary.Leaves(new Color(0.26f, 0.42f, 0.20f)),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.On
		});

		var body = new StaticBody3D { Name = "Collision", CollisionLayer = 1, CollisionMask = 0 };
		body.AddChild(new CollisionShape3D { Position = new Vector3(0f, h * 0.5f, 0f), Shape = new BoxShape3D { Size = new Vector3(w, h, w * 0.8f) } });
		root.AddChild(body);
		return root;
	}

	public static Node3D BicycleRow(Node3D parent, Vector3 position, float yawDegrees, int count, ulong seed)
	{
		var rng = new Rng(seed);
		var root = new Node3D
		{
			Name = "Bicycles",
			Position = position,
			RotationDegrees = new Vector3(0f, yawDegrees, 0f)
		};
		parent.AddChild(root);

		var frames = new MeshKit();
		var tyres = new MeshKit();
		var baskets = new MeshKit();

		for (var i = 0; i < count; i++)
		{
			var x = (i - (count - 1) * 0.5f) * 0.44f;
			var lean = rng.Range(-0.10f, 0.10f);
			var yaw = rng.Range(-0.12f, 0.12f);
			var origin = new Vector3(x, 0f, rng.Jitter(0.08f));
			var xf = new Transform3D(
				Basis.Identity.Rotated(Vector3.Up, yaw).Rotated(Vector3.Forward, lean), origin);

			var b = new MeshKit();
			var t = new MeshKit();
			var k = new MeshKit();
			Bicycle(b, t, k, rng);
			frames.Append(b, xf);
			tyres.Append(t, xf);
			baskets.Append(k, xf);
		}

		var frameColor = rng.Pick(new[]
		{
			new Color(0.14f, 0.16f, 0.20f), new Color(0.48f, 0.14f, 0.14f),
			new Color(0.16f, 0.30f, 0.24f), new Color(0.62f, 0.60f, 0.56f)
		});

		root.AddChild(new MeshInstance3D { Name = "Frames", Mesh = frames.Build(), MaterialOverride = MaterialLibrary.PaintedMetal(frameColor, 0.38f) });
		root.AddChild(new MeshInstance3D { Name = "Tyres", Mesh = tyres.Build(), MaterialOverride = MaterialLibrary.Solid(new Color(0.055f, 0.055f, 0.06f), 0.85f) });
		root.AddChild(new MeshInstance3D { Name = "Baskets", Mesh = baskets.Build(), MaterialOverride = MaterialLibrary.Metal(new Color(0.55f, 0.55f, 0.52f), 0.6f) });

		var body = new StaticBody3D { Name = "Collision", CollisionLayer = 1, CollisionMask = 0 };
		body.AddChild(new CollisionShape3D
		{
			Position = new Vector3(0f, 0.5f, 0f),
			Shape = new BoxShape3D { Size = new Vector3(count * 0.44f + 0.2f, 1.0f, 1.75f) }
		});
		root.AddChild(body);
		return root;
	}

	private static void Bicycle(MeshKit frame, MeshKit tyre, MeshKit basket, Rng rng)
	{
		const float wheelR = 0.33f;
		var rear = new Vector3(0f, wheelR, 0.52f);
		var front = new Vector3(0f, wheelR, -0.52f);

		// Wheels as thin tori approximated by a tube ring.
		foreach (var c in new[] { rear, front })
		{
			var pts = new List<Vector3>();
			var radii = new List<float>();
			const int seg = 16;
			for (var i = 0; i <= seg; i++)
			{
				var a = i / (float)seg * Mathf.Tau;
				pts.Add(c + new Vector3(0f, Mathf.Sin(a) * wheelR, Mathf.Cos(a) * wheelR));
				radii.Add(0.022f);
			}

			tyre.Tube(pts, radii, 5, capEnds: false);
			// A few spokes for silhouette.
			for (var i = 0; i < 6; i++)
			{
				var a = i / 6f * Mathf.Tau;
				frame.Cylinder(c, c + new Vector3(0f, Mathf.Sin(a) * wheelR * 0.94f, Mathf.Cos(a) * wheelR * 0.94f), 0.005f, 0.005f, 4);
			}
		}

		var bb = new Vector3(0f, 0.30f, 0.16f);
		var seatTop = new Vector3(0f, 0.86f, 0.30f);
		var headTop = new Vector3(0f, 0.92f, -0.34f);

		frame.Cylinder(rear, bb, 0.018f, 0.018f, 6);
		frame.Cylinder(bb, seatTop, 0.018f, 0.016f, 6);
		frame.Cylinder(seatTop, headTop, 0.016f, 0.016f, 6);
		frame.Cylinder(bb, headTop, 0.018f, 0.016f, 6);
		frame.Cylinder(rear, seatTop, 0.014f, 0.014f, 6);
		frame.Cylinder(headTop, front, 0.016f, 0.014f, 6);
		// Handlebars and saddle.
		frame.Cylinder(headTop + new Vector3(-0.22f, 0.04f, 0f), headTop + new Vector3(0.22f, 0.04f, 0f), 0.012f, 0.012f, 6);
		frame.Box(seatTop + new Vector3(0f, 0.04f, 0f), new Vector3(0.07f, 0.045f, 0.22f));
		// Kickstand.
		frame.Cylinder(bb + new Vector3(0f, -0.06f, 0.06f), bb + new Vector3(0.16f, -0.30f, 0.10f), 0.010f, 0.010f, 5);

		// Front basket — almost every bike here has one.
		if (rng.Chance(0.75f))
		{
			var c = headTop + new Vector3(0f, -0.06f, -0.20f);
			basket.Box(c, new Vector3(0.30f, 0.22f, 0.24f), new Vector2(6f, 6f), BoxFace.PosY);
			for (var i = 0; i < 4; i++)
			{
				var t = (i + 0.5f) / 4f;
				basket.Box(c + new Vector3(0f, 0.11f - t * 0.22f, 0f), new Vector3(0.31f, 0.012f, 0.25f));
			}
		}
	}

	public static Node3D CrateStack(Node3D parent, Vector3 position, float yawDegrees, ulong seed)
	{
		var rng = new Rng(seed);
		var root = new Node3D
		{
			Name = "Crates",
			Position = position,
			RotationDegrees = new Vector3(0f, yawDegrees, 0f)
		};
		parent.AddChild(root);

		var k = new MeshKit();
		var n = rng.RangeInt(2, 6);
		var y = 0f;
		for (var i = 0; i < n; i++)
		{
			var w = rng.Range(0.38f, 0.52f);
			var h = rng.Range(0.22f, 0.32f);
			var offset = new Vector3(rng.Jitter(0.06f), 0f, rng.Jitter(0.06f));
			var rot = Basis.Identity.Rotated(Vector3.Up, rng.Jitter(0.25f));
			k.BoxTransformed(new Transform3D(rot, offset + new Vector3(0f, y + h * 0.5f, 0f)),
				new Vector3(w, h, w * rng.Range(0.8f, 1.1f)), new Vector2(4f, 4f));
			y += h;
		}

		root.AddChild(new MeshInstance3D
		{
			Name = "Stack",
			Mesh = k.Build(),
			MaterialOverride = MaterialLibrary.PaintedMetal(rng.Pick(new[]
			{
				new Color(0.16f, 0.28f, 0.44f), new Color(0.52f, 0.20f, 0.16f), new Color(0.30f, 0.32f, 0.30f)
			}), 0.7f)
		});

		var body = new StaticBody3D { Name = "Collision", CollisionLayer = 1, CollisionMask = 0 };
		body.AddChild(new CollisionShape3D { Position = new Vector3(0f, y * 0.5f, 0f), Shape = new BoxShape3D { Size = new Vector3(0.6f, y, 0.6f) } });
		root.AddChild(body);
		return root;
	}

	public static Node3D AirConUnit(Node3D parent, Vector3 position, float yawDegrees)
	{
		var root = new Node3D
		{
			Name = "AirCon",
			Position = position,
			RotationDegrees = new Vector3(0f, yawDegrees, 0f)
		};
		parent.AddChild(root);

		var k = new MeshKit();
		k.Box(new Vector3(0f, 0f, -0.16f), new Vector3(0.80f, 0.56f, 0.30f), new Vector2(3f, 3f), BoxFace.PosZ);
		// Fan grille.
		k.Cylinder(new Vector3(-0.09f, 0f, -0.31f), new Vector3(-0.09f, 0f, -0.335f), 0.20f, 0.19f, 14);
		for (var i = 0; i < 5; i++)
		{
			var a = i / 5f * Mathf.Pi;
			k.BoxTransformed(
				new Transform3D(Basis.Identity.Rotated(Vector3.Forward, a), new Vector3(-0.09f, 0f, -0.336f)),
				new Vector3(0.38f, 0.012f, 0.008f));
		}

		// Wall brackets and the condensate hose.
		k.Box(new Vector3(0f, -0.32f, -0.16f), new Vector3(0.84f, 0.05f, 0.32f));
		k.Tube(new List<Vector3>
		{
			new(0.34f, -0.26f, -0.05f), new(0.40f, -0.5f, 0.02f), new(0.36f, -0.9f, 0.02f)
		}, new List<float> { 0.016f, 0.016f, 0.016f }, 5);

		root.AddChild(new MeshInstance3D
		{
			Name = "Unit",
			Mesh = k.Build(),
			MaterialOverride = MaterialLibrary.PaintedMetal(new Color(0.72f, 0.71f, 0.68f), 0.45f)
		});
		return root;
	}

	public static Node3D IceCabinet(Node3D parent, Vector3 position, float yawDegrees)
	{
		var root = new Node3D
		{
			Name = "IceCabinet",
			Position = position,
			RotationDegrees = new Vector3(0f, yawDegrees, 0f)
		};
		parent.AddChild(root);

		var k = new MeshKit();
		// Solid closed cabinet — no open top/bottom that reads as a hollow void.
		k.Box(new Vector3(0f, 0.44f, 0f), new Vector3(1.15f, 0.88f, 0.72f), new Vector2(2f, 2f), BoxFace.Bottom);
		k.Box(new Vector3(0f, 0.90f, 0f), new Vector3(1.18f, 0.06f, 0.75f), new Vector2(3f, 3f));

		var lid = new MeshKit();
		lid.Box(new Vector3(0f, 0.94f, 0f), new Vector3(1.05f, 0.04f, 0.64f), new Vector2(3f, 3f));

		root.AddChild(new MeshInstance3D { Name = "Body", Mesh = k.Build(), MaterialOverride = MaterialLibrary.PaintedMetal(new Color(0.85f, 0.86f, 0.86f), 0.4f) });
		root.AddChild(new MeshInstance3D
		{
			Name = "Lid",
			Mesh = lid.Build(),
			MaterialOverride = MaterialLibrary.Emissive(new Color(0.68f, 0.86f, 0.94f), new Color(0.55f, 0.85f, 1.0f), 1.2f)
		});

		var body = new StaticBody3D { Name = "Collision", CollisionLayer = 1, CollisionMask = 0 };
		body.AddChild(new CollisionShape3D { Position = new Vector3(0f, 0.45f, 0f), Shape = new BoxShape3D { Size = new Vector3(1.15f, 0.9f, 0.72f) } });
		root.AddChild(body);
		return root;
	}

	public static Node3D BusShelter(Node3D parent, Vector3 position, float yawDegrees, ulong seed)
	{
		var rng = new Rng(seed);
		var root = new Node3D
		{
			Name = "BusShelter",
			Position = position,
			RotationDegrees = new Vector3(0f, yawDegrees, 0f)
		};
		parent.AddChild(root);

		var frame = new MeshKit();
		var glass = new MeshKit();
		const float w = 3.4f;
		const float d = 1.3f;
		const float h = 2.45f;

		foreach (var sx in new[] { -1f, 1f })
		{
			foreach (var sz in new[] { -1f, 1f })
			{
				frame.Cylinder(new Vector3(sx * (w * 0.5f - 0.06f), 0f, sz * (d * 0.5f - 0.06f)),
					new Vector3(sx * (w * 0.5f - 0.06f), h, sz * (d * 0.5f - 0.06f)), 0.045f, 0.04f, 8);
			}
		}

		frame.Box(new Vector3(0f, h + 0.06f, 0f), new Vector3(w + 0.3f, 0.12f, d + 0.4f), new Vector2(2f, 2f));
		// Back and end panels.
		glass.QuadUnit(
			new Vector3(-w * 0.5f, 0.25f, d * 0.5f), new Vector3(w * 0.5f, 0.25f, d * 0.5f),
			new Vector3(w * 0.5f, h - 0.1f, d * 0.5f), new Vector3(-w * 0.5f, h - 0.1f, d * 0.5f));

		root.AddChild(new MeshInstance3D { Name = "Frame", Mesh = frame.Build(), MaterialOverride = MaterialLibrary.PaintedMetal(new Color(0.28f, 0.30f, 0.30f), 0.45f) });
		root.AddChild(new MeshInstance3D
		{
			Name = "Glass",
			Mesh = glass.Build(),
			MaterialOverride = MaterialLibrary.Glass(new Color(0.72f, 0.82f, 0.86f, 0.22f)),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		});

		Bench(root, new Vector3(0f, 0f, 0.30f), 180f);
		CanopyLight(root, new Vector3(0f, h - 0.02f, 0f));
		SignBoard(root, new Vector3(w * 0.5f + 0.22f, 1.6f, 0f), 90f, 0.55f, 1.4f,
			new Color(0.20f, 0.36f, 0.52f), rng.Range(0f, 100f), vertical: true, rows: 6, energy: 1.0f);
		return root;
	}

	public static Node3D Clock(Node3D parent, Vector3 position)
	{
		var root = new Node3D { Name = "Clock", Position = position };
		parent.AddChild(root);

		var k = new MeshKit();
		k.Cylinder(new Vector3(0f, 0f, 0.06f), new Vector3(0f, 0f, -0.02f), 0.34f, 0.33f, 20);

		var face = new MeshKit();
		face.Cylinder(new Vector3(0f, 0f, -0.02f), new Vector3(0f, 0f, -0.035f), 0.30f, 0.30f, 20);
		for (var i = 0; i < 12; i++)
		{
			var a = i / 12f * Mathf.Tau;
			var p = new Vector3(Mathf.Sin(a) * 0.25f, Mathf.Cos(a) * 0.25f, -0.04f);
			face.BoxTransformed(
				new Transform3D(Basis.Identity.Rotated(Vector3.Forward, -a), p),
				new Vector3(0.022f, 0.045f, 0.008f));
		}

		root.AddChild(new MeshInstance3D { Name = "Case", Mesh = k.Build(), MaterialOverride = MaterialLibrary.PaintedMetal(new Color(0.20f, 0.20f, 0.21f), 0.45f) });
		root.AddChild(new MeshInstance3D
		{
			Name = "Face",
			Mesh = face.Build(),
			MaterialOverride = MaterialLibrary.Emissive(new Color(0.94f, 0.93f, 0.90f), new Color(0.98f, 0.96f, 0.90f), 1.2f),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		});
		root.AddChild(new ClockHands { Name = "Hands" });
		return root;
	}

	// ------------------------------------------------------------------ shrine

	public static Node3D Torii(Node3D parent, Vector3 position, float width, float height)
	{
		var root = new Node3D { Name = "Torii", Position = position };
		parent.AddChild(root);

		var k = new MeshKit();
		var hw = width * 0.5f;
		// Slightly battered posts.
		foreach (var s in new[] { -1f, 1f })
		{
			k.Cylinder(new Vector3(s * hw, 0f, 0f), new Vector3(s * (hw - 0.09f), height, 0f), height * 0.055f, height * 0.045f, 12);
		}

		// Nuki (lower tie beam) and kasagi/shimaki (curved top lintel).
		k.Box(new Vector3(0f, height * 0.76f, 0f), new Vector3(width + 0.5f, height * 0.05f, height * 0.05f), new Vector2(2f, 2f));
		k.Box(new Vector3(0f, height * 0.86f, 0f), new Vector3(0.12f, height * 0.20f, 0.12f), new Vector2(3f, 3f));

		// Curved top: a shallow arc of segments.
		const int seg = 9;
		var span = width + 1.1f;
		for (var i = 0; i < seg; i++)
		{
			var t0 = i / (float)seg;
			var t1 = (i + 1) / (float)seg;
			var x0 = Mathf.Lerp(-span * 0.5f, span * 0.5f, t0);
			var x1 = Mathf.Lerp(-span * 0.5f, span * 0.5f, t1);
			var y0 = height + Mathf.Pow(Mathf.Abs(t0 - 0.5f) * 2f, 2f) * height * 0.075f;
			var y1 = height + Mathf.Pow(Mathf.Abs(t1 - 0.5f) * 2f, 2f) * height * 0.075f;
			k.Cylinder(new Vector3(x0, y0, 0f), new Vector3(x1, y1, 0f), height * 0.045f, height * 0.045f, 8);
			k.Box(new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f + height * 0.055f, 0f),
				new Vector3(span / seg + 0.02f, height * 0.035f, height * 0.13f), new Vector2(2f, 2f));
		}

		root.AddChild(new MeshInstance3D
		{
			Name = "Frame",
			Mesh = k.Build(),
			MaterialOverride = MaterialLibrary.Facade(MaterialLibrary.Wall.PaintedPanel,
				new Color(0.60f, 0.16f, 0.11f), new Color(0.44f, 0.11f, 0.08f), position.Z, position.Y)
		});

		var body = new StaticBody3D { Name = "Collision", CollisionLayer = 1, CollisionMask = 0 };
		foreach (var s in new[] { -1f, 1f })
		{
			body.AddChild(new CollisionShape3D
			{
				Position = new Vector3(s * hw, height * 0.5f, 0f),
				Shape = new CylinderShape3D { Radius = height * 0.06f, Height = height }
			});
		}

		root.AddChild(body);
		return root;
	}

	public static Node3D OfferingBox(Node3D parent, Vector3 position)
	{
		var root = new Node3D { Name = "OfferingBox", Position = position };
		parent.AddChild(root);

		var k = new MeshKit();
		k.Box(new Vector3(0f, 0.32f, 0f), new Vector3(1.5f, 0.64f, 0.66f), new Vector2(2f, 2f), BoxFace.Top | BoxFace.Bottom);
		// Slatted grille lid.
		for (var i = 0; i < 11; i++)
		{
			var x = Mathf.Lerp(-0.70f, 0.70f, i / 10f);
			k.Box(new Vector3(x, 0.66f, 0f), new Vector3(0.045f, 0.05f, 0.66f), new Vector2(4f, 4f));
		}

		k.Box(new Vector3(0f, 0.68f, 0.34f), new Vector3(1.54f, 0.07f, 0.07f), new Vector2(3f, 3f));
		k.Box(new Vector3(0f, 0.68f, -0.34f), new Vector3(1.54f, 0.07f, 0.07f), new Vector2(3f, 3f));

		var inspect = new InspectInteractable
		{
			Name = "Offering",
			Title = "Offering box",
			Description = "Worn cedar, a coin slot polished smooth by decades of hands. Two bows, two claps, one bow."
		};
		inspect.AddChild(new CollisionShape3D { Position = new Vector3(0f, 0.35f, 0f), Shape = new BoxShape3D { Size = new Vector3(1.55f, 0.72f, 0.7f) } });
		inspect.AddChild(new MeshInstance3D
		{
			Name = "Mesh",
			Mesh = k.Build(),
			MaterialOverride = MaterialLibrary.Wood(new Color(0.22f, 0.15f, 0.10f))
		});
		root.AddChild(inspect);
		return root;
	}

	/// <summary>注連縄 — the twisted rice-straw rope with paper streamers.</summary>
	public static Node3D Shimenawa(Node3D parent, Vector3 position, float width)
	{
		var root = new Node3D { Name = "Shimenawa", Position = position };
		parent.AddChild(root);

		var rope = new MeshKit();
		var pts = new List<Vector3>();
		var radii = new List<float>();
		const int seg = 14;
		for (var i = 0; i <= seg; i++)
		{
			var t = i / (float)seg;
			var x = Mathf.Lerp(-width * 0.5f, width * 0.5f, t);
			pts.Add(new Vector3(x, -Mathf.Sin(t * Mathf.Pi) * 0.14f, 0f));
			// Thick in the middle, tapering to the ends.
			radii.Add(Mathf.Lerp(0.045f, 0.14f, Mathf.Sin(t * Mathf.Pi)));
		}

		rope.Tube(pts, radii, 9);

		var paper = new MeshKit();
		for (var i = 1; i < 5; i++)
		{
			var t = i / 5f;
			var x = Mathf.Lerp(-width * 0.4f, width * 0.4f, t);
			var y = -Mathf.Sin(t * Mathf.Pi) * 0.14f - 0.10f;
			// Zigzag shide streamer.
			var w = 0.09f;
			var h = 0.30f;
			for (var s = 0; s < 3; s++)
			{
				var yy = y - s * h / 3f;
				var off = (s % 2 == 0 ? 1f : -1f) * w * 0.4f;
				paper.Quad(
					new Vector3(x - w * 0.5f + off, yy - h / 3f, 0.01f),
					new Vector3(x + w * 0.5f + off, yy - h / 3f, 0.01f),
					new Vector3(x + w * 0.5f + off, yy, 0.01f),
					new Vector3(x - w * 0.5f + off, yy, 0.01f));
			}
		}

		root.AddChild(new MeshInstance3D { Name = "Rope", Mesh = rope.Build(), MaterialOverride = MaterialLibrary.Solid(new Color(0.72f, 0.64f, 0.44f), 0.95f) });
		root.AddChild(new MeshInstance3D
		{
			Name = "Shide",
			Mesh = paper.Build(),
			MaterialOverride = MaterialLibrary.Solid(new Color(0.96f, 0.95f, 0.92f), 0.9f)
		});
		return root;
	}

	public static Node3D EmaRack(Node3D parent, Vector3 position, float yawDegrees, ulong seed)
	{
		var rng = new Rng(seed);
		var root = new Node3D
		{
			Name = "EmaRack",
			Position = position,
			RotationDegrees = new Vector3(0f, yawDegrees, 0f)
		};
		parent.AddChild(root);

		var frame = new MeshKit();
		frame.Box(new Vector3(-1.0f, 0.9f, 0f), new Vector3(0.09f, 1.8f, 0.09f));
		frame.Box(new Vector3(1.0f, 0.9f, 0f), new Vector3(0.09f, 1.8f, 0.09f));
		frame.Box(new Vector3(0f, 1.78f, 0f), new Vector3(2.2f, 0.09f, 0.14f));
		frame.ShedRoof(new Vector3(0f, 1.92f, -0.4f), 2.5f, 0.9f, 0.22f, Vector3.Back, 0.05f);

		var plaques = new MeshKit();
		for (var i = 0; i < 22; i++)
		{
			var x = rng.Range(-0.88f, 0.88f);
			var y = rng.Range(0.75f, 1.62f);
			var z = rng.Range(-0.03f, 0.03f);
			var rot = Basis.Identity.Rotated(Vector3.Forward, rng.Jitter(0.22f));
			plaques.SetColor(new Color(rng.Range(0.62f, 0.86f), rng.Range(0.48f, 0.66f), rng.Range(0.32f, 0.46f)));
			plaques.BoxTransformed(new Transform3D(rot, new Vector3(x, y, z)), new Vector3(0.14f, 0.10f, 0.012f), new Vector2(6f, 6f));
		}

		var plaqueMat = MaterialLibrary.Wood(Colors.White);
		plaqueMat.VertexColorUseAsAlbedo = true;

		root.AddChild(new MeshInstance3D { Name = "Frame", Mesh = frame.Build(), MaterialOverride = MaterialLibrary.Wood(new Color(0.26f, 0.18f, 0.12f)) });
		root.AddChild(new MeshInstance3D { Name = "Ema", Mesh = plaques.Build(), MaterialOverride = plaqueMat });

		var inspect = new InspectInteractable
		{
			Name = "EmaBoard",
			Position = new Vector3(0f, 1.2f, -0.1f),
			Title = "Ema plaques",
			Description = "Rows of little wooden tablets, each one someone's hope in careful handwriting. Exam results. A grandmother's health. Rain on Sunday, please."
		};
		inspect.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(2f, 1.4f, 0.3f) } });
		root.AddChild(inspect);
		return root;
	}

	public static Node3D Chozuya(Node3D parent, Vector3 position, float yawDegrees)
	{
		var root = new Node3D
		{
			Name = "Chozuya",
			Position = position,
			RotationDegrees = new Vector3(0f, yawDegrees, 0f)
		};
		parent.AddChild(root);

		var stone = new MeshKit();
		stone.Box(new Vector3(0f, 0.38f, 0f), new Vector3(1.35f, 0.76f, 0.95f), new Vector2(2f, 2f), BoxFace.Top);
		stone.Box(new Vector3(0f, 0.74f, -0.45f), new Vector3(1.35f, 0.10f, 0.06f), new Vector2(3f, 3f));
		stone.Box(new Vector3(0f, 0.74f, 0.45f), new Vector3(1.35f, 0.10f, 0.06f), new Vector2(3f, 3f));
		stone.Box(new Vector3(-0.65f, 0.74f, 0f), new Vector3(0.06f, 0.10f, 0.95f), new Vector2(3f, 3f));
		stone.Box(new Vector3(0.65f, 0.74f, 0f), new Vector3(0.06f, 0.10f, 0.95f), new Vector2(3f, 3f));

		var water = new MeshKit();
		water.Quad(
			new Vector3(-0.62f, 0.66f, -0.42f), new Vector3(0.62f, 0.66f, -0.42f),
			new Vector3(0.62f, 0.66f, 0.42f), new Vector3(-0.62f, 0.66f, 0.42f));

		var bamboo = new MeshKit();
		bamboo.Cylinder(new Vector3(-0.5f, 0.76f, 0.3f), new Vector3(-0.5f, 1.35f, 0.3f), 0.035f, 0.033f, 8);
		bamboo.Cylinder(new Vector3(-0.5f, 1.33f, 0.3f), new Vector3(-0.1f, 1.30f, 0.1f), 0.030f, 0.028f, 8);
		// Ladles resting across the basin.
		for (var i = 0; i < 3; i++)
		{
			var x = -0.35f + i * 0.35f;
			bamboo.Cylinder(new Vector3(x, 0.80f, -0.42f), new Vector3(x, 0.80f, 0.42f), 0.011f, 0.011f, 6);
			bamboo.Cylinder(new Vector3(x, 0.80f, 0.30f), new Vector3(x, 0.75f, 0.30f), 0.055f, 0.05f, 10);
		}

		var waterMat = MaterialLibrary.CanalWater();
		waterMat.SetShaderParameter("ripple_scale", 26f);
		waterMat.SetShaderParameter("ripple_strength", 0.08f);
		waterMat.SetShaderParameter("petal_amount", 0.6f);
		waterMat.SetShaderParameter("flow_speed", 0.05f);

		root.AddChild(new MeshInstance3D
		{
			Name = "Basin",
			Mesh = stone.Build(),
			MaterialOverride = MaterialLibrary.Facade(MaterialLibrary.Wall.Concrete,
				new Color(0.44f, 0.45f, 0.42f), new Color(0.35f, 0.38f, 0.33f), position.X, position.Y)
		});
		root.AddChild(new MeshInstance3D { Name = "Water", Mesh = water.Build(), MaterialOverride = waterMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
		root.AddChild(new MeshInstance3D { Name = "Bamboo", Mesh = bamboo.Build(), MaterialOverride = MaterialLibrary.Solid(new Color(0.62f, 0.60f, 0.36f), 0.7f) });

		var body = new StaticBody3D { Name = "Collision", CollisionLayer = 1, CollisionMask = 0 };
		body.AddChild(new CollisionShape3D { Position = new Vector3(0f, 0.4f, 0f), Shape = new BoxShape3D { Size = new Vector3(1.4f, 0.8f, 1.0f) } });
		root.AddChild(body);
		return root;
	}

	// ----------------------------------------------------------------- helpers

	private static void AddMesh(Node3D parent, MeshKit kit, Material material, string name)
	{
		var mesh = kit.Build();
		if (mesh.GetSurfaceCount() == 0)
		{
			return;
		}

		parent.AddChild(new MeshInstance3D { Name = name, Mesh = mesh, MaterialOverride = material });
	}

	/// <summary>Convenience wrapper: a capsule-ish static collider for posts.</summary>
	private sealed class CollisionShape3DHolder
	{
		public readonly StaticBody3D Body;

		public CollisionShape3DHolder(float radius, float height)
		{
			Body = new StaticBody3D { Name = "Collision", CollisionLayer = 1, CollisionMask = 0 };
			Body.AddChild(new CollisionShape3D
			{
				Position = new Vector3(0f, height * 0.5f, 0f),
				Shape = new CylinderShape3D { Radius = radius, Height = height }
			});
		}
	}
}

/// <summary>Drives the station clock hands from the in-game time of day.</summary>
public partial class ClockHands : Node3D
{
	private MeshInstance3D _hour = null!;
	private MeshInstance3D _minute = null!;

	public override void _Ready()
	{
		var hourKit = new MeshKit();
		hourKit.Box(new Vector3(0f, 0.075f, -0.05f), new Vector3(0.026f, 0.16f, 0.010f));
		var minKit = new MeshKit();
		minKit.Box(new Vector3(0f, 0.11f, -0.055f), new Vector3(0.018f, 0.235f, 0.010f));

		var mat = MaterialLibrary.Solid(new Color(0.10f, 0.10f, 0.11f), 0.6f);
		_hour = new MeshInstance3D { Name = "Hour", Mesh = hourKit.Build(), MaterialOverride = mat };
		_minute = new MeshInstance3D { Name = "Minute", Mesh = minKit.Build(), MaterialOverride = mat };
		AddChild(_hour);
		AddChild(_minute);
	}

	public override void _Process(double delta)
	{
		var hour = TimeOfDay.Instance?.Hour ?? 12f;
		_hour.RotationDegrees = new Vector3(0f, 0f, -(hour % 12f) / 12f * 360f);
		_minute.RotationDegrees = new Vector3(0f, 0f, -(hour % 1f) * 360f);
	}
}
