shader_type canvas_item;
render_mode unshaded;
uniform float elapsed=0.0;
uniform float motion_scale=1.0;
uniform float entrance_zoom=0.0;
float patch(vec2 p,vec2 c,vec2 r){
    return 1.0-smoothstep(0.06,1.0,length((p-c)/r));
}
float flame(vec2 p,vec2 c,vec2 r,float phase){
    float flicker=.55+.23*sin(elapsed*3.1+phase)+.12*sin(elapsed*5.7+phase*2.0);
    return patch(p,c,r)*flicker;
}
void fragment(){
    vec2 p=UV;
    // Keep architectural lines fixed. Only the transition approaches the actual open doorway.
    vec2 gate=vec2(.773,.56);
    vec2 sample_uv=clamp(mix(p,gate,entrance_zoom*.72),vec2(0),vec2(1));
    float t=elapsed*motion_scale;
    vec2 d=vec2(0);
    // Warm flicker is restricted to the two flames, never to the masonry.
    d.y+=patch(sample_uv,vec2(.596,.599),vec2(.012,.035))*sin(t*3.8)*.0009*motion_scale;
    d.y+=patch(sample_uv,vec2(.923,.599),vec2(.012,.035))*sin(t*3.3+2.0)*.0009*motion_scale;
    vec3 col=texture(TEXTURE,clamp(sample_uv+d,vec2(0),vec2(1))).rgb;
    float glow=0.0;
    glow+=flame(sample_uv,vec2(.596,.60),vec2(.049,.078),.5);
    glow+=flame(sample_uv,vec2(.924,.60),vec2(.046,.070),2.1);
    glow+=flame(sample_uv,vec2(.773,.385),vec2(.038,.079),3.7)*.53;
    glow+=flame(sample_uv,vec2(.787,.646),vec2(.073,.040),4.6)*.65;
    float reflection=patch(sample_uv,vec2(.76,.842),vec2(.13,.135))*(.5+.5*sin(p.y*83.0-t*.9))*sin(t*.72)*.11;
    col+=vec3(.13,.072,.020)*(glow-.24)*motion_scale;
    col+=vec3(.09,.048,.016)*reflection*motion_scale;
    float mist=(patch(sample_uv,vec2(.30+.032*sin(t*.17),.61),vec2(.19,.09))+
                patch(sample_uv,vec2(.17+.027*sin(t*.21+1.6),.69),vec2(.19,.08)))*(.6+.4*sin(p.x*19.0+p.y*14.0-t*.25));
    col=mix(col,vec3(.36,.35,.48),mist*.045*motion_scale);
    // The ink wash secures contrast only behind the typographic area.
    float left=.76*(1.0-smoothstep(.03,.61,p.x));
    float bottom=.81*smoothstep(.70,1.0,p.y);
    col=mix(col,vec3(.045,.033,.075),left);
    col=mix(col,vec3(.032,.025,.060),bottom);
    COLOR=vec4(clamp(col,vec3(0),vec3(1)),1.0);
}
