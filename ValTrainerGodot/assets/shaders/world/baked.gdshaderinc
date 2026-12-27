// A map that brings its own baked light: the bounce light and sky light of every spot are in tex_light (second UV set,
// square-root encoded), the sun and its shadows are drawn live, so enemies, muzzle flashes and bullet holes fit in.
uniform sampler2D tex_colour : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D tex_light : filter_linear_mipmap, repeat_disable;
uniform vec3 tint = vec3(1.0);
uniform vec3 glow = vec3(0.0);
uniform float light_scale = 1.0;
uniform float rough = 0.9;
uniform float metal = 0.0;
#ifndef LITE
uniform sampler2D tex_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D tex_shade : filter_linear_mipmap_anisotropic, repeat_enable; // r = small shadows, g = roughness
uniform bool has_shade = false;
#endif
#ifdef LEAF
uniform float cutoff = 0.45;
#endif

#if defined(LEAF) && !defined(LITE)
void vertex() {
	// Leaves move a few centimetres in the wind.
	vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	VERTEX += vec3(sin(TIME * 1.35 + w.x * 0.9 + w.z * 0.6), 0.35 * sin(TIME * 2.3 + w.x * 2.1), cos(TIME * 1.15 + w.z * 0.8 + w.y * 0.7)) * 0.02;
}
#endif

void fragment() {
#ifdef ROPE
	// A player on the rope looks from inside it: the piece at the eyes is left out, with a grainy edge.
	float grain = fract(52.9829189 * fract(dot(FRAGCOORD.xy, vec2(0.06711056, 0.00583715))));
	if (length(VERTEX) < mix(0.5, 0.9, grain)) discard;
#endif
	vec4 c = texture(tex_colour, UV);
#ifdef LEAF
	ALPHA = c.a;
	ALPHA_SCISSOR_THRESHOLD = cutoff;
	BACKLIGHT = c.rgb * vec3(0.35, 0.40, 0.15);
#endif
	vec3 l = texture(tex_light, UV2).rgb;
	l = l * l * light_scale;
	ALBEDO = c.rgb * tint;
	IRRADIANCE = vec4(l, 1.0);
	EMISSION = ALBEDO * glow;
	ROUGHNESS = rough;
	METALLIC = metal;
	SPECULAR = 0.5 * clamp(dot(l, vec3(1.0)), 0.0, 1.0); // dark corners don't reflect the sky
#ifndef LITE
	NORMAL_MAP = texture(tex_normal, UV).xyz;
	if (has_shade) {
		vec3 s = texture(tex_shade, UV).rgb;
		AO = s.r;
		AO_LIGHT_AFFECT = 0.4;
		ROUGHNESS = clamp(s.g, 0.08, 1.0);
	}
#endif
}
