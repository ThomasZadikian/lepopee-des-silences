using Godot;
using System.Globalization;
using System.Text;

/// <summary>Rendering only for No’Ooluth. One source painting; local pigment
/// changes on plates/props, independent water masks and bounded weather grains.
/// No astronomical clock, collision, passage, inventory or save-state authority.</summary>
internal sealed class NoOoluthWeather
{
    internal enum Climate { Calm, Drought, Frost, Storm, Darkness, Transition }
    internal readonly Climate State;
    internal static Climate FromKey(string key)=>key switch{"frost"=>Climate.Frost,"dry"=>Climate.Drought,"storm"=>Climate.Storm,"dark"=>Climate.Darkness,"transition"=>Climate.Transition,_=>Climate.Calm};
    internal bool IsCalm=>State==Climate.Calm;
    internal string PreviewName=>State switch
    {
        Climate.Drought=>"secheresse",Climate.Frost=>"gel",Climate.Storm=>"orage",
        Climate.Darkness=>"obscurite",Climate.Transition=>"transition",_=>"accalmie"
    };
    readonly bool reduced;
    Node2D? particles;
    Rect2 visible;
    Func<Vector2,string>? regionAt;
    Func<Vector2,Climate>? climateAt;
    bool ambient;
    float elapsed;

    internal NoOoluthWeather(bool reducedMotion,Climate? proofState=null)
    {
        reduced=reducedMotion;
        State=proofState??Preview(OS.GetCmdlineUserArgs());
    }
    // Hidden developer argument only. Normal play is calm until the future
    // astronomical system owns this state; no menu or save contains this flag.
    internal static Climate Preview(IEnumerable<string> args)
    {
        const string prefix="--noooluth-weather=";
        var arg=args.FirstOrDefault(x=>x.StartsWith(prefix,StringComparison.Ordinal));
        if(arg==null)return Climate.Calm;
        string name=string.Concat(arg[prefix.Length..].Trim().Normalize(NormalizationForm.FormD)
            .Where(c=>CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark)).ToLowerInvariant();
        return name switch
        {
            "secheresse"=>Climate.Drought,"gel"=>Climate.Frost,"orage"=>Climate.Storm,
            "obscurite"=>Climate.Darkness,"transition"=>Climate.Transition,_=>Climate.Calm
        };
    }
    // Calibrated exposure, not a shelter-health rule. Canopy/ravines and the
    // recessed city stay more sheltered than the exposed crags and massif.
    internal static float Exposure(string region)=>region switch
    {
        "canopy"=>.42f,"marsh"=>.76f,"crags"=>1f,"red"=>.70f,
        "roots"=>.49f,"massif" or "mountain"=>.87f,"city"=>.30f,_=>.63f
    };

