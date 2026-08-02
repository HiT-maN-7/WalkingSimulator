shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

#include "res://shaders/lib/noise.gdshaderinc"

// Sidewalk / curb / plaza concrete. World-space slab grid with chipped seams,
// rain staining, moss in the joints, and an optional tactile-paving mode
// (the yellow 点字ブロック strips that make a Japanese street read instantly).

uniform vec3 albedo_color : source_color = vec3(0.44, 0.435, 0.425);
uniform vec3 slab_variation : source_color = vec3(0.50, 0.49, 0.47);
uniform vec3 seam_color : source_color = vec3(0.17, 0.175, 0.165);
uniform vec3 moss_color : source_color = vec3(0.20, 0.26, 0.16);
uniform vec3 stain_color : source_color = vec3(0.30, 0.29, 0.27);
uniform vec2 slab_size = vec2(0.9, 0.9);
uniform float seam_width : hint_range(0.002, 0.12) = 0.022;
uniform float moss_amount : hint_range(0.0, 1.0) = 0.35;
uniform float stain_amount : hint_range(0.0, 1.0) = 0.4;
uniform float wet_amount : hint_range(0.0, 1.0) = 0.10;
uniform float bump_strength : hint_range(0.0, 3.0) = 1.1;
// 0 = slabs, 1 = tactile dots, 2 = tactile guide bars
uniform int pattern_mode : hint_range(0, 2) = 0;
uniform vec3 tactile_color : source_color = vec3(0.60, 0.47, 0.14);
uniform float tactile_axis : hint_range(0.0, 1.0) = 0.0; // 0 = bars along X, 1 = along Z

varying vec3 world_pos;
varying vec3 world_normal;

float slab_seam(vec2 p, out vec2 slab_id, out vec2 slab_uv) {
	vec2 g = p / slab_size;
	slab_id = floor(g);
	slab_uv = fract(g);
	vec2 d = min(slab_uv, 1.0 - slab_uv) * slab_size;
	float e = min(d.x, d.y);
	// Wobble the joint a little so it is not laser-straight.
	float wobble = (vnoise(p * 9.0) - 0.5) * seam_width * 0.5;
	return 1.0 - smoothstep(seam_width * 0.35, seam_width + wobble, e);
}

float tactile_height(vec2 p) {
	if (pattern_mode == 1) {
		vec2 g = fract(p / 0.075) - 0.5;
		float d = length(g);
		return 1.0 - smoothstep(0.22, 0.36, d);
	}
	float a = mix(p.x, p.y, tactile_axis);
	float bar = abs(fract(a / 0.075) - 0.5);
	return 1.0 - smoothstep(0.14, 0.30, bar);
}

float surface_height(vec2 p) {
	vec2 id;
	vec2 uv;
	float seam = slab_seam(p, id, uv);
	float grain = fbm(p * 22.0, 3, 0.5, 2.1) * 0.25;
	vec2 w = worley(p * 55.0);
	float chips = (1.0 - clamp(w.x * 2.2, 0.0, 1.0)) * 0.18;
	float h = 0.7 + grain + chips - seam * 0.9;
	if (pattern_mode > 0) {
		h += tactile_height(p) * 1.6;
	}
	return h;
}

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec2 p = world_pos.xz;
	float facing_up = clamp(world_normal.y, 0.0, 1.0);

	vec2 slab_id;
	vec2 slab_uv;
	float seam = slab_seam(p, slab_id, slab_uv);

	// Per-slab tone variation — the thing that stops a pavement looking painted.
	float slab_rnd = hash21(slab_id + 0.5);
	vec3 col = mix(albedo_color, slab_variation, slab_rnd * 0.9);
	col *= mix(0.94, 1.06, hash21(slab_id * 3.7 + 1.3));

	// Grain + aggregate chips
	float grain = fbm(p * 22.0, 3, 0.5, 2.1);
	vec2 w = worley(p * 55.0);
	float chips = 1.0 - clamp(w.x * 2.2, 0.0, 1.0);
	col *= mix(0.90, 1.08, grain);
	col = mix(col, col * 1.14, chips * 0.35);

	// Rain streaks / dirt gradient, biased along one axis so it feels wind-driven.
	float stain = fbm(p * vec2(1.6, 0.42) + 9.0, 4, 0.55, 2.2);
	col = mix(col, stain_color, smoothstep(0.45, 0.85, stain) * stain_amount * 0.55);

	// Moss and grit collect in the joints.
	float joint_moss = seam * smoothstep(0.35, 0.75, fbm(p * 1.1 + 21.0, 3, 0.5, 2.0));
	col = mix(col, seam_color, seam * 0.75);
	col = mix(col, moss_color, joint_moss * moss_amount);

	float rough = mix(0.88, 0.94, grain);

	// Tactile paving overlay
	if (pattern_mode > 0) {
		float t = tactile_height(p);
		vec3 tc = tactile_color * mix(0.82, 1.05, hash21(floor(p / 0.075)));
		// Worn tops: the raised bumps lose paint where feet land.
		float wear = smoothstep(0.35, 0.9, fbm(p * 3.2 + 44.0, 3, 0.5, 2.0));
		tc = mix(tc, tc * 0.7 + vec3(0.12), wear * 0.45);
		col = mix(col, tc, clamp(t * 1.1, 0.0, 1.0));
		rough = mix(rough, 0.62, t);
	}

	float wet = clamp(wet_amount + seam * 0.25, 0.0, 0.85) * facing_up;
	col *= mix(1.0, 0.66, wet);

	if (facing_up > 0.4 && bump_strength > 0.001) {
		float e = 0.008;
		float h0 = surface_height(p);
		float hx = surface_height(p + vec2(e, 0.0));
		float hz = surface_height(p + vec2(0.0, e));
		vec3 n_ws = normalize(vec3(-(hx - h0) / e, 1.0 / max(bump_strength, 0.05), -(hz - h0) / e));
		n_ws = normalize(mix(vec3(0.0, 1.0, 0.0), n_ws, 0.75));
		NORMAL = normalize((VIEW_MATRIX * vec4(n_ws, 0.0)).xyz);
	}

	ALBEDO = col;
	ROUGHNESS = mix(rough, 0.22, wet);
	METALLIC = 0.0;
	SPECULAR = mix(0.28, 0.5, wet);
	AO = mix(1.0, 0.62, seam);
	AO_LIGHT_AFFECT = 0.6;
}
