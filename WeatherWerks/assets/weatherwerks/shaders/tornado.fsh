#version 330 core
#extension GL_ARB_explicit_attrib_location: enable

layout(location = 0) out vec4 outColor;
layout(location = 1) out vec4 outGlow;
#if SSAOLEVEL > 0
layout(location = 2) out vec4 outGNormal;
layout(location = 3) out vec4 outGPosition;
#endif

in vec3 at;

uniform vec3 eye;
uniform mat4 back;       // from the picture to the world around the eye
uniform sampler2D depthTex;
uniform vec4 haze;       // its colour, and how thick it is
// The body of a tornado: how thick the cloud is at a place, and the walk of one line of sight through it.
uniform float tall;      // blocks from the ground to the cloud
uniform float core;      // blocks from the middle to the strongest wind
uniform float turn;      // seconds, for what turns
uniform float sway;      // seconds of its life, for how it bends. Funnel.cs and Twister.cs do the same sum
uniform float side;      // 1 turns left as seen from above, -1 right
uniform float seed;
uniform vec2 lean;       // how far its top stands beside its foot, in blocks
uniform vec2 bend;       // how far it winds, in blocks, and how many times
uniform float cone;      // 0 a rope, 1 a cone, 2 a wedge
uniform float down;      // where its tip hangs: 1 in the cloud, 0 on the ground
uniform float rise;      // how far the dust has climbed by itself, 0 to 1
uniform float rope;      // 0 whole, 1 torn apart
uniform float lidUp;     // the turning cloud above
uniform float dustUp;    // what it whirls up at its foot
uniform float wet;       // 1 for a waterspout
uniform sampler2D land;  // how high the ground or a roof is, one block a dot, laid out like tiles
uniform vec4 place;      // where its foot is on that map, east and south, how high it stands, and up to which height anything stands in the way
uniform vec3 sunDir;
uniform vec3 lit;        // light from the sky
uniform vec3 sunlit;     // light from the sun
uniform vec3 deck;       // the colour of the cloud it grows out of

float hash(vec3 p) { p = fract(p * .3183099 + .1); p *= 17.0; return fract(p.x * p.y * p.z * (p.x + p.y + p.z)); }
float noise(vec3 x) {
	vec3 i = floor(x), f = fract(x); f = f * f * (3.0 - 2.0 * f);
	return mix(mix(mix(hash(i), hash(i + vec3(1, 0, 0)), f.x), mix(hash(i + vec3(0, 1, 0)), hash(i + vec3(1, 1, 0)), f.x), f.y),
	           mix(mix(hash(i + vec3(0, 0, 1)), hash(i + vec3(1, 0, 1)), f.x), mix(hash(i + vec3(0, 1, 1)), hash(i + vec3(1, 1, 1)), f.x), f.y), f.z);
}
float rough(vec3 p) { return noise(p) * .55 + noise(p * 2.03 + 7.1) * .28 + noise(p * 4.1 + 3.7) * .17; }

// Where the middle of the funnel is at a height, 0 to 1.
vec2 middle(float h) { float e = 3.2 * h * (1.0 - h) + .25 * h, a = 6.2832 * bend.y * h; return lean * h * sqrt(h) + bend.x * e * vec2(sin(a - .21 * sway + seed), cos(a * .83 - .17 * sway + seed * 1.7)); }
float inner = 8.0;       // its core as it is now: at the end the widest thins out to a rope as well
float wide(float h) {
	float now = cone * (1.0 - smoothstep(.0, .55, rope)), c1 = min(now, 1.0), c2 = max(now - 1.0, 0.0); vec3 k = mix(mix(vec3(.30, .16, .75), vec3(.36, .55, 1.25), c1), vec3(.80, .75, 1.10), c2);
	return mix(inner, core, .6 * h * h * h) * (k.x + k.y * h + k.z * h * h * h) * (1.0 - .4 * rope * (1.0 - h * h));
}
vec3 turned(vec2 d, float y, float by) { float c = cos(side * by), s = sin(side * by); return vec3(c * d.x + s * d.y, y, c * d.y - s * d.x); }

