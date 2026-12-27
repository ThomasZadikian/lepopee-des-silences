shader_type canvas_item;
render_mode unshaded;
uniform float elapsed=0.0;
uniform float motion_scale=1.0;
uniform float entrance_zoom=0.0;
uniform float submenu=0.0;

float patch(vec2 p,vec2 center,vec2 radius){
    return 1.0-smoothstep(0.06,1.0,length((p-center)/radius));
}

void fragment(){
    vec2 gate=vec2(.5,.925);
    vec2 uv=mix(UV,gate,.81*entrance_zoom);
    vec3 col=texture(TEXTURE,uv).rgb;
    float t=elapsed*motion_scale;
    float lamp=patch(uv,vec2(.80,.762),vec2(.073,.123));
    float glow=patch(uv,gate,vec2(.045,.087));
    float flame=.54+.23*sin(t*3.1)+.14*sin(t*6.7+1.7);
    col+=vec3(.17,.091,.012)*motion_scale*(lamp*flame+glow*(.5+.5*sin(t*1.65)));
    float wash=1.0-smoothstep(.103,.222,abs(UV.x-.5));
    float footer=smoothstep(.85,1.0,UV.y)*smoothstep(.19,.42,abs(UV.x-.5));
    col=mix(col,vec3(.018,.035,.101),max(wash*mix(.09,.64,submenu),footer*.88)*(1.0-entrance_zoom));
    COLOR=vec4(col,1.0);
}
