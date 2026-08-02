shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

#include "res://shaders/lib/noise.gdshaderinc"

// 瓦 kawara pantiles. Overlapping barrel rows with the characteristic
// dark-slate sheen, plus moss in the pan valleys and per-tile tone variation.
// Applied to a simple sloped plane; the profile is entirely in the shader.

uniform vec3 tile_color : source_color = vec3(0.20, 0.215, 0.235);
uniform vec3 tile_accent : source_color = vec3(0.30, 0.315, 0.33);
uniform vec3 valley_color : source_color = vec3(0.11, 0.12, 0.13);
uniform vec3 moss_color : source_color = vec3(0.20, 0.26, 0.15);
uniform float tile_width : hint_range(0.05, 1.0) = 0.235;
uniform float row_length : hint_range(0.05, 1.5) = 0.30;
uniform float profile_depth : hint_range(0.0, 3.0) = 1.4;
uniform float moss_amount : hint_range(0.0, 1.0) = 0.3;
uniform float sheen : hint_range(0.0, 1.0) = 0.5;
uniform float slope_axis : hint_range(0.0, 1.0) = 0.0; // 0 = rows run along X, 1 = along Z

varying vec3 world_pos;
varying vec3 world_normal;

vec2 roof_uv(vec3 p) {
	return mix(vec2(p.x, p.z), vec2(p.z, p.x), slope_axis);
}

// Returns height, and outputs the barrel coordinate + per-tile id.
float tile_height(vec2 uv, out float barrel, out vec2 id, out float step_edge) {
	float bx = uv.x / tile_width;
	float by = uv.y / row_length;
	id = vec2(floor(bx), floor(by));
	float fx = fract(bx);
	float fy = fract(by);
	// Barrel: convex roll across the tile with a flat pan on one side.
	barrel = fx;
	float roll = sin(clamp(fx, 0.0, 1.0) * 3.14159265);
	float pan = smoothstep(0.0, 0.28, fx) * smoothstep(1.0, 0.72, fx);
	// Course step: each row overlaps the one below it.
	step_edge = 1.0 - smoothstep(0.0, 0.16, fy);
	return roll * 0.75 + pan * 0.25 + step_edge * 0.55;
}

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec2 uv = roof_uv(world_pos);
	float barrel;
	vec2 id;
	float step_edge;
	float h = tile_height(uv, barrel, id, step_edge);

	float rnd = hash21(id + 0.5);
	vec3 col = mix(tile_color, tile_accent, rnd * 0.7);
	col *= mix(0.90, 1.10, hash21(id * 3.1 + 7.0));

	// Valleys between barrels stay dark and damp.
	float valley = 1.0 - smoothstep(0.0, 0.35, min(barrel, 1.0 - barrel));
	col = mix(col, valley_color, valley * 0.8);
	col = mix(col, valley_color, step_edge * 0.6);

	// Moss creeps along the valleys and course lines.
	float moss = max(valley, step_edge) * smoothstep(0.45, 0.85, fbm(uv * 2.4 + 19.0, 4, 0.55, 2.1));
	col = mix(col, moss_color, moss * moss_amount);

	// Slate sheen: strongest on the barrel crowns.
	float crown = smoothstep(0.45, 1.0, h);

	float e = 0.004;
	float b2;
	vec2 i2;
	float s2;
	float h0 = tile_height(uv, b2, i2, s2);
	float hx = tile_height(uv + vec2(e, 0.0), b2, i2, s2);
	float hy = tile_height(uv + vec2(0.0, e), b2, i2, s2);
	vec3 t = normalize(TANGENT);
	vec3 bn = normalize(BINORMAL);
	vec3 nn = normalize(NORMAL);
	NORMAL = normalize(nn - (t * (hx - h0) + bn * (hy - h0)) * profile_depth * 0.9);

	ALBEDO = col;
	ROUGHNESS = mix(0.72, 0.30, crown * sheen);
	METALLIC = 0.05;
	SPECULAR = mix(0.35, 0.7, crown * sheen);
	AO = mix(1.0, 0.6, max(valley, step_edge));
	AO_LIGHT_AFFECT = 0.55;
}
