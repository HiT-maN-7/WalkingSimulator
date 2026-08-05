shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

#include "res://shaders/lib/noise.gdshaderinc"

// Windows with real depth. Ray-marches the view direction against a virtual room
// box behind the pane (interior mapping), so a flat quad reads as a room with
// walls, a floor, a back shelf and a ceiling lamp. Then lays glass over the top:
// fresnel sky reflection, dirt film, and curtains on some panes.
//
// Per-pane variation comes in through vertex COLOR:
//   r = random seed   g = interior light level   b = curtain amount   a = unused

uniform vec3 wall_color : source_color = vec3(0.36, 0.33, 0.30);
uniform vec3 floor_color : source_color = vec3(0.24, 0.20, 0.17);
uniform vec3 ceiling_color : source_color = vec3(0.44, 0.41, 0.38);
uniform vec3 back_color : source_color = vec3(0.30, 0.27, 0.25);
uniform vec3 lamp_color : source_color = vec3(1.0, 0.86, 0.62);
uniform vec3 glass_tint : source_color = vec3(0.72, 0.82, 0.86);
uniform vec3 sky_reflect_color : source_color = vec3(0.62, 0.74, 0.94);
uniform vec3 curtain_color : source_color = vec3(0.86, 0.84, 0.78);
uniform float room_depth : hint_range(0.1, 4.0) = 1.15;
uniform float interior_energy : hint_range(0.0, 8.0) = 1.6;
uniform float reflect_strength : hint_range(0.0, 2.0) = 0.7;
uniform float dirt_amount : hint_range(0.0, 1.0) = 0.35;
uniform float night_blend : hint_range(0.0, 1.0) = 0.0;
uniform float mullion_width : hint_range(0.0, 0.2) = 0.035;
uniform vec3 mullion_color : source_color = vec3(0.18, 0.17, 0.16);
uniform vec2 pane_grid = vec2(2.0, 3.0);

varying vec3 world_pos;
varying vec4 pane_data;

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	pane_data = COLOR;
}

