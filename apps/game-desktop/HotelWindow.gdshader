shader_type canvas_item;
render_mode unshaded;
uniform int weather_kind=0;
uniform float motion=1.0;
uniform float clock=0.0;
uniform float night_amount : hint_range(0.0,1.0)=0.0;
uniform float dawn=0.0;
uniform float dusk=0.0;
float hash(vec2 p){return fract(sin(dot(p,vec2(127.1,311.7)))*43758.5453);}
void fragment(){
 vec4 src=texture(TEXTURE,UV); vec3 c=src.rgb; float l=dot(c,vec3(.2126,.7152,.0722)); vec2 p=UV*vec2(1672.,941.);
 // The glass is clipped by authored window polygons. No roof or floor rain.
 if(weather_kind==1){c=c*vec3(1.72,1.08,.56)+vec3(.15,.06,.008);c+=.07*sin(p.y*.07+sin(p.x*.04+clock*.8*motion));}
 else if(weather_kind==2){c=mix(c*vec3(.82,1.22,1.54),vec3(.72,.86,.93),.27);vec2 q=vec2(p.x+sin(p.y*.012)*12.,p.y-clock*12.*motion);float snow=step(.93,hash(floor(q/11.)))*(1.-smoothstep(.4,3.,length(mod(q,11.)-5.5)));c+=snow*.55;}
 else if(weather_kind==3){c=c*vec3(.30,.57,1.12);vec2 q=vec2(p.x+p.y*.35,p.y-clock*300.*motion);float rain=step(.82,hash(floor(q/vec2(7.,46.))))*step(mod(q.x,7.),1.2)*step(mod(q.y,46.),14.);c+=rain*vec3(.24,.38,.53);float flash=motion*max(0.,1.-abs(mod(clock,8.)-3.0)*9.);c+=flash*vec3(.48,.62,.85);}
 else if(weather_kind==4){c=c*vec3(.16,.29,.45);c+=vec3(.012,.036,.07)+pow(max(l,0.),4.)*vec3(.025,.15,.37);}
 else if(weather_kind==5){float k=.5+.5*sin(p.x*.007+clock*.6*motion);c=mix(c*vec3(.65,.82,1.17),c*vec3(1.35,.93,.58),k);}
 c=mix(c,c*vec3(1.13,.91,.74)+vec3(.04,.012,0.),dawn*.45);
 c=mix(c,c*vec3(1.0,.62,.56)+vec3(.07,.01,.015),dusk*.82);
 c=mix(c,c*vec3(.26,.39,.69)+vec3(.008,.015,.037),night_amount);
 COLOR=vec4(clamp(c,0.,1.),src.a);
}
