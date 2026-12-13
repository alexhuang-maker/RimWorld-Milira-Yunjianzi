"""Bake a breaking wave from a moving front, a shearing sheet of foam and airborne spray.
The game supplies the overall radial expansion. Nothing here consumes simulation RNG."""
from pathlib import Path
import math
import random
import numpy as np
from PIL import Image, ImageDraw

OUT = Path(__file__).resolve().parents[2] / "1.7/Textures/Yunjianzi/Lianyan/Surf"
N, FRAMES = 320, 32
tau = math.tau

def ramp(x):
    x = np.clip(x, 0, 1)
    return x*x*(3-2*x)

def cells(x,y):
    # Curved foam cell boundaries measured in advected coordinates.
    ix,iy=np.floor(x),np.floor(y)
    a=b=np.full_like(x,100.)
    for i in (-1,0,1):
        for j in (-1,0,1):
            k,l=ix+i,iy+j
            h=np.sin(k*127.1+l*311.7)*43758.5453
            q=np.sin(k*269.5+l*183.3)*43758.5453
            d=(k+.16+.68*(h-np.floor(h))-x)**2+(l+.16+.68*(q-np.floor(q))-y)**2
            b=np.minimum(b,np.maximum(a,d)); a=np.minimum(a,d)
    return np.sqrt(b)-np.sqrt(a)