    // All cuts of the same painted plate use the same world pigment field. The
    // source alpha never enters the colour calculation and is not changed by it.
    const string Pigment="""
        uniform int weather_kind=0;
        uniform bool baked_palette=false;
        uniform float exposure=.63;
        uniform float motion=1.0;
        uniform vec2 world_origin=vec2(0.0);
        uniform vec2 world_extent=vec2(1.0);
        uniform float foliage=0.0;
        uniform float emissive=0.0;
        float lum(vec3 c){return dot(c,vec3(.2126,.7152,.0722));}
        float hash21(vec2 p){
            vec2 q=fract(p*vec2(.1031,.11369));
            q+=dot(q,q.yx+33.33);
            return fract((q.x+q.y)*q.x);
        }
        float pigment_noise(vec2 p){
            vec2 i=floor(p);vec2 f=fract(p);vec2 w=f*f*(3.0-2.0*f);
            return mix(mix(hash21(i),hash21(i+vec2(1.,0.)),w.x),mix(hash21(i+vec2(0.,1.)),hash21(i+vec2(1.,1.)),w.x),w.y);
        }
        float bio_glow(vec3 c){
            return smoothstep(.10,.30,c.g-c.r)*smoothstep(.07,.24,c.b-c.r)*smoothstep(.12,.48,lum(c));
        }
        float water_pigment(vec3 c){
            return smoothstep(.018,.15,max(c.b,c.g)-c.r)*smoothstep(.004,.095,c.b-c.r);
        }
        vec3 pigment(vec3 original,vec2 world){
            if(weather_kind==0||baked_palette)return original;
            float l=lum(original);
            float green=smoothstep(.008,.11,original.g-max(original.r,original.b*.92));
            float warm=smoothstep(.02,.23,original.r-original.b);
            float teal=bio_glow(original);
            float growth=clamp(green+foliage*.24,0.0,1.0)*(1.0-teal*.88);
            float broad=pigment_noise(world/110.0);
            float grain=pigment_noise(world/8.0);
            float exposed=.31+.69*exposure;
            vec3 c=original;
            if(weather_kind==1){
                // Dry pigment appears first on sunlit fronds and exposed earth;
                // the dark sheltered foliage retains its original green ink.
                float dry=clamp(growth*exposed*(.52+.48*broad),0.0,1.0);
                vec3 ochre=l*vec3(1.44,1.10,.58)+vec3(.018,.010,0.);
                c=mix(c,ochre,dry*.85);
                float soil=warm*(.32+.68*broad)*exposed;
                c=mix(c,c*vec3(1.12,1.02,.82)+vec3(.026,.015,.004)*soil,soil*.70);
                c*=vec3(1.05,.96,.85)+vec3(.06,.018,-.015)*exposed;
            }else if(weather_kind==2){
                // Rime collects on leaves, moss and brighter stone surfaces,
                // with feathered granular edges, never an opaque snow sheet.
                vec3 cold=c*vec3(.64,.84,1.15)+vec3(.021,.036,.061)*l;
                float grain_cover=smoothstep(.16,.54,l*.68+broad*.25+grain*.14);
                float surface=clamp(.20+growth*.82+warm*.24,0.0,1.0);
                // Sheltered land still experiences global frost; local exposure only modulates accumulation.
                float rime=grain_cover*surface*(.62+.38*exposure)*(1.0-teal*.94);
                vec3 frost_ink=vec3(.65,.77,.84)*(.60+.40*l)+vec3(.05,.06,.07)*grain;
                c=mix(cold,frost_ink,rime*.84);
            }else if(weather_kind==3){
                // Water-darkened pigment and sparse reflective edges, not a
                // flat grey veil. Wet foreground and stone keep their texture.
                c*=mix(vec3(.86,.91,.98),vec3(.60,.72,.84),exposed);
                float edge=smoothstep(.25,.73,l)*(.28+.72*grain)*exposed;
                c+=vec3(.080,.105,.133)*edge*(1.0-teal*.50);
            }else if(weather_kind==4){
                // Low blue ambient light. Only genuine bright teal/known lamp
                // pigments retain local radiance. Character light is separate.
                c*=mix(vec3(.49,.59,.79),vec3(.29,.42,.67),exposed);
                c=mix(c,original*vec3(.64,1.02,1.09)+vec3(.006,.058,.075),teal*.87);
                c=mix(c,original*vec3(1.13,.97,.72),emissive*smoothstep(.22,.64,l));
            }else if(weather_kind==5){
                // Local transition wash: amber foliage and cooler shaded stone
                // coexist. Its slow breath is visual only, never a state timer.
                float ebb=.62+.10*sin(TIME*.22*motion+world.x*.002);
                float shifting=smoothstep(.18,.79,broad*.65+ebb*.35)*exposed;
                c=mix(c*vec3(.76,.87,1.03),c*vec3(1.15,1.00,.75),shifting);
                c=mix(c,l*vec3(1.27,1.03,.68),growth*shifting*.39);
            }
            // Bioluminescent paint remains local through weather changes;
            // protect it from inappropriate yellow or white recolouring.
            if(weather_kind!=4)c=mix(c,original,teal*.66);
            if(emissive>0.0&&weather_kind!=4)c=mix(c,original,emissive*.32*smoothstep(.16,.55,l));
            return clamp(c,vec3(0.),vec3(1.));
        }
        """;
    const string OverlayMasks="""
        uniform int overlay_count=0;
        uniform sampler2D overlay_mask0; uniform vec4 overlay_rect0=vec4(0.);
        uniform sampler2D overlay_mask1; uniform vec4 overlay_rect1=vec4(0.);
        uniform sampler2D overlay_mask2; uniform vec4 overlay_rect2=vec4(0.);
        uniform sampler2D overlay_mask3; uniform vec4 overlay_rect3=vec4(0.);
        float mask_ink(sampler2D image, vec4 rect, vec2 world){
            if(rect.z<=0.||rect.w<=0.)return 1.;
            vec2 q=(world-rect.xy)/rect.zw;
            if(any(lessThan(q,vec2(0.)))||any(greaterThan(q,vec2(1.))))return 1.;
            return 1.-texture(image,q).a;
        }
        float old_ink(vec2 world){
            if(overlay_count==0)return 1.;
            float a=mask_ink(overlay_mask0,overlay_rect0,world);
            if(overlay_count>1)a*=mask_ink(overlay_mask1,overlay_rect1,world);
            if(overlay_count>2)a*=mask_ink(overlay_mask2,overlay_rect2,world);
            if(overlay_count>3)a*=mask_ink(overlay_mask3,overlay_rect3,world);
            return a;
        }
        """;
    internal static void MaskOverlay(ShaderMaterial material,int slot,Texture2D texture,Rect2 bounds)
    {
        if(slot is <0 or >3)throw new ArgumentOutOfRangeException(nameof(slot));
        material.SetShaderParameter("overlay_count",slot+1);
        material.SetShaderParameter("overlay_mask"+slot,texture);
        material.SetShaderParameter("overlay_rect"+slot,new Vector4(bounds.Position.X,bounds.Position.Y,bounds.Size.X,bounds.Size.Y));
    }
    const string Header="shader_type canvas_item;\nrender_mode unshaded;\n";
    const string Border="""
        uniform vec2 border[64];
        uniform int point_count=0;
        varying vec2 local_point;
        void vertex(){local_point=VERTEX;}
        float border_distance(){
            float d=100000.0;
            for(int i=0;i<64;i++){
                if(i>=point_count)break;
                vec2 a=border[i];vec2 b=border[(i+1)%point_count];
                vec2 ab=b-a;
                float u=clamp(dot(local_point-a,ab)/max(dot(ab,ab),0.00001),0.0,1.0);
                d=min(d,length(local_point-(a+ab*u)));
            }
            return d;
        }
        """;
    // Per-instance alpha controls the centre only. The shared material of
    // painted cuts receives the same world-space focus for the entire sector.
    const string Silhouette="""
        uniform vec2 torso=vec2(-100000.0);
        vec4 reveal(vec4 ink,vec2 point){
            if(ink.a<1.0 && torso.x>-99999.0){
                vec2 d=(point-torso)/vec2(48.0,46.0);
                ink.a=mix(ink.a,1.0,smoothstep(.35,1.0,length(d)));
            }
            return ink;
        }
        """;
    const string PlateFragment="""
        uniform vec4 blend_width=vec4(0.0);
        void fragment(){
            vec4 source=texture(TEXTURE,plate_uv(UV));
            float a=1.0;
            // Exact alpha contract of the overlapping sector feather.
            if(blend_width.x>0.0)a*=smoothstep(0.0,blend_width.x,UV.x);
            if(blend_width.y>0.0)a*=smoothstep(0.0,blend_width.y,UV.y);
            if(blend_width.z>0.0)a*=smoothstep(0.0,blend_width.z,1.0-UV.x);
            if(blend_width.w>0.0)a*=smoothstep(0.0,blend_width.w,1.0-UV.y);
            vec2 point=world_origin+UV*world_extent;
            COLOR=vec4(pigment(source.rgb,point),source.a*a*old_ink(point))*plate_ink(point);
        }
        """;
    static readonly Shader Plate=new(){Code=Header+Pigment+OverlayMasks+Silhouette+"""
        varying vec4 modulate_ink;
        void vertex(){modulate_ink=COLOR;}
        vec2 plate_uv(vec2 uv){return uv;}
        vec4 plate_ink(vec2 point){return reveal(modulate_ink,point);}
        """+PlateFragment};
    // Only the authored distant canopy pays for the edge calculation.
    // Fade to the exact original texels at the cut and at the sheet seams.
    static readonly Shader Canopy=new(){Code=Header+Pigment+OverlayMasks+Border+"""
        uniform vec2 canopy_shift=vec2(0.);
        vec4 plate_ink(vec2 point){return vec4(1.);}
        vec2 plate_uv(vec2 uv){
            float weight=smoothstep(0.,64.,border_distance());
            return uv-weight*canopy_shift/world_extent;
        }
        """+PlateFragment};
    static readonly Shader Link=new(){Code=Header+Pigment+Border+"""
        void fragment(){
            vec4 source=texture(TEXTURE,UV);
            COLOR=vec4(pigment(source.rgb,local_point),source.a*smoothstep(0.0,40.0,border_distance()));
        }
        """};
    static readonly Shader Prop=new(){Code=Header+Pigment+OverlayMasks+Silhouette+"""
        uniform float tip_offset=0.;
        uniform float wind_phase=0.;
        uniform float passage_time=-1.;
        uniform float wind_strength=0.;
        uniform bool root_top=false;
        varying vec4 modulate_ink;
        void vertex(){modulate_ink=COLOR;}
        void fragment(){
            // Root anchor remains still. The existing independent foliage
            // movement is absorbed into this shader rather than double applied.
            float span=root_top?UV.y:1.0-UV.y;
            float tip=span*span;
            float weather_wind=weather_kind==3?1.65:weather_kind==5?1.28:weather_kind==2?.48:1.0;
            float t=TIME*motion;
            float wind=(.62*sin(t*.90+wind_phase+UV.y*5.0)+.38*sin(t*.47+wind_phase*1.7+UV.y*3.0));
            // The pressure front travels west to east. Anchor vines at the top.
            if(passage_time>0.){
                float lag=passage_time-7.5-(world_origin.x-2600.)*.0017;
                float gust=smoothstep(0.,2.8,lag)*(1.-smoothstep(3.,10.,lag));
                wind+=gust*(-2.15+.79*sin(3.2*lag+wind_phase+UV.y*2.));
            }
            vec2 uv=UV+vec2(wind*wind_strength*weather_wind*tip*motion,0.0);
            if(uv.x<0.0||uv.x>1.0)COLOR=vec4(0.0);
            else{
                vec4 source=texture(TEXTURE,uv);
                vec2 point=world_origin+UV*world_extent+vec2(tip_offset*span,0.);
                COLOR=vec4(pigment(source.rgb,point),source.a*old_ink(point))*reveal(modulate_ink,point);
            }
        }
        """};
    static readonly Shader Water=new(){Code=Header+Pigment+OverlayMasks+Border+"""
        uniform vec3 passage=vec3(0.,0.,-1.);
        uniform sampler2D shell:source_color,filter_linear,repeat_disable;
        uniform vec4 blend_width=vec4(0.0);
        void fragment(){
            vec4 source=texture(TEXTURE,UV);
            vec2 world=world_origin+UV*world_extent;
            // A physical water surface includes green reflections and darker pools, not just cyan highlights.
            float liquid=max(water_pigment(source.rgb),smoothstep(.007,.085,max(source.g,source.b)-source.r)*.88);
            float t=TIME*motion;
            float edge=border_distance();
            float feather=smoothstep(0.0,18.0,edge)*liquid;
            float near_bank=1.0-smoothstep(24.0,130.0,edge);
            // World-space short wavelets. Never refract a bank or a frozen surface.
            float moving=weather_kind==2?0.:motion*feather;
            float wave_speed=weather_kind==3?1.55:(weather_kind==1?.38:.85);
            float w=t*wave_speed;
            float swell=sin(world.y*.136+w*1.6+sin(world.x*.025+w*.63)*1.8);
            float cross_wave=cos(world.y*.27-world.x*.041-w*2.15);
            float crest=smoothstep(.71,.99,swell*.65+cross_wave*.35);
            vec2 flow=vec2(cross_wave,swell*.82+cross_wave*.37)*moving*wave_speed*1.65;
            vec3 c=pigment(texture(TEXTURE,clamp(UV+flow/world_extent,vec2(0.),vec2(1.))).rgb,world);
            float scatter=pigment_noise(world/vec2(96.,43.)+vec2(-w*.14,0.));
            if(weather_kind==0){
                c+=vec3(.17,.21,.17)*crest*scatter*moving;
                if(passage.z>0.0){
                    vec2 local=UV*vec2(1672.,941.);
                    float swell_age=passage.z;
                    float dist=length((local-vec2(867.,447.))*vec2(1.,2.));
                    float rings=sin((dist-99.*swell_age)*.119+swell*.5+sin(local.x*.017));
                    float wake=smoothstep(6.,9.,swell_age)*(1.-smoothstep(44.,49.,swell_age));
                    c+=vec3(.012,.036,.041)*rings*wake*moving;
                    vec2 mirror=vec2(local.x-passage.x+14.*swell,(572.-local.y)*.88+(347.-passage.y)*.54+17.*cross_wave);
                    vec2 uv_ref=(mirror/1.96+vec2(1678.,458.))/vec2(2172.,724.);
                    vec4 reflection=texture(shell,uv_ref);
                    c=mix(c,reflection.rgb,reflection.a*feather*wake*(.34+.09*cross_wave));
                }
                c+=vec3(.025,.055,.049)*near_bank*feather*(.53+.47*swell);
            }else if(weather_kind==1&&!baked_palette){
                // Apparent drawdown only inside the current water polygons.
                // The visible bed is a coloured dry pigment, not new geometry.
                float dry=smoothstep(.16,.76,.32+near_bank*.46+pigment_noise(world/62.)*.48)*(.65+.35*exposure);
                float value=lum(source.rgb);
                vec3 bed=vec3(.39,.285,.18)*(.42+.70*value)+vec3(.10,.074,.035)*pigment_noise(world/9.);
                c=mix(c,bed,feather*dry*.91);
                c*=mix(vec3(1.),vec3(.92,.93,.91),feather*(1.0-dry)*.32);
            }else if(weather_kind==1&&baked_palette){
                // The authored residual pools are real water even in a dry landscape.
                c+=vec3(.035,.055,.046)*crest*scatter*moving;
            }else if(weather_kind==2&&!baked_palette){
                // Frozen surface, textured pale-blue sheen and faint fractured
                // highlights. Rock/leaf pixels enclosed by a polygon stay rock.
                float frosted=clamp((.91+.09*near_bank)*(.90+.10*exposure),0.0,1.0);
                float n=pigment_noise(world/19.);
                vec3 ice=vec3(.52,.72,.86)*(.80+.30*lum(source.rgb)) + vec3(.085,.095,.105)*n;
                float fissure=pow(1.0-abs(sin(world.x*.019+world.y*.043+pigment_noise(world/65.)*2.7)),27.0);
                fissure*=smoothstep(.46,.79,pigment_noise(world/34.));
                ice+=vec3(.12,.15,.17)*fissure*.76;
                c=mix(c,ice,feather*frosted*.98);
            }else if(weather_kind==3){
                // Rain reflection is masked to water. A moving, broken wet
                // sheen, not a full-screen flash or a changed traversable area.
                vec2 rain=world/vec2(78.,38.);
                vec2 seed=floor(rain);
                float age=fract(t*1.61+hash21(seed));
                vec2 center=.3+.4*vec2(hash21(seed+3.),hash21(seed+17.));
                float ring=abs(length(fract(rain)-center)-.255*age);
                float impact=(1.-smoothstep(.005,.046,ring))*(1.-age)*motion;
                float line=crest*.94+impact*1.7;
                float patches=smoothstep(.38,.81,pigment_noise(world/27.));
                c+=vec3(.10,.16,.20)*line*patches*feather*(.38+.62*exposure);
            }else if(weather_kind==4){
                float glint=crest*scatter*2.4;
                c+=vec3(.015,.06,.082)*feather*glint*.86;
            }else if(weather_kind==5){
                c+=vec3(.24,.145,.05)*feather*scatter*crest;
            }
            float a=1.;
            if(blend_width.x>0.0)a*=smoothstep(0.0,blend_width.x,UV.x);
            if(blend_width.y>0.0)a*=smoothstep(0.0,blend_width.y,UV.y);
            if(blend_width.z>0.0)a*=smoothstep(0.0,blend_width.z,1.0-UV.x);
            if(blend_width.w>0.0)a*=smoothstep(0.0,blend_width.w,1.0-UV.y);
            COLOR=vec4(clamp(c,vec3(0.),vec3(1.)),source.a*a*old_ink(world));
        }
        """};

