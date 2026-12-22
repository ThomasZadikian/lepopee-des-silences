shader_type canvas_item;

uniform vec2 lantern = vec2(.5, .84);
uniform vec2 haze_drift = vec2(0.0);

void fragment() {
	float r = length((UV - lantern) / vec2(.32, .43));
	float darkness = smoothstep(.23, .66, r) * .44 + smoothstep(.66, 1.0, r) * .24;
	vec2 mist = UV - vec2(.5, .63) - haze_drift;
	float a = radians(34.0);
	mist.x *= 16.0 / 9.0;
	mist = mat2(vec2(cos(a), -sin(a)), vec2(sin(a), cos(a))) * mist;
	mist.x *= 9.0 / 16.0;
	float fog = max(0.0, 1.0 - length(mist / vec2(.28, .07)) / .83);
	float warmth = max(0.0, 1.0 - length((UV - lantern) / vec2(.15, .11)) / .86);
	float soft = .18 * fog + .13 * warmth;
	vec3 shade = mix(vec3(.016, .016, .028), vec3(.79, .53, .28),
		soft / max(.001, darkness + soft));
	COLOR = vec4(shade, darkness + soft * (1.0 - darkness));
}
