shader_type sky;
render_mode use_half_res_pass;

#include "res://shaders/lib/noise.gdshaderinc"

// Painterly Shinkai-adjacent sky: deep zenith, warm horizon, layered cumulus with
// rim light, a real sun disc with Mie glow, and a night pass with stars.
// All driven from C# (TimeOfDay) so sky, sun and fog always agree.

group_uniforms gradient;
uniform vec3 zenith_color : source_color = vec3(0.16, 0.36, 0.72);
uniform vec3 mid_color : source_color = vec3(0.47, 0.66, 0.92);
uniform vec3 horizon_color : source_color = vec3(0.98, 0.80, 0.66);
uniform vec3 ground_color : source_color = vec3(0.52, 0.47, 0.44);
uniform float horizon_falloff : hint_range(0.5, 12.0) = 6.5;
uniform float mid_falloff : hint_range(0.2, 6.0) = 0.85;
uniform float exposure : hint_range(0.1, 4.0) = 1.0;

group_uniforms sun;
uniform vec3 sun_direction = vec3(0.42, 0.28, -0.86); // points TOWARD the sun
uniform vec3 sun_color : source_color = vec3(1.0, 0.86, 0.66);
uniform float sun_disc_size : hint_range(0.001, 0.2) = 0.022;
uniform float sun_disc_energy : hint_range(0.0, 60.0) = 18.0;
uniform float sun_glow_size : hint_range(1.0, 200.0) = 34.0;
uniform float sun_glow_energy : hint_range(0.0, 6.0) = 1.35;
uniform float sky_scatter : hint_range(0.0, 3.0) = 0.85;

group_uniforms clouds;
uniform vec3 cloud_lit_color : source_color = vec3(1.0, 0.95, 0.90);
uniform vec3 cloud_shadow_color : source_color = vec3(0.55, 0.56, 0.68);
uniform vec3 cloud_rim_color : source_color = vec3(1.0, 0.78, 0.55);
uniform float cloud_coverage : hint_range(0.0, 1.0) = 0.46;
uniform float cloud_softness : hint_range(0.01, 0.6) = 0.22;
uniform float cloud_rim_energy : hint_range(0.0, 4.0) = 1.6;
uniform float cloud_scale : hint_range(0.05, 4.0) = 0.5;
uniform float cloud_speed : hint_range(0.0, 0.2) = 0.012;
uniform float cirrus_amount : hint_range(0.0, 1.0) = 0.35;

group_uniforms night;
uniform float star_amount : hint_range(0.0, 1.0) = 0.0;
uniform float night_blend : hint_range(0.0, 1.0) = 0.0;

// Project the view ray onto a horizontal cloud plane. Stylised but reads as depth.
vec2 cloud_uv(vec3 dir, float plane_height) {
	float t = plane_height / max(dir.y, 0.045);
	return dir.xz * t;
}

float cloud_density(vec2 uv, float t, float detail_gain) {
	vec2 drift = vec2(t * cloud_speed * 60.0, t * cloud_speed * 22.0);
	float base = fbm(uv * cloud_scale + drift, 5, 0.52, 2.07);
	// Billowy tops: warp the domain by a lower-frequency field
	vec2 warp = vec2(
		fbm(uv * cloud_scale * 0.5 + drift * 0.4 + 3.1, 3, 0.5, 2.0),
		fbm(uv * cloud_scale * 0.5 - drift * 0.3 + 7.7, 3, 0.5, 2.0)) - 0.5;
	float shaped = fbm(uv * cloud_scale * 1.35 + warp * 1.6 + drift, 4, 0.5, 2.11);
	float d = mix(base, shaped, 0.6);
	d += (fbm(uv * cloud_scale * 4.0 + drift * 2.0, 3, 0.5, 2.0) - 0.5) * 0.16 * detail_gain;
	return d;
}

float stars(vec3 dir) {
	vec2 g = dir.xz / max(abs(dir.y) + 0.35, 0.001);
	vec2 cell = floor(g * 90.0);
	float h = hash21(cell);
	float pick = step(0.9955, h);
	vec2 local = fract(g * 90.0) - 0.5 + (hash22(cell) - 0.5) * 0.55;
	float d = length(local);
	float twinkle = 0.55 + 0.45 * sin(TIME * (1.5 + h * 4.0) + h * 30.0);
	return pick * smoothstep(0.16, 0.0, d) * twinkle;
}

