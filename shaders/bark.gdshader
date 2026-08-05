shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

#include "res://shaders/lib/noise.gdshaderinc"

// Sakura bark: horizontal lenticel banding (very characteristic of prunus),
// vertical fissures, lichen blotches, and damp moss creeping up from the base.

uniform vec3 bark_dark : source_color = vec3(0.28, 0.20, 0.17);
uniform vec3 bark_light : source_color = vec3(0.46, 0.38, 0.32);
uniform vec3 lichen_color : source_color = vec3(0.52, 0.53, 0.44);
uniform vec3 moss_color : source_color = vec3(0.17, 0.24, 0.13);
uniform float lenticel_freq : hint_range(1.0, 60.0) = 18.0;
uniform float fissure_amount : hint_range(0.0, 1.0) = 0.45;
uniform float lichen_amount : hint_range(0.0, 1.0) = 0.35;
uniform float moss_height : hint_range(0.0, 3.0) = 0.55;
uniform float bump_strength : hint_range(0.0, 3.0) = 0.75;
uniform float base_y = 0.0;
// Softens high branches so they sit inside the pink canopy instead of stabbing through.
uniform float canopy_soft_start : hint_range(0.0, 12.0) = 2.4;
uniform float canopy_soft_end : hint_range(0.0, 16.0) = 5.5;

varying vec3 world_pos;
varying vec3 local_pos;

float bark_height(vec3 p, vec2 cyl) {
	// cyl = (angle-ish arc length, height)
	float fissure = fbm(vec2(cyl.x * 6.0, cyl.y * 1.1), 4, 0.55, 2.2);
	float ridges = abs(sin(cyl.x * 22.0 + fissure * 5.0)) ;
	float lent = smoothstep(0.55, 0.95, vnoise(vec2(cyl.x * 3.0, cyl.y * lenticel_freq)));
	return fissure * 0.6 + ridges * 0.25 * fissure_amount + lent * 0.15;
}

void vertex() {
	local_pos = VERTEX;
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	// Wrap coordinates around the trunk so the pattern follows the cylinder.
	vec2 cyl = vec2(atan(local_pos.z, local_pos.x) * 0.4, world_pos.y);

	float fissure = fbm(vec2(cyl.x * 6.0, cyl.y * 1.1), 4, 0.55, 2.2);
	float deep = smoothstep(0.62, 0.30, fissure);
	float lent = smoothstep(0.58, 0.92, vnoise(vec2(cyl.x * 3.0, cyl.y * lenticel_freq)));

	vec3 col = mix(bark_dark, bark_light, fissure);
	col = mix(col, bark_dark * 0.7, deep * fissure_amount);
	// Pale horizontal lenticel scars.
	col = mix(col, bark_light * 1.25, lent * 0.5);

	// Lichen patches, mostly on the shaded side.
	float lich = smoothstep(0.60, 0.82, fbm(vec2(cyl.x * 2.2, cyl.y * 0.7) + 13.0, 4, 0.5, 2.1));
	col = mix(col, lichen_color, lich * lichen_amount);

	// Moss climbing the base.
	float moss_mask = smoothstep(moss_height, 0.0, world_pos.y - base_y);
	moss_mask *= smoothstep(0.35, 0.75, fbm(vec2(cyl.x * 4.0, cyl.y * 3.0) + 41.0, 3, 0.5, 2.0));
	col = mix(col, moss_color, moss_mask * 0.8);

	// Lift contrast and warm the tone once branches enter the blossom volume.
	float canopy = smoothstep(canopy_soft_start, canopy_soft_end, world_pos.y - base_y);
	col = mix(col, mix(col, vec3(0.55, 0.42, 0.40), 0.55), canopy * 0.7);
	col = mix(col, bark_light * 1.05, canopy * 0.35);

	float e = 0.02;
	float h0 = bark_height(local_pos, cyl);
	float hx = bark_height(local_pos, cyl + vec2(e, 0.0));
	float hy = bark_height(local_pos, cyl + vec2(0.0, e));
	vec3 n = normalize(NORMAL);
	vec3 t = normalize(TANGENT);
	vec3 b = normalize(BINORMAL);
	NORMAL = normalize(n - (t * (hx - h0) + b * (hy - h0)) * bump_strength * mix(6.0, 2.5, canopy));

	ALBEDO = col;
	ROUGHNESS = mix(mix(0.95, 0.80, lich), 0.88, canopy);
	METALLIC = 0.0;
	SPECULAR = mix(0.18, 0.08, canopy);
	AO = mix(mix(1.0, 0.7, deep), 0.92, canopy);
	AO_LIGHT_AFFECT = 0.5;
}
