// Inlaid metal ribbons. Every join uses the same profile exactly at the cell midpoint.
const {createCanvas,Path2D}=require('@napi-rs/canvas');
const {cos,sin,PI}=Math;
const ink='#45281d',gold='#efb753',light='#ffe6a1',ivory='#fff3d1',sea='#145551',jade='#6ed5ba',red='#c53f29';
function paint(key,j){
  const wide=key==='Crane',n=wide?512:256;
  let img=createCanvas(n,n),g=img.getContext('2d');
  g.translate(n/2,n/2);g.scale(n/256,n/256);g.rotate(-PI*j/2);
  g.lineCap='round';g.lineJoin='round';
  function draw(d,fill,color,width){
    let p=typeof d==='string'?new Path2D(d):d;
    if(fill){g.fillStyle=fill;g.fill(p);}
    if(color){g.lineWidth=width;g.strokeStyle=color;g.stroke(p);}
  }
  function disk(x,y,r,c,line,w=2){
    let p=new Path2D();p.arc(x,y,r,0,2*PI);draw(p,c,line,w);
  }
  function repeat(n,f){
    for(let i=0;i<n;i++){g.save();g.rotate(2*PI*i/n);f(i);g.restore();}
  }
  function flower(x,y,s){
    g.save();g.translate(x,y);g.scale(s,s);
    repeat(5,()=>draw('M0 0 Q-17 -13 0 -25 Q17 -13 0 0Z',ivory,ink,2.3));
    disk(0,0,9,gold,ink);disk(0,0,4,red);
    g.restore();
  }
  if(wide){
    // Two-tile roundel: a red-crowned crane descending past the moon.
    disk(0,0,116,null,ink,6);disk(0,0,116,null,gold,3.3);
    disk(0,0,106,null,ink,14);disk(0,0,106,null,sea,10);
    disk(0,0,99,null,light,2.6);
    repeat(12,()=>{
      draw('M-21 -106 L-10 -106 L-10 -103 L-4 -103 L-4 -109 L-14 -109',null,gold,2.1);
      draw('M21 -106 L10 -106 L10 -109 L4 -109 L4 -103 L14 -103',null,gold,2.1);
      disk(0,-106,1.8,ivory);
    });
    repeat(4,()=>{
      draw('M0 -123 L13 -106 L0 -91 L-13 -106Z',gold,ink,2);
      draw('M0 -118 L8 -106 L0 -96 L-8 -106Z',jade,sea,2);
    });
    disk(32,-32,40,sea,ink,3);disk(32,-32,38,gold,light,2);
    disk(32,-32,32,'#e37738',light,1.5);
    draw('M-20 -25 C-43 -45 -50 -76 -14 -90 Q-30 -71 -23 -60 L-10 -78 Q-19 -53 5 -31 Q17 -12 14 5 Z',jade,ink,3);
    // Tail, trailing legs, body and curling neck.
    draw('M-19 19 L-80 45 M-22 25 L-66 54',null,ink,5);
    draw('M-19 19 L-80 45 M-22 25 L-66 54',null,gold,2);
    draw('M-22 -1 Q-48 15 -90 14 Q-76 28 -59 27 L-81 34 Q-36 45 -9 19Z',sea,ink,2.7);
    draw('M-59 19 Q-52 24 -38 22 M-57 31 Q-44 31 -32 25',null,jade,2.4);
    draw('M-52 14 Q-34 -5 -4 -6 C24 -4 18 -28 38 -35 Q53 -41 58 -31 L90 -25 L56 -23 C35 -23 43 -1 24 14 Q0 32 -52 14Z',ivory,ink,3.5);
    draw('M18 1 Q25 -32 44 -34 L56 -31 L87 -25 L49 -27 Q37 -26 32 -9 Q26 -1 18 1Z',sea);
    draw('M37 -34 Q48 -43 57 -32 L51 -30Z',red,ink,1.4);disk(49,-30,1.9,light);
    draw('M2 6 C-4 -35 -51 -66 -85 -53 Q-62 -48 -59 -38 L-90 -34 Q-84 -23 -63 -21 L-92 -14 Q-85 -3 -56 -5 L-75 5 Q-33 14 2 6Z',sea,ink,3);
    draw('M3 8 C-9 -25 -34 -42 -62 -45 Q-49 -34 -40 -31 L-66 -30 Q-55 -22 -40 -20 L-70 -14 Q-59 -8 -41 -9 L-59 0 Q-24 5 3 8Z',ivory,ink,2.2);
    draw('M-50 -37 Q-29 -28 -18 -15 M-49 -26 Q-30 -20 -20 -10 M-49 -14 L-22 -7',null,gold,2);
    for(let [x,y,k] of [[24,50,1],[-16,74,.81]]){
      g.save();g.translate(x,y);g.scale(k,k);
      let d='M-54 2 L26 2 C48 2 53 -26 31 -25 C14 -25 15 -6 28 -7 C36 -7 35 -14 31 -14 M-29 3 Q-1 3 2 -11 Q7 -23 16 -22';
      draw(d,null,ink,7.3);draw(d,null,light,4);g.restore();
    }
    flower(-44,55,.43);flower(76,8,.46);
  }else{
    // South preview: horizontal straight, east/south elbow, south-facing end.
    const segments={Band:['M-134 0 H134'],Bend:['M0 134 V56 Q0 0 56 0 H134'],
      Tip:['M0 134 V0'],Fork:['M-134 0 H134','M0 0 V134'],Knot:['M-134 0 H134','M0 -134 V134']};
    for(let [w,c] of [[40,ink],[32,gold],[21,sea],[5,jade]])
      for(let d of segments[key])draw(d,null,c,w);
    function fin(){
      draw('M-25 59 L0 84 L25 59 L0 69Z',light,ink,3.8);
      draw('M-14 25 C-16 50 -44 61 -50 40 C-54 21 -30 21 -32 35 Q-35 43 -42 38',null,ink,12);
      draw('M-14 25 C-16 50 -44 61 -50 40 C-54 21 -30 21 -32 35 Q-35 43 -42 38',null,gold,6);
    }
    if(key==='Bend'){
      draw('M-18 55 Q-18 -18 55 -18',null,ink,12);
      draw('M-18 55 Q-18 -18 55 -18',null,light,6);
      flower(14,14,1.23);
      draw('M-4 -4 Q-24 -7 -31 -31 Q-7 -24 -4 -4Z',jade,ink,3.2);
    }else{
      repeat(4,k=>{
        if(key==='Knot'||(key==='Band'&&k%2)||(key==='Fork'&&k!==2)||key==='Tip'&&k===0)fin();
      });
      if(key==='Tip')draw('M-25 -16 Q-19 -52 0 -76 Q19 -52 25 -16Z',gold,ink,5);
      g.rotate(PI/4);
      const a=key==='Band'?23:33;
      g.scale(a/33,a/33);
      draw('M-33 -33 H33 V33 H-33Z',gold,ink,5);
      draw('M-24 -24 H24 V24 H-24Z',sea,ink,3);
      g.rotate(-PI/4);
      if(key==='Band'){disk(0,0,16,jade);disk(-4,-5,6,ivory);}
      else flower(0,0,1.05);
    }
  }
  return img;
}
exports.Crane=j=>paint('Crane',j);
// Archived pieces remain loadable for old saves. Only rebake them explicitly.
if(process.argv[3]==='legacy'){
  for(const name of ['Band','Bend','Tip','Fork','Knot'])exports[name]=j=>paint(name,j);
}
