#version 330 core
#extension GL_ARB_explicit_attrib_location: enable

in vec2 uv;
in vec4 rgba;
in vec4 rgbaFog;
in float fogAmount;
in vec4 worldPos;

layout(location = 0) out vec4 outColor;
layout(location = 1) out vec4 outGlow;

uniform int debugMode;

#include vertexflagbits.ash
#include fogandlight.fsh

void main()
{
	// round, soft-edged puff with a slightly lumpy outline (the quad is rotated per puff on the CPU, so every puff differs)
	if (debugMode == 1) { outColor = vec4(1.0, 0.0, 1.0, 1.0); outGlow = vec4(0.0); return; }
	if (debugMode == 2) { outColor = vec4(uv, 0.0, 1.0); outGlow = vec4(0.0); return; }
	if (debugMode == 3) { outColor = vec4(rgba.rgb, 1.0); outGlow = vec4(0.0); return; }
	if (debugMode == 4) { outColor = vec4(vec3(rgba.a), 1.0); outGlow = vec4(0.0); return; }
	vec2 c = uv * 2.0 - 1.0;
	float ang = atan(c.y, c.x);
	float edge = 0.80 + 0.11 * sin(ang * 3.0 + 1.3) + 0.06 * sin(ang * 5.0 + 0.4);
	float d = length(c) / edge;
	if (d >= 1.0) discard;
	float a = exp(-d * d * 2.4) * (1.0 - smoothstep(0.7, 1.0, d)) * rgba.a;
	if (a < 0.004) discard;

	vec4 fogged = applyFog(vec4(rgba.rgb, 1.0), fogAmount);
	fogged = applySpheresFog(fogged, fogAmount, worldPos.xyz);
	outColor = vec4(fogged.rgb, a);
	outGlow = vec4(0.0, 0.0, 0.0, a);
}
