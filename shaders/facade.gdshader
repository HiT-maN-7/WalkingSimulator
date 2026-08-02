shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

#include "res://shaders/lib/noise.gdshaderinc"

// One shader for every wall in town. Projects world-space wall coordinates per
// face so untextured box geometry gains real material identity, then layers the
// weathering that makes a Japanese street feel lived in: rain streaks under
// sills, splash grime at the base, sun-bleaching on south walls, joint dirt.
//
// mode 0 = painted plaster / mortar     3 = corrugated steel (sheds, shutters)
//      1 = ceramic tile grid            4 = poured concrete with form marks
//      2 = vertical wood siding (下見板)  5 = smooth painted panel (konbini)

uniform int mode : hint_range(0, 5) = 0;
uniform vec3 base_color : source_color = vec3(0.78, 0.75, 0.70);
uniform vec3 accent_color : source_color = vec3(0.62, 0.58, 0.53);
uniform vec3 joint_color : source_color = vec3(0.42, 0.40, 0.37);
uniform vec3 grime_color : source_color = vec3(0.30, 0.28, 0.25);
uniform vec2 pattern_size = vec2(0.22, 0.11);
uniform float pattern_strength : hint_range(0.0, 1.0) = 0.8;
uniform float grime_amount : hint_range(0.0, 1.5) = 0.55;
uniform float streak_amount : hint_range(0.0, 1.5) = 0.5;
uniform float base_splash : hint_range(0.0, 3.0) = 0.7;
uniform float bleach_amount : hint_range(0.0, 1.0) = 0.25;
uniform float roughness_base : hint_range(0.0, 1.0) = 0.85;
uniform float bump_strength : hint_range(0.0, 3.0) = 0.8;
uniform float ground_y = 0.0;
uniform float variation_seed : hint_range(0.0, 100.0) = 0.0;

varying vec3 world_pos;
varying vec3 world_normal;

// Wall-space coordinates: horizontal run along the wall, vertical = height.
vec2 wall_uv(vec3 p, vec3 n) {
	vec3 a = abs(n);
	if (a.y > 0.7) {
		return p.xz; // roof / soffit
	}
	return a.x > a.z ? vec2(p.z, p.y) : vec2(p.x, p.y);
}

