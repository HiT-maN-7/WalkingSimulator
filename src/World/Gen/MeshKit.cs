using System;
using System.Collections.Generic;
using Godot;

namespace SmolProject.World.Gen;

/// <summary>
/// Triangle accumulator on top of SurfaceTool. Everything in town is generated,
/// so this is the single place that knows how to emit a quad with sane UVs,
/// normals, tangents and vertex colours.
///
/// UVs are emitted in metres by default (u,v = surface-space metres) so the
/// world-space procedural shaders line up across separately built meshes.
/// </summary>
public sealed class MeshKit
{
	private readonly SurfaceTool _st = new();
	private bool _open;
	private Color _color = Colors.White;

	public MeshKit()
	{
		Begin();
	}

	private void Begin()
	{
		_st.Begin(Mesh.PrimitiveType.Triangles);
		_open = true;
	}

	public MeshKit SetColor(Color c)
	{
		_color = c;
		return this;
	}

	/// <summary>Emit one triangle with an explicit normal.</summary>
	public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc, Vector3? normal = null)
	{
		var n = normal ?? (b - a).Cross(c - a).Normalized();
		if (!n.IsFinite() || n.LengthSquared() < 1e-8f)
		{
			return;
		}

		Vertex(a, n, ua);
		Vertex(b, n, ub);
		Vertex(c, n, uc);
	}

	private void Vertex(Vector3 p, Vector3 n, Vector2 uv)
	{
		_st.SetColor(_color);
		_st.SetNormal(n);
		_st.SetUV(uv);
		_st.AddVertex(p);
		_vertexCount++;
	}

	private int _vertexCount;

	/// <summary>True until at least one triangle has been emitted.</summary>
	public bool IsEmpty => _vertexCount == 0;

	/// <summary>
	/// Quad a→b→c→d (counter-clockwise when seen from the front face).
	/// UVs are derived from edge lengths in metres unless overridden.
	/// </summary>
	public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2? uvScale = null, Vector2 uvOffset = default, bool explicitUv = false, Vector2 uvA = default, Vector2 uvB = default, Vector2 uvC = default, Vector2 uvD = default)
	{
		var n = (b - a).Cross(d - a);
		if (n.LengthSquared() < 1e-10f)
		{
			n = (b - a).Cross(c - a);
		}

		n = n.Normalized();
		if (!n.IsFinite())
		{
			return;
		}

		Vector2 ta, tb, tc, td;
		if (explicitUv)
		{
			ta = uvA;
			tb = uvB;
			tc = uvC;
			td = uvD;
		}
		else
		{
			var s = uvScale ?? Vector2.One;
			var w = a.DistanceTo(b);
			var h = a.DistanceTo(d);
			ta = uvOffset;
			tb = uvOffset + new Vector2(w * s.X, 0f);
			tc = uvOffset + new Vector2(w * s.X, h * s.Y);
			td = uvOffset + new Vector2(0f, h * s.Y);
		}

		Tri(a, b, c, ta, tb, tc, n);
		Tri(a, c, d, ta, tc, td, n);
	}

	/// <summary>Quad with 0..1 UVs — used for panes, signs, banners.</summary>
	public void QuadUnit(Vector3 a, Vector3 b, Vector3 c, Vector3 d, bool flipV = false)
	{
		var v0 = flipV ? 1f : 0f;
		var v1 = flipV ? 0f : 1f;
		Quad(a, b, c, d, explicitUv: true,
			uvA: new Vector2(0f, v0), uvB: new Vector2(1f, v0),
			uvC: new Vector2(1f, v1), uvD: new Vector2(0f, v1));
	}

	/// <summary>Axis-aligned box. <paramref name="skipFaces"/> hides hidden faces.</summary>
	public void Box(Vector3 center, Vector3 size, Vector2? uvScale = null, BoxFace skipFaces = BoxFace.None)
	{
		var h = size * 0.5f;
		var p000 = center + new Vector3(-h.X, -h.Y, -h.Z);
		var p100 = center + new Vector3(h.X, -h.Y, -h.Z);
		var p110 = center + new Vector3(h.X, h.Y, -h.Z);
		var p010 = center + new Vector3(-h.X, h.Y, -h.Z);
		var p001 = center + new Vector3(-h.X, -h.Y, h.Z);
		var p101 = center + new Vector3(h.X, -h.Y, h.Z);
		var p111 = center + new Vector3(h.X, h.Y, h.Z);
		var p011 = center + new Vector3(-h.X, h.Y, h.Z);

		if (!skipFaces.HasFlag(BoxFace.PosZ)) Quad(p001, p101, p111, p011, uvScale);
		if (!skipFaces.HasFlag(BoxFace.NegZ)) Quad(p100, p000, p010, p110, uvScale);
		if (!skipFaces.HasFlag(BoxFace.PosX)) Quad(p101, p100, p110, p111, uvScale);
		if (!skipFaces.HasFlag(BoxFace.NegX)) Quad(p000, p001, p011, p010, uvScale);
		if (!skipFaces.HasFlag(BoxFace.PosY)) Quad(p011, p111, p110, p010, uvScale);
		if (!skipFaces.HasFlag(BoxFace.NegY)) Quad(p000, p100, p101, p001, uvScale);
	}

	/// <summary>Box with an arbitrary basis (for tilted eaves, leaning poles, …).</summary>
	public void BoxTransformed(Transform3D xf, Vector3 size, Vector2? uvScale = null, BoxFace skipFaces = BoxFace.None)
	{
		var sub = new MeshKit();
		sub.SetColor(_color);
		sub.Box(Vector3.Zero, size, uvScale, skipFaces);
		Append(sub, xf);
	}

	/// <summary>Tapered cylinder / cone / capped tube.</summary>
	public void Cylinder(Vector3 from, Vector3 to, float radiusFrom, float radiusTo, int segments = 12, bool capStart = true, bool capEnd = true, float uvTwist = 0f)
	{
		var axis = to - from;
		var len = axis.Length();
		if (len < 1e-5f)
		{
			return;
		}

		axis /= len;
		var (u, v) = Basis3(axis);
		var circumference = Mathf.Tau * Mathf.Max(radiusFrom, radiusTo);

		for (var i = 0; i < segments; i++)
		{
			var a0 = i / (float)segments * Mathf.Tau;
			var a1 = (i + 1) / (float)segments * Mathf.Tau;
			var d0 = u * Mathf.Cos(a0) + v * Mathf.Sin(a0);
			var d1 = u * Mathf.Cos(a1) + v * Mathf.Sin(a1);

			var b0 = from + d0 * radiusFrom;
			var b1 = from + d1 * radiusFrom;
			var t0 = to + d0 * radiusTo;
			var t1 = to + d1 * radiusTo;

			var uv0 = new Vector2(a0 / Mathf.Tau * circumference + uvTwist, 0f);
			var uv1 = new Vector2(a1 / Mathf.Tau * circumference + uvTwist, 0f);
			var n0 = d0;
			var n1 = d1;

			Vertex(b0, n0, uv0);
			Vertex(b1, n1, uv1);
			Vertex(t1, n1, uv1 + new Vector2(0f, len));
			Vertex(b0, n0, uv0);
			Vertex(t1, n1, uv1 + new Vector2(0f, len));
			Vertex(t0, n0, uv0 + new Vector2(0f, len));
		}

		if (capStart && radiusFrom > 1e-4f)
		{
			Disc(from, -axis, u, v, radiusFrom, segments);
		}

		if (capEnd && radiusTo > 1e-4f)
		{
			Disc(to, axis, u, v, radiusTo, segments);
		}
	}

	private void Disc(Vector3 center, Vector3 normal, Vector3 u, Vector3 v, float radius, int segments)
	{
		var flip = normal.Dot(u.Cross(v)) < 0f;
		for (var i = 0; i < segments; i++)
		{
			var a0 = i / (float)segments * Mathf.Tau;
			var a1 = (i + 1) / (float)segments * Mathf.Tau;
			var p0 = center + (u * Mathf.Cos(a0) + v * Mathf.Sin(a0)) * radius;
			var p1 = center + (u * Mathf.Cos(a1) + v * Mathf.Sin(a1)) * radius;
			var uv0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * radius;
			var uv1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * radius;
			if (flip)
			{
				Vertex(center, normal, Vector2.Zero);
				Vertex(p1, normal, uv1);
				Vertex(p0, normal, uv0);
			}
			else
			{
				Vertex(center, normal, Vector2.Zero);
				Vertex(p0, normal, uv0);
				Vertex(p1, normal, uv1);
			}
		}
	}

	/// <summary>
	/// Swept tube through a polyline with per-point radii. Used for branches,
	/// overhead cables, handrails, drainpipes and hoses.
	/// </summary>
	public void Tube(IReadOnlyList<Vector3> points, IReadOnlyList<float> radii, int segments = 8, bool capEnds = true)
	{
		if (points.Count < 2)
		{
			return;
		}

		// Parallel-transport a frame along the curve so the tube never pinches.
		var tangents = new Vector3[points.Count];
		for (var i = 0; i < points.Count; i++)
		{
			var prev = points[Mathf.Max(i - 1, 0)];
			var next = points[Mathf.Min(i + 1, points.Count - 1)];
			var t = (next - prev);
			if (t.LengthSquared() < 1e-10f)
			{
				t = Vector3.Up;
			}

			tangents[i] = t.Normalized();
		}

		var (u0, _) = Basis3(tangents[0]);
		var refUp = u0;
		var frames = new (Vector3 u, Vector3 v)[points.Count];
		for (var i = 0; i < points.Count; i++)
		{
			var t = tangents[i];
			var u = (refUp - t * refUp.Dot(t));
			if (u.LengthSquared() < 1e-8f)
			{
				(u, _) = Basis3(t);
			}

			u = u.Normalized();
			var v = t.Cross(u).Normalized();
			frames[i] = (u, v);
			refUp = u;
		}

		var vLen = 0f;
		for (var i = 0; i < points.Count - 1; i++)
		{
			var lenSeg = points[i].DistanceTo(points[i + 1]);
			var r0 = radii[Mathf.Min(i, radii.Count - 1)];
			var r1 = radii[Mathf.Min(i + 1, radii.Count - 1)];
			var (ua, va) = frames[i];
			var (ub, vb) = frames[i + 1];
			var circ = Mathf.Tau * Mathf.Max(r0, r1);

			for (var s = 0; s < segments; s++)
			{
				var a0 = s / (float)segments * Mathf.Tau;
				var a1 = (s + 1) / (float)segments * Mathf.Tau;
				var da0 = ua * Mathf.Cos(a0) + va * Mathf.Sin(a0);
				var da1 = ua * Mathf.Cos(a1) + va * Mathf.Sin(a1);
				var db0 = ub * Mathf.Cos(a0) + vb * Mathf.Sin(a0);
				var db1 = ub * Mathf.Cos(a1) + vb * Mathf.Sin(a1);

				var p00 = points[i] + da0 * r0;
				var p01 = points[i] + da1 * r0;
				var p10 = points[i + 1] + db0 * r1;
				var p11 = points[i + 1] + db1 * r1;

				var uv00 = new Vector2(a0 / Mathf.Tau * circ, vLen);
				var uv01 = new Vector2(a1 / Mathf.Tau * circ, vLen);
				var uv10 = new Vector2(a0 / Mathf.Tau * circ, vLen + lenSeg);
				var uv11 = new Vector2(a1 / Mathf.Tau * circ, vLen + lenSeg);

				Vertex(p00, da0, uv00);
				Vertex(p01, da1, uv01);
				Vertex(p11, db1, uv11);
				Vertex(p00, da0, uv00);
				Vertex(p11, db1, uv11);
				Vertex(p10, db0, uv10);
			}

			vLen += lenSeg;
		}

		if (capEnds)
		{
			var (uS, vS) = frames[0];
			Disc(points[0], -tangents[0], uS, vS, radii[0], segments);
			var last = points.Count - 1;
			var (uE, vE) = frames[last];
			Disc(points[last], tangents[last], uE, vE, radii[Mathf.Min(last, radii.Count - 1)], segments);
		}
	}

	/// <summary>UV-sphere. Used for heads, hands, joints, fruit, lantern bodies.</summary>
	public void Sphere(Vector3 center, float radius, int segments = 14, int rings = 9)
	{
		Ellipsoid(center, Vector3.One * radius, segments, rings);
	}

	/// <summary>
	/// Ellipsoid with an optional orientation basis. Normals are computed from the
	/// implicit surface so squashed spheres still shade correctly.
	/// </summary>
	public void Ellipsoid(Vector3 center, Vector3 radii, int segments = 14, int rings = 9, Basis? orientation = null)
	{
		if (radii.X < 1e-5f || radii.Y < 1e-5f || radii.Z < 1e-5f)
		{
			return;
		}

		var b = orientation ?? Basis.Identity;
		var circ = Mathf.Tau * Mathf.Max(radii.X, radii.Z);

		Vector3 P(float u, float v)
		{
			var phi = v * Mathf.Pi;          // 0 = north pole
			var theta = u * Mathf.Tau;
			var sp = Mathf.Sin(phi);
			return new Vector3(sp * Mathf.Cos(theta) * radii.X, Mathf.Cos(phi) * radii.Y, sp * Mathf.Sin(theta) * radii.Z);
		}

		Vector3 N(Vector3 local)
		{
			var n = new Vector3(local.X / (radii.X * radii.X), local.Y / (radii.Y * radii.Y), local.Z / (radii.Z * radii.Z));
			return n.LengthSquared() < 1e-10f ? Vector3.Up : (b * n).Normalized();
		}

		for (var j = 0; j < rings; j++)
		{
			var v0 = j / (float)rings;
			var v1 = (j + 1) / (float)rings;
			for (var i = 0; i < segments; i++)
			{
				var u0 = i / (float)segments;
				var u1 = (i + 1) / (float)segments;

				var l00 = P(u0, v0);
				var l10 = P(u1, v0);
				var l11 = P(u1, v1);
				var l01 = P(u0, v1);

				var p00 = center + b * l00;
				var p10 = center + b * l10;
				var p11 = center + b * l11;
				var p01 = center + b * l01;

				var t00 = new Vector2(u0 * circ, v0 * radii.Y * Mathf.Pi);
				var t10 = new Vector2(u1 * circ, v0 * radii.Y * Mathf.Pi);
				var t11 = new Vector2(u1 * circ, v1 * radii.Y * Mathf.Pi);
				var t01 = new Vector2(u0 * circ, v1 * radii.Y * Mathf.Pi);

				if (j > 0)
				{
					Vertex(p00, N(l00), t00);
					Vertex(p01, N(l01), t01);
					Vertex(p11, N(l11), t11);
				}

				if (j < rings - 1)
				{
					Vertex(p00, N(l00), t00);
					Vertex(p11, N(l11), t11);
					Vertex(p10, N(l10), t10);
				}
			}
		}
	}

	/// <summary>
	/// Tapered limb: a cone frustum with a ball at each end. Cheap, but it reads as
	/// an arm or a leg rather than a stick because the joints are round.
	/// </summary>
	public void Limb(Vector3 from, Vector3 to, float radiusFrom, float radiusTo, int segments = 9, bool ballStart = true, bool ballEnd = true)
	{
		Cylinder(from, to, radiusFrom, radiusTo, segments, capStart: !ballStart, capEnd: !ballEnd);
		if (ballStart)
		{
			Sphere(from, radiusFrom, segments, Mathf.Max(4, segments / 2));
		}

		if (ballEnd)
		{
			Sphere(to, radiusTo, segments, Mathf.Max(4, segments / 2));
		}
	}

	/// <summary>
	/// Sweep an ellipse of varying radii up a polyline. Torsos, hips, sleeves and
	/// skirts are all this shape; a plain tube makes them read as pipes.
	/// </summary>
	public void LoftEllipse(IReadOnlyList<Vector3> points, IReadOnlyList<Vector2> radii, int segments = 12, bool capEnds = true)
	{
		if (points.Count < 2)
		{
			return;
		}

		Vector3 Ring(int i, float a)
		{
			var r = radii[Mathf.Min(i, radii.Count - 1)];
			return points[i] + new Vector3(Mathf.Cos(a) * r.X, 0f, Mathf.Sin(a) * r.Y);
		}

		var vLen = 0f;
		for (var i = 0; i < points.Count - 1; i++)
		{
			var segLen = points[i].DistanceTo(points[i + 1]);
			var r0 = radii[Mathf.Min(i, radii.Count - 1)];
			var circ = Mathf.Tau * Mathf.Max(r0.X, r0.Y);

			for (var s = 0; s < segments; s++)
			{
				var a0 = s / (float)segments * Mathf.Tau;
				var a1 = (s + 1) / (float)segments * Mathf.Tau;

				var p00 = Ring(i, a0);
				var p01 = Ring(i, a1);
				var p10 = Ring(i + 1, a0);
				var p11 = Ring(i + 1, a1);

				var n0 = new Vector3(Mathf.Cos(a0), (points[i].Y - points[i + 1].Y) * 0.25f, Mathf.Sin(a0)).Normalized();
				var n1 = new Vector3(Mathf.Cos(a1), (points[i].Y - points[i + 1].Y) * 0.25f, Mathf.Sin(a1)).Normalized();

				var uv00 = new Vector2(a0 / Mathf.Tau * circ, vLen);
				var uv01 = new Vector2(a1 / Mathf.Tau * circ, vLen);
				var uv10 = new Vector2(a0 / Mathf.Tau * circ, vLen + segLen);
				var uv11 = new Vector2(a1 / Mathf.Tau * circ, vLen + segLen);

				Vertex(p00, n0, uv00);
				Vertex(p01, n1, uv01);
				Vertex(p11, n1, uv11);
				Vertex(p00, n0, uv00);
				Vertex(p11, n1, uv11);
				Vertex(p10, n0, uv10);
			}

			vLen += segLen;
		}

		if (!capEnds)
		{
			return;
		}

		var last = points.Count - 1;
		EllipseFan(points[0], radii[0], segments, Vector3.Down);
		EllipseFan(points[last], radii[Mathf.Min(last, radii.Count - 1)], segments, Vector3.Up);
	}

	/// <summary>Flat elliptical cap, wound to face <paramref name="normal"/>.</summary>
	private void EllipseFan(Vector3 center, Vector2 radius, int segments, Vector3 normal)
	{
		for (var s = 0; s < segments; s++)
		{
			var a0 = s / (float)segments * Mathf.Tau;
			var a1 = (s + 1) / (float)segments * Mathf.Tau;
			var p0 = center + new Vector3(Mathf.Cos(a0) * radius.X, 0f, Mathf.Sin(a0) * radius.Y);
			var p1 = center + new Vector3(Mathf.Cos(a1) * radius.X, 0f, Mathf.Sin(a1) * radius.Y);
			var uv0 = new Vector2(Mathf.Cos(a0) * radius.X, Mathf.Sin(a0) * radius.Y);
			var uv1 = new Vector2(Mathf.Cos(a1) * radius.X, Mathf.Sin(a1) * radius.Y);
			if (normal.Y > 0f)
			{
				Vertex(center, normal, Vector2.Zero);
				Vertex(p0, normal, uv0);
				Vertex(p1, normal, uv1);
			}
			else
			{
				Vertex(center, normal, Vector2.Zero);
				Vertex(p1, normal, uv1);
				Vertex(p0, normal, uv0);
			}
		}
	}

	/// <summary>
	/// Japanese temple roof (反り): a gable whose slopes are concave and whose eaves
	/// flare upward at the corners. This single shape is most of what separates a
	/// shrine from a shed.
	/// </summary>
	public void SoriRoof(Vector3 center, Vector2 footprint, float rise, float overhang, float thickness,
		float sori = 0.55f, float cornerLift = 0.34f, bool alongX = true, int steps = 7, int spans = 8)
	{
		var hRidge = (alongX ? footprint.X : footprint.Y) * 0.5f + overhang;
		var hSlope = (alongX ? footprint.Y : footprint.X) * 0.5f + overhang;

		// t: 0 at the ridge, 1 at the eave. Concave profile plus an upturned tip.
		float Height(float t, float u)
		{
			var fall = Mathf.Pow(1f - t, 1f + sori * 1.6f);
			var tip = Mathf.Pow(Mathf.Max(0f, t - 0.70f) / 0.30f, 2f) * rise * 0.16f * sori;
			var corner = Mathf.Pow(Mathf.Abs(u), 3.2f) * cornerLift * t * t;
			return rise * fall + tip + corner;
		}

		Vector3 At(float u, float t, float side, float drop)
		{
			var along = u * hRidge;
			var across = side * t * hSlope;
			var y = center.Y + Height(t, u) - drop;
			return alongX
				? new Vector3(center.X + along, y, center.Z + across)
				: new Vector3(center.X + across, y, center.Z + along);
		}

		foreach (var side in new[] { -1f, 1f })
		{
			for (var i = 0; i < spans; i++)
			{
				var u0 = -1f + 2f * i / spans;
				var u1 = -1f + 2f * (i + 1) / spans;
				for (var j = 0; j < steps; j++)
				{
					var t0 = j / (float)steps;
					var t1 = (j + 1) / (float)steps;

					var a = At(u0, t0, side, 0f);
					var b = At(u1, t0, side, 0f);
					var c = At(u1, t1, side, 0f);
					var d = At(u0, t1, side, 0f);

					// Slope faces outward; flip winding on the far side.
					if ((side > 0f) == alongX)
					{
						Quad(a, b, c, d, new Vector2(1f, 1f));
					}
					else
					{
						Quad(b, a, d, c, new Vector2(1f, 1f));
					}

					// Underside, so the roof has thickness when seen from the street.
					var a2 = At(u0, t0, side, thickness);
					var b2 = At(u1, t0, side, thickness);
					var c2 = At(u1, t1, side, thickness);
					var d2 = At(u0, t1, side, thickness);
					if ((side > 0f) == alongX)
					{
						Quad(d2, c2, b2, a2, new Vector2(1f, 1f));
					}
					else
					{
						Quad(c2, d2, a2, b2, new Vector2(1f, 1f));
					}
				}

				// Eave fascia strip.
				var e0 = At(u0, 1f, side, 0f);
				var e1 = At(u1, 1f, side, 0f);
				var e0b = At(u0, 1f, side, thickness);
				var e1b = At(u1, 1f, side, thickness);
				if ((side > 0f) == alongX)
				{
					Quad(e0, e1, e1b, e0b, new Vector2(2f, 2f));
				}
				else
				{
					Quad(e1, e0, e0b, e1b, new Vector2(2f, 2f));
				}
			}
		}

		// Gable ends: close the triangle between the two slopes at each end.
		foreach (var u in new[] { -1f, 1f })
		{
			for (var j = 0; j < steps; j++)
			{
				var t0 = j / (float)steps;
				var t1 = (j + 1) / (float)steps;
				var p0 = At(u, t0, -1f, 0f);
				var p1 = At(u, t1, -1f, 0f);
				var q0 = At(u, t0, 1f, 0f);
				var q1 = At(u, t1, 1f, 0f);
				var p0b = At(u, t0, -1f, thickness);
				var p1b = At(u, t1, -1f, thickness);
				var q0b = At(u, t0, 1f, thickness);
				var q1b = At(u, t1, 1f, thickness);

				if (u > 0f)
				{
					Quad(p0, p1, p1b, p0b, new Vector2(2f, 2f));
					Quad(q1, q0, q0b, q1b, new Vector2(2f, 2f));
				}
				else
				{
					Quad(p1, p0, p0b, p1b, new Vector2(2f, 2f));
					Quad(q0, q1, q1b, q0b, new Vector2(2f, 2f));
				}
			}
		}
	}

	/// <summary>
	/// Low pent roof skirting a building (庇). Four curved slopes falling away from a
	/// flat top ring — the lower tier of an irimoya silhouette.
	/// </summary>
	public void SkirtRoof(Vector3 center, Vector2 footprint, float projection, float fall, float thickness,
		float lift = 0.22f, int steps = 5, int spans = 6)
	{
		var hx = footprint.X * 0.5f;
		var hz = footprint.Y * 0.5f;

		// Each side is a strip sloping outward and down, with the tip curling up.
		void Side(Vector3 outward)
		{
			var alongDir = new Vector3(outward.Z, 0f, -outward.X);
			var halfAlong = Mathf.Abs(outward.X) > 0.5f ? hz : hx;
			var start = Mathf.Abs(outward.X) > 0.5f ? hx : hz;

			for (var i = 0; i < spans; i++)
			{
				var u0 = -1f + 2f * i / spans;
				var u1 = -1f + 2f * (i + 1) / spans;
				for (var j = 0; j < steps; j++)
				{
					var t0 = j / (float)steps;
					var t1 = (j + 1) / (float)steps;

					Vector3 P(float u, float t, float drop)
					{
						var y = center.Y - fall * Mathf.Pow(t, 1.55f)
							+ Mathf.Pow(Mathf.Max(0f, t - 0.65f) / 0.35f, 2f) * fall * 0.30f
							+ Mathf.Pow(Mathf.Abs(u), 3f) * lift * t * t - drop;
						return center + outward * (start + projection * t) + alongDir * (u * (halfAlong + projection * t * 0.9f))
							+ new Vector3(0f, y - center.Y, 0f);
					}

					Quad(P(u0, t0, 0f), P(u1, t0, 0f), P(u1, t1, 0f), P(u0, t1, 0f), new Vector2(1f, 1f));
					Quad(P(u0, t1, thickness), P(u1, t1, thickness), P(u1, t0, thickness), P(u0, t0, thickness), new Vector2(1f, 1f));
				}

				Vector3 E(float u, float drop) => center + outward * (start + projection)
					+ alongDir * (u * (halfAlong + projection * 0.9f))
					+ new Vector3(0f, -fall + fall * 0.30f + Mathf.Pow(Mathf.Abs(u), 3f) * lift - drop, 0f);

				Quad(E(u0, 0f), E(u1, 0f), E(u1, thickness), E(u0, thickness), new Vector2(2f, 2f));
			}
		}

		Side(Vector3.Forward);
		Side(Vector3.Back);
		Side(Vector3.Left);
		Side(Vector3.Right);
	}

	/// <summary>A catenary between two points — overhead cables, festoon lights.</summary>
	public void Catenary(Vector3 a, Vector3 b, float sag, float radius, int spans = 12, int segments = 5)
	{
		var pts = new List<Vector3>(spans + 1);
		var radii = new List<float>(spans + 1);
		for (var i = 0; i <= spans; i++)
		{
			var t = i / (float)spans;
			var p = a.Lerp(b, t);
			// Parabolic approximation of a catenary; visually indistinguishable here.
			p.Y -= sag * 4f * t * (1f - t);
			pts.Add(p);
			radii.Add(radius);
		}

		Tube(pts, radii, segments, capEnds: false);
	}

	/// <summary>Gabled roof volume with overhanging eaves. Returns the ridge height.</summary>
	public void GableRoof(Vector3 center, Vector2 footprint, float rise, float overhang, float thickness, bool alongX = true)
	{
		var hx = footprint.X * 0.5f + overhang;
		var hz = footprint.Y * 0.5f + overhang;
		var y0 = center.Y;
		var y1 = center.Y + rise;

		if (alongX)
		{
			var ridgeA = new Vector3(center.X - hx, y1, center.Z);
			var ridgeB = new Vector3(center.X + hx, y1, center.Z);
			var eaveA0 = new Vector3(center.X - hx, y0, center.Z - hz);
			var eaveB0 = new Vector3(center.X + hx, y0, center.Z - hz);
			var eaveA1 = new Vector3(center.X - hx, y0, center.Z + hz);
			var eaveB1 = new Vector3(center.X + hx, y0, center.Z + hz);

			Quad(eaveA1, eaveB1, ridgeB, ridgeA);            // front slope
			Quad(eaveB0, eaveA0, ridgeA, ridgeB);            // back slope
			// Underside + gable ends give the roof thickness from the street.
			var d = new Vector3(0f, -thickness, 0f);
			Quad(eaveB1 + d, eaveA1 + d, ridgeA + d, ridgeB + d);
			Quad(eaveA0 + d, eaveB0 + d, ridgeB + d, ridgeA + d);
			Quad(eaveA1, eaveA1 + d, eaveB1 + d, eaveB1);
			Quad(eaveB0, eaveB0 + d, eaveA0 + d, eaveA0);
			Tri(ridgeA, eaveA0, eaveA1, Vector2.Zero, new Vector2(hz * 2f, 0f), new Vector2(0f, rise));
			Tri(ridgeB, eaveB1, eaveB0, Vector2.Zero, new Vector2(hz * 2f, 0f), new Vector2(0f, rise));
		}
		else
		{
			var ridgeA = new Vector3(center.X, y1, center.Z - hz);
			var ridgeB = new Vector3(center.X, y1, center.Z + hz);
			var eaveA0 = new Vector3(center.X - hx, y0, center.Z - hz);
			var eaveA1 = new Vector3(center.X - hx, y0, center.Z + hz);
			var eaveB0 = new Vector3(center.X + hx, y0, center.Z - hz);
			var eaveB1 = new Vector3(center.X + hx, y0, center.Z + hz);

			Quad(eaveB0, eaveB1, ridgeB, ridgeA);
			Quad(eaveA1, eaveA0, ridgeA, ridgeB);
			var d = new Vector3(0f, -thickness, 0f);
			Quad(eaveB1 + d, eaveB0 + d, ridgeA + d, ridgeB + d);
			Quad(eaveA0 + d, eaveA1 + d, ridgeB + d, ridgeA + d);
			Quad(eaveB0, eaveB0 + d, eaveB1 + d, eaveB1);
			Quad(eaveA1, eaveA1 + d, eaveA0 + d, eaveA0);
			Tri(ridgeA, eaveB0, eaveA0, Vector2.Zero, new Vector2(hx * 2f, 0f), new Vector2(0f, rise));
			Tri(ridgeB, eaveA1, eaveB1, Vector2.Zero, new Vector2(hx * 2f, 0f), new Vector2(0f, rise));
		}
	}

	/// <summary>Single-pitch (shed / lean-to) roof plane, e.g. shop canopies.</summary>
	public void ShedRoof(Vector3 lowEdgeCenter, float width, float depth, float rise, Vector3 slopeDir, float thickness = 0.06f)
	{
		var right = slopeDir.Cross(Vector3.Up).Normalized() * width * 0.5f;
		var low0 = lowEdgeCenter - right;
		var low1 = lowEdgeCenter + right;
		var high0 = low0 - slopeDir * depth + Vector3.Up * rise;
		var high1 = low1 - slopeDir * depth + Vector3.Up * rise;

		Quad(low0, low1, high1, high0);
		var d = new Vector3(0f, -thickness, 0f);
		Quad(low1 + d, low0 + d, high0 + d, high1 + d);
		Quad(low0, low0 + d, low1 + d, low1);
		Quad(low0, high0, high0 + d, low0 + d);
		Quad(low1 + d, high1 + d, high1, low1);
	}

	/// <summary>Wall with a rectangular hole punched in it (windows, doorways).</summary>
	public void WallWithOpening(Vector3 origin, Vector3 right, Vector3 up, float width, float height, Rect2 opening)
	{
		var x0 = 0f;
		var x1 = Mathf.Clamp(opening.Position.X, 0f, width);
		var x2 = Mathf.Clamp(opening.Position.X + opening.Size.X, 0f, width);
		var x3 = width;
		var y0 = 0f;
		var y1 = Mathf.Clamp(opening.Position.Y, 0f, height);
		var y2 = Mathf.Clamp(opening.Position.Y + opening.Size.Y, 0f, height);
		var y3 = height;

		void Strip(float ax, float bx, float ay, float by)
		{
			if (bx - ax < 1e-4f || by - ay < 1e-4f)
			{
				return;
			}

			// Winding faces −right×up so street fronts (right=X, up=Y) face −Z.
			Quad(origin + right * bx + up * ay,
				origin + right * ax + up * ay,
				origin + right * ax + up * by,
				origin + right * bx + up * by);
		}

		Strip(x0, x1, y0, y3);
		Strip(x2, x3, y0, y3);
		Strip(x1, x2, y0, y1);
		Strip(x1, x2, y2, y3);
	}

	/// <summary>Merge another kit's triangles, optionally transformed.</summary>
	public void Append(MeshKit other, Transform3D? xf = null)
	{
		var mesh = other.BuildRaw();
		if (mesh.GetSurfaceCount() == 0)
		{
			return;
		}

		var arrays = mesh.SurfaceGetArrays(0);
		var verts = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
		var norms = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
		var uvs = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
		var cols = arrays[(int)Mesh.ArrayType.Color].AsColorArray();
		var idx = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();

		var t = xf ?? Transform3D.Identity;
		var nb = t.Basis.Inverse().Transposed();

		for (var i = 0; i < idx.Length; i++)
		{
			var k = idx[i];
			_st.SetColor(cols.Length > k ? cols[k] : Colors.White);
			_st.SetNormal((nb * norms[k]).Normalized());
			_st.SetUV(uvs.Length > k ? uvs[k] : Vector2.Zero);
			_st.AddVertex(t * verts[k]);
		}
	}

	private ArrayMesh BuildRaw()
	{
		if (_open)
		{
			_open = false;
			_cached = _vertexCount == 0 ? new ArrayMesh() : Commit();
		}

		return _cached ?? new ArrayMesh();

		ArrayMesh Commit()
		{
			_st.Index();
			return _st.Commit();
		}
	}

	private ArrayMesh? _cached;

	/// <summary>Finish the mesh: index, generate tangents, commit.</summary>
	public ArrayMesh Build(bool generateTangents = true)
	{
		if (_open)
		{
			if (_vertexCount == 0)
			{
				_open = false;
				_cached = new ArrayMesh();
				return _cached;
			}

			_st.Index();
			if (generateTangents)
			{
				_st.GenerateTangents();
			}

			_open = false;
			_cached = _st.Commit();
		}

		return _cached ?? new ArrayMesh();
	}

	private static (Vector3, Vector3) Basis3(Vector3 axis)
	{
		var up = Mathf.Abs(axis.Y) > 0.95f ? Vector3.Right : Vector3.Up;
		var u = up.Cross(axis).Normalized();
		if (!u.IsFinite() || u.LengthSquared() < 1e-8f)
		{
			u = Vector3.Right;
		}

		var v = axis.Cross(u).Normalized();
		return (u, v);
	}
}

[Flags]
public enum BoxFace
{
	None = 0,
	PosX = 1,
	NegX = 2,
	PosY = 4,
	NegY = 8,
	PosZ = 16,
	NegZ = 32,
	Bottom = NegY,
	Top = PosY
}