    ShaderMaterial Material(Shader shader,Vector2 origin,Vector2 size,string region,float foliageBias=0,float light=0)
    {
        var m=new ShaderMaterial{Shader=shader};
        m.SetShaderParameter("weather_kind",(int)State);
        m.SetShaderParameter("exposure",Exposure(region));
        m.SetShaderParameter("motion",reduced?0f:1f);
        m.SetShaderParameter("world_origin",origin);m.SetShaderParameter("world_extent",size);
        m.SetShaderParameter("foliage",foliageBias);m.SetShaderParameter("emissive",light);
        return m;
    }
    static void SetBorder(ShaderMaterial material,Vector2[] p)
    {
        if(p.Length<3)throw new ArgumentException("Polygone météo : au moins 3 sommets.",nameof(p));
        // The shader only feathers the pigment; Polygon2D still clips the
        // exact source geometry even for a very detailed authored outline.
        int count=Math.Min(p.Length,64);var border=new Vector2[64];
        for(int i=0;i<count;i++)border[i]=p[i*p.Length/count];
        material.SetShaderParameter("border",border);material.SetShaderParameter("point_count",count);
    }
    internal ShaderMaterial PlateMaterial(Vector2 origin,Vector2 size,Vector4 feather,string region,bool bakedPalette=false)
    {
        var m=Material(Plate,origin,size,region);m.SetShaderParameter("blend_width",feather);m.SetShaderParameter("baked_palette",bakedPalette);return m;
    }
    internal ShaderMaterial CanopyMaterial(NoOoluthTerrain.Sector s,Vector2[] poly,Vector4 feather)
    {
        var m=Material(Canopy,s.Origin,s.Size,s.RegionId);
        m.SetShaderParameter("blend_width",feather);m.SetShaderParameter("baked_palette",s.BakedClimate);
        SetBorder(m,poly);return m;
    }
    internal ShaderMaterial LinkMaterial(Vector2[] p)
    {
        var m=Material(Link,Vector2.Zero,Vector2.One,"link");SetBorder(m,p);return m;
    }
    internal ShaderMaterial WaterMaterial(Vector2 origin,Vector2 size,Vector2[] waterPolygon,string region,Vector4 feather=default,bool bakedPalette=false)
    {
        var m=Material(Water,origin,size,region);SetBorder(m,waterPolygon);m.SetShaderParameter("blend_width",feather);m.SetShaderParameter("baked_palette",bakedPalette);return m;
    }
    internal ShaderMaterial PropMaterial(Vector2 topLeft,Vector2 size,string region,bool breeze,float phase=0,
        bool rootTop=false,bool foliage=false,bool emissive=false)
    {
        var m=Material(Prop,topLeft,size,region,(foliage||breeze) ? .78f : 0,emissive?1f:0);
        m.SetShaderParameter("wind_phase",phase);m.SetShaderParameter("wind_strength",!reduced&&breeze?.011f:0);
        m.SetShaderParameter("root_top",rootTop);return m;
    }