void fragment() {
	float seed = pane_data.r;
	float lit = pane_data.g;
	float curtain = pane_data.b;

	// ---- frame / mullions ------------------------------------------------
	vec2 g = UV * pane_grid;
	vec2 f = fract(g);
	vec2 d = min(f, 1.0 - f) / pane_grid;
	vec2 outer = min(UV, 1.0 - UV);
	float bar = 1.0 - smoothstep(mullion_width * 0.6, mullion_width, min(d.x, d.y));
	float frame = 1.0 - smoothstep(mullion_width * 1.1, mullion_width * 2.2, min(outer.x, outer.y));
	float structure = clamp(max(bar, frame), 0.0, 1.0);

	// ---- interior mapping ------------------------------------------------
	// Build the view ray in tangent space of the pane.
	vec3 T = normalize(TANGENT);
	vec3 B = normalize(BINORMAL);
	vec3 N = normalize(NORMAL);
	vec3 v = -normalize(VIEW); // pointing into the surface
	vec3 rd = normalize(vec3(dot(v, T), dot(v, B), dot(v, -N)));
	rd = vec3(rd.x, rd.y, max(rd.z, 0.02));

	// Room-space start position; UV maps to the window opening.
	vec3 ro = vec3(UV.x, UV.y, 0.0);
	// Slab intersections for x/y walls and the back wall at z = room_depth.
	float tx = rd.x > 0.0 ? (1.0 - ro.x) / rd.x : (rd.x < 0.0 ? -ro.x / rd.x : 1e9);
	float ty = rd.y > 0.0 ? (1.0 - ro.y) / rd.y : (rd.y < 0.0 ? -ro.y / rd.y : 1e9);
	float tz = room_depth / rd.z;

	float t = min(min(tx, ty), tz);
	vec3 hit = ro + rd * t;

	vec3 interior;
	float depth_fade;
	if (t == tz) {
		// Back wall: shelves + product rows so a shopfront reads as a real shop.
		vec2 buv = hit.xy;
		float shelf = 0.0;
		shelf = max(shelf, smoothstep(0.18, 0.21, buv.y) * smoothstep(0.30, 0.27, buv.y));
		shelf = max(shelf, smoothstep(0.40, 0.43, buv.y) * smoothstep(0.52, 0.49, buv.y));
		shelf = max(shelf, smoothstep(0.62, 0.65, buv.y) * smoothstep(0.74, 0.71, buv.y));
		float goods = 0.0;
		float gx = fract(buv.x * 7.0 + seed * 3.0);
		float gy = fract(buv.y * 5.0 + seed);
		goods = step(0.35, gx) * step(gx, 0.78) * step(0.15, gy) * step(gy, 0.85);
		goods *= shelf > 0.01 ? 0.0 : (smoothstep(0.20, 0.28, buv.y) * smoothstep(0.78, 0.70, buv.y));
		float poster = smoothstep(0.55, 0.58, buv.y) * smoothstep(0.86, 0.83, buv.y)
			* smoothstep(0.12, 0.16, buv.x) * smoothstep(0.38, 0.34, buv.x);
		interior = back_color * mix(0.85, 1.15, vnoise(buv * 9.0 + seed * 31.0));
		interior = mix(interior, vec3(0.48, 0.36, 0.26), shelf * 0.85);
		// Bright product cans / boxes on the shelves.
		vec3 product = mix(vec3(0.85, 0.35, 0.28), vec3(0.30, 0.55, 0.70), hash11(floor(buv.x * 7.0) + seed * 11.0));
		product = mix(product, vec3(0.92, 0.88, 0.55), hash11(floor(buv.x * 7.0 + 3.0) + seed));
		interior = mix(interior, product, goods * 0.9);
		interior = mix(interior, vec3(0.72, 0.34, 0.30) * (0.6 + hash11(seed * 7.0)), poster * 0.8);
		// Counter strip near the glass.
		float counter = smoothstep(0.08, 0.12, buv.y) * smoothstep(0.22, 0.18, buv.y);
		interior = mix(interior, vec3(0.55, 0.42, 0.32), counter * 0.75);
		depth_fade = 1.0;
	} else if (t == ty) {
		bool is_floor = rd.y < 0.0;
		interior = is_floor ? floor_color : ceiling_color;
		float along = hit.z / room_depth;
		interior *= mix(1.0, 0.55, along);
		if (!is_floor) {
			// Ceiling lamp: a bright strip near the front of the room.
			float lamp = smoothstep(0.22, 0.28, along) * smoothstep(0.48, 0.42, along)
				* smoothstep(0.28, 0.34, hit.x) * smoothstep(0.72, 0.66, hit.x);
			interior += lamp_color * lamp * interior_energy * lit;
		}
		depth_fade = 1.0 - along * 0.35;
	} else {
		interior = wall_color;
		float along = hit.z / room_depth;
		interior *= mix(1.0, 0.45, along);
		depth_fade = 1.0 - along * 0.4;
	}

	// Ambient interior light level: dim by day, glowing by night.
	float glow = lit * mix(0.55, 1.0, night_blend);
	interior *= mix(0.55, 1.0, glow) * depth_fade;
	vec3 emissive = interior * lamp_color * glow * interior_energy * 0.35;

	// ---- curtains --------------------------------------------------------
	if (curtain > 0.01) {
		float folds = 0.5 + 0.5 * sin(UV.x * (18.0 + seed * 14.0) + seed * 20.0);
		folds = mix(folds, fbm(UV * vec2(14.0, 3.0) + seed * 9.0, 3, 0.5, 2.0), 0.35);
		// Curtains hang from the top and cover a random fraction of the pane.
		float cover = smoothstep(1.0 - curtain, 1.0 - curtain + 0.06, 1.0 - UV.y + 0.001);
		vec3 c = curtain_color * mix(0.72, 1.05, folds);
		interior = mix(interior, c, cover);
		emissive = mix(emissive, c * glow * 0.6, cover);
	}

	// ---- glass -----------------------------------------------------------
	float fres = pow(1.0 - clamp(dot(N, normalize(VIEW)), 0.0, 1.0), 3.2);
	vec3 refl = sky_reflect_color * (0.35 + 0.65 * fres) * reflect_strength;
	refl *= mix(1.0, 0.25, night_blend);

	float dirt = fbm(UV * vec2(9.0, 4.0) + seed * 17.0, 4, 0.55, 2.2);
	float dirt_mask = smoothstep(0.55, 0.95, dirt) * dirt_amount;
	// Grime collects along the bottom edge and in the corners.
	dirt_mask += smoothstep(0.14, 0.0, UV.y) * dirt_amount * 0.5;

	vec3 col = interior * glass_tint + refl;
	col = mix(col, vec3(0.42, 0.41, 0.39), clamp(dirt_mask, 0.0, 0.7));

	// Frame sits in front of everything.
	col = mix(col, mullion_color, structure);
	emissive *= 1.0 - structure;

	ALBEDO = col;
	EMISSION = emissive;
	ROUGHNESS = mix(0.06, 0.75, structure) + dirt_mask * 0.25;
	METALLIC = mix(0.35, 0.0, structure);
	SPECULAR = mix(0.85, 0.35, structure);
}
