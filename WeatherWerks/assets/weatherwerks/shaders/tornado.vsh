#version 330 core
#extension GL_ARB_explicit_attrib_location: enable

// A hull around the tornado, wide enough for all of it, seen from the inside. What is in it is worked out dot by dot.
layout(location = 0) in vec3 corner;

uniform mat4 projectionMatrix;
uniform mat4 viewMatrix;
uniform vec3 eye;        // the eye seen from its foot
uniform vec3 top;        // the middle of the hull at the top, seen from its foot
uniform vec2 broad;      // how wide the hull is at the bottom and at the top

out vec3 at;

void main()
{
	float r = mix(broad.x, broad.y, corner.y); at = vec3(top.x * corner.y + corner.x * r, top.y * corner.y, top.z * corner.y + corner.z * r) - eye;
	gl_Position = projectionMatrix * viewMatrix * vec4(at, 1.0);
}