// The top of the ground or of a roof at a place, seen from its foot.
float ground(vec2 p) { if (place.w <= 0.0 || abs(p.x) > 78.0 || abs(p.y) > 78.0) return 0.0; vec4 c = texelFetch(land, ivec2(mod(floor(p + place.xy), 160.0)), 0); return floor(c.g * 255.0 + .5) + 256.0 * floor(c.r * 255.0 + .5) - place.z; }

float shade = 1.0;       // the cloud base above is darker than the funnel

// x how thick, y 0 cloud to 1 dust. Each part turns as one piece with a fixed twist in it, so that it never winds itself up into rings.
vec2 thick(vec3 p, vec2 d, float h) {
	float floor0 = p.y < place.w ? ground(p.xz) : 0.0; if (p.y < floor0) return vec2(0);          // in a room, a cellar or the hill there is none of it
	float over = p.y - floor0, far = length(d), r = wide(h), body = 0.0, lid = 0.0, dust = 0.0, earth = 0.0, quick = 5.5 / (core + 1.6);
	if (far < r * 1.75) {
		vec3 q = turned(d, p.y * .34 - turn * 2.6, turn * (1.2 + 2.0 * quick) + p.y * .55 / (r + 3.0)); float n = rough(q * (2.6 / (r * .6 + 2.6))), b = q.x / (far + .01), band = (b * b - .5) * .30;
		float there = max(smoothstep(down - .04, down + .10, h + (n - .5) * .16), smoothstep(rise + .02, rise - .22, h + (n - .5) * .2) * .9);
		if (rope > .5) there *= smoothstep(-.02, .10, abs(h - .34 + .05 * sin(seed * 5.0)) - (rope - .5) * .7 + (n - .5) * .12);
		body = smoothstep(1.16, .58, far / r + (n - .5) * 1.1 + band) * there; earth = clamp(max(smoothstep(.10 + .12 * dustUp, .0, h) * .8, (1.0 - smoothstep(down - .05, down + .1, h)) * smoothstep(rise + .1, rise - .04, h) * .9), 0.0, 1.0);
	}
	// The wall cloud: a low, wide, ragged lid that turns with it and widens upwards into the cloud.
	float up = smoothstep(.72, .95, h) * (1.0 - .55 * smoothstep(.93, 1.0, h)) * lidUp;
	if (up > 0.0) { float R = (core * mix(3.6, 2.6, wet) + 11.0) * (.5 + .5 * lidUp) * (.72 + .5 * smoothstep(.74, 1.0, h)), b = far / R; float n = rough(turned(d, p.y * 1.2, turn * 1.5 * quick * .4 + far * .36 / (core + 3.0)) * (4.2 / R) + 11.0); lid = smoothstep(1.15, .3, b + (n - .5)) * smoothstep(.30, .85, up * (1.55 - .75 * b) + (n - .5) * 1.3); lid *= 1.0 - .85 * smoothstep(.84, .97, h + .06 * b); }
	// What it whirls up at its foot: low and wide, torn at its rim, thrown outward and up.
	float low = (core * .8 + 2.5) * mix(1.0, .7, wet) * (.4 + .6 * dustUp);
	if (over < low * 3.2 && dustUp > .01) { float R = (core * 2.0 + 4.0) * mix(1.0, .75, wet), b = far / R; float n = rough(turned(d, over * 1.3 - turn * 2.4, turn * (.5 + 1.1 * quick) - far * .4 / core) * (12.0 / (core + 4.0) / 8.0) + 5.0); dust = smoothstep(1.25, .25, b + (n - .5) * 1.5) * smoothstep(1.2, .0, over / (low * (.5 + 1.5 * b)) + (n - .5) * 1.6) * dustUp; }
	float all = max(max(body, lid), dust * .75); shade = mix(1.0, .78, smoothstep(.45, .8, h) * (1.0 - wet * .7)); return vec2(all, clamp(max(dust * 1.6 * step(body * .7, dust), earth), 0.0, 1.0));
}

