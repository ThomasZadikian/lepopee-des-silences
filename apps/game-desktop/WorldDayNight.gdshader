shader_type canvas_item;
render_mode unshaded;
uniform sampler2D screen : hint_screen_texture, repeat_disable, filter_linear;
uniform float night_amount : hint_range(0.0,1.0)=0.0;
uniform vec2 lantern=vec2(0.5);
uniform vec2 light_radius=vec2(0.15,0.12);
uniform float darkness : hint_range(0.0,1.0)=0.0;
uniform float dawn=0.0;
uniform float dusk=0.0;
uniform float exposure : hint_range(0.0,1.0)=1.0;
uniform float natural_sun : hint_range(0.0,1.0)=0.0;
// Screen-space centres and ellipsoid radii of actual local light emitters.
// The jungle's current shader behavior is identical when no extras are set.
uniform int local_count=0;
uniform vec4 local_sources[8];
void fragment(){
 // A painted, soft-edged filter, never a new collision map. The original
 // pigment and local warm lantern remain visible through the indigo glaze.
 float dist=length((SCREEN_UV-lantern)/max(light_radius,vec2(.001)));
 float refuge=1.-smoothstep(.20,1.0,dist);
 for (int i=0;i<8;i++){
   if(i>=local_count) break;
   vec4 lamp=local_sources[i];
   float r=length((SCREEN_UV-lamp.xy)/max(lamp.zw,vec2(.001)));
   refuge=max(refuge,.95*(1.-smoothstep(.12,1.,r)));
 }
 vec3 pigment=texture(screen,SCREEN_UV).rgb;
 // Reserve the brightest cyan pigments for luminous fungi and wet glow.
 // Deep foliage and shadows keep the indigo glaze; no extra map asset.
 float emission=smoothstep(.08,.27,min(pigment.g,pigment.b)-pigment.r)*smoothstep(.25,.68,max(pigment.g,pigment.b));
 float glaze=mix(.63,.35,darkness)*night_amount*(1.-.83*refuge)*(1.-.80*emission);
 // Reduce baked warm shafts at night without extinguishing torches
 // or luminous pigments. Actual animated sunlight is faded separately.
 float solar=smoothstep(.35,.8,max(pigment.r,max(pigment.g,pigment.b)))*smoothstep(.04,.25,pigment.r-pigment.b);
 glaze+=natural_sun*night_amount*solar*.24*(1.-refuge);
 float twilight=(1.-night_amount)*(dawn*(.14+.065*natural_sun)+dusk*(.23+.085*natural_sun));
 vec3 evening=mix(vec3(.91,.42,.18),vec3(.38,.12,.19),dusk);
 vec3 night_color=mix(vec3(.035,.055,.15),vec3(.02,.025,.085),darkness);
 float a=clamp(glaze+twilight,0.,.85+.05*natural_sun);
 COLOR=vec4(mix(night_color,evening,twilight/max(a,.001)),a*exposure);
}
