#version 330 core
#extension GL_ARB_explicit_attrib_location: enable

in vec2 uv;
in vec4 rgba;
in vec4 vTint;
in vec4 rgbaFog;
in float fogAmount;
in vec3 normal;
in vec4 worldPos;
in float nb;
in float vFade;
in float vWet;
in float vDryness;
in float vSunAmt;
flat in int renderFlags;

layout(location = 0) out vec4 outColor;
layout(location = 1) out vec4 outGlow;

uniform sampler2D decalTex;
uniform int debugMode;

#include vertexflagbits.ash
#include fogandlight.fsh

void main()
{
	if (debugMode == 1) { outColor = vec4(1.0, 0.0, 1.0, 1.0); outGlow = vec4(0.0); return; }
	vec4 tex = texture(decalTex, uv);
	// bit 8 (zOffset bits, unused here): soft decal (scorch): blend in a blurrier mip so the soot edge feathers out
	if ((renderFlags & 0x100) != 0) {
		vec4 blurred = texture(decalTex, uv, 2.5);
		tex = mix(tex, blurred, 0.65);
		tex.a = smoothstep(0.0, 0.9, tex.a);
	}
	float a = tex.a * vTint.a * vFade;
	if (a < 0.004) discard;

	vec3 col = tex.rgb * vTint.rgb;

	// Drying fluids: darker, a little browner and flatter; thin edges soak in first.
	if (vDryness > 0.0) {
		float l = dot(col, vec3(0.3, 0.5, 0.2));
		vec3 dried = mix(col, vec3(l), 0.2) * vec3(0.58, 0.5, 0.48);
		col = mix(col, dried, vDryness);
		a *= 1.0 - 0.18 * vDryness * (1.0 - smoothstep(0.3, 0.9, tex.a));
	}

	vec4 lit = vec4(col, 1.0) * rgba;
	float b = min(getBrightnessFromShadowMap(), nb);
	lit.rgb *= b * (1.0 + max(0.0, shadowIntensity * 2.0 - 1.66) / 1.5);

	// Wet sheen on fresh fluids: a tight sun highlight (shadowed like the surface) plus a faint view-angle sheen, both
	// strongest where the film is thick (texture alpha).
	if (vWet > 0.0) {
		vec3 V = normalize(-worldPos.xyz);
		vec3 L = normalize(lightPosition);   // the engine uniform is not unit length
		vec3 H = normalize(L + V);
		float thick = smoothstep(0.45, 0.95, tex.a);
		float spec = pow(max(dot(normal, H), 0.0), 90.0) * 0.6 * vSunAmt * getBrightnessFromShadowMap() * step(0.0, dot(normal, L));
		float lum = (rgba.r + rgba.g + rgba.b) / 3.0;
		float sheen = pow(1.0 - max(dot(normal, V), 0.0), 5.0) * 0.1 * lum;
		lit.rgb += vec3(1.0, 0.96, 0.92) * (spec + sheen) * vWet * thick;
		lit.rgb *= 1.0 + 0.12 * vWet * thick;   // fresh fluid is glossier / more saturated
	}

	vec4 fogged = applyFog(lit, fogAmount);
	fogged = applySpheresFog(fogged, fogAmount, worldPos.xyz);

	outColor = vec4(fogged.rgb, a);
	outGlow = vec4(0.0, 0.0, 0.0, a);
}
