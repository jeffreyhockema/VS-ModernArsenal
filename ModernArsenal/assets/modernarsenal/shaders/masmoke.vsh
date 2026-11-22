#version 330 core
#extension GL_ARB_explicit_attrib_location: enable

// Modern Arsenal soft smoke (v0.6 feedback): camera-facing quads built on the CPU (SoftSmoke.cs), already lit and tinted per
// vertex (rgb = colour x light, a = opacity), a round soft puff in the fragment shader and the same fog as the world.

layout(location = 0) in vec3 vertexPos;   // camera-relative
layout(location = 1) in vec2 uvIn;
layout(location = 2) in vec4 rgbaIn;

uniform vec4 rgbaFogIn;
uniform vec3 rgbaAmbientIn;
uniform float fogDensityIn;
uniform float fogMinIn;
uniform mat4 projectionMatrix;
uniform mat4 modelViewMatrix;

out vec2 uv;
out vec4 rgba;
out vec4 rgbaFog;
out float fogAmount;
out vec4 worldPos;

#include vertexflagbits.ash
#include shadowcoords.vsh
#include fogandlight.vsh

void main(void)
{
	uv = uvIn;
	rgba = rgbaIn;
	rgbaFog = rgbaFogIn;
	worldPos = vec4(vertexPos, 1.0);
	fogAmount = getFogLevel(worldPos, fogMinIn, fogDensityIn);
	gl_Position = projectionMatrix * modelViewMatrix * worldPos;
}