float pattern_height(vec2 uv, out float joint, out vec2 cell_id) {
	joint = 0.0;
	cell_id = vec2(0.0);
	if (mode == 1) {
		// Ceramic tile: running bond, thin recessed grout.
		vec2 g = uv / pattern_size;
		float row = floor(g.y);
		g.x += fract(row * 0.5);
		cell_id = vec2(floor(g.x), row);
		vec2 f = fract(g);
		vec2 d = min(f, 1.0 - f);
		float e = min(d.x * pattern_size.x, d.y * pattern_size.y);
		joint = 1.0 - smoothstep(0.004, 0.016, e);
		return (1.0 - joint) * 0.9 + vnoise(uv * 40.0) * 0.1;
	}
	if (mode == 2) {
		// Vertical wood siding: boards with a chamfered shadow line.
		float w = max(pattern_size.x, 0.04);
		float g = uv.x / w;
		cell_id = vec2(floor(g), 0.0);
		float f = fract(g);
		joint = 1.0 - smoothstep(0.0, 0.09, min(f, 1.0 - f));
		float grain = fbm(vec2(uv.x * 30.0, uv.y * 2.2), 4, 0.5, 2.2);
		return (1.0 - joint) * 0.7 + grain * 0.3;
	}
	if (mode == 3) {
		// Corrugated steel: sine profile.
		float w = max(pattern_size.x, 0.03);
		float s = sin(uv.x / w * 6.2831853);
		cell_id = vec2(floor(uv.x / w), 0.0);
		joint = smoothstep(0.2, 1.0, -s) * 0.6;
		return s * 0.5 + 0.5;
	}
	if (mode == 4) {
		// Concrete form panels with tie-rod dimples.
		vec2 g = uv / max(pattern_size * 8.0, vec2(0.2));
		cell_id = floor(g);
		vec2 f = fract(g);
		vec2 d = min(f, 1.0 - f);
		joint = 1.0 - smoothstep(0.0, 0.02, min(d.x, d.y));
		vec2 tie = abs(f - 0.5);
		float dimple = 1.0 - smoothstep(0.03, 0.06, length(tie - vec2(0.28)));
		joint = max(joint, dimple * 0.8);
		return fbm(uv * 5.0, 4, 0.5, 2.1) * 0.6 + 0.4 - joint * 0.5;
	}
	if (mode == 5) {
		return 0.5 + vnoise(uv * 60.0) * 0.06;
	}
	// mode 0 — plaster / stucco with hairline crazing
	float coarse = fbm(uv * 6.0, 4, 0.55, 2.15);
	float fine = fbm(uv * 40.0, 3, 0.5, 2.1);
	// Hairline crazing, only in patches — a wall of visible cracks reads as
	// crocodile skin, which is exactly what it looked like before this clamp.
	vec2 w = worley(uv * 1.6 + variation_seed);
	float craze = smoothstep(0.012, 0.0, w.y - w.x);
	craze *= smoothstep(0.55, 0.85, fbm(uv * 0.7 + variation_seed * 2.3, 3, 0.5, 2.0));
	joint = craze * 0.35;
	return coarse * 0.6 + fine * 0.4 - craze * 0.25;
}

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec3 n = normalize(world_normal);
	vec2 uv = wall_uv(world_pos, n);
	float height_above_ground = world_pos.y - ground_y;

	float joint;
	vec2 cell_id;
	float h = pattern_height(uv, joint, cell_id);

	vec3 col = base_color;

	// Per-cell tone break-up (tiles / boards / panels).
	if (mode == 1 || mode == 2 || mode == 4) {
		float r = hash21(cell_id + variation_seed + 0.37);
		col = mix(col, accent_color, r * 0.45 * pattern_strength);
		col *= mix(0.93, 1.07, hash21(cell_id * 2.7 + variation_seed));
	} else {
		col = mix(col, accent_color, smoothstep(0.35, 0.75, h) * 0.35 * pattern_strength);
	}

	col *= mix(0.90, 1.08, h);
	col = mix(col, joint_color, joint * pattern_strength * (mode == 3 ? 0.35 : 0.85));

	// --- weathering -----------------------------------------------------
	// Vertical rain streaks, strongest just under horizontal breaks.
	float streak = fbm(vec2(uv.x * 26.0, uv.y * 0.55) + variation_seed, 4, 0.6, 2.3);
	float streak_mask = smoothstep(0.55, 0.95, streak) * smoothstep(6.0, 1.2, height_above_ground);
	col = mix(col, grime_color, streak_mask * streak_amount * 0.5);

	// Splash / capillary dirt rising off the pavement.
	float splash = smoothstep(base_splash, 0.0, height_above_ground);
	splash *= 0.55 + 0.45 * fbm(vec2(uv.x * 8.0, uv.y * 14.0) + 71.0, 3, 0.5, 2.0);
	col = mix(col, grime_color * 0.85, splash * grime_amount * 0.8);

	// Broad soiling patches so large walls are never flat.
	float soil = fbm(uv * 0.55 + variation_seed * 1.7, 4, 0.55, 2.1);
	col = mix(col, grime_color, smoothstep(0.62, 0.95, soil) * grime_amount * 0.35);

	// Sun bleaching on the sky-facing / south side.
	float bleach = clamp(n.y * 0.5 + 0.5, 0.0, 1.0) * bleach_amount;
	col = mix(col, col * vec3(1.10, 1.07, 1.02) + 0.03, bleach);

	// --- normal ---------------------------------------------------------
	if (bump_strength > 0.001) {
		float e = 0.006;
		float j;
		vec2 c;
		float h0 = pattern_height(uv, j, c);
		float hx = pattern_height(uv + vec2(e, 0.0), j, c);
		float hy = pattern_height(uv + vec2(0.0, e), j, c);
		vec3 t = normalize(TANGENT);
		vec3 b = normalize(BINORMAL);
		vec3 nn = normalize(NORMAL);
		NORMAL = normalize(nn - (t * (hx - h0) + b * (hy - h0)) * bump_strength * 3.0);
	}

	float rough = roughness_base;
	if (mode == 3) {
		rough = 0.42;
	}
	if (mode == 5) {
		rough = 0.35;
	}

	ALBEDO = col;
	ROUGHNESS = clamp(rough * mix(1.0, 0.9, streak_mask), 0.05, 1.0);
	METALLIC = mode == 3 ? 0.55 : 0.0;
	SPECULAR = mode == 3 ? 0.6 : 0.3;
	AO = mix(1.0, 0.68, joint * pattern_strength);
	AO_LIGHT_AFFECT = 0.5;
}