    // Match character illumination after the existing painted light field is
    // sampled; preserve alpha and enough silhouette readability in darkness.
    internal Color Tint(Color original,string region)
    {
        float k=.40f+.60f*Exposure(region);
        Color multiplier=State switch
        {
            Climate.Drought=>new(1.12f,.96f,.80f),Climate.Frost=>new(.85f,.97f,1.13f),
            Climate.Storm=>new(.75f,.86f,.99f),Climate.Darkness=>new(.68f,.78f,.98f),
            Climate.Transition=>new(.98f,.97f,.92f),_=>Colors.White
        };
        multiplier=Colors.White.Lerp(multiplier,k);
        return new(original.R*multiplier.R,original.G*multiplier.G,original.B*multiplier.B,original.A);
    }
    // When called after PicturalCharacterLight.Apply, the local rim still
    // reflects the same source but no longer pretends the sun is bright at night.
    internal void ApplyCharacter(Sprite2D sprite,string region)
    {
        sprite.Modulate=Tint(sprite.Modulate,region);
        if(State is not (Climate.Darkness or Climate.Storm)||sprite.Material is not ShaderMaterial m||
            m.Shader?.Code.Contains("uniform float sun",StringComparison.Ordinal)!=true)return;
        float shade=State==Climate.Darkness?.26f:.66f;
        float sun=m.GetShaderParameter("sun").AsSingle();
        m.SetShaderParameter("sun",sun*shade);
    }
    internal Color MoteTint(Color original,string region)=>State switch
    {
        Climate.Drought=>new(.91f,.65f,.30f,original.A*.76f),
        Climate.Frost=>new(.58f,.78f,.95f,original.A*.72f),
        Climate.Storm=>new(.58f,.73f,.80f,original.A*.48f),
        Climate.Darkness=>new(.28f,.91f,.91f,Math.Min(1,original.A*1.65f)),
        Climate.Transition=>new(.98f,.67f,.33f,original.A),_=>original
    };
    internal Color LanternTint(Color original,string region)
    {
        float power=State switch
        {Climate.Darkness=>2.30f,Climate.Storm=>1.35f,Climate.Frost=>1.23f,Climate.Drought=>.74f,_=>1f};
        return new(original.R,original.G,original.B,Math.Min(.54f,original.A*power));
    }