def image(t,form):
    y,x=np.mgrid[0:N,0:N].astype(float)
    x=(x+.5-N/2)/(N*.49); y=(y+.5-N/2)/(N*.49)
    th=np.arctan2(y,x); r=np.hypot(x,y)
    # One continuous sheet. Only its whitecaps detach. Keep the outline
    # smooth enough to read as water when several waves overlap at colony zoom.
    a=th+.08*np.sin(3*th-2.3*t)+.036*np.sin(7*th+3*t)
    lumps=.53*np.sin(3*a+.7)+.32*np.sin(5*a-1)+.15*np.cos(8*a+.9)
    age=np.clip(t+.105*lumps,0,1)
    lip=.855+.065*lumps+.025*np.sin(7*a-3*t)+.009*np.sin(13*a+4*t)
    peak=np.sin(np.pi*age)**.8
    lift=.5+.5*np.cos(5*a-3.5*t+1.2*np.sin(3*a))
    lip+=.035*peak*lift
    width=(.067+.13*peak+.05*(1-t))*(.76+.46*lift)
    if form=="Fold":
        lip=.875+.033*np.cos(2*th-.6*t)+.024*np.sin(5*th+1.8*t)
        width=.080+.035*peak+.015*np.sin(4*th-2*t)
    if form=="Spiral":
        lip=.84+.075*np.sin(3*th-2.1*t)+.022*np.cos(6*th-4.2*t)
        width=.086+.058*peak+.026*np.sin(3*th-2.1*t+.7)
    behind=(lip-r)/width
    # Colour bands follow the curling face. The foam stretches and slips
    # laterally while the wave travels outwards.
    u=(x*(4.8+3*t)+.58*np.sin(4*y-2.5*t)+.48*np.sin(3*th+2*t))
    v=(y*(4.8+3*t)+.6*np.sin(4*x+1.5*t)+.9*behind)
    u+=.34*np.sin(2.7*v+1.7*t)+.12*np.sin(5.8*v-2*t)
    v+=.28*np.sin(2.2*u-1.3*t)+.12*np.sin(4.6*u+t)
    edge=cells(u,v)
    surf=np.clip(.51+.30*np.sin(3*a+1.3)+.23*np.cos(7*a-1.8*t)+.13*np.sin(13*a+4*t),0,1)
    # Local breakup applies only to white water and to the thin trailing edge.
    depth=np.clip(behind,0,1.5)
    tear=.14*depth**1.4+.10*np.sin(2.6*depth+7*a-2.8*t)
    froth=ramp((surf-(.005+.48*t**1.6)-tear)/.30)
    face=ramp((behind+.06)/.12)*ramp((1.38-behind)/.62)*(.76+.24*froth)
    lipline=np.exp(-((behind-.10)/.12)**2)
    foam=np.exp(-((edge)/(.073+.035*peak))**2)*ramp((1.35-behind)/.48)
    white=np.clip((.44+.51*froth)*lipline+foam*froth*(.14+.63*ramp((behind-.13)/.65))+.12*lift,0,1)
    sheen=.45+.55*np.cos((behind-.25)*3.6)
    shape=np.clip(.38+.48*sheen+.11*lumps,0,1)[...,None]
    rgb=np.array([16,102,134]) + shape*np.array([38,100,73])
    rgb=rgb*(1-white[...,None])+np.array([232,255,249])*white[...,None]
    alpha=face*(.41+.27*peak+.28*white)*ramp((1.03-t)/.17)
    # Patches of foam lag behind the main face and separate into thin eddies.
    wake=np.exp(-((behind-1.63-.20*np.sin(8*a+4*t))/.38)**2)*ramp((surf-.27)/.42)*np.exp(-(edge/.065)**2)
    wake*=peak*.35
    total=alpha+wake*(1-alpha)
    rgb=(rgb*alpha[...,None]+np.array([155,232,225])*(wake*(1-alpha))[...,None])/np.maximum(.0001,total[...,None])
    if form!="Break":
        if form=="Fold":
            # A following swell catches the first on one shoulder while the
            # opposite side still shows open water between the two ridges.
            offset=.20+.085*np.sin(th-3*t)+.06*np.cos(2*th+.9*t)-.04*t
            inner=(lip-offset-r)/(.07+.055*peak)
            wall=ramp((inner+.12)/.22)*ramp((1.55-inner)/1.1)
            cap=np.exp(-((inner-.14)/.18)**2)
            strength=wall*(.68+.24*np.sin(th+2*t)**2)*ramp(t/.23)
            lines=np.exp(-(edge/.061)**2)*.30
            tint=np.array([54,174,183])+(cap*.78+lines).clip(0,1)[...,None]*np.array([170,79,66])
        else:
            # Three attached, curved streams feed one rim. Their leading
            # shoulders turn faster than their trailing, narrow ends.
            depth=(lip-r)
            theta=3*th-2.1*t+11*depth+6*depth**2+1.9*t*depth
            span=ramp((depth+.05)/.09)*ramp((.58-depth)/.20)
            arm=(.5+.5*np.cos(theta))**(8+7*ramp(depth/.4))
            wall=span*arm
            cap=(.5+.5*np.cos(theta-.30))**29
            strength=wall*(.66+.24*peak)
            tint=np.array([42,145,169])+(cap*.86+.12*np.exp(-(edge/.074)**2))[...,None]*np.array([186,103,77])
        extra=strength*ramp((1.03-t)/.17)
        mixed=extra+total*(1-extra)
        rgb=(tint*extra[...,None]+rgb*(total*(1-extra))[...,None])/np.maximum(.0001,mixed[...,None])
        total=mixed
    img=Image.fromarray(np.uint8(np.clip(np.dstack((rgb,total*255)),0,255)))

    # Droplets detach in small fans, drift on their own arcs, then fall away.
    # Event parameters are identical across frames, avoiding flicker.
    overlay=Image.new("RGBA",(N,N))
    pen=ImageDraw.Draw(overlay)
    # A tongue rolls over the leading edge of each shoulder. Its tip turns
    # back towards the sheet; a narrow fringe of foam rides the outside bend.
    # The shoulders roll at different times and in different directions.
    for j,base in enumerate((.36,1.08,2.44,3.55,4.22,5.63) if form=="Break" else ()):
        q=base+.12*math.sin(2.8*t+j)
        aq=q+.08*math.sin(3*q-2.3*t)+.036*math.sin(7*q+3*t)
        l=.53*math.sin(3*aq+.7)+.32*math.sin(5*aq-1)+.15*math.cos(8*aq+.9)
        strength=.51+.30*math.sin(3*aq+1.3)+.23*math.cos(7*aq-1.8*t)+.13*math.sin(13*aq+4*t)
        opacity=float(ramp((strength-.18-.46*t**1.6)/.22))
        stage=float(np.clip((t-.035*(j%4))/.85,0,1))
        size=math.sin(math.pi*stage)**.85
        if opacity*size<.025: continue
        radius=.855+.065*l+.025*math.sin(7*aq-3*t)+.009*math.sin(13*aq+4*t)
        radius+=.035*math.sin(math.pi*float(np.clip(t+.105*l,0,1)))**.8*(.5+.5*math.cos(5*aq-3.5*t+1.2*math.sin(3*aq)))
        rdir=np.array([math.cos(q),math.sin(q)])
        tdir=np.array([-math.sin(q),math.cos(q)])*(1 if j%3 else -1)
        s=np.linspace(0,1,38)
        angle=-1.46+(3.5+2.75*stage)*s
        coil=(1-.76*s)
        along=(np.cos(angle)*coil-math.cos(-1.46))*.125*size
        out=(np.sin(angle)*coil-math.sin(-1.46))*.122*size
        spine=(radius-.018)*rdir+along[:,None]*tdir+out[:,None]*rdir
        tangent=np.gradient(spine,axis=0)
        normal=tangent[:,[1,0]]*np.array([-1,1])/np.maximum(.00001,np.linalg.norm(tangent,axis=1)[:,None])
        width=(.040*(1-s)**.72+.002)*size
        def ribbon(lo,hi,color):
            a=spine+normal*(width*lo)[:,None]
            b=spine+normal*(width*hi)[:,None]
            pts=N*(.5+.49*np.vstack((a,b[::-1])))
            pen.polygon([tuple(p) for p in pts],fill=color)
        ribbon(-1,1,(49,158,171,int(218*opacity*size)))
        ribbon(.14,.86,(147,226,224,int(215*opacity*size)))
        ribbon(.65,1.02,(234,255,249,int(239*opacity*size)))
    rng=random.Random({"Break":12788,"Fold":14122,"Spiral":21777}[form])
    for group in range(9):
        angle=tau*group/9+rng.uniform(-.20,.20)
        emit=rng.uniform(.11,.61)
        for _ in range(rng.randint(4,8)):
            q=angle+rng.uniform(-.14,.14); birth=emit+rng.uniform(-.05,.06)
            life=rng.uniform(.19,.33); height=rng.uniform(.045,.13); drift=rng.uniform(.03,.12)
            outward=rng.uniform(.11,.22); w=rng.uniform(.0035,.010)
            p=(t-birth)/life
            if not 0<p<1:continue
            theta=q+drift*p
            aq=q+.08*math.sin(3*q-2.3*birth)+.036*math.sin(7*q+3*birth)
            local=.53*math.sin(3*aq+.7)+.32*math.sin(5*aq-1)+.15*math.cos(8*aq+.9)
            start=.855+.065*local+.025*math.sin(7*aq-3*birth)+.009*math.sin(13*aq+4*birth)
            if form=="Fold":start=.875+.033*math.cos(2*q-.6*birth)+.024*math.sin(5*q+1.8*birth)
            if form=="Spiral":start=.84+.075*math.sin(3*q-2.1*birth)+.022*math.cos(6*q-4.2*birth)
            # The quad expands while the droplet is in flight.
            radius=start*(.08+.92*(2*birth-birth**2))/(.08+.92*(2*t-t**2))+outward*p
            cx=(.5+.49*radius*math.cos(theta))*N
            cy=(.5+.49*(radius*math.sin(theta)-height*4*p*(1-p)))*N
            width=w*N*(.4+.6*math.sin(math.pi*p))
            skew=width*(1.3-p); opacity=int(230*math.sin(math.pi*p)**.6)
            pen.ellipse((cx-width*.6,cy-width-skew,cx+width*.6,cy+width),fill=(214,252,251,opacity))
    return Image.alpha_composite(img,overlay)

if __name__=="__main__":
    OUT.mkdir(parents=True,exist_ok=True)
    for form in ("Break","Fold","Spiral"):
        for i in range(FRAMES):
            image((i+.5)/FRAMES,form).save(OUT/f"{form}{i:02}.png")
