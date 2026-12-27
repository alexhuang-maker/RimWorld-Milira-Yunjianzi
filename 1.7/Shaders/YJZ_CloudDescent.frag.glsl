#version 450
layout(location = 1) in vec2 vUv;
layout(location = 0) out vec4 outColor;
layout(set = 2, binding = 0) uniform MaterialUniforms
{
    vec4 _Color;
    vec4 _Footprint;
    vec4 _Motion;
    vec4 _CloudScale;
} sky;
layout(set = 2, binding = 1) uniform sampler2D _MainTex;

float hash(vec2 p){
    vec3 q=fract(p.xyx*vec3(.1031,.1030,.0973));
    q+=dot(q,q.yzx+33.33);
    return fract((q.x+q.y)*q.z);
}
float noiseAt(vec2 v){
    vec2 p=floor(v),d=fract(v);
    d=d*d*(3.-2.*d);
    return mix(mix(hash(p),hash(p+vec2(1,0)),d.x),
               mix(hash(p+vec2(0,1)),hash(p+1.),d.x),d.y);
}
// Same order as CaptureCloud: fifteen columns, five cells per column.
float covered(ivec2 p){
    if(p.x<0 || p.x>=15 || p.y<0 || p.y>=5)return 0.;
    int i=p.x*5+p.y;
    return float((int(sky._Footprint[i/20])>>(i%20))&1);
}
float silhouette(vec2 cell,float cloud){
    ivec2 id=ivec2(floor(cell));
    if(covered(id)<.5)return 0.;
    vec2 q=fract(cell);
    vec2 side=step(vec2(.5),q)*2.-1.;
    vec2 dist=min(q,1.-q);
    // Feather only against occluded neighbours, never between open cells.
    float x=dist.x+covered(id+ivec2(int(side.x),0));
    float y=dist.y+covered(id+ivec2(0,int(side.y)));
    return smoothstep(.02,.39+.49*cloud,min(x,y));
}
void main(){
    bool vertical=sky._Motion.w>.5;
    float t=sky._Motion.y;
    float fall=clamp(1.+t,0.,1.), ebb=max(0.,t);
    float strike=exp2(-t*t*40.);
    vec2 p=vertical?vUv.yx:vUv;
    // Keep the occlusion mask at world scale while the cloud opens.
    vec2 cells=(.5+(p-.5)*sky._CloudScale.xy)*vec2(15.,5.);
    float unfurl=1.-sky._CloudScale.z;
    float roll=noiseAt(cells*.69+vec2(-.41,1.1)*t);
    float n=noiseAt(cells*1.81+roll+vec2(.76,.81)*t);
    vec2 border=min(p,1.-p);
    float rim=min(border.x,border.y);
    float edge=silhouette(cells,roll)*smoothstep(.0,.03+.12*unfurl,rim+unfurl*(n-.54)*.085);
    if(edge<=0.)discard;

    // Keep the gold leaf curls intact in flight, then roll them outwards
    // and tear the paint into fine wisps on the ground.
    vec2 uv=p-.5;
    // New strands emerge at the flanks as the centre rolls outwards.
    uv.x*=1.022-.49*unfurl-.041*ebb;
    uv.y*=.575+.052*(1.-fall)-.046*strike+.017*ebb;
    uv.y+=unfurl*(.16*uv.x*uv.x+.045*(roll-.5));
    uv+=vec2(roll-.5,n-.5)*vec2(.012,.029)*(1.+3.5*ebb);
    uv.y+=.012*sin(cells.x*1.5-t*3.)-.027*ebb;
    vec4 pigment=texture(_MainTex,clamp(vec2(.5+uv.x,.5-uv.y),.001,.999));
    float value=dot(pigment.rgb,vec3(.24,.66,.10));
    vec3 honey=mix(vec3(.44,.23,.066),vec3(.93,.61,.18),smoothstep(.38,.73,value));
    honey=mix(honey,vec3(.98,.83,.43),smoothstep(.71,.92,value));
    // A few quieter, reverse-curling wisps fill the gaps. No flat wash
    // between the cloud and the bounding edge of its footprint.
    vec2 back=.5-uv*vec2(.94,.79)+vec2(.029*(n-.5),.12*(roll-.5)-.05*t);
    float breath=texture(_MainTex,clamp(back,.001,.999)).a;
    float wisp=breath*(.03+.23*smoothstep(.31,.90,roll+.28*(n-.5)));
    float body=smoothstep(.02,.89,pigment.a)*(.24+.54*value);
    float vapor=mix(wisp,body,smoothstep(.02,.93,pigment.a));
    honey=mix(vec3(.96,.70,.23),honey,smoothstep(.04,.92,pigment.a));
    float dissolve=1.-smoothstep(.27,.97,ebb+.49*(roll-.5)+.37*(n-.5));
    float opacity=vapor*(.48+.12*fall+.10*strike)*dissolve;

    // Sparse sinking grains, stretched with velocity and still on contact.
    vec2 g=(vertical?cells.yx:cells)*vec2(2.8,1.7)+vec2(.14*roll,3.*fall*fall+.9*ebb);
    float h=hash(floor(g));
    vec2 d=fract(g)-vec2(.22+.54*h,.5);
    d*=vec2(10.,mix(3.1,8.,max(strike,step(0.,t))));
    float fleck=smoothstep(.71,.95,h)*exp2(-dot(d,d))*dissolve*smoothstep(.07,.32,vapor)*sky._CloudScale.z;
    vec3 color=mix(honey,vec3(.99,.85,.43),fleck);
    float alpha=edge*sky._Color.a*min(.52,opacity+.42*fleck);
    if(alpha<.006)discard;
    outColor=vec4(color,alpha);
}