    // One bounded CanvasItem, anchored to the common world and above scenery,
    // below the GUI. No per-drop nodes/physics, no per-sector weather system.
    internal void AttachParticles(Node2D parent)
    {
        if(particles is not null)return;
        particles=new Node2D{Name="MétéoNoOoluth",ZIndex=3150,Visible=false};
        particles.Draw+=DrawParticles;parent.AddChild(particles);
    }
    internal void Update(float dt,Rect2 visibleWorld,bool localAmbient,Func<Vector2,string> getRegion,Func<Vector2,Climate>? getClimate=null)
    {
        visible=visibleWorld;ambient=localAmbient;regionAt=getRegion;climateAt=getClimate;
        if(!reduced){elapsed+=Math.Max(0,dt);}
        if(particles==null)return;
        particles.Visible=ambient&&!reduced&&!IsCalm&&visible.Size.X>0&&visible.Size.Y>0;
        if(particles.Visible)particles.QueueRedraw();
    }
    static float Hash(int x,int y,int salt)
    {
        unchecked
        {
            uint n=(uint)x*0x85ebca6bu^(uint)y*0xc2b2ae35u^(uint)salt*0x9e3779b9u;
            n^=n>>16;n*=0x7feb352du;n^=n>>15;n*=0x846ca68bu;n^=n>>16;
            return (n&0x00ffffffu)/16777216f;
        }
    }
    void DrawParticles()
    {
        if(particles is not {} p||regionAt is null||reduced||!ambient||IsCalm)return;
        // Advect whole seed fields. Start the scan at the inverse-translated
        // viewport, so a flake never jumps back by a cell at the end of a period.
        bool precipitation=State is Climate.Storm or Climate.Frost;
        int layers=precipitation?3:1;
        Rect2 clip=visible.Grow(62);
        for(int layer=0;layer<layers;layer++)
        {
            float depth=layer*.5f;
            float nominal=State switch{Climate.Storm=>105,Climate.Frost=>120,Climate.Darkness=>145,Climate.Transition=>140,_=>124};
            // Do not rescale the seed field when the camera zooms.
            float cell=nominal*(1+.46f*depth);
            Vector2 speed=State switch
            {
                Climate.Storm=>new(-169-118*depth,440+271*depth),
                Climate.Frost=>new(-12-22*depth,34+61*depth),
                Climate.Transition=>new(24,7),
                _=>Vector2.Zero
            };
            Vector2 shift=speed*elapsed;
            Vector2 lo=(clip.Position-shift-Vector2.One*55)/cell,hi=(clip.End-shift+Vector2.One*55)/cell;
            int budget=480/layers;
            float density=Mathf.Min(1,budget*.83f*cell*cell/(clip.Size.X*clip.Size.Y));
            for(int y=Mathf.FloorToInt(lo.Y);y<=Mathf.CeilToInt(hi.Y)&&budget>0;y++)
            for(int x=Mathf.FloorToInt(lo.X);x<=Mathf.CeilToInt(hi.X)&&budget>0;x++)
            {
                int salt=layer*7;
                if(Hash(x,y,salt+4)>density)continue;
                float a=Hash(x,y,salt+1),b=Hash(x,y,salt+2),c=Hash(x,y,salt+3),phase=c*Mathf.Tau;
                Vector2 q=new Vector2(x+a,y+b)*cell+shift;
                if(State==Climate.Storm)q.X+=12*Mathf.Sin(elapsed*1.6f+phase);
                else q+=new Vector2(Mathf.Sin(elapsed*(.44f+b*.49f)+phase)*(State==Climate.Frost?19+26*depth:14),
                    Mathf.Cos(elapsed*.71f+phase)*(State==Climate.Transition?21:10));
                if(!clip.HasPoint(q)||climateAt!=null&&climateAt(q)!=State)continue;
                string region=regionAt(q);
                if(region=="city")continue;
                float exp=Exposure(region);
                if(c>.34f+.64f*exp&&State!=Climate.Darkness)continue;
                switch(State)
                {
                case Climate.Storm:
                    var tail=q+speed*(.032f+.029f*b);
                    p.DrawLine(q,tail,new Color(.68f,.84f,.97f,(.13f+.17f*a)*(.42f+.58f*exp)),.65f+.81f*depth,true);
                    break;
                case Climate.Drought:
                    p.DrawCircle(q,.9f+1.6f*b,new Color(.92f,.65f,.30f,(.11f+.18f*a)*exp),true);break;
                case Climate.Frost:
                    float radius=.86f+depth*1.83f+b*.66f;
                    float opacity=(.29f+.31f*a)*(.42f+exp*.58f)*(.81f+.19f*Mathf.Sin(phase+elapsed*1.23f));
                    p.DrawCircle(q,radius*1.85f,new Color(.62f,.81f,1,opacity*.19f),true,-1,true);
                    p.DrawCircle(q,radius,new Color(.88f,.95f,1,opacity),true,-1,true);
                    break;
                case Climate.Darkness:
                    float glow=(.56f+.44f*Mathf.Sin(elapsed*.73f+phase))*(.23f+.29f*a);
                    p.DrawCircle(q,5f+2*b,new Color(.13f,.61f,.68f,glow*.13f),true);
                    p.DrawCircle(q,1f+1.1f*b,new Color(.52f,.96f,.95f,glow),true);break;
                case Climate.Transition:
                    // A tiny tapered warm leaf, rotating as it drifts. No
                    // giant decorative confetti or collisions attached to it.
                    Vector2 axis=Vector2.FromAngle(phase+Mathf.Sin(elapsed*.8f+phase)*.7f)*(2.2f+1.8f*a);
                    Vector2 n=axis.Orthogonal()*.33f;
                    // Triangulate in leaf-local coordinates; large world offsets
                    // destroy precision for a two-pixel polygon in Compatibility.
                    p.DrawSetTransform(q);
                    p.DrawColoredPolygon([-axis,n,axis,-n],new Color(.83f,.52f,.19f,.32f+.27f*b));
                    p.DrawSetTransform(Vector2.Zero);
                    break;
            }
                budget--;
            }
        }
    }

