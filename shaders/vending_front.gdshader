shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

#include "res://shaders/lib/noise.gdshaderinc"

// The face of a Japanese drinks machine: a lit display of stacked cans and PET
// bottles behind glass, a price strip under each shelf, and the selection button
// row. The whole panel is the strongest local light source on the street.

uniform vec3 shelf_color : source_color = vec3(0.10, 0.11, 0.12);
uniform vec3 back_light : source_color = vec3(1.0, 0.97, 0.90);
uniform vec3 price_color : source_color = vec3(0.95, 0.24, 0.18);
uniform float rows : hint_range(1.0, 8.0) = 4.0;
uniform float columns : hint_range(1.0, 10.0) = 5.0;
uniform float emission_energy : hint_range(0.0, 12.0) = 2.4;
uniform float night_blend : hint_range(0.0, 1.0) = 0.0;
uniform float seed : hint_range(0.0, 100.0) = 1.0;
uniform float glass_reflect : hint_range(0.0, 1.0) = 0.4;

vec3 drink_palette(float h) {
	// Melon soda green, ramune blue, tea amber, coffee brown, pink soda, white.
	if (h < 0.17) return vec3(0.42, 0.80, 0.42);
	if (h < 0.34) return vec3(0.35, 0.62, 0.90);
	if (h < 0.50) return vec3(0.86, 0.62, 0.24);
	if (h < 0.64) return vec3(0.42, 0.28, 0.20);
	if (h < 0.78) return vec3(0.94, 0.55, 0.66);
	if (h < 0.90) return vec3(0.93, 0.92, 0.88);
	return vec3(0.86, 0.24, 0.22);
}

void fragment() {
	vec2 uv = UV;

	// Rows: display band on top ~78%, button row beneath.
	float display_top = 0.20;
	vec3 col;
	vec3 emis = vec3(0.0);
	float rough = 0.12;
	float metal = 0.2;

	if (uv.y > display_top) {
		vec2 duv = vec2(uv.x, (uv.y - display_top) / (1.0 - display_top));
		vec2 g = duv * vec2(columns, rows);
		vec2 id = floor(g);
		vec2 f = fract(g);

		// Shelf structure: a dark bar at the bottom of each row carrying the price.
		float shelf = smoothstep(0.16, 0.13, f.y);
		float price_strip = smoothstep(0.055, 0.05, f.y) * smoothstep(0.005, 0.01, f.y);

		// The product itself sits in the upper part of the cell.
		vec2 puv = vec2(f.x, (f.y - 0.16) / 0.84);
		float rnd = hash21(id + seed);
		bool bottle = hash21(id * 2.3 + seed) > 0.45;

		// Silhouette: can = straight cylinder, bottle = tapered neck.
		float half_w = bottle ? 0.19 : 0.24;
		float neck = bottle ? smoothstep(0.62, 0.94, puv.y) : 0.0;
		float w = half_w * (1.0 - neck * 0.55);
		float body = step(abs(puv.x - 0.5), w) * step(0.04, puv.y) * step(puv.y, 0.96);

		vec3 drink = drink_palette(rnd);
		// Cylindrical shading + a label band.
		float cyl = 1.0 - pow(abs(puv.x - 0.5) / max(w, 1e-3), 2.0);
		float label = smoothstep(0.22, 0.26, puv.y) * smoothstep(0.72, 0.68, puv.y);
		vec3 prod = drink * mix(0.55, 1.25, cyl);
		prod = mix(prod, vec3(0.96, 0.95, 0.92) * mix(0.8, 1.0, cyl), label * 0.45);
		// Metal top on cans.
		prod = mix(prod, vec3(0.78, 0.79, 0.80) * mix(0.7, 1.2, cyl), (1.0 - step(puv.y, 0.90)) * (1.0 - float(bottle)));

		// Backlit panel behind the products.
		vec3 back = back_light * mix(0.75, 1.0, vnoise(duv * 30.0));
		col = mix(back, prod, body);
		col = mix(col, shelf_color, shelf);
		col = mix(col, price_color, price_strip * step(0.12, f.x) * step(f.x, 0.88));

		// Emission: the lightbox behind, plus product rim pickup.
		float lit = mix(0.7, 1.0, night_blend);
		emis = back_light * (1.0 - body) * emission_energy * lit;
		emis += prod * body * emission_energy * 0.22 * lit;
		emis += price_color * price_strip * emission_energy * 0.5 * lit;
		rough = 0.10;
		metal = 0.1;
	} else {
		// Button / coin panel: brushed steel, a coin slot, a change tray, buttons.
		vec2 buv = vec2(uv.x, uv.y / display_top);
		vec3 steel = vec3(0.36, 0.37, 0.39) * mix(0.9, 1.1, vnoise(vec2(uv.x * 180.0, uv.y * 6.0)));
		col = steel;

		// Button row along the top of the panel.
		float brow = smoothstep(0.66, 0.70, buv.y) * smoothstep(0.94, 0.90, buv.y);
		vec2 bg = vec2(uv.x * columns, 0.0);
		float bid = floor(bg.x);
		float bf = fract(bg.x);
		float btn = brow * step(abs(bf - 0.5), 0.30);
		vec3 bcol = drink_palette(hash11(bid * 5.7 + seed)) * 0.9;
		col = mix(col, bcol, btn);
		emis += bcol * btn * emission_energy * 0.35 * mix(0.5, 1.0, night_blend);

		// Coin slot and change tray.
		float slot = step(abs(uv.x - 0.80), 0.02) * smoothstep(0.30, 0.33, buv.y) * smoothstep(0.60, 0.57, buv.y);
		float tray = step(abs(uv.x - 0.28), 0.14) * smoothstep(0.10, 0.13, buv.y) * smoothstep(0.34, 0.31, buv.y);
		col = mix(col, vec3(0.05), max(slot, tray * 0.85));

		rough = 0.42;
		metal = 0.7;
	}

	// Glass over the display.
	float fres = pow(1.0 - clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0), 3.0);
	col += vec3(0.55, 0.66, 0.80) * fres * glass_reflect;

	ALBEDO = col;
	EMISSION = emis;
	ROUGHNESS = rough;
	METALLIC = metal;
	SPECULAR = 0.7;
}
