shader_type canvas_item;
void fragment(){
    COLOR.a *= UV.y < .17 ? clamp((UV.y - .04) / .13, 0., 1.) * .6 : mix(.6, 1., clamp((UV.y - .17) / .10, 0., 1.));
}
