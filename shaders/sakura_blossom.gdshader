shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx, depth_prepass_alpha, shadows_disabled, world_vertex_coords;

#include "res://shaders/lib/noise.gdshaderinc"

// Sakura blossom clusters rendered as MultiMesh cross-cards.
//   instance COLOR   : rgb = per-cluster tint, a = depth-in-canopy occlusion
//   INSTANCE_CUSTOM  : xyz = canopy volume normal (encoded 0..1), w = wind phase
// Lighting is wrap-diffuse + back translucency so the canopy glows when backlit
// instead of reading as a shaded plastic ball.

uniform sampler2D cluster_tex : source_color, filter_linear_mipmap_anisotropic;
uniform vec3 albedo_light : source_color = vec3(0.97, 0.84, 0.88);
uniform vec3 albedo_deep : source_color = vec3(0.78, 0.46, 0.57);
uniform vec3 sss_color : source_color = vec3(1.0, 0.66, 0.76);
uniform float wrap : hint_range(0.0, 1.0) = 0.62;
uniform float sss_gain : hint_range(0.0, 3.0) = 0.55;
uniform float translucency : hint_range(0.0, 3.0) = 0.62;
uniform float normal_blend : hint_range(0.0, 1.0) = 0.82;
uniform float up_bias : hint_range(0.0, 1.0) = 0.18;
uniform float occlusion_strength : hint_range(0.0, 1.0) = 0.75;
uniform float alpha_cutoff : hint_range(0.0, 1.0) = 0.42;
uniform float soft_emission : hint_range(0.0, 0.6) = 0.012;

group_uniforms wind;
uniform vec3 wind_dir = vec3(0.86, 0.0, -0.5);
uniform float wind_strength : hint_range(0.0, 3.0) = 0.5;
uniform float sway_amount : hint_range(0.0, 1.0) = 0.22;
uniform float flutter_amount : hint_range(0.0, 0.4) = 0.09;

varying vec3 volume_normal;
varying vec3 tint;
varying float canopy_ao;
varying float card_center_dist;

void vertex() {
	volume_normal = normalize(INSTANCE_CUSTOM.xyz * 2.0 - 1.0 + vec3(1e-5));
	tint = COLOR.rgb;
	canopy_ao = COLOR.a;
	float phase = INSTANCE_CUSTOM.w * 6.2831853;

	// Distance from the card centre drives flutter amplitude (UV space, so this
	// works with world_vertex_coords where local position is unavailable).
	card_center_dist = clamp(length(UV - vec2(0.5)) * 2.0, 0.0, 1.0);

	// VERTEX is already world-space here (world_vertex_coords).
	vec3 wdir = normalize(wind_dir + vec3(1e-5));
	float t = TIME;

	// Branch-scale sway: whole cluster leans with a gusting sine.
	float gust = 0.62 + 0.38 * sin(t * 0.31 + phase * 0.7) * sin(t * 0.13 + phase * 1.7);
	float sway = sin(t * 1.15 + phase + VERTEX.x * 0.35 + VERTEX.z * 0.27);
	VERTEX += wdir * sway * sway_amount * wind_strength * gust;

	// Card-scale flutter: edges of the card move more than the centre.
	float flutter = sin(t * 4.1 + phase * 3.0 + VERTEX.x * 6.0) * card_center_dist;
	VERTEX.y += flutter * flutter_amount * wind_strength * gust;
}

void light() {
	vec3 Ngeo = normalize(NORMAL);
	vec3 Nvol = normalize(mix(volume_normal, vec3(0.0, 1.0, 0.0), up_bias));
	// Face the geometric normal the same way as the view so cross-cards never
	// self-darken, then blend heavily toward the canopy volume normal.
	if (dot(Ngeo, VIEW) < 0.0) {
		Ngeo = -Ngeo;
	}
	vec3 N = normalize(mix(Ngeo, Nvol, normal_blend));

	float ndotl = dot(N, LIGHT);
	float wrapped = clamp((ndotl + wrap) / (1.0 + wrap), 0.0, 1.0);
	wrapped *= wrapped * 0.6 + wrapped * 0.4;

	// Back-scatter through the pink volume.
	float back = clamp(0.5 - ndotl * 0.5, 0.0, 1.0);
	vec3 sss = sss_color * sss_gain * back * back * 0.5;

	// Direct translucency: looking toward the sun through the canopy.
	float trans = pow(clamp(dot(normalize(VIEW), -LIGHT), 0.0, 1.0), 2.6);
	vec3 trans_col = sss_color * trans * translucency;

	float ao = mix(1.0, mix(0.35, 1.0, canopy_ao), occlusion_strength);

	DIFFUSE_LIGHT += (ALBEDO * wrapped + sss + trans_col) * LIGHT_COLOR * ATTENUATION * ao * 0.62;
	// Barely-there sheen keeps petals from looking like matte paper.
	float spec = pow(clamp(dot(N, normalize(VIEW + LIGHT)), 0.0, 1.0), 18.0);
	SPECULAR_LIGHT += LIGHT_COLOR * spec * 0.035 * ATTENUATION;
}

void fragment() {
	vec4 tex = texture(cluster_tex, UV);
	float a = tex.a;
	if (a < alpha_cutoff) {
		discard;
	}

	// Blossoms nearer the canopy surface are paler; interior clusters go deeper pink.
	vec3 base = mix(albedo_deep, albedo_light, clamp(canopy_ao, 0.0, 1.0));
	base *= tint;
	// Per-cluster hue break-up.
	base *= mix(0.94, 1.07, tex.r);

	ALPHA = 1.0;
	ALBEDO = base * mix(0.86, 1.06, tex.g);
	ROUGHNESS = 0.88;
	METALLIC = 0.0;
	SPECULAR = 0.06;
	EMISSION = base * soft_emission * canopy_ao;
	AO = mix(0.55, 1.0, canopy_ao);
	AO_LIGHT_AFFECT = 0.4;
}
