shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx, depth_draw_always;

#include "res://shaders/lib/noise.gdshaderinc"

// Shallow concrete-channel water: slow drift, crossing ripple trains, a fake
// screen-space refraction of what is behind, sky-coloured fresnel, and fallen
// petals rotating on the surface.

uniform sampler2D screen_texture : hint_screen_texture, repeat_disable, filter_linear_mipmap;
uniform sampler2D depth_texture : hint_depth_texture, repeat_disable, filter_nearest;

uniform vec3 shallow_color : source_color = vec3(0.30, 0.44, 0.44);
uniform vec3 deep_color : source_color = vec3(0.10, 0.20, 0.24);
uniform vec3 sky_color : source_color = vec3(0.62, 0.76, 0.95);
uniform vec3 petal_color : source_color = vec3(1.0, 0.80, 0.86);
uniform vec3 flow_dir = vec3(1.0, 0.0, 0.0);
uniform float flow_speed : hint_range(0.0, 2.0) = 0.22;
uniform float ripple_scale : hint_range(0.5, 30.0) = 9.0;
uniform float ripple_strength : hint_range(0.0, 1.0) = 0.22;
uniform float refraction : hint_range(0.0, 0.2) = 0.028;
uniform float depth_fade : hint_range(0.05, 4.0) = 0.85;
uniform float foam_amount : hint_range(0.0, 1.0) = 0.3;
uniform float petal_amount : hint_range(0.0, 1.0) = 0.35;

varying vec3 world_pos;

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	// Gentle surface displacement so the plane is not geometrically flat.
	float t = TIME * flow_speed;
	VERTEX.y += sin(world_pos.x * 3.1 + t * 3.0) * 0.006
		+ sin(world_pos.z * 4.7 - t * 2.1) * 0.004;
}

vec2 ripple_normal(vec2 p, float t) {
	// Two counter-drifting fbm fields make a convincing crossing chop.
	vec2 d1 = flow_dir.xz * t;
	vec2 d2 = vec2(-flow_dir.z, flow_dir.x) * t * 0.55;
	float e = 0.02;
	float h = fbm(p * ripple_scale + d1, 3, 0.5, 2.1) + fbm(p * ripple_scale * 1.9 + d2, 3, 0.5, 2.2) * 0.5;
	float hx = fbm((p + vec2(e, 0.0)) * ripple_scale + d1, 3, 0.5, 2.1)
		+ fbm((p + vec2(e, 0.0)) * ripple_scale * 1.9 + d2, 3, 0.5, 2.2) * 0.5;
	float hz = fbm((p + vec2(0.0, e)) * ripple_scale + d1, 3, 0.5, 2.1)
		+ fbm((p + vec2(0.0, e)) * ripple_scale * 1.9 + d2, 3, 0.5, 2.2) * 0.5;
	return vec2(hx - h, hz - h) / e;
}

void fragment() {
	vec2 p = world_pos.xz;
	float t = TIME * flow_speed;

	vec2 grad = ripple_normal(p, t);
	vec3 n_ws = normalize(vec3(-grad.x * ripple_strength, 1.0, -grad.y * ripple_strength));
	NORMAL = normalize((VIEW_MATRIX * vec4(n_ws, 0.0)).xyz);

	// Fake refraction: offset the screen sample by the surface slope.
	vec2 suv = SCREEN_UV + grad * refraction * 0.05;
	vec3 behind = texture(screen_texture, clamp(suv, vec2(0.001), vec2(0.999))).rgb;

	// Water depth from the depth buffer → how much of the bed shows through.
	float d = texture(depth_texture, clamp(suv, vec2(0.001), vec2(0.999))).r;
	vec4 ndc = vec4(SCREEN_UV * 2.0 - 1.0, d, 1.0);
	vec4 view = INV_PROJECTION_MATRIX * ndc;
	view.xyz /= view.w;
	float bed_dist = -view.z;
	float surf_dist = -(VERTEX.z);
	float water_depth = clamp((bed_dist - surf_dist) * depth_fade, 0.0, 1.0);

	vec3 water = mix(shallow_color, deep_color, water_depth);
	vec3 col = mix(behind * mix(vec3(1.0), water * 2.2, 0.65), water, clamp(water_depth * 0.85 + 0.15, 0.0, 1.0));

	// Fresnel sky pickup + enough gloss for Godot SSR to catch the horizon.
	float fres = pow(1.0 - clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0), 3.2);
	col = mix(col, sky_color, clamp(fres * 0.95, 0.0, 0.88));

	// Foam where the water meets the channel walls / obstacles.
	float shore = 1.0 - smoothstep(0.0, 0.22, bed_dist - surf_dist);
	float foam = shore * (0.6 + 0.4 * fbm(p * 22.0 + vec2(t * 2.0, 0.0), 3, 0.5, 2.0));
	col = mix(col, vec3(0.90, 0.93, 0.94), clamp(foam, 0.0, 1.0) * foam_amount);

	// Petals drifting downstream, each rotating slowly.
	if (petal_amount > 0.001) {
		vec2 flow_uv = p - flow_dir.xz * TIME * flow_speed * 1.4;
		vec2 g = flow_uv / 0.34;
		vec2 id = floor(g);
		vec2 f = fract(g) - 0.5;
		float pick = step(1.0 - petal_amount * 0.45, hash21(id + 3.7));
		float ang = hash21(id * 1.7) * 6.283 + TIME * (0.4 + hash21(id * 2.9) * 0.8);
		float cs = cos(ang);
		float sn = sin(ang);
		vec2 r = vec2(f.x * cs - f.y * sn, f.x * sn + f.y * cs);
		float m = 1.0 - smoothstep(0.11, 0.16, length(r * vec2(1.0, 1.5)));
		col = mix(col, petal_color, m * pick * 0.85);
	}

	ALBEDO = col;
	ROUGHNESS = 0.045;
	METALLIC = 0.15;
	SPECULAR = 1.0;
	EMISSION = sky_color * fres * 0.08;
}
