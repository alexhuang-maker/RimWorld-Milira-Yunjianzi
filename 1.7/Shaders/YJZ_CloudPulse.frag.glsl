#version 450
layout(location = 1) in vec2 vUv;
layout(location = 0) out vec4 outColor;
layout(set = 2, binding = 0) uniform MaterialUniforms
{
    vec4 _Color;
    vec4 _Accent;
    vec4 _Motion;
} sky;

float rnd(vec2 p) {
    vec2 a=fract(p*vec2(.3571,.8473));
    a+=dot(a,a.yx+17.9);
    return fract(a.x*a.y*9.2);
}
float grain(vec2 p) {
    vec2 i=floor(p),f=fract(p);
    f=f*f*(3.0-2.0*f);
    return mix(mix(rnd(i),rnd(i+vec2(1,0)),f.x),
               mix(rnd(i+vec2(0,1)),rnd(i+vec2(1)),f.x),f.y);
}
float soft(float d) {return exp2(-d*d);}
void emitLight(vec3 c,float a) {
    // Straight alpha keeps coincident traces in the same gamut as a single trace.
    // High energy tightens the core without turning overlapping attacks white.
    float intensity=max(max(c.r,c.g),c.b);
    float opacity=sky._Color.a*a*min(.78,1.-exp2(-2.6*intensity));
    if(opacity<.006)discard;
    vec3 hue=mix(sky._Color.rgb,c/max(intensity,.001),.46);
    float core=smoothstep(.35,1.55,intensity);
    vec3 pigment=mix(hue*.76,hue*.83+vec3(.095,.083,.062),core);
    outColor=vec4(min(pigment,vec3(.88,.89,.9)),opacity);
}

// 0 condensation, 1 outgoing current, 3 crescent, 5 converging shards, 6 star.
void main() {
    vec2 p=vUv*2.-1.;
    float r=length(p);
    if(r>=1.)discard;
    float time=sky._Motion.x,age=sky._Motion.y,kind=sky._Motion.z;
    float spin=sky._Motion.w;
    vec3 rim=sky._Color.rgb,fringe=sky._Accent.rgb,hot=vec3(1.,.98,.94);
    vec2 d=p/max(r,.0005);
    float theta=atan(d.y,d.x+.00001);
    if(kind>5.5){
        float axes=soft(p.x*13.)*soft(p.y*2.3)+soft(p.y*16.)*soft(p.x*3.4);
        float spark=soft((abs(p.x)+abs(p.y)*.62)*4.8);
        emitLight(rim*(axes+spark)+fringe*(.43*soft(2.7*r))+hot*spark,
            (.76+.24*sin(age*10.))*smoothstep(1.,1.4,2.-r));
        return;
    }
    if(kind>4.5){
        // Stagger two banks of tapered, broken brush strokes. Each uses a
        // different bearing and folds into the side of the replenished shield.
        float turn=theta+.5*age+.23*sin(3.*theta+time*.8);
        vec3 shards=vec3(0.);
        for(int i=0;i<2;i++) {
            float layer=float(i);
            float band=(turn+3.141593+layer*.58)*(i==0?1.114085:1.750704);
            float h=rnd(vec2(mod(floor(band),i==0?7.:11.),3.71+layer));
            float k=rnd(vec2(2.43,h*12.));
            float phase=clamp((age-.29*k)/(.54+.25*h),0.,1.);
            float flight=phase*phase*(3.-2.*phase);
            float pos=mix(.91-.19*h,.34+.09*k,flight);
            float along=(r-pos)/(.076+h*.128);
            float across=fract(band)-.5+.29*(k-.5);
            across+=along*(.18+.16*k)-along*along*.055;
            float v=grain(p*19.+vec2(time*2.,-time*1.4));
            float taper=smoothstep(-1.,-.21,along)*(1.-smoothstep(-.42,1.,along));
            float cut=across+(.38-v)*.068;
            float width=.015+taper*(.064+.082*h);
            float body=soft(cut/width)*taper;
            float lip=soft((cut-.047*taper)/.021)*taper;
            float thread=soft((cut+.10*taper)/.031)*taper*v;
            vec3 glass=mix(rim,fringe,.15+.69*k*k);
            float alpha=sin(3.14159*phase)*(.55+.42*h)*(1.-.38*layer);
            shards+=(glass*(body*(.66+.76*v)+.47*thread)+hot*(.86*lip+.23*body))*alpha;
        }
        vec2 field=p*vec2(9.,8.)+d*(age*2.9);
        vec2 spot=fract(field)-.5;
        float h=rnd(floor(field));
        float sparks=smoothstep(.57,.88,h)*soft(spot.x*8.)*soft(spot.y*5.);
        shards+=mix(rim,fringe,h)*sparks*soft((r-.9+age*.58)*5.)*sin(age*3.14159);
        emitLight(shards,smoothstep(.26,.42,r)*(1.-smoothstep(.86,1.,r)));
        return;
    }
    float sweep=time*2.71+spin;
    float t=sweep-r*5.7;
    vec2 flow=mat2(cos(t),sin(t),-sin(t),cos(t))*p;
    float n=grain(flow*4.7+time*.57)*.68+grain(flow*10.3-time*.43)*.32;
    float ray=sin(theta*3.+t*1.55+3.8*n);
    float wave=.95+.04*ray;
    vec3 light=vec3(0.);
    float u=1.-(1.-age)*(1.-age);
    if(kind<.5) {
        float spikes=soft(p.x*38.)*soft(p.y*3.4)+soft(p.y*49.)*soft(p.x*2.3);
        float blush=soft(r*3.7)*(.83+.17*sin(4.7*time));
        light=hot*(spikes*.73+1.4*soft(r*11.))+rim*blush+fringe*(.6*soft(r*2.2)*n);
        light+=rim*.43*soft((r-.33-.08*ray)*19.)*pow(n,2.);
    } else if(kind<2.5) {
        float x=r-(.09+.79*u)*wave;
        float inner=soft((x+.10*ray)*9.);
        float streak=soft(x*36.)*(.07+.93*smoothstep(.18,.87,n));
        vec3 vapor=fringe*(.16+.84*n)*soft((x+.08)*6.2)*smoothstep(-.04,.12,-x);
        light=hot*streak*.71+rim*inner*(.32+n*.28)+vapor;
    } else {
        float eye=theta+spin;
        float facing=.5+.5*cos(eye);
        float cut=r-(.72+.12*cos(eye)+.026*ray);
        light=(hot*soft(cut*47.)+rim*soft(cut*13.)+fringe*soft((cut+.12)*9.)*n)*pow(facing,2.1);
        light+=rim*soft((cut+.19-.035*ray)*58.)*facing*n;
    }
    vec2 lattice=vec2(theta*3.82,r*8.-time*1.37);
    float h=rnd(floor(lattice)+.372);
    vec2 jitter=fract(lattice)-vec2(h,.5);
    float sparks=smoothstep(.63,.89,h)*soft(jitter.x*10.)*soft(jitter.y*5.);
    light+=mix(fringe,hot,h)*sparks*smoothstep(.24,.62,r)*.64;
    emitLight(light,1.-smoothstep(.85,1.,r));
}
