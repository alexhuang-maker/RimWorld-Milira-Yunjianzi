"""Bake one-shot game particles from painted material studies into nine RGBA atlases.

All particle births and trajectories are deterministic. Coordinates are local to the
impact and measured in fractions of the quad. Atlas cells run left to right, top down.
"""
from pathlib import Path
from math import sin, cos, pi, exp, atan2, degrees, hypot
from random import Random
from PIL import Image, ImageDraw, ImageChops
from build_relics import RELICS, relic_frame

HERE=Path(__file__).resolve().parent
DEST=HERE.parents[1]/'1.7/Textures/Yunjianzi/ElementMotion'
CELL,N=192,320
TAU=2*pi
forms=('Torch','Crown','Scythe','Silk','Vortex','Gale','Bloom','Wing','Prism','Coals','Comet')+RELICS
def clamp(x): return max(0.,min(1.,x))
def smooth(x):
    x=clamp(x);return x*x*(3-2*x)
def pulse(t,attack=.16,release=.35):return smooth(t/attack)*smooth((1-t)/release)
def radians_to_heading(dx,dy):return degrees(atan2(-dx,dy))

def load_brushes():
    source=Image.open(HERE/'Brushes.png').convert('RGBA')
    brushes=[]
    for n in range(9):
        x,y=n%3,n//3;w,h=source.size
        b=source.crop((x*w//3,y*h//3,(x+1)*w//3,(y+1)*h//3)).resize((224,224),Image.Resampling.LANCZOS)
        # Feather the cut edges of the working atlas. This avoids square footprints.
        edge=Image.new('L',b.size)
        edge.putdata([int(255*smooth(min(i,j,223-i,223-j)/20)) for j in range(224) for i in range(224)])
        b.putalpha(ImageChops.multiply(b.getchannel('A'),edge))
        brushes.append(b)
    return brushes
BRUSHES=load_brushes()
# Feather and leaf samples point diagonally in the source sheet. Correct their rest heading.
BRUSHES[4]=BRUSHES[4].rotate(34,Image.Resampling.BICUBIC,expand=True)
BRUSHES[8]=BRUSHES[8].rotate(29,Image.Resampling.BICUBIC,expand=True)
for i in (4,6,8):
    b=BRUSHES[i];BRUSHES[i]=b.crop(b.getchannel('A').point(lambda v:255 if v>14 else 0).getbbox())
rr=Random(215879)
seeds=[[rr.random() for _ in range(8)] for _ in range(120)]

def frame(name,t):
    out=Image.new('RGBA',(N,N))
    def place(im,x,y,w,h,angle=0,opacity=1.,mirror=False):
        if opacity<=.012 or w*N<1 or h*N<1:return
        b=im.resize((max(1,int(w*N)),max(1,int(h*N))),Image.Resampling.BILINEAR)
        if mirror:b=b.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
        if angle:b=b.rotate(angle,Image.Resampling.BICUBIC,expand=True)
        if opacity<.999:b.putalpha(b.getchannel('A').point(lambda v:int(v*clamp(opacity))))
        out.alpha_composite(b,(round((.5+x)*N-b.width/2),round((.5-y)*N-b.height/2)))
    def dab(i,*args,**kwargs):place(BRUSHES[i],*args,**kwargs)
    def glow(x,y,w,h,color,alpha):
        place(glows[color],x,y,w,h,opacity=alpha)
    def spark(x,y,dx,dy,r,a,color):
        if a<=0:return
        gl=glows[color];place(gl,x,y,r*5,r*4,opacity=.7*a)
        # A comet-shaped spark with an incandescent head.
        draw=ImageDraw.Draw(out); p=((.5+x)*N,(.5-y)*N)
        draw.line([(p[0]-dx*N,p[1]+dy*N),p],fill=(*color,int(190*a)),width=max(1,round(N*r*.52)))
        rr=max(.7,N*r*.55);draw.ellipse((p[0]-rr,p[1]-rr,p[0]+rr,p[1]+rr),fill=(255,248,211,int(242*a)))
    if name in RELICS:
        relic_frame(name,t,out,place,dab,glow,spark,BRUSHES,seeds,pulse,smooth)
    elif name in ('Coals','Comet'):
        comet=name=='Comet'
        glow(0,-.08,.39 if comet else .73,.19,(255,130,41),.55)
        for i,(a,b,c,d,e,f,g,h) in enumerate(seeds[:11 if comet else 18]):
            u=(t+a)%1
            if comet:
                x=.046*sin(TAU*u+i)*u; y=-.09+.45*u
                size=(.19+.12*c)*(1-.76*u)
            else:
                x=.26*(c-.5)+.065*u*sin(i+TAU*u);y=-.10+.26*u
                size=(.24+.12*d)*(1-.41*u)
            dab(0,x,y,size,size*(1+.38*u),14+24*sin(i+TAU*u),pulse(u,.19,.52),i%3==0)
        if comet:dab(1,0,-.09,.18,.19,32,.99)
        for i,(a,b,c,d,e,f,g,h) in enumerate(seeds[64:70]):
            u=(t+a)%1;x=(b-.5)*(.12 if comet else .36)+.033*u;y=-.055+(.38 if comet else .31)*u
            spark(x,y,.003,.010,.004+.003*d,pulse(u),(255,181,74))
    elif name in ('Torch','Crown','Scythe'):
        ring=name=='Crown';slash=name=='Scythe'
        # Different birth fronts: a fuel pocket, an expanding ground surge, or a moving blade.
        def front(birth,i,j):
            if ring:
                a=i*2.39996
                r=.028+.29*smooth(birth/.60)
                return r*cos(a),-.08+.52*r*sin(a),cos(a),.25+.3*sin(a)
            if slash:
                a=(-.68+1.48*smooth(birth/.60))*pi
                return .335*sin(a),.235*cos(a),cos(a),-.70*sin(a)
            return -.065+.047*(j-.5),-.24+.024*sin(i),.14,1.
        if not slash:
            glow(.0,-.08 if ring else -.18,.75 if ring else .34,.23,(255,130,41),.47*pulse(t,.18,.68))
        # Hot smoke continues after the flare, drifting upward and out of the active flame.
        for i,(a,b,c,d,e,f,g,h) in enumerate(seeds[:17]):
            birth=.04+i*.030;u=(t-birth)/(.32+.19*b)
            if not 0<u<1:continue
            x,y,dx,dy=front(birth,i,b)
            x+=(.075*(a-.25)+dx*.044)*u;y+=(.10+.13*b)*u
            size=(.1+.21*u)*(.75+.42*c)
            dab(2,x,y+.05,size,size*.77,38*d+16*u,pulse(u,.28,.65)*.52)
        if slash:
            # Deposit a connected hot edge along the swept arc; sparks cool after it passes.
            for j in range(45):
                b=t-.23+j*.23/44
                if not 0<b<.62:continue
                x,y,dx,dy=front(b,0,0)
                age=(t-b)/.23
                place(glows[(255,181,74)],x,y,.051,.048,opacity=(1-age)**.55*pulse(b/.62,.07,.08))
        for i,(a,b,c,d,e,f,g,h) in enumerate(seeds[:43]):
            birth=i*(.014 if not slash else .013);life=(.16+.23*a)*(.79 if slash else 1.)
            u=(t-birth)/life
            if not 0<u<1:continue
            x,y,dx,dy=front(birth,i,b)
            rise=.07+.20*u
            if slash:
                x+=dx*.058*u;y+=dy*.058*u
            elif ring:
                x+=dx*.085*u;y+=rise*(.43+.36*b)
            else:
                x+=.11*u*u+.045*sin(TAU*(u*.83+c))*u;y+=rise*u*1.25
            size=(.15+.10*c)*(.63+.56*sin(pi*u))*(.53 if slash else 1.)
            dab(0,x,y,size*(.71+.30*d),size*(.84+.72*u),(-20 if slash else 10)+38*(d-.35)+23*u,
                pulse(u,.20,.50),mirror=(i%3==0))
        if slash:
            # The leading edge crosses in one sweep; the hot tail breaks up behind it.
            for j in range(11):
                s=t-.010*j
                if not 0<s<.65:continue
                x,y,dx,dy=front(s,0,0)
                spark(x,y,dx*.032,dy*.032,.006,(1-j/12)*pulse(s/.65),(255,181,74))
        for i,(a,b,c,d,e,f,g,h) in enumerate(seeds[49:79]):
            birth=.02+.49*a;life=.23+.28*b;u=(t-birth)/life
            if not 0<u<1:continue
            x,y,dx,dy=front(birth,i,d)
            vx=(c-.46)*.43+dx*.105;vy=.19+.37*d
            x+=vx*u;y+=vy*u-.28*u*u
            alpha=pulse(u,.13,.48)
            if i%5==0:dab(1,x,y,.034+.018*e,.05,55*u+90*c,alpha)
            else:spark(x,y,vx*.035,(vy-.56*u)*.035,.0045+.003*e,alpha,(255,181,74))
    elif name in ('Silk','Vortex','Gale'):
        vortex=name=='Vortex';fan=name=='Gale'
        def wind(u,i,k):
            if vortex:
                a=(.92*u+.21*k)*TAU+i*.078
                r=.11+.215*sin(pi*u*.89)+.045*(k-.5)
                return r*cos(a),.64*r*sin(a)+.11*u-.055
            return (-.44+.88*u, (.095*sin(TAU*(u-.08)) if not fan else (k-.5)*.56*u**1.65)+.033*sin(9*u+3*k))
        # Eddies from successive parcels overlap; the heavier dust stays close to the ground.
        if not vortex:
            for j in range(3 if fan else 1):
                for i in range(29):
                    loc=i/28
                    lead=clamp((t+.04)/.67);tail=clamp((t-.28)/.75)
                    s=tail+(lead-tail)*loc
                    x,y=wind(s,0,j*.48 if fan else .5)
                    xx,yy=wind(s+.012,0,j*.48 if fan else .5)
                    dab(5,x,y,.08+.055*sin(pi*loc),.018+.038*sin(pi*loc),
                        degrees(atan2(yy-y,xx-x)),.49*pulse(t)*sin(pi*loc)**.6)
        for i,(a,b,c,d,e,f,g,h) in enumerate(seeds[:32]):
            birth=-.08+.60*a;life=.31+.18*b;u=(t-birth)/life
            if not 0<u<1:continue
            s=clamp((t*.64+u*.61-.09));x,y=wind(s,i,c)
            tx,ty=wind(min(.999,s+.02),i,c)
            angle=degrees(atan2(ty-y,tx-x))
            if i%3==0:
                dab(3,x,y-.025,.18+.17*u,.075+.08*u,angle,pulse(u)*.54)
            else:
                dab(5,x,y,.20+.18*d,.050+.064*e,angle,pulse(u)*(.45+.38*f))
        for i,(a,b,c,d,e,f,g,h) in enumerate(seeds[45:58]):
            birth=.01+.53*a;u=(t-birth)/(.31+.15*b)
            if not 0<u<1:continue
            s=clamp(.57*t+.68*u);x,y=wind(s,i,c);xx,yy=wind(s+.015,i,c)
            y+=.048*sin(5*u+TAU*e);x+=.022*(d-.5)
            flutter=cos(u*8+d*TAU)
            dab(4,x,y,.016+.036*abs(flutter),.053+.031*f,
                radians_to_heading(xx-x,yy-y)+26*sin(8*u+d),pulse(u)*.92,flutter<0)
    else:
        bloom=name=='Bloom';wing=name=='Wing'
        open_=smooth((t-.05)/.53);release=smooth((t-.62)/.38)
        glow(0,-.13,.78 if bloom else .59,.245,(255,198,111),pulse(t)*.74)
        # These sit behind the figure. Individual petals and feathers hinge around their bases.
        if bloom:
            petals=[]
            for layer,n in ((0,8),(1,5)):
                for i in range(n):
                    a=TAU*i/n+.34+.41*layer
                    local=smooth((t-.03-.032*(i%3)-layer*.095)/.51)
                    radius=(.055+.27*local)*(1-.34*layer)
                    dx=cos(a)*radius
                    dy=.21*(1-local)+(.10+.13*sin(a))*local+.12*layer
                    baseX=.029*cos(a);baseY=-.155+.023*sin(a)
                    length=hypot(dx,dy)
                    petals.append((layer*2-sin(a),baseX+dx*.5,baseY+dy*.5,.058+.072*local,length*1.15,
                                   radians_to_heading(dx,dy),pulse(t,.20,.31)*(.87+.1*layer)))
            for _,x,y,w,h,angle,alpha in sorted(petals):
                dab(6,x,y+.065*release,w,h,angle,alpha)
            glow(0,-.085,.21,.14,(255,226,161),pulse(t)*.98)
        elif wing:
            for sign in (-1,1):
                for i in range(8):
                    k=i/7;u=smooth((t-.022*i)/.45)
                    dx=sign*(.045+(.30-.115*k)*u)
                    dy=.09+(.08+.30*k)*u
                    rootx=sign*(.025+.061*k);rooty=-.165+.085*k
                    dab(8,rootx+dx*.5+sign*.04*release,rooty+dy*.5+.048*release,
                        .055+.039*u,hypot(dx,dy),radians_to_heading(dx,dy),pulse(t,.19,.38),sign<0)
            glow(0,-.055,.27,.19,(255,226,161),pulse(t)*.85)
        else:
            # A staggered curtain descends, focuses, then dust continues to rise.
            for i,(a,b,c,d,e,f,g,h) in enumerate(seeds[:7]):
                u=clamp((t-i*.021)/(.67+.14*a));p=pulse(u,.22,.43)
                dab(7,(i-3)*.037+.055*(1-u),.11+.105*(1-smooth(u/.46)),.033+.104*c,
                    .32+.38*d,-17+3*i,p*.55)
            glow(0,-.09,.26+.25*open_,.065,(255,226,161),pulse(t/.87)*.92)
            glow(0,-.08,.12,.26,(255,226,161),pulse(t/.73)*.88)
        for i,(a,b,c,d,e,f,g,h) in enumerate(seeds[63:85]):
            birth=.13+.50*a;u=(t-birth)/(.26+.20*b)
            if not 0<u<1:continue
            x=(c-.5)*(.66 if wing or bloom else .34)+.024*sin(TAU*u+d)
            y=-.13+.12*f+.32*u
            if bloom and i%7==0:dab(6,x,y,.024,.045,65*u+80*c,pulse(u)*.79)
            else:spark(x,y,.003,.007,.004+.005*e,pulse(u),(255,226,161))
    if name in ('Silk','Vortex','Gale'):
        # Keep the brush texture while making the edge readable against grass and pale ground.
        r,g,b,a=out.split()
        out=Image.merge('RGBA',(r.point(lambda x:int(x*.90)),g.point(lambda x:min(255,int(x*1.07))),
            b.point(lambda x:min(255,int(x*1.06))),a.point(lambda x:min(255,int(x*1.48)))))
    size=256 if name in ('Furnace','Spill') else CELL
    return out.resize((size,size),Image.Resampling.LANCZOS)

def falloff(rgb):
    b=Image.new('RGBA',(96,96))
    b.putdata([(*rgb,round(255*max(0.,exp(-4.7*((x-47.5)**2+(y-47.5)**2)/47.5**2)-.009))) for y in range(96) for x in range(96)])
    return b
glows={c:falloff(c) for c in ((255,130,41),(255,181,74),(255,198,111),(255,226,161),(83,216,195),(160,220,255),(197,155,255))}
if __name__=='__main__':
    DEST.mkdir(exist_ok=True,parents=True)
    import sys
    selected=sys.argv[1:] or forms
    for name in selected:
        if name not in forms:raise ValueError(name)
        size=256 if name in ('Furnace','Spill') else CELL
        atlas=Image.new('RGBA',(8*size,4*size))
        for i in range(32):atlas.paste(frame(name,(i+.35)/32),((i%8)*size,i//8*size))
        atlas.save(DEST/(name+'.png'))
        if name=='Spill':
            from build_spill_mask import bake
            bake()
    cinder=Image.new('RGBA',(96,96))
    bit=BRUSHES[1].resize((42,57),Image.Resampling.LANCZOS)
    cinder.alpha_composite(bit,((96-bit.width)//2,(96-bit.height)//2));cinder.save(DEST/'Cinder.png')
