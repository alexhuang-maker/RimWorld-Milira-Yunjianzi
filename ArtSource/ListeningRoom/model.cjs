// Offline sprite bake. Run with Node and @napi-rs/canvas. World units are tiles.
// X east, Y north, Z up. Rotate the models, keeping the camera and key light fixed.
const {createCanvas,ImageData}=require('@napi-rs/canvas');
const {cos:C,sin:S,sqrt,PI}=Math, tau=PI*2;
const add=(a,b)=>a.map((x,i)=>x+b[i]), sub=(a,b)=>a.map((x,i)=>x-b[i]);
const mul=(a,k)=>a.map(x=>x*k),dot=(a,b)=>a[0]*b[0]+a[1]*b[1]+a[2]*b[2];
const unit=a=>mul(a,1/(sqrt(dot(a,a))||1));
const cross=([a,b,c],[d,e,f])=>[b*f-c*e,c*d-a*f,a*e-b*d];
const polar=(r,t,h=0)=>[r*C(t),r*S(t),h];
const clamp=(a,b,c)=>Math.min(c,Math.max(b,a));
const palette={gold:'edac43', gilt:'ffdb80', bronze:'ae6728', iron:'543339', dark:'143336',
  sea:'096367', teal:'0d8b8c', jade:'4bd6bb', snow:'fff2d8', pearl:'e7dcc5', red:'bc3830',
  coral:'ff7051', rose:'ec756e', pink:'ffb7a0', flame:'ffb52c', light:'fff194', pine:'58834b'};