    internal static void Verify()
    {
        string[] names=["accalmie","sécheresse","gel","orage","obscurité","transition"];
        for(int i=0;i<names.Length;i++)
            if(Preview(["--noooluth-weather="+names[i]])!=(Climate)i)throw new Exception("Aperçu météo inconnu : "+names[i]);
        if(Preview([])!=Climate.Calm||Preview(["--noooluth-weather=autre"])!=Climate.Calm||
           !(Exposure("canopy")<Exposure("crags")&&Exposure("city")<Exposure("crags")&&Exposure("massif")>Exposure("canopy")))
            throw new Exception("Météo visuelle : état par défaut / exposition.");
        var c=new Color(.72f,.81f,.86f,.6f);var poly=new Vector2[]{new(0,0),new(60,0),new(70,80),new(0,75)};
        foreach(var climate in Enum.GetValues<Climate>())
        {
            var w=new NoOoluthWeather(true,climate);
            var plate=w.PlateMaterial(new(20,30),new(180,110),new(.12f,.08f,0,0),"canopy");
            var water=w.WaterMaterial(new(20,30),new(180,110),poly,"marsh",new(.12f,.08f,.12f,.08f));
            var prop=w.PropMaterial(Vector2.Zero,new(180,110),"canopy",true,foliage:true);
            var link=w.LinkMaterial(poly);
            if(plate.GetShaderParameter("weather_kind").AsInt32()!=(int)climate||
                plate.GetShaderParameter("blend_width").AsVector4()!=new Vector4(.12f,.08f,0,0)||
                water.GetShaderParameter("blend_width").AsVector4()!=new Vector4(.12f,.08f,.12f,.08f)||
                water.GetShaderParameter("point_count").AsInt32()!=poly.Length||link.GetShaderParameter("point_count").AsInt32()!=poly.Length||
                plate.GetShaderParameter("motion").AsSingle()!=0||water.GetShaderParameter("motion").AsSingle()!=0||
                prop.GetShaderParameter("wind_strength").AsSingle()!=0||w.Tint(c,"crags").A!=c.A)
                throw new Exception("Météo visuelle : masque d’eau, plume de bord ou mouvement réduit.");
            if(climate==Climate.Calm&&w.Tint(c,"canopy")!=c)throw new Exception("Le calme doit préserver l’éclairage existant.");
        }
        GD.Print("NOOOLUTH_WEATHER_VISUAL_OK : six états visuels, masques, exposition, lumière, mouvement réduit.");
    }
}
