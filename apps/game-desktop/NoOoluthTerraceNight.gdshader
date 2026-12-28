shader_type canvas_item;
render_mode unshaded;
// Authored exposure matte: R = outside, G = precipitation behind protected
// instruments, B = distant sky/canopy. Shared by the base AND its depth cuts.
uniform sampler2D exposure_mask : filter_linear, repeat_disable;
uniform int weather_kind=0;
uniform float motion=1.0;
uniform float clock=0.0;
uniform float night_amount : hint_range(0.0,1.0)=0.0;
uniform float dawn=0.0;
uniform float dusk=0.0;
float hash(vec2 p){return fract(sin(dot(p,vec2(127.1,311.7)))*43758.5453);}
void fragment(){
 vec4 src=texture(TEXTURE,UV);
 vec3 m=texture(exposure_mask,UV).rgb;
 vec3 c=src.rgb;
 float strength=.80;
 vec2 p=UV*vec2(1672.,941.);
 // Broad state colour affects the whole instrument and its surroundings equally.
 vec3 state=c;
 if(weather_kind==1){state=c*vec3(1.38,1.02,.68)+vec3(.055,.016,0.);}
 else if(weather_kind==2){state=mix(c*vec3(.85,1.08,1.25),vec3(.71,.81,.9),.18);}
 else if(weather_kind==3){
  state=c*vec3(.55,.69,.97);
  float flash=motion*max(0.,1.-abs(mod(clock,8.)-3.0)*9.);
  state+=flash*vec3(.22,.31,.43);
 }
 else if(weather_kind==4){state=c*vec3(.30,.43,.62)+vec3(.012,.026,.043);}
 else if(weather_kind==5){state=mix(c*vec3(.72,.86,1.1),c*vec3(1.22,.96,.72),.5+.5*sin(p.x*.007+clock*.6*motion));}
 c=mix(c,state,strength);
 c=mix(c,c*vec3(1.10,.92,.79)+vec3(.035,.01,0.),dawn*.45);
 c=mix(c,c*vec3(1.0,.62,.56)+vec3(.05,.01,.015),dusk*.68);
 // Keep warm lantern pigments and some detail in the dark stone and brass.
 vec3 dark=c*vec3(.40,.50,.75)+vec3(.009,.014,.028);
 c=mix(c,dark,night_amount);
 // Fine weather only in exposed air; no geometric rectangle across instruments.
 // Motion-reduced uses a stable, precipitation-free painting.
 if(weather_kind==2){
  vec2 q=vec2(p.x+sin(p.y*.012)*12.,p.y-clock*12.*motion);
  float snow=step(.94,hash(floor(q/11.)))*(1.-smoothstep(.4,2.1,length(mod(q,11.)-5.5)));
  c+=vec3(.34,.40,.48)*snow*m.g*motion*mix(.72,1.,m.b);
 } else if(weather_kind==3){
  vec2 q=vec2(p.x+p.y*.35,p.y-clock*260.*motion);
  float rain=step(.83,hash(floor(q/vec2(8.,48.))))*step(mod(q.x,8.),1.)*step(mod(q.y,48.),14.);
  c+=rain*vec3(.22,.32,.42)*m.g*motion*mix(.72,1.,m.b);
 }
 COLOR=vec4(mix(src.rgb,clamp(c,0.,1.),m.r),src.a);
}
