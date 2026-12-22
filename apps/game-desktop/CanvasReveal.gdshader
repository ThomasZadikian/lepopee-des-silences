shader_type canvas_item;
uniform vec2 focus = vec2(-1000.0);
uniform vec2 size_px = vec2(1.0);
uniform float amount = 0.0;
void fragment() {
    float a = smoothstep(30.096, 93.632, distance(UV * size_px, focus));
    COLOR.a *= mix(1.0 - amount, 1.0, a);
}
