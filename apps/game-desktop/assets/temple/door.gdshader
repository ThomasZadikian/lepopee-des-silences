shader_type canvas_item;

// The reference door samples stone from the painted room. The two leaves
// remain independent of the blocking mask and pivot about their hinges.
uniform sampler2D stone : filter_linear, repeat_disable;
uniform float side = 0.0;
uniform float opening = 0.0;
uniform vec2 leaf_size = vec2(110.4, 382.5);
varying vec2 leaf_uv;

void vertex() { leaf_uv = VERTEX / leaf_size; }

void fragment() {
	vec2 at = vec2((leaf_uv.x + side) * .5, leaf_uv.y);
	float d = abs(at.x - .5) * 2.0;
	float arched_top;
	if (d < .30) { arched_top = d * .20; }
	else if (d < .58) { arched_top = .06 + (d - .30) * .25; }
	else if (d < .80) { arched_top = .13 + (d - .58) * .363636; }
	else if (d < .94) { arched_top = .21 + (d - .80) * .571429; }
	else { arched_top = .29 + (d - .94); }
	float visible_arch = smoothstep(arched_top, arched_top + .004, at.y);
	vec2 sheet = vec2(leaf_uv.x / 12.0, leaf_uv.y / 5.6)
		+ vec2(mix(.36, .33, side) * (1.0 - 1.0 / 12.0), mix(.36, .37, side) * (1.0 - 1.0 / 5.6));
	vec3 stone_rgb = texture(stone, sheet).rgb;
	float seam = exp(-12.0 * mix(1.0 - leaf_uv.x, leaf_uv.x, side));
	stone_rgb *= (1.0 - .66 * seam) * mix(1.0, .47, opening);
	COLOR = vec4(stone_rgb, visible_arch);
}
