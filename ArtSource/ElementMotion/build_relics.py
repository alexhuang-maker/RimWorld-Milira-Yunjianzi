"""Short combat cues baked from the same brushes as the elemental spells."""
from math import sin,cos,pi,atan2,degrees,exp
from pathlib import Path
from functools import lru_cache
from build_gourd import paint
from PIL import Image,ImageDraw

RELICS=('Pressure','Furnace','Pearls','Spring','SwordWard','Orrery','Fulgur','Spill')
TAU=2*pi
gold=(255,226,161);mint=(83,216,195);blue=(160,220,255);violet=(197,155,255)
blade=Image.open(Path(__file__).resolve().parents[2]/'Content/Textures/Yunjianzi/Apparel/CloudSwordArray/CloudSwordBlade.png').convert('RGBA')
blade=blade.crop(blade.getchannel('A').getbbox())
@lru_cache(maxsize=32)
def surf(frame):
    return Image.open(Path(__file__).resolve().parents[2]/f'1.7/Textures/Yunjianzi/Lianyan/Surf/Fold{frame:02}.png').convert('RGBA')

def relic_frame(name,t,out,place,dab,glow,spark,brushes,seeds,pulse,smooth):
    n=out.width
    def line(points,col,width,alpha):
        overlay=Image.new('RGBA',out.size)
        ImageDraw.Draw(overlay).line([((.5+x)*n,(.5-y)*n) for x,y in points],
            fill=(*col,int(255*min(1,max(0,alpha)))),width=max(1,int(width*n)),joint='curve')
        out.alpha_composite(overlay)
    def orb(x,y,r,color,a):
        glow(x,y,r*4,r*4,color,a)
        glow(x,y,r,r,color,a)
        spark(x,y,0,0,r*.27,a,color)
    strength=pulse(t,.12,.32)
    if name=='Pressure':
        # One bowed shock front, sampled in contiguous lateral strips by the renderer.
        def brow(y):return .38-1.10*y*y+.019*sin(18*y+8*t)+.009*sin(43*y-9*t)
        for j in range(44):
            y=(j-21.5)/46;x=brow(y);a=strength*min(1,(.5-abs(y))*10)
            glow(x-.07,y,.31,.135,mint,a*.76)
            dab(3,x-.12-.045*sin(j+t*9),y,.24,.18,24*sin(j*.4+4*t),a*.82)
        for k in range(3):
            pts=[(brow(y)-.035*k-.016*sin(14*y+2*k+5*t),y) for y in [(j-31)/66 for j in range(63)]]
            line(pts,[(25,111,111),(101,232,210),(239,255,222)][k],[.039,.026,.012][k],strength*(1-.1*k))
        for i,(a,b,c,d,e,f,g,h) in enumerate(seeds[:39]):
            y=(a-.5)*.91;u=(b+t*1.4)%1;x=brow(y)-.07-u*(.12+.49*d)
            if i%3==0:dab(4,x,y+.024*sin(TAU*u),.021+.031*abs(cos(8*u+c)),.065,65+135*b+73*u,strength*pulse(u))
            else:dab(5,x,y,.12+.24*c,.025+.045*d,9*sin(i+7*t),strength*pulse(u)*.87)
    elif name in ('Furnace','Spill'):
        paint(name,t,out)
        if name=='Furnace' and t>.18:
            for i in range(12):
                a,b,c,d,*_=seeds[i];u=(t*2+a)%1
                x=-.08+(-1 if i%3 else 1)*(.045+.13*c)*u
                y=-.14+(.13+.12*b)*u-.20*u*u
                spark(x,y,.006,.012,.005+.004*d,pulse(u)*smooth((t-.18)/.14)*smooth((1-t)/.15),(255,181,74))
    elif name=='Pearls':
        for i in range(10):
            a=i*TAU/10+.68*(1-t)
            r=.33-.19*smooth(t/.50)+.29*smooth((t-.47)/.49)
            x,y=r*cos(a),.78*r*sin(a)+.055*t
            dab(6,x-.044*cos(a),y-.040*sin(a),.044,.102,90-degrees(a),strength*.89)
            glow(x,y,.088,.088,gold,strength*.95)
            pearl=Image.new('RGBA',out.size);pen=ImageDraw.Draw(pearl)
            for dx,dy,rad,color in [(0,0,.022,(172,112,54)),(-.002,.002,.018,(251,211,147)),(-.006,.007,.010,(255,251,232))]:
                px=(.5+x+dx)*n;py=(.5-y-dy)*n
                pen.ellipse((px-rad*n,py-rad*n,px+rad*n,py+rad*n),fill=(*color,int(255*strength)))
            out.alpha_composite(pearl)
        glow(0,0,.31,.26,gold,exp(-((t-.5)/.16)**2))
    elif name=='Spring':
        wake=surf(min(31,int(t*32)))
        place(wake,0,-.16+.06*t,.87,.46,-11,strength*.90)
        for i in range(3):
            pts=[]
            for j in range(29):
                u=j/28;a=TAU*(u*.64+t*.82+i/3)
                r=(.28-.20*u)*(.49+.51*smooth(t/.36))
                pts.append((r*cos(a),-.23+.13*r*sin(a)+(.28+.28*t)*u))
            for j in range(2,26,2):
                x,y=pts[j];dx,dy=pts[j+1][0]-x,pts[j+1][1]-y
                dab(5,x,y,.14,.039,degrees(atan2(dy,dx)),strength*.62)
            line(pts[4:20],(93,196,212),.011,strength*.61)
        for i,(a,b,c,d,e,f,g,h) in enumerate(seeds[:23]):
            u=(t+a)%1;x=(b-.5)*(.31+.38*u);y=-.2+.74*u-.49*u*u
            orb(x,y,.014+.017*d,blue,strength*pulse(u))
    elif name=='SwordWard':
        for i in range(6):
            a=TAU*i/6+pi/6;u=smooth(t/.84);r=.09+.345*u
            x,y=r*cos(a),r*sin(a)
            glow(x,y,.10,.10,blue,strength)
            line([((r-.13*u)*cos(a),(r-.13*u)*sin(a)),(x,y)],blue,.013,strength)
            place(blade,x,y,.040+.010*u,.16-.04*u,degrees(a)-90,strength)
        glow(0,0,.41,.16,blue,exp(-((t-.2)/.12)**2)*.7)
    elif name=='Orrery':
        for i in range(3):
            a=TAU*i/3+.65*t
            pts=[]
            for j in range(32):
                u=j/31;ang=a-.92+u*.92;r=.14+.17*sin(pi*t)
                pts.append((r*cos(ang),r*sin(ang)))
            line(pts,gold,.014,strength*.82)
            x,y=pts[-1]
            glow(x,y,.25,.25,gold,.76*strength)
            glow(x,y,.073,.073,gold,strength)
            for dx,dy in ((.027,0),(0,.043)):
                line([(x-dx,y-dy),(x+dx,y+dy)],gold,.01,strength)
            line([(x,y),(.38*x,.38*y)],gold,.009,strength*.56)
        glow(0,0,.26,.26,gold,strength*.52)
    else:
        for i in range(7):
            a=TAU*i/7+.3+.20*sin(3*i);pts=[]
            for j in range(10):
                u=j/9;r=(.39-.31*u)*(.67+.33*t)*(.84+.16*cos(5*i))
                s=.034*sin(j*11+i*13+5*t)*sin(pi*u)
                pts.append((r*cos(a)-s*sin(a),r*sin(a)+s*cos(a)))
            intensity=strength*(.72+.28*sin(12*t+2*i))
            line(pts,(122,90,200),.035,intensity*.75);line(pts,(232,221,255),.012,intensity)
            x,y=pts[4];fork=[(x,y),(x+.052*cos(a+.9),y+.052*sin(a+.9)),(x+.071*cos(a+.7),y+.071*sin(a+.7))]
            line(fork,(216,187,255),.009,intensity*.78)
            orb(*pts[-1],.035,violet,strength)
        glow(0,0,.38,.24,violet,strength*.87)
