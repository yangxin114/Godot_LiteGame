shader_type canvas_item;
render_mode unshaded;
uniform float wake : hint_range(0,1);
uniform float pulse : hint_range(0,1);

uniform float snowfall;
uniform float rainfall;
void fragment(){
    vec2 p=UV*vec2(800.,450.);
    float t=TIME;
    vec2 q=p-vec2(655.,165.);
    float inside=(1.-smoothstep(23.,29.,abs(q.x)))*(1.-smoothstep(39.,47.,abs(q.y)));
    float fog=sin(q.y*.21+t*1.8)+sin(q.x*.32-q.y*.09-t*1.1);
    float pool=smoothstep(225.,235.,p.y)*(1.-smoothstep(325.,422.,p.y));
    float reflection=exp(-abs(p.x-655.)*.021)+exp(-abs(p.x-400.)*.021);
    vec2 uv=UV;
    uv.x+=inside*(.001+.0018*wake)*fog;
    uv.x+=pool*reflection*.002*sin(floor(p.y*.65)*13.+t*2.);
    vec3 c=texture(TEXTURE,uv).rgb;
    c=mix(c,c*vec3(.84,.96,1.09)+vec3(.037,.051,.062)*pool,snowfall);
    c*=1.-.075*rainfall;
    float glow=exp(-length(q*vec2(.025,.015)));
    float fissure=exp(-abs(q.x+fog)*(.6-.38*wake))*inside;
    vec3 jade=vec3(.39,.87,.76);
    c+=jade*(inside*(.045+.018*fog)+glow*(.08+.4*wake+.07*sin(t*1.8))+fissure*(.13+wake*.68));
    c+=jade*pool*exp(-abs(q.x)*.045)*wake*.18;
    c+=vec3(.96,.43,.13)*(.13+.04*sin(t*2.1)+.016*sin(t*11.)+pulse*.21)*exp(-distance(p,vec2(400.,100.))*.028);
    c*=1.-.26*smoothstep(.36,.72,length(UV-.5));
    COLOR=vec4(c,1.);
}