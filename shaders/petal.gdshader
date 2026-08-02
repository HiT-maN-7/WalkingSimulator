shader_type spatial;
render_mode cull_disabled, depth_prepass_alpha, diffuse_lambert, specular_disabled;

// A single sakura petal. Five-lobed silhouette with a notched tip, thin enough
// that the sun shines through it — so the petals catch light rather than reading
// as grey confetti. Used by GPUParticles3D (billboard via the particle mesh).

uniform vec3 petal_light : source_color = vec3(1.0, 0.94, 0.96);
uniform vec3 petal_deep : source_color = vec3(0.96, 0.68, 0.78);
uniform vec3 rim_color : source_color = vec3(1.0, 0.80, 0.86);
uniform float translucency : hint_range(0.0, 4.0) = 1.9;
uniform float ambient_lift : hint_range(0.0, 2.0) = 0.55;
uniform float edge_softness : hint_range(0.0, 0.4) = 0.10;

varying vec3 view_normal;
varying vec4 inst;

float petal_mask(vec2 uv) {
	vec2 p = (uv - 0.5) * 2.0;
	// Slightly teardrop: narrower at the base.
	p.x /= mix(0.62, 1.0, clamp(uv.y, 0.0, 1.0));
	float r = length(p);
	float a = atan(p.x, p.y);
	// Five shallow lobes with a notch at the tip.
	float lobes = 0.86 + 0.14 * cos(a * 5.0);
	float notch = 1.0 - 0.22 * smoothstep(0.55, 1.0, p.y) * (1.0 - smoothstep(0.0, 0.22, abs(p.x)));
	return 1.0 - smoothstep(lobes * notch - edge_softness, lobes * notch, r);
}

void vertex() {
	view_normal = NORMAL;
	// Particle / MultiMesh instance colour: rgb tints, a fades the petal in and out.
	inst = COLOR;
}

void fragment() {
	float m = petal_mask(UV);
	if (m < 0.35) {
		discard;
	}

	// Gradient from a pale tip to a deeper base, plus a faint vein.
	float grad = clamp(UV.y * 1.15, 0.0, 1.0);
	vec3 col = mix(petal_deep, petal_light, grad);
	float vein = 1.0 - smoothstep(0.0, 0.045, abs(UV.x - 0.5));
	col = mix(col, petal_deep * 0.94, vein * 0.35);

	// Petals are thin: fake two-sided transmission so backlit petals blaze.
	float wrap = 0.5;
	col *= inst.rgb;
	ALBEDO = col;
	ALPHA = inst.a * smoothstep(0.35, 0.55, m);
	ROUGHNESS = 0.9;
	METALLIC = 0.0;
	SPECULAR = 0.0;
	BACKLIGHT = vec3(translucency * 0.35);
	// Constant lift so petals never fall into pure shadow silhouette.
	EMISSION = col * ambient_lift * 0.16 + rim_color * (1.0 - grad) * 0.05;
	NORMAL = normalize(mix(normalize(view_normal), normalize(VIEW), wrap * 0.4));
}
