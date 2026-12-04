#version 330 core
#extension GL_ARB_explicit_attrib_location: enable

// Modern Arsenal decal shader (gore W2). Structure follows vanilla chunkopaque/decals: light from the per-vertex block light
// (rgb) + sun level (a), the same normal / shadow-map shading as the block underneath, fog, and an alpha fade in the shader so
// the static mesh is only rebuilt when decals are added or removed.

layout(location = 0) in vec3 vertexPos;      // relative to `origin` + camera (see the C# DecalRenderer)
layout(location = 1) in vec2 uvIn;
layout(location = 2) in vec4 rgbaLightIn;    // rgb = block light, a = sun light level
layout(location = 3) in int renderFlagsIn;   // vertexflagbits.ash (only the packed normal is used)
layout(location = 4) in vec4 tintIn;         // texture tint, a = opacity
layout(location = 5) in vec4 timeIn;         // birth, life (0 = forever), grow seconds, dry seconds (0 = not a fluid)
layout(location = 6) in vec4 centerIn;       // grow centre (same space as vertexPos), w = start scale of the grow

uniform vec4 rgbaFogIn;
uniform vec3 rgbaAmbientIn;
uniform float fogDensityIn;
uniform float fogMinIn;
uniform vec3 origin;
uniform mat4 projectionMatrix;
uniform mat4 modelViewMatrix;
uniform float nowSec;
uniform float lodDist;
uniform float holeLodDist;
uniform float pullBase;
uniform float pullScale;
uniform int debugMode;
uniform float shadowIntensity = 1;
uniform vec3 lightPosition;

out vec2 uv;
out vec4 rgba;
out vec4 vTint;
out vec4 rgbaFog;
out float fogAmount;
out vec3 normal;
out vec4 worldPos;
out float nb;
out float vFade;
out float vWet;
out float vDryness;
out float vSunAmt;
flat out int renderFlags;

#include vertexflagbits.ash
#include shadowcoords.vsh
#include fogandlight.vsh

void main(void)
{
	renderFlags = renderFlagsIn;
	float age = nowSec - timeIn.x;
	float life = timeIn.y;

	// --- visibility over time (age < 0: droplet still in flight)
	float a = age < 0.0 ? 0.0 : clamp(age / 0.035, 0.0, 1.0);
	if (life > 0.0) a *= 1.0 - smoothstep(0.75 * life, life, age);

	// --- grow (pools spread, splats "land" with a short spread)
	float s = 1.0;
	if (timeIn.z > 0.0) {
		float g = clamp(age / timeIn.z, 0.0, 1.0);
		g = 1.0 - (1.0 - g) * (1.0 - g);   // ease out
		s = mix(centerIn.w, 1.0, g);
	}
	vec3 p = centerIn.xyz + (vertexPos - centerIn.xyz) * s;

	vec4 truePos = vec4(p + origin, 1.0);   // camera-relative world position
	float dist = length(truePos.xyz);
	// fluids (timeIn.w > 0) fade at the gore LOD distance, holes / chips / scorch (no drying time) at the much larger hole distance (v052-world)
	float lodUse = timeIn.w > 0.0 ? lodDist : holeLodDist;
	a *= 1.0 - smoothstep(lodUse * 0.8, lodUse, dist);
	vFade = a;

	// --- pull towards the camera along the view ray: no screen-space shift, only depth (anti z-fight at every distance)
	float pull = pullBase + pullScale * dist;
	vec4 drawPos = vec4(truePos.xyz * max(0.0, 1.0 - pull / max(dist, 0.01)), 1.0);
	vec4 camPos = modelViewMatrix * drawPos;
	gl_Position = projectionMatrix * camPos;
	if (a <= 0.0 && debugMode == 0) gl_Position = vec4(2.0, 2.0, 2.0, 1.0);   // fully faded: outside the clip volume, no fragments

	worldPos = truePos;
	calcShadowMapCoords(modelViewMatrix, truePos);
	fogAmount = getFogLevel(truePos, fogMinIn, fogDensityIn);
	rgba = applyLight(rgbaAmbientIn, rgbaLightIn, renderFlags, camPos);
	rgbaFog = rgbaFogIn;
	normal = unpackNormal(renderFlags);

#if SHADOWQUALITY > 0
	float intensity = 0.34 + (1 - shadowIntensity) / 8.0;
#else
	float intensity = 0.45;
#endif
	nb = max(max(intensity, 0.5 + 0.5 * dot(normal, lightPosition)), normal.y * 0.95);   // same as chunkopaque (unnormalized there too)

	// --- fluids: fresh = wet sheen, then they dry darker
	float dry = timeIn.w;
	vDryness = dry > 0.0 ? smoothstep(0.0, dry, max(0.0, age)) : 0.0;
	vWet = dry > 0.0 ? 1.0 - vDryness : 0.0;
	vSunAmt = rgbaLightIn.a * max(rgbaAmbientIn.r, max(rgbaAmbientIn.g, rgbaAmbientIn.b));

	uv = uvIn;
	vTint = tintIn;
}
