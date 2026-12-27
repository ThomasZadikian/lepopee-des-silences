shader_type canvas_item;
render_mode unshaded;
uniform float night_amount : hint_range(0.0,1.0)=0.0;
void fragment(){
 float outside=smoothstep(.47,.56,UV.x)*(1.-smoothstep(.41,.55,UV.y));
 COLOR=vec4(.025,.045,.13,night_amount*.48*outside);
}
