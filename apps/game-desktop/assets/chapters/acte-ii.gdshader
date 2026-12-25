shader_type canvas_item;
render_mode unshaded;
uniform float elapsed=0.0;
uniform float motion_scale=1.0;
float patch(vec2 p, vec2 c, vec2 r) {
    return 1.0-smoothstep(0.07,1.0,length((p-c)/r));
}
vec2 breeze(vec2 p,vec2 c,vec2 r,float phase,float mag) {
    float w=patch(p,c,r);
    return motion_scale*w*vec2(sin(elapsed*motion_scale*.95+phase+p.y*24.0),.24*sin(elapsed*motion_scale*.69+phase+p.x*25.0))*mag;
}
float ray(vec2 p,vec2 start,vec2 end,float width,float phase){
    vec2 d=end-start;
    float t=dot(p-start,d)/dot(d,d);
    float along=smoothstep(.03,.16,t)*(1.0-smoothstep(.69,1.05,t));
    float off=dot(p-start-d*t,normalize(vec2(-d.y,d.x)))-sin(elapsed*motion_scale*.43+phase)*.004*t;
    float w=width*(.32+max(0.0,t)*1.24);
    return exp(-2.0*pow(off/max(w,.001),2.0))*along*(.65+.35*sin(elapsed*motion_scale*.47+phase));
}
void fragment(){
    vec2 p=UV, d=vec2(0);
    // The title, eye, feet, lantern and cliff are deliberately unmoving.
    // Small local movements on the free edges of fern leaves.
    d+=breeze(p,vec2(.13,.095),vec2(.11,.065),1.2,.0019);
    d+=breeze(p,vec2(.245,.062),vec2(.12,.054),3.7,.0022);
    d+=breeze(p,vec2(.142,.592),vec2(.13,.095),2.1,.0032);
    d+=breeze(p,vec2(.185,.712),vec2(.10,.091),4.4,.0028);
    d+=breeze(p,vec2(.068,.873),vec2(.09,.091),1.0,.0034);
    d+=breeze(p,vec2(.872,.823),vec2(.11,.098),5.5,.0031);
    d+=breeze(p,vec2(.952,.943),vec2(.08,.05),3.0,.0029);
    d+=breeze(p,vec2(.928,.360),vec2(.065,.064),2.8,.0018);
    // Cape tips, the priestess' trailing ribbons and skirt, Mina's hair,
    // small edge of Satyr's long coat. Anchors are narrow and feathered.
    d+=breeze(p,vec2(.337,.682),vec2(.027,.074),1.8,.0029);
    d+=breeze(p,vec2(.412,.598),vec2(.025,.056),3.0,.0022);
    d+=breeze(p,vec2(.411,.749),vec2(.032,.068),2.4,.0026);
    d+=breeze(p,vec2(.494,.661),vec2(.024,.043),4.6,.0019);
    d+=breeze(p,vec2(.487,.753),vec2(.024,.056),5.3,.0018);
    d+=breeze(p,vec2(.548,.758),vec2(.025,.06),2.1,.0024);
    vec3 col=texture(TEXTURE,clamp(p+d,vec2(.0001),vec2(.9999))).rgb;
    float awakening=smoothstep(.8,3.8,elapsed);
    float r=0.0;
    r+=ray(p,vec2(.21,.325),vec2(.345,.595),.029,.8);
    r+=ray(p,vec2(.21,.325),vec2(.267,.624),.015,2.1);
    r+=ray(p,vec2(.757,.347),vec2(.633,.688),.026,3.8);
    r+=ray(p,vec2(.875,.154),vec2(.689,.54),.019,1.4);
    r+=ray(p,vec2(.875,.154),vec2(.79,.467),.013,5.6);
    col+=vec3(.09,.056,.021)*r*awakening;
    // Keep the ambience forest-dark, with local soft movement in ravines.
    float mistA=patch(p,vec2(.683+.018*sin(elapsed*motion_scale*.18),.529),vec2(.13,.055));
    float mistB=patch(p,vec2(.225-.016*sin(elapsed*motion_scale*.19),.63),vec2(.10,.075));
    float mist=(mistA+mistB)*(.70+.30*sin(p.x*24.0-p.y*13.0-elapsed*.29));
    col=mix(col,vec3(.40,.50,.53),mist*.040*awakening);
    float lamp=patch(p,vec2(.398,.658),vec2(.012,.026))*(.62+.38*sin(elapsed*motion_scale*3.4+.3*sin(elapsed*motion_scale*6.0)));
    col+=vec3(.075,.039,.012)*lamp*awakening;
    // Gentle entrance, light effects grow from an attenuated state.
    col*=smoothstep(0.0,1.65,elapsed);
    COLOR=vec4(clamp(col,vec3(0),vec3(1)),1.0);
}
