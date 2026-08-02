shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

#include "res://shaders/lib/noise.gdshaderinc"

// Damp early-spring asphalt. World-space so tiled road boxes never show seams.
// Aggregate + repair patches + cracks + polished tire paths + gutter wetness,
// with a height field driven normal so the road catches raking sunlight.

uniform vec3 albedo_color : source_color = vec3(0.085, 0.086, 0.095);
uniform vec3 aggregate_color : source_color = vec3(0.20, 0.195, 0.19);
uniform vec3 patch_color : source_color = vec3(0.125, 0.122, 0.125);
uniform vec3 wet_tint : source_color = vec3(0.72, 0.76, 0.82);
uniform float roughness_dry : hint_range(0.0, 1.0) = 0.86;
uniform float roughness_wet : hint_range(0.0, 1.0) = 0.16;
uniform float wet_amount : hint_range(0.0, 1.0) = 0.18;
uniform float road_half_width : hint_range(0.5, 12.0) = 2.6;
uniform float detail_scale : hint_range(0.2, 6.0) = 1.0;
uniform float bump_strength : hint_range(0.0, 2.0) = 0.75;
uniform float crack_amount : hint_range(0.0, 1.0) = 0.45;
uniform float patch_amount : hint_range(0.0, 1.0) = 0.4;
uniform float grime_amount : hint_range(0.0, 1.0) = 0.35;

varying vec3 world_pos;
varying vec3 world_normal;

float height_field(vec2 p) {
	vec2 w = worley(p * 26.0 * detail_scale);
	float aggregate = 1.0 - clamp(w.x * 1.7, 0.0, 1.0);
	float coarse = fbm(p * 1.4 * detail_scale, 4, 0.5, 2.1);
	float fine = vnoise(p * 90.0 * detail_scale);
	return aggregate * 0.55 + coarse * 0.32 + fine * 0.13;
}

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec2 p = world_pos.xz;
	float facing_up = clamp(world_normal.y, 0.0, 1.0);

	// ---- macro layers ---------------------------------------------------
	vec2 cell = worley(p * 26.0 * detail_scale);
	float aggregate = 1.0 - clamp(cell.x * 1.7, 0.0, 1.0);
	float chip_edge = smoothstep(0.02, 0.16, cell.y - cell.x);

	float macro = fbm(p * 0.55, 4, 0.5, 2.05);
	float grime = fbm(p * 2.3 + 17.0, 4, 0.55, 2.2);

	// Repair patches: big soft cells of slightly different, smoother tarmac.
	vec2 pw = worley(p * 0.09 + 5.5);
	float patch = smoothstep(0.42, 0.28, pw.x) * patch_amount;
	float patch_seam = smoothstep(0.05, 0.0, abs(pw.y - pw.x) - 0.02) * patch_amount;

	// Cracks: thin dark ridges from the second worley distance.
	vec2 cr = worley(p * 1.9 + 31.0);
	float crack = smoothstep(0.055, 0.0, cr.y - cr.x) * crack_amount;
	crack *= smoothstep(0.35, 0.65, fbm(p * 0.8 + 3.0, 3, 0.5, 2.0)); // only in weathered zones

	// ---- wetness --------------------------------------------------------
	// Wetter toward the gutters of a road of half-width `road_half_width`
	// (works for a cross: either axis can be the carriageway).
	float edge_x = smoothstep(road_half_width - 0.7, road_half_width + 0.10, abs(p.x));
	float edge_z = smoothstep(road_half_width - 0.7, road_half_width + 0.10, abs(p.y));
	float gutter = max(edge_x, edge_z);

	// Polished tire tracks either side of the centreline.
	float track_x = smoothstep(0.42, 0.06, abs(abs(p.x) - 0.85));
	float track_z = smoothstep(0.42, 0.06, abs(abs(p.y) - 0.85));
	float tracks = max(track_x, track_z) * (0.6 + 0.4 * fbm(p * vec2(0.35, 3.0), 3, 0.5, 2.0));

	// Low spots hold water.
	float pooling = smoothstep(0.52, 0.30, macro);

	float wet = clamp(wet_amount + gutter * 0.52 + pooling * 0.30 + crack * 0.5, 0.0, 0.94);
	wet *= facing_up;

	// ---- albedo ---------------------------------------------------------
	vec3 col = albedo_color;
	col = mix(col, aggregate_color, aggregate * 0.55 + chip_edge * 0.12);
	col = mix(col, patch_color, patch);
	col *= 1.0 - patch_seam * 0.35;
	col *= mix(0.86, 1.12, macro);
	col *= 1.0 - crack * 0.75;

	// Dust / pollen film, stronger away from tire paths.
	vec3 dust = vec3(0.34, 0.31, 0.27);
	col = mix(col, dust, grime * grime_amount * 0.35 * (1.0 - tracks * 0.7));

	// Wet asphalt darkens and cools, then picks up sky.
	col *= mix(1.0, 0.52, wet);
	col = mix(col, col * wet_tint, wet * 0.5);
	// Polished tracks read slightly lighter/greyer than untravelled tarmac.
	col = mix(col, col * vec3(1.16, 1.15, 1.14), tracks * 0.35);

	// ---- normal from the height field -----------------------------------
	if (facing_up > 0.4 && bump_strength > 0.001) {
		float e = 0.012;
		float h0 = height_field(p);
		float hx = height_field(p + vec2(e, 0.0));
		float hz = height_field(p + vec2(0.0, e));
		vec3 n_ws = normalize(vec3(-(hx - h0) / e, 1.0 / max(bump_strength * (1.0 - wet * 0.75), 0.05), -(hz - h0) / e));
		n_ws = normalize(mix(vec3(0.0, 1.0, 0.0), n_ws, 0.6));
		NORMAL = normalize((VIEW_MATRIX * vec4(n_ws, 0.0)).xyz);
	}

	ALBEDO = col;
	ROUGHNESS = clamp(mix(roughness_dry, roughness_wet, wet) * mix(1.0, 0.82, tracks), 0.05, 1.0);
	METALLIC = 0.0;
	SPECULAR = mix(0.32, 0.62, wet);
	AO = mix(1.0, 0.78, crack + patch_seam * 0.5);
	AO_LIGHT_AFFECT = 0.55;
}