void sky() {
	vec3 dir = normalize(EYEDIR);
	vec3 sun = normalize(sun_direction);
	float up = dir.y;
	float sun_up = clamp(sun.y, -1.0, 1.0);

	// ---- base gradient -------------------------------------------------
	float h = clamp(up, 0.0, 1.0);
	vec3 col = mix(mid_color, zenith_color, pow(h, mid_falloff));
	float horizon_mix = pow(1.0 - h, horizon_falloff);
	col = mix(col, horizon_color, horizon_mix);

	// Below-horizon: melt into a haze band, never a hard seam.
	float below = smoothstep(0.0, -0.10, up);
	col = mix(col, mix(horizon_color, ground_color, 0.55), below);

	// ---- sun scattering ------------------------------------------------
	float cos_sun = dot(dir, sun);
	float glow = pow(max(cos_sun, 0.0), sun_glow_size);
	float wide = pow(max(cos_sun * 0.5 + 0.5, 0.0), 4.0);
	col += sun_color * glow * sun_glow_energy;
	col += sun_color * wide * sky_scatter * 0.14 * (1.0 - horizon_mix * 0.4);

	// Sun disc with a soft limb, hidden once the sun sinks.
	float disc = smoothstep(sun_disc_size, sun_disc_size * 0.45, acos(clamp(cos_sun, -1.0, 1.0)));
	float sun_visible = smoothstep(-0.06, 0.03, sun_up);
	col += sun_color * disc * sun_disc_energy * sun_visible;

	// ---- clouds --------------------------------------------------------
	float above = smoothstep(0.0, 0.10, up);
	if (above > 0.001) {
		// Two cumulus decks at different heights for parallax.
		vec2 uv_lo = cloud_uv(dir, 1.0) * 0.09;
		vec2 uv_hi = cloud_uv(dir, 2.3) * 0.055;

		float d_lo = cloud_density(uv_lo, TIME, 1.0);
		float d_hi = cloud_density(uv_hi + 41.0, TIME * 0.7, 0.6);

		float thr = 1.0 - cloud_coverage;
		float a_lo = smoothstep(thr, thr + cloud_softness, d_lo);
		float a_hi = smoothstep(thr + 0.06, thr + 0.06 + cloud_softness * 1.4, d_hi);

		// Fade decks toward the horizon so the plane projection never streaks.
		a_lo *= smoothstep(0.02, 0.24, up);
		a_hi *= smoothstep(0.05, 0.40, up);

		// Density gradient toward the sun approximates self-shadowing.
		vec2 sun_step = normalize(sun.xz + vec2(1e-4)) * 0.55;
		float lit_lo = cloud_density(uv_lo + sun_step, TIME, 1.0);
		float lit_hi = cloud_density(uv_hi + 41.0 + sun_step, TIME * 0.7, 0.6);

		float shade_lo = clamp((d_lo - lit_lo) * 3.4 + 0.5, 0.0, 1.0);
		float shade_hi = clamp((d_hi - lit_hi) * 3.0 + 0.5, 0.0, 1.0);

		vec3 c_lo = mix(cloud_shadow_color, cloud_lit_color, shade_lo);
		vec3 c_hi = mix(cloud_shadow_color, cloud_lit_color, shade_hi);

		// Silver-lining rim where the deck edge faces the sun.
		float rim_lo = pow(smoothstep(0.0, 0.55, a_lo) * (1.0 - a_lo), 1.4);
		float rim_hi = pow(smoothstep(0.0, 0.55, a_hi) * (1.0 - a_hi), 1.4);
		float toward = pow(max(cos_sun, 0.0), 2.2);
		c_lo += cloud_rim_color * rim_lo * cloud_rim_energy * (0.25 + toward);
		c_hi += cloud_rim_color * rim_hi * cloud_rim_energy * (0.20 + toward * 0.8);

		// Warm the undersides at low sun (golden hour bounce).
		float warm = clamp(1.0 - sun_up * 2.2, 0.0, 1.0);
		c_lo = mix(c_lo, c_lo * cloud_rim_color * 1.15, warm * 0.45);
		c_hi = mix(c_hi, c_hi * cloud_rim_color * 1.10, warm * 0.35);

		col = mix(col, c_hi, a_hi * 0.75);
		col = mix(col, c_lo, a_lo);

		// High cirrus streaks for sky interest without occluding much.
		if (cirrus_amount > 0.001) {
			vec2 cu = cloud_uv(dir, 5.0) * vec2(0.010, 0.045) + vec2(TIME * 0.0035, 0.0);
			float cir = fbm(cu * 3.0, 4, 0.55, 2.3);
			cir = smoothstep(0.56, 0.80, cir) * smoothstep(0.10, 0.55, up);
			col = mix(col, mix(cloud_lit_color, cloud_rim_color, warm * 0.6), cir * cirrus_amount * 0.5);
		}
	}

	// ---- night ---------------------------------------------------------
	if (star_amount > 0.001) {
		col += vec3(0.85, 0.90, 1.0) * stars(dir) * star_amount * smoothstep(-0.02, 0.15, up);
	}

	COLOR = col * exposure;
}
