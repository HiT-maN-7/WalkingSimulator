shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

#include "res://shaders/lib/noise.gdshaderinc"

// Shop signage: a lightbox panel carrying abstract stroke glyphs arranged in
// CJK-style columns. The glyphs are deliberately non-representational marks —
// they read as signage at street distance without pretending to be real text.
// Also does the tube-lit border, the grime, and the flicker of a tired ballast.

uniform vec3 panel_color : source_color = vec3(0.94, 0.93, 0.90);
uniform vec3 glyph_color : source_color = vec3(0.13, 0.14, 0.16);
uniform vec3 border_color : source_color = vec3(0.72, 0.20, 0.18);
uniform vec3 glow_color : source_color = vec3(1.0, 0.92, 0.72);
uniform float glyph_columns : hint_range(1.0, 8.0) = 1.0;
uniform float glyph_rows : hint_range(1.0, 10.0) = 4.0;
uniform float glyph_weight : hint_range(0.02, 0.35) = 0.11;
uniform float border_width : hint_range(0.0, 0.3) = 0.06;
uniform float seed : hint_range(0.0, 100.0) = 3.0;
uniform float emission_energy : hint_range(0.0, 12.0) = 1.4;
uniform float night_blend : hint_range(0.0, 1.0) = 0.0;
uniform float flicker_amount : hint_range(0.0, 1.0) = 0.12;
uniform float grime_amount : hint_range(0.0, 1.0) = 0.3;
uniform bool vertical_layout = true;

// A single abstract "glyph": 2-4 strokes inside the cell, chosen by hash.
float glyph(vec2 uv, float id) {
	float m = 0.0;
	float w = glyph_weight;
	int strokes = 2 + int(hash11(id * 3.1) * 3.0);
	for (int i = 0; i < 5; i++) {
		if (i >= strokes) {
			break;
		}
		float fi = float(i);
		float h = hash11(id * 7.3 + fi * 13.7);
		float h2 = hash11(id * 11.9 + fi * 5.1);
		float h3 = hash11(id * 4.7 + fi * 21.3);
		bool horizontal = h3 > 0.42;
		float pos = 0.18 + h * 0.64;
		float len = 0.34 + h2 * 0.58;
		float off = 0.5 + (h3 - 0.5) * 0.30;
		vec2 c = horizontal ? vec2(off, pos) : vec2(pos, off);
		vec2 half_size = horizontal ? vec2(len * 0.5, w * 0.5) : vec2(w * 0.5, len * 0.5);
		vec2 dd = abs(uv - c) - half_size;
		float box = 1.0 - smoothstep(0.0, 0.012, max(dd.x, dd.y));
		m = max(m, box);
	}
	// An enclosing box on some glyphs, a diagonal on others.
	if (hash11(id * 17.1) > 0.72) {
		vec2 dd = abs(uv - 0.5) - vec2(0.33);
		float outer = 1.0 - smoothstep(0.0, 0.012, max(dd.x, dd.y));
		vec2 dd2 = abs(uv - 0.5) - vec2(0.33 - w);
		float inner = 1.0 - smoothstep(0.0, 0.012, max(dd2.x, dd2.y));
		m = max(m, outer - inner);
	}
	return clamp(m, 0.0, 1.0);
}

void fragment() {
	vec2 uv = UV;

	// Border / frame
	vec2 outer = min(uv, 1.0 - uv);
	float edge = min(outer.x, outer.y);
	float border = 1.0 - smoothstep(border_width, border_width + 0.012, edge);
	float inner_line = smoothstep(border_width, border_width + 0.008, edge)
		* (1.0 - smoothstep(border_width + 0.018, border_width + 0.026, edge));

	// Glyph field inside the frame
	vec2 field = (uv - border_width * 1.8) / max(1.0 - border_width * 3.6, 0.05);
	float glyphs = 0.0;
	if (field.x > 0.0 && field.x < 1.0 && field.y > 0.0 && field.y < 1.0) {
		vec2 cols = vertical_layout ? vec2(glyph_columns, glyph_rows) : vec2(glyph_rows, glyph_columns);
		vec2 g = field * cols;
		vec2 id = floor(g);
		vec2 cell = fract(g);
		// Slight per-glyph inset so they do not touch.
		cell = (cell - 0.5) * 1.14 + 0.5;
		if (cell.x > 0.0 && cell.x < 1.0 && cell.y > 0.0 && cell.y < 1.0) {
			glyphs = glyph(cell, hash21(id + seed) * 97.0 + seed);
		}
	}

	vec3 col = panel_color;
	float grime = fbm(uv * vec2(7.0, 3.0) + seed, 4, 0.55, 2.2);
	col = mix(col, vec3(0.55, 0.53, 0.50), smoothstep(0.6, 0.95, grime) * grime_amount);
	col = mix(col, col * 0.86, smoothstep(0.12, 0.0, uv.y) * grime_amount);

	col = mix(col, glyph_color, glyphs);
	col = mix(col, border_color, border);
	col = mix(col, border_color * 1.2, inner_line * 0.6);

	// Backlit lightbox: panel glows, glyphs stay dark, border tube burns brighter.
	float flick = 1.0 - flicker_amount * (0.5 + 0.5 * sin(TIME * 37.0 + seed * 11.0)) *
		step(0.85, hash11(floor(TIME * 6.0) + seed));
	float lit = mix(0.35, 1.0, night_blend) * flick;
	vec3 emis = glow_color * lit * emission_energy * (1.0 - glyphs * 0.92);
	emis += border_color * lit * emission_energy * border * 0.5;

	ALBEDO = col;
	EMISSION = emis;
	ROUGHNESS = mix(0.45, 0.7, glyphs);
	METALLIC = 0.0;
	SPECULAR = 0.4;
}
