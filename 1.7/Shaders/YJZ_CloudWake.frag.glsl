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

// Transverse coordinate, distance along the stroke, and phase are independent.
// 0 thread, 1 travelling cut, 2 aurora, 4 split ray, 5 solar beam, 6 banked wind.
void main() {
    float s=vUv.y,x=vUv.x*2.-1.;
    float time=sky._Motion.x,age=sky._Motion.y,mode=sky._Motion.z;
    float lengthScale=sky._Motion.w;
    vec3 core=vec3(1.,.98,.93),wash=sky._Color.rgb,edge=sky._Accent.rgb;
    float lift=s*(1.-s)*4.;
    if(mode>5.5) {
        float drift=x+.53*lift-.19+.07*sin(7.*s-time*4.);
        float strand=soft(drift/.064)+.61*soft((drift+.21*lift)/.048);
        emitLight(wash*(.51*soft(drift/.28)+strand)+edge*.31*strand,lift*lift);
        return;
    }
    if(mode>4.5) {
        float phase=s*lengthScale*1.6-time*11.;
        float ribbon=sin(phase*.56)*lift;
        float taper=.66+.34*lift;
        float fine=soft(x/(.084*taper));
        float silk=soft((x+.22*ribbon)/.039)*(.63+.34*cos(phase));
        float wind=soft((x-.07*ribbon)/.32)*(.29+.08*sin(phase*1.2));
        float glint=soft((s-age*1.47)*8.)*soft(x/.22);
        emitLight(wash*(wind+.61*fine)+edge*(silk+.67*fine)+core*(.37*fine+.38*glint),
            taper*smoothstep(0.,.065,lift));
        return;
    }
    if(mode>3.5) {
        // Same quadratic centreline as the moving head. Use one continuous
        // surface so no gaps open at the joins when viewed at normal zoom.
        float turn=time*4.2-12.*s;
        float d=x-lengthScale*lift;
        float silk=soft((d-.035*sin(turn)*lift)/.019)+soft((d+.056*cos(turn*.7)*lift)/.014);
        float streak=soft(d/.029);
        float cloud=soft(d/.115)*(.43+.31*sin(turn*.55));
        float glow=soft((age-s)*11.);
        float visible=smoothstep(-.026,.019,age-s)*smoothstep(0.,.08,lift);
        emitLight(edge*(.29*silk+.5*cloud)+wash*(cloud+streak)+core*(.8*streak+.83*glow*soft(d/.117)),visible);
        return;
    }
    float veil=1.-smoothstep(.76,1.,abs(x));
    float roll=time*3.8-s*lengthScale*2.6;
    float ripple=sin(roll)*.67+sin(roll*1.85+time)*.33;
    vec2 samplePos=vec2(x*3.2,s*lengthScale*1.6-time*1.6);
    float mist=grain(samplePos+grain(samplePos*.74+time)*1.7)*.63+grain(samplePos*2.2)*.37;
    bool column=mode>1.5 && mode<2.5;
    float progress=1.-(1.-age)*(1.-age);
    float center=column?.14*sin(roll*.67)*lift:(mode<.5?.021:.062)*ripple*lift;
    float y=x-center;
    float spread=column?(.46-.31*s):(.051+.17*lift);
    float turbulence=(mist-.5)*spread;
    float cloud=soft((y+turbulence)/spread)*(.17+mist*.58);
    float filament=soft((y-.55*turbulence)/(.022+.016*mist));
    float silk=soft((y+turbulence+.17*lift*sin(roll))/.031)
              +soft((y-.13*lift*cos(roll*.72))/.018);
    float head=soft((s-progress)*max(7.,lengthScale*2.4));
    float trail=smoothstep(-.12,.018,progress-s)*soft((s-progress)*2.65);
    float amp=.35+.65*lift;
    float flow=.53+.47*sin(roll*.68);
    vec3 light;
    if(column) {
        float reed=soft((y+.35*lift*sin(roll*.62)+turbulence)/.048);
        light=(.38*filament+.43*silk+.32*reed)*wash+cloud*(wash+edge*.75);
        light+=core*.69*soft(y/.061)*soft((s-.18)*6.);
        amp*=pow(1.-s,.53)*1.5;
    } else if(mode<.5) {
        light=core*(.45+.29*flow)*filament+wash*(cloud+.28*silk)+edge*.52*flow*silk;
    } else {
        light=(core*filament*.94+wash*(cloud*1.31+.35*silk)+edge*silk*.32)*(.12+trail);
        light+=head*(wash*soft(y/.36)+core*soft(y/.083)*1.15);
    }
    // Pinpricks detach from the edge, maintaining the direction of the cast.
    vec2 cell=vec2(x*5.,s*max(3.,lengthScale*2.)-time*2.7);
    float h=rnd(floor(cell));
    vec2 dust=fract(cell)-vec2(.18+.65*h,.5);
    float speck=soft(dust.x*15.)*soft(dust.y*4.6)*smoothstep(.6,.92,h);
    light+=mix(core,edge,h)*speck*(column?1.3:.5+head)*soft(x*1.8);
    emitLight(light,amp*veil*smoothstep(0.,.055,lift));
}