let tris=[],group=0;
const point=(p,n)=>({p,n});
function quad(a,b,c,d,m){
  tris.push([a,b,c,m,group],[a,c,d,m,group]);
}
function bridge(a,b,m){
  for(let i=1;i<a.length;i++) quad(a[i-1],a[i],b[i],b[i-1],m);
}
// Cloth, bent leaves and other open surfaces. The caller supplies world-space
// points and a colour for each interval along the two parameters.
function surface(fn,material,cols=24,rows=12){
  group++;
  let prev;
  for(let j=0;j<=rows;j++){
    let v=j/rows;
    const row=Array.from({length:cols+1},(_,i)=>{
      const u=i/cols;
      const a=sub(fn(u+.0001,v),fn(u-.0001,v));
      const b=sub(fn(u,v+.0001),fn(u,v-.0001));
      return point(fn(u,v),unit(cross(a,b)));
    });
    if(prev)for(let i=1;i<=cols;i++){
      const m=typeof material==='string'?material:material((i-.5)/cols,(j-.5)/rows);
      quad(prev[i-1],prev[i],row[i],row[i-1],m);
    }
    prev=row;
  }
}
// Stacked lathe bands with distinct glaze, lip and foot profiles.
function lathe([x,y,z],profile,steps=32,aspect=1,start=0){
  group++;
  for(let i=1;i<profile.length;i++){
    const [r,h]=profile[i-1],[R,H,m]=profile[i];
    function ring(radius,height){
      return Array.from({length:steps+1},(_,j)=>{
        let t=tau*j/steps+start,a=C(t),b=S(t);
        return point([x+a*radius,y+b*radius*aspect,z+height],
          unit([a*(H-h),b*(H-h)/aspect,r-R]));
      });
    }
    bridge(ring(r,h),ring(R,H),m);
  }
}
// Parametric quilt surface, with the first parameter circling the seat.
function quilt(fn,m){
  group++;
  let prev;
  for(let j=0;j<=40;j++){
    const v=j/40;
    const ring=Array.from({length:145},(_,k)=>{
      const a=tau*k/144;
      const du=sub(fn(a+.001,v),fn(a-.001,v));
      const dv=sub(fn(a,v+.001),fn(a,v-.001));
      return point(fn(a,v),unit(cross(dv,du)));
    });
    if(prev)bridge(prev,ring,m);
    prev=ring;
  }
}
function box(x,y,z,w,d,h,m,b=.008,angle=0){
  group++;
  b=Math.min(b,h*.46,w*.35,d*.35);
  let c=C(angle),s=S(angle);
  function ring(inset,Z){
    let a=w/2-inset,l=d/2-inset,r=Math.max(.0001,b*1.5-inset);
    return [[-a+r,-l],[a-r,-l],[a,-l+r],[a,l-r],[a-r,l],[-a+r,l],[-a,l-r],[-a,-l+r]]
      .map(([u,v])=>[x+u*c-v*s,y+v*c+u*s,z+Z]);
  }
  const rings=[ring(b,0),ring(0,b),ring(0,h-b),ring(b,h)];
  for(let i=0;i<8;i++){
    const j=(i+1)%8;
    for(let t=1;t<4;t++){
      let a=rings[t-1][i],v=rings[t-1][j],u=rings[t][i],n=unit(cross(sub(v,a),sub(u,a)));
      quad(...[a,v,rings[t][j],u].map(p=>point(p,n)),m);
    }
    for(let t of [0,3]){
      let n=[0,0,t===0?-1:1];
      tris.push([point([x,y,z+(t?h:0)],n),point(rings[t][i],n),point(rings[t][j],n),m,group]);
    }
  }
}
function ball(p,r,m,sy=1,sz=1,ang=0){
  group++;let prev;
  for(let j=0;j<=10;j++){
    let a=j*PI/10-PI/2;
    let ring=Array.from({length:17},(_,k)=>{
      let t=tau*k/16,u=C(t)*C(a),v=S(t)*C(a),w=S(a);
      let rot=(x,y,z)=>[x*C(ang)-y*S(ang),x*S(ang)+y*C(ang),z];
      return point(add(p,rot(u*r,v*r*sy,w*r*sz)),unit(rot(u,v/sy,w/sz)));
    });
    if(prev)bridge(prev,ring,m);
    prev=ring;
  }
}
function tube(path,r,m){
  group++;let prev,v;
  for(let j=0;j<path.length;j++){
    let d=unit(sub(path[Math.min(j+1,path.length-1)],path[Math.max(0,j-1)]));
    if(!v)v=Math.abs(d[2])>.95?[0,1,0]:[0,0,1];
    let u=unit(cross(d,v));v=unit(cross(u,d));
    let ring=Array.from({length:11},(_,k)=>{
      let t=tau*k/10,n=add(mul(u,C(t)),mul(v,S(t)));
      return point(add(path[j],mul(n,Array.isArray(r)?r[j]:r)),n);
    });
    if(prev)bridge(prev,ring,m);
    prev=ring;
  }
}
function arc(f,r,m,n=28){tube(Array.from({length:n+1},(_,j)=>f(j/n)),r,m);}
const dirs=['south','east','north','west'];
function model(fn){group=0;tris=[];fn();}
function render(direction,span,offset,size=320){
  const aa=3,w=size*aa,scale=w/span,rot=dirs.indexOf(direction)*PI/2;
  const depth=new Float32Array(w*w).fill(-10),ids=new Uint32Array(w*w),rgb=new Float32Array(w*w*3);
  const view=p=>[p[0]*C(rot)-p[1]*S(rot),p[0]*S(rot)+p[1]*C(rot),p[2]];
  const key=unit([-.55,-.42,.91]),half=unit([-.47,-1.12,1.68]);
  const colors={},cache=new Map();
  function vertex(a){
    let out=cache.get(a);
    if(!out){
      const [x,y,z]=view(a.p),n=view(a.n);
      const l=dot(n,key),spec=Math.max(0,dot(n,half));
      const glint=Math.pow(spec,23)*.55+Math.pow(spec,85)*.5;
      out=[w*.5+x*scale,w*.5+(offset-.76*y-.65*z)*scale,.76*z-.65*y,
        .76+.27*l+.09*n[2],glint,l];
      cache.set(a,out);
    }
    return out;
  }
  for(let [va,vb,vc,m,id] of tris){
    let a=vertex(va),b=vertex(vb),c=vertex(vc);
    let ux=b[0]-a[0],uy=b[1]-a[1],vx=c[0]-a[0],vy=c[1]-a[1],det=ux*vy-vx*uy;
    if(Math.abs(det)<.00001)continue;
    let left=Math.max(0,Math.ceil(Math.min(a[0],b[0],c[0])-.5)),right=Math.min(w-1,Math.max(a[0],b[0],c[0])-.5);
    let top=Math.max(0,Math.ceil(Math.min(a[1],b[1],c[1])-.5)),bottom=Math.min(w-1,Math.max(a[1],b[1],c[1])-.5);
    let base=colors[m]??=(palette[m]||m).match(/../g).map(x=>parseInt(x,16));
    let metal=['gold','gilt','bronze','jade','sea','teal'].includes(m);
    for(let y=top;y<=bottom;y++)for(let x=left;x<=right;x++){
      let dx=x+.5-a[0],dy=y+.5-a[1],v=(dx*vy-dy*vx)/det,t=(ux*dy-uy*dx)/det,u=1-v-t;
      if(v<-.000001||t<-.000001||u<-.000001)continue;
      let i=y*w+x,z=u*a[2]+v*b[2]+t*c[2];if(z<depth[i])continue;
      depth[i]=z;ids[i]=id;
      let l=u*a[3]+v*b[3]+t*c[3],spec=u*a[4]+v*b[4]+t*c[4];
      let shine=(metal?99:34)*spec;
      if(m==='flame'||m==='light'){l=.99+.11*spec;shine=20;}
      for(let k=0;k<3;k++)rgb[3*i+k]=base[k]*l+shine+(metal?7:3);
    }
  }
  // Screen-space ink, contact shadows and a thin reflected rim at depth breaks.
  let accum=new Float32Array(size*size*4),edge=Math.max(1,Math.round(scale*.010)),r=Math.round(scale*.0055),occ=Math.round(scale*.034);
  let margin=w;
  for(let y=0;y<w;y++)for(let x=0;x<w;x++){
    let i=y*w+x,idx=4*(Math.floor(y/aa)*size+Math.floor(x/aa));
    if(!ids[i]){
      if(!ids[i-edge]&&!ids[i+edge]&&!ids[i-edge*w]&&!ids[i+edge*w])continue;
      accum[idx]+=45;accum[idx+1]+=33;accum[idx+2]+=27;accum[idx+3]++;
      continue;
    }
    margin=Math.min(margin,x,y,w-1-x,w-1-y);
    let shadow=0,outline=0,rim=0;
    for(let j of [-r,r,-w*r,w*r]){
      let dist=depth[i+j]-depth[i];
      if(!ids[i+j])outline=Math.max(outline,.65);
      else if(dist>.014)outline=Math.max(outline,.61);
      else if(ids[i+j]!==ids[i]&&dist>-.006)outline=Math.max(outline,.42);
      if(j<0&&dist<-.04)rim=.10;
    }
    for(let j of [-occ,occ,-occ*w,occ*w,occ*w+occ,occ*w-occ,-occ*w-occ,-occ*w+occ]){
      let f=depth[i+j]-depth[i];if(f>.035&&f<.42)shadow+=.052;
    }
    for(let k=0;k<3;k++)accum[idx+k]+=(rgb[3*i+k]*(1-shadow)+rim*180)*(1-outline)+[40,23,16][k]*outline;
    accum[idx+3]++;
  }
  if(margin<=edge+1)throw Error('Clipped view '+direction+' margin '+margin);
  let pixels=new Uint8ClampedArray(accum.length);
  for(let i=0;i<accum.length;i+=4){
    let count=accum[i+3];
    if(!count)continue;
    for(let k=0;k<3;k++)pixels[i+k]=accum[i+k]/count;
    pixels[i+3]=255*count/(aa*aa);
  }
  let out=createCanvas(size,size);
  out.getContext('2d').putImageData(new ImageData(pixels,size,size),0,0);
  return out;
}
module.exports={surface,quilt,ball,tube,arc,box,lathe,polar,add,model,render,dirs};
