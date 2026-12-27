#version 450
layout(location = 1) in vec2 vUv;
layout(location = 0) out vec4 outColor;
layout(set = 2, binding = 0) uniform MaterialUniforms
{
    vec4 _Color;
    vec4 _Accent;
    vec4 _Motion;
} sky;

// Build a single translucent silhouette. Overlapping roof, glass and currents
// never add their brightness to the battlefield or to another cast.
layout(set = 2, binding = 1) uniform sampler2D _MainTex;
vec4 ink=vec4(0.);
const vec3 gold=vec3(.98,.68,.24);
const vec3 silk=vec3(.99,.86,.56);
const vec3 ice=vec3(.56,.94,.92);
float halo(float d){return exp2(-d*d);}
void paint(vec3 c,float a){
    a=clamp(a,0.,1.);
    ink=ink*(1.-a)+vec4(c*a,a);
}
float rand2(vec2 p){
    vec3 q=fract(p.xyx*vec3(.1031,.1030,.0973));
    q+=dot(q,q.yzx+33.33);
    return fract((q.x+q.y)*q.z);
}
float mist(vec2 v){
    vec2 n=floor(v),d=fract(v);d=d*d*(3.-2.*d);
    return mix(mix(rand2(n),rand2(n+vec2(1,0)),d.x),mix(rand2(n+vec2(0,1)),rand2(n+1.),d.x),d.y);
}
// A short-lived sheet of suspended water. The reflected pawn is sampled
// through ripples and disappears with the same broken edge as the water.
void mirrorFace(vec2 p) {
    float age=sky._Motion.y,time=sky._Motion.x;
    vec2 q=vec2(p.x,2.*p.y-1.);
    float pull=smoothstep(0.,.30,age);
    float burst=halo((age-.4)*6.);
    float ebb=smoothstep(.55,1.,age);
    float n=mist(q*vec2(3.4,5.2)-vec2(.65,time*1.6));
    float froth=mist(q*vec2(8.,14.)+vec2(time*.5,-time*2.4)+n);
    q.x+=.057*sin(q.y*6.+time*3.)+.076*(n-.5);
    q.y+=.043*(froth-.5);
    float r=length(q);
    float wave=cos(19.*r+age*24.+2.*n);
    float shore=r+.085*(n-.5)+.045*(froth-.5)+wave*.021;
    float rad=.52+.28*pull-.24*ebb;
    float aa=clamp(fwidth(shore),.016,.083);
    float wet=1.-smoothstep(rad-.11,rad+aa,shore);
    float eddy=halo((shore-rad+.08)*11.)*smoothstep(.37,.83,froth);
    float light=halo((q.x-.59*q.y+1.17-age*3.6+.038*wave)*9.);
    vec3 water=mix(vec3(.07,.30,.39),vec3(.21,.71,.74),.29+.35*n+.19*q.y);
    water=mix(water,ice,.20*wave*wave*burst+.28*light);
    paint(water,wet*(.36+.21*n+.1*burst));
    if(abs(sky._Motion.w)>.5) {
        vec2 uv=vec2(.5)+q*vec2(-.32,-.32);
        uv+=.011*q*wave+.016*vec2(froth-.5,n-.5)+vec2(.010*sin(23.*q.y+time*4.),0.);
        vec4 src=texture(_MainTex,uv);
        float luma=dot(src.rgb,vec3(.21,.71,.08));
        vec3 echo=mix(vec3(.045,.20,.28),vec3(.71,.95,.91),luma);
        paint(mix(echo,ice,.17*burst),src.a*wet*(.69+.24*froth));
    }
    float crescent=smoothstep(.01,.77,-q.x-.64*q.y+.40*n);
    float foam=halo((shore-rad+.06)/(.018+.42*aa))*(.06+.82*crescent);
    float echoWave=halo((shore-.88+age*1.95)/(.026+.43*aa));
    paint(mix(ice,sky._Accent.rgb,.29),.53*eddy+.69*foam+.48*wet*echoWave);
    paint(mix(ice,silk,.43),.46*light*wet+.46*foam*froth);
    vec2 cell=p*vec2(8.,10.)-vec2(0.,3.*age);
    float h=rand2(floor(cell));
    vec2 dotPos=fract(cell)-vec2(.18+.6*h,.46);
    paint(ice,smoothstep(.58,.91,h)*halo((r-rad-.093)/.18)*halo(dotPos.x*6.)*halo(dotPos.y*4.));
}
// Transient imprints use different material responses for gold vapour,
// feather vanes and the fleeting blade. Keep the centres free of any aura.
void imprint(vec2 p,float t,float kind){
    float a=sky._Motion.y;
    float n=mist(p*vec2(5.,7.)+vec2(.54*t,-1.1*t));
    float g=mist(p*vec2(13.,14.)+n-vec2(0.,2.2*t));
    vec2 uv=vec2(vUv.x,1.-vUv.y);
    uv+=vec2(n-.5,g-.5)*(.01+.066*a*a);
    vec4 src=texture(_MainTex,clamp(uv,.001,.999));
    float v=dot(src.rgb,vec3(.21,.71,.08));
    float front=smoothstep(-.14,.11,1.-a*1.28+.39*(n-.5)+.29*(g-.5));
    if(kind<6.5){
        float form=smoothstep(-.23,.07,a*5.9-1.+p.y+.23*(g-.5));
        float veil=front*form*smoothstep(.0,.175,n+.12*g);
        float sweep=halo((p.y-.98+a*2.4)*13.);
        vec3 tint=mix(src.rgb,mix(vec3(.65,.33,.095),silk,v),.35);
        tint=mix(tint,silk,.28*halo((p.y-.16+.08*p.x*p.x)/.03));
        paint(mix(tint,silk,sweep*.65),src.a*veil*(.71+.28*g));
        vec2 cell=p*vec2(8.,11.)-vec2(.23*sin(t*4.+p.y*6.),t*2.);
        float h=rand2(floor(cell));
        vec2 dust=fract(cell)-vec2(.24+.53*h,.5);
        paint(silk,front*form*smoothstep(.66,.93,h)*halo(dust.x*8.)*halo(dust.y*5.));
    } else {
        float edge=halo((v-.84)*9.);
        float streak=halo((p.y-.14-a*1.29+.25*p.x)*9.);
        vec3 tint=mix(sky._Color.rgb*.49,sky._Color.rgb,v);
        tint=mix(tint,sky._Accent.rgb,.37*edge+.25*streak);
        if(kind<7.5)tint=mix(tint,ice,.38*streak+.18*g);
        else tint=mix(tint,ice,.47*v);
        paint(tint,src.a*front*(.66+.34*g));
    }
}
// Gate and moving projections share a straight-alpha pipeline. The silhouette
// comes from the painted apparition or the same pawn render used by Flame Echo.
void apparition(vec2 p,float t,float kind){
    vec4 tex=texture(_MainTex,vec2(vUv.x,1.-vUv.y));
    float y=p.y;
    float n=mist(p*vec2(6.,6.)-vec2(0.,t*1.36));
    float m=mist(p*vec2(11.,10.)+vec2(t*.6,-t*1.7)+n);
    float wave=halo((fract(.52*y+.3*m-t*.48)-.5)*7.);
    float light=dot(tex.rgb,vec3(.21,.71,.08));
    if(kind<.5){
        float edge=min(min(vUv.x,1.-vUv.x),min(y,1.-y));
        float show=smoothstep(-.14,.04,sky._Motion.y*1.23-y+.19*(m-.6));
        // Preserve the painted roof and inset gold for the full lifetime.
        // Only the wispy pillars breathe. No additive halo or fade in crowds.
        float roof=smoothstep(.52,.78,y+.045*(n-.5));
        float pulse=sky._Motion.w;
        float glint=pulse<0.?0.:halo((y-1.10+1.30*pulse+.08*(m-.5))*9.);
        vec3 cloud=mix(tex.rgb,sky._Color.rgb,.09*(1.-y)+.032*wave);
        cloud=mix(cloud,sky._Accent.rgb,glint*(.23+.29*light));
        float fade=show*smoothstep(0.,.029,edge);
        float strength=mix(.77+.10*m+.08*wave,.99,roof);
        paint(cloud,tex.a*fade*strength);
        // Independent rising flecks follow the two streams of vapour.
        vec2 field=p*vec2(12.,13.)-vec2(.23*sin(t+y*6.),t*2.3);
        float h=rand2(floor(field));
        vec2 dotPos=fract(field)-vec2(.19+.62*h,.5);
        paint(silk,fade*smoothstep(.63,.89,h)*halo((abs(p.x)-.69)/.22)*halo(dotPos.x*10.)*halo(dotPos.y*5.));
    }else if(kind>3.5){
        vec3 flow=mix(tex.rgb,sky._Color.rgb,.17);
        paint(mix(flow,ice,.26*wave*sky._Motion.y),tex.a*(.88+.12*n));
    }else{
        vec3 jade=mix(vec3(.045,.18,.25),vec3(.21,.71,.69),smoothstep(.05,.69,light));
        jade=mix(jade,vec3(.76,.94,.88),smoothstep(.53,.92,light));
        float gild=smoothstep(.06,.28,tex.r-tex.b)*smoothstep(.35,.75,tex.r);
        vec3 color=mix(jade,mix(gold,silk,light),gild*.89);
        float fade=smoothstep(-.18,.055,sky._Motion.y*1.29-1.+y+.185*(n-.5));
        if(kind<2.5){
            fade*=smoothstep(.09,.54-.19*sky._Motion.w,y+.16*(m-.5));
            color=mix(color,tex.rgb,.19*sky._Motion.w);
            color=mix(color,ice,.16*wave);
            vec2 dust=p*vec2(9.,11.)-vec2(.35*sin(t*2.+y*9.),t*2.4);
            vec2 q=fract(dust)-.5;
            float h=rand2(floor(dust));
            float fleck=halo((abs(p.x)-.41)/.21)*halo((y-.38)/.26);
            paint(mix(ice,silk,h),fade*fleck*smoothstep(.58,.89,h)*halo(q.x*9.)*halo(q.y*5.));
        }
        paint(color,fade*tex.a*(.81+.19*m));
    }
}
void lantern(vec2 p,float t){
    vec4 tex=texture(_MainTex,vec2(vUv.x,1.-vUv.y));
    float fire=.53+.29*sin(t*5.)+.18*sin(t*9.1);
    float core=halo((p.x-.064*sin(t*5.3))/.44)*halo((p.y-.56-.065*fire)/.197);
    float edge=smoothstep(.05,.36,tex.a);
    paint(sky._Color.rgb,.21*halo(p.x/.73)*halo((p.y-.56)/.238));
    paint(mix(tex.rgb,silk,.46*core*fire),tex.a*(.59+.41*edge));
}
void main(){
    vec2 p=vec2(vUv.x*2.-1.,vUv.y);
    if(sky._Motion.z==5.)mirrorFace(p);
    else if(sky._Motion.z>5.5)imprint(p,sky._Motion.x,sky._Motion.z);
    else if(sky._Motion.z==1.)lantern(p,sky._Motion.x);
    else apparition(p,sky._Motion.x,sky._Motion.z);
    float fade=smoothstep(0.,sky._Motion.z==0.?.014:.054,min(1.-abs(p.x),min(p.y,1.-p.y)));
    float alpha=ink.a*sky._Color.a*fade;
    if(alpha<.006)discard;
    vec3 color=min(ink.rgb/ink.a,vec3(.94,.91,.92));
    outColor=vec4(color,alpha*.98);
}
