shader_type canvas_item;
render_mode unshaded;
uniform sampler2D atlas : source_color, filter_nearest, repeat_disable;
uniform sampler2D objects : source_color, filter_nearest, repeat_disable;
uniform sampler2D field : filter_linear, repeat_disable;
uniform sampler2D marks : filter_linear, repeat_disable;

const vec2 extent = vec2(1536.,1152.);
float hash(vec2 v){
    vec3 q=fract(v.xyx*vec3(.1031,.1030,.0973));
    q+=dot(q,q.yzx+33.33);
    return fract((q.x+q.y)*q.z);
}
float grain(vec2 p){
    vec2 a=floor(p), t=smoothstep(vec2(0.),vec2(1.),fract(p));
    return mix(mix(hash(a),hash(a+vec2(1,0)),t.x),mix(hash(a+vec2(0,1)),hash(a+1.),t.x),t.y);
}
// Mirrored continuation makes the boundary texels identical. Each material
// has a different period; sampling stays on the logical world pixel grid.
vec3 swatch(vec2 p,vec2 quadrant){
    vec2 st=1.-abs(mod(p,2.)-1.);
    return texture(atlas,quadrant*.5+.007+st*.486).rgb;
}
void fragment(){
    vec2 p=floor(UV*extent)+.5;
    vec2 cell=floor(p/32.);
    vec2 local=mod(p,32.)-16.;
    vec4 tag=texture(marks,(cell+.5)*32./extent);
    float fine=hash(floor(p/2.));
    float rough=grain(p/6.)-.5;
    float large=grain(p/94.)-.5;
    float wear=rough*.24+(fine-.5)*.09;
    vec4 coverage=texture(field,p/extent);
    vec4 south=texture(field,(p-vec2(4,10))/extent);
    vec4 north=texture(field,(p+vec2(1,5))/extent);
    vec2 drift=vec2(grain(p/61.),grain(p/39.))*19.;
    vec2 soil=(p+drift)/337.;
    float patch=smoothstep(.32,.68,grain(p/57.));
    vec3 moss=mix(swatch(soil,vec2(0)),swatch(soil.yx+vec2(.46,.29),vec2(0)),patch);
    moss=mix(moss,vec3(.135,.165,.16),.17);
    vec2 tar=(p+drift*.4)/388.;
    vec3 road=mix(swatch(tar,vec2(1,0)),swatch(tar.yx+.58,vec2(1,0)),smoothstep(.33,.66,grain(p/83.)));
    vec2 canopy=(p+drift)/279.;
    // Break the mirror axes at rock silhouettes with a second canopy sample.
    vec2 near_fold=abs(fract(canopy+.5)-.5);
    float branch=smoothstep(.07,.25,min(near_fold.x,near_fold.y)+.08*rough);
    vec3 forest=mix(swatch(canopy.yx*vec2(.93,1.21)+vec2(.32,.54),vec2(0,1)),
                    swatch(canopy,vec2(0,1)),branch);
    vec3 masonry=swatch((p+vec2(4,21))/vec2(303,294),vec2(1));
    float r=max(coverage.r,coverage.a*.92)+wear;
    vec3 base=mix(moss,road*1.17,smoothstep(.32,.59,r));
    // Eroded shoulder with a dark joint and a broken gravel lip.
    base*=1.-.32*(1.-smoothstep(.02,.16,abs(r-.4)));
    base+=vec3(.076,.07,.046)*step(.58,fine)*(1.-smoothstep(.01,.08,abs(r-.56)));
    float stripe=max(step(.9,tag.r)*step(abs(local.y),2.)*step(abs(local.x),12.),
                     tag.g*step(abs(local.x),2.)*step(abs(local.y),12.));
    base=mix(base,vec3(.76,.56,.29),stripe*smoothstep(.14,.7,fine+rough)*.82);
    float w=coverage.b+wear*.28;
    float wood=coverage.g+wear*1.12+(forest.g-.15)*.43;
    float shadow=max(south.g,south.b);
    base*=1.-.53*smoothstep(.14,.79,shadow);
    float foot=texture(marks,(p-vec2(2.,14.))/extent).b;
    float contact=texture(marks,(p-vec2(0.,21.))/extent).b;
    base*=1.-.58*smoothstep(.08,.88,foot)-.29*smoothstep(.19,.93,contact);
    if(tag.r>.4 && tag.r<.6) base+=vec3(.23,.095,.021)*(1.-smoothstep(0.,16.,length(local)));
    // A chipped coping, recessed face and damp base share the same footprint.
    vec3 wall=masonry*(.78+.48*smoothstep(.44,.72,north.b));
    wall+=vec3(.20,.19,.15)*smoothstep(.51,.64,w)*(1.-smoothstep(.37,.52,south.b));
    wall*=.56+.44*smoothstep(.27,.58,north.b);
    base=mix(base,wall,smoothstep(.44,.51,w));
    base=mix(base,forest*(.78+.32*north.g),smoothstep(.39,.49,wood));
    // Recessed timber shutter on the painted dark wall cells.
    if(tag.a>.45 && tag.a<.55){
        float x=mod(p.x,32.);
        float seam=mod(x,8.);
        float rim=step(seam,1.);
        float rail=step(mod(p.y+3.,32.),5.);
        vec3 timber=vec3(.23,.143,.107)*(.68+.46*grain(vec2(floor(p.x/2.),p.y/26.)));
        timber=mix(timber,masonry*.55,.32)*(1.-.68*rim);
        timber*=.6+.5*grain(p/16.);
        float side=texture(marks,(p+vec2(12.,0.))/extent).a*texture(marks,(p-vec2(12.,0.))/extent).a;
        timber*=.48+.52*smoothstep(.065,.24,side);
        timber=mix(timber,vec3(.083,.092,.101)+.18*masonry,rail);
        timber+=vec3(.28,.19,.09)*step(mod(p.y+2.,32.),1.)*step(mod(x,16.),2.);
        timber+=vec3(.12,.095,.065)*step(mod(p.y+3.,32.),1.);
        float recess=smoothstep(.48,.81,south.b);
        base=mix(base,timber,recess);
    }
    if(tag.a>.8){
        vec2 q=local;
        q.x*=hash(cell)>.5?1.:-1.;
        vec4 rock=texture(objects,(vec2(224.,32.)+q*1.98)/vec2(256.,128.));
        base*=1.-.61*(1.-smoothstep(5.,17.,length((local-vec2(0,9))*vec2(1,2))));
        base=mix(base,rock.rgb*.88,rock.a);
    }
    COLOR=vec4(base*(1.+large*.24)*vec3(.94,1.,1.025),1.);
}