// Along one line of sight, from a place seen from its foot. rgb light on the way, a how much is hidden.
vec4 look(vec3 from, vec3 way, float most, float shake) {
	inner = mix(core, min(core, 3.2), smoothstep(.0, .55, rope)); vec3 sum = vec3(0); float clear = 1.0, t = 0.0, lidR = (core * 3.6 + 11.0) * 1.9, dustR = (core * 2.0 + 4.0) * 1.8, dustH = (core * .8 + 2.5) * 3.2, most2 = most;
	if (way.y > .0001) { most2 = min(most2, (tall - from.y) / way.y); if (from.y < 0.0) t = -from.y / way.y; } else if (way.y < -.0001) { most2 = min(most2, -from.y / way.y); if (from.y > tall) t = (tall - from.y) / way.y; }
	t += shake * (inner * .12 + .4);          // or who stands in it sees shells
	for (int i = 0; i < 52; i++) {
		if (t >= most2 || clear < .02) break; vec3 p = from + way * t; float h = clamp(p.y / tall, 0.0, 1.0); vec2 d = p.xz - middle(h); float far = length(d), w = wide(h), R = max(w * 1.75, h > .70 ? lidR : p.y < dustH + place.w ? dustR : 0.0);
		if (far > R) { if (far > 3.0 * lidR && dot(d, way.xz) > 0.0) break; float jump = max((far - R) * .7, inner * .12 + .3), edge = way.y > .0001 ? (.70 * tall - p.y) / way.y : way.y < -.0001 ? (dustH + place.w - p.y) / way.y : -1.0;
			t += edge > .0 ? min(jump, edge + .3 + shake * .5) : jump; continue; }          // never past the edge of the lid or of the dust in one go
		float pace = max(inner * .10 + .25, (far > w * 1.8 ? .16 * core + .8 : w * .17)) ; vec2 k = thick(p, d, h);
		if (k.x > .01) {
			float hide = 1.0 - exp(-k.x * pace * mix(4.4, 2.6, k.y) / (mix(inner, core, max(smoothstep(.65, .8, h), k.y)) * .7 + 1.5)), deep = smoothstep(0.0, 1.0, k.x); vec3 n = normalize(vec3(d.x, far * .35, d.y) + .001); float sun = .5 + .5 * dot(n, sunDir);
			vec3 tint = mix(mix(vec3(.50, .52, .55), vec3(.80, .84, .88), wet), mix(vec3(.47, .39, .30), vec3(.92, .95, .97), wet), k.y);
			vec3 own = tint * shade * (lit * mix(1.15, .78, deep) * (.8 + .2 * h) + sunlit * sun * sun * mix(.9, .45, deep)); sum += clear * hide * mix(own, deck, max(.45 * smoothstep(.80, 1.0, h + .10 * smoothstep(w, 2.6 * w, far)), .9 * (1.0 - lidUp) * smoothstep(.55, .75, h))); clear *= 1.0 - hide;
		}
		t += sum == vec3(0) ? pace * (.5 + .5 * shake) : pace;          // no two dots look at the same places, but each counts its step in full
	}
	return vec4(sum, 1.0 - clear);
}

void main()
{
	ivec2 size = textureSize(depthTex, 0); float deep = texelFetch(depthTex, ivec2(gl_FragCoord.xy), 0).r, most = 1e6;
	if (deep < 1.0) { vec4 w = back * vec4(gl_FragCoord.xy / vec2(size) * 2.0 - 1.0, deep * 2.0 - 1.0, 1.0); most = length(w.xyz / w.w); }
	vec4 k = look(eye, normalize(at), most, fract(52.9829189 * fract(dot(gl_FragCoord.xy, vec2(.06711056, .00583715))))); float seen = (k.a - .02) / .98; if (seen <= 0.0) discard;          // what nobody would see leaves the shading of the land behind it alone
	k.rgb = mix(k.rgb / k.a, haze.rgb, 1.0 - exp(-length(vec3(eye.x, 0.0, eye.z)) * haze.a));
	k.a = seen; outColor = k; outGlow = vec4(0.0, 0.0, 0.0, k.a);
#if SSAOLEVEL > 0
	outGNormal = vec4(0.0); outGPosition = vec4(0.0);
#endif
}
