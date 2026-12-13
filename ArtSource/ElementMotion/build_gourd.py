"""Register hand-painted cels to the spout and floor, then in-between the moving paint.

All coordinates below are local to the artwork. The runtime draws the air and ground
on different planes so spilled fire stays on the terrain when its target moves away.
"""
from functools import lru_cache
from pathlib import Path
import numpy as np
from PIL import Image

HERE=Path(__file__).resolve().parent
SIDE=256
def smooth(x):
    x=np.clip(x,0,1);return x*x*(3-2*x)
def sample(a,x,y):
    h,w=a.shape[:2]
    x=np.clip(x,0,w-1.001);y=np.clip(y,0,h-1.001)
    ix=x.astype(int);iy=y.astype(int);fx=x-ix;fy=y-iy
    if a.ndim==3:fx=fx[...,None];fy=fy[...,None]
    return (a[iy,ix]*(1-fx)+a[iy,ix+1]*fx)*(1-fy)+(a[iy+1,ix]*(1-fx)+a[iy+1,ix+1]*fx)*fy
def resized(a,wh):
    return np.asarray(Image.fromarray(a.astype('float32')).resize(wh,Image.Resampling.BILINEAR))
def box(a,r):
    s=np.pad(a,((r,r),(r,r)),mode='edge')
    s=np.pad(s,((1,0),(1,0))).cumsum(0).cumsum(1)
    n=2*r+1
    return (s[n:,n:]-s[:-n,n:]-s[n:,:-n]+s[:-n,:-n])/(n*n)
def optical(a,b):
    def brightness(im):return im[:,:,3]*.65+im[:,:,0]*.20+im[:,:,1]*.15
    a=brightness(a);b=brightness(b);dx=dy=None
    for k in (32,64,128,256):
        aa=resized(a,(k,k));bb=resized(b,(k,k));yy,xx=np.mgrid[:k,:k];by,bx=np.gradient(bb)
        if dx is None:dx=np.zeros_like(aa);dy=dx.copy()
        else:dx=resized(dx,(k,k))*2;dy=resized(dy,(k,k))*2
        for _ in range(4):
            x=xx+dx;y=yy+dy;d=aa-sample(bb,x,y);gx=sample(bx,x,y);gy=sample(by,x,y)
            gxx=box(gx*gx,3)+.00012;gyy=box(gy*gy,3)+.00012;gxy=box(gx*gy,3)
            xt=box(d*gx,3);yt=box(d*gy,3);det=gxx*gyy-gxy*gxy
            dx=box(dx+np.clip((gyy*xt-gxy*yt)/det,-1.65,1.65),2)
            dy=box(dy+np.clip((gxx*yt-gxy*xt)/det,-1.65,1.65),2)
    return dx,dy
@lru_cache(maxsize=2)
def source(name):
    return Image.open(HERE/('PourKeys.png' if name=='Furnace' else 'PoolKeys.png')).convert('RGBA')
@lru_cache(maxsize=18)
def key(name,i):
    sheet=source(name);w,h=sheet.size
    cell=sheet.crop((i%3*w//3,i//3*h//3,(i%3+1)*w//3,(i//3+1)*h//3))
    a=np.asarray(cell).astype('float32')/255
    a[:,:,3]=np.clip((a[:,:,3]-.018)/.982,0,1)
    a[:,:,:3]*=a[:,:,3,None]
    yy,xx=np.mgrid[:SIDE,:SIDE]/(SIDE-1)
    if name=='Furnace':
        # (.82,.16) is the jar lip, (.42,.64) is the impact in the runtime quad.
        base=(.793,.792,.791,.811,.810,.814,.819,.821,.821)[i]
        v=.115+(yy-.16)*(base-.115)/.48
        u=.998+(xx-.82)*(.998-.483)/.40
        # Narrow the final few pixels to the neck band; the falling sheet then unfurls.
        v=.115+(v-.115)/(1-.55*smooth((u-.85)/.15))
        mask=smooth((1.007-u)/.017)*smooth((u+.004)/.04)*smooth((.86-v)/.075)
        # Keep the overturning crest at contact; the larger pool is a separate ground layer.
        mask*=1-smooth((v-.66)/.13)*smooth((.41-u)/.22)
    else:
        # The origin in the floor artwork is at the right and stays fixed.
        # Keep the leftmost curl inside the quad when several fully spread pools are visible.
        u=(xx-.66)/.77+.815;v=(yy-.5)/1.7+(.65 if i<3 else .64)
        mask=smooth(u/.035)*smooth((1-u)/.035)*smooth(v/.04)*smooth((1-v)/.04)
    mask*=((u>=0)&(u<=1)&(v>=0)&(v<=1))
    return sample(a,u*(cell.width-1),v*(cell.height-1))*mask[:,:,None]
@lru_cache(maxsize=18)
def paths(name,i):
    a,b=key(name,i),key(name,i+1)
    return optical(a,b),optical(b,a)
def paint(name,t,out):
    stop=[.0,.18,.29,.39,.50,.62,.74,.88,1.] if name=='Furnace' else [.0,.13,.24,.35,.47,.58,.69,.84,1.]
    i=min(7,max(0,int(np.searchsorted(stop,t,side='right'))-1));q=(t-stop[i])/(stop[i+1]-stop[i])
    a,b=key(name,i),key(name,i+1);(dx,dy),(ex,ey)=paths(name,i)
    yy,xx=np.mgrid[:SIDE,:SIDE]
    rgba=sample(a,xx-q*dx,yy-q*dy)*(1-q)+sample(b,xx-(1-q)*ex,yy-(1-q)*ey)*q
    alpha=rgba[:,:,3].copy()
    rgba[:,:,:3]/=np.maximum(alpha[:,:,None],.001)
    if name=='Furnace':
        alpha*=smooth((.16+.63*smooth(t/.20)-yy/(SIDE-1))/.08)*smooth(t/.065)*smooth((1-t)/.115)
    else:alpha*=smooth(t/.12)*smooth((1-t)/.22)
    rgba[:,:,3]=alpha
    out.alpha_composite(Image.fromarray(np.uint8(np.clip(rgba,0,1)*255)).resize(out.size,Image.Resampling.LANCZOS))
