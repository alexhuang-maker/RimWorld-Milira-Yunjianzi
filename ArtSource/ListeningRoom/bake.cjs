// node bake.cjs [preview-output-directory]   (requires @napi-rs/canvas)
const {createCanvas}=require('@napi-rs/canvas'),fs=require('fs'),path=require('path');
const {model,render,dirs}=require('./model.cjs');
const studio=require('./studio.cjs');
const floor=require('./inlay.cjs');
const out=path.join(__dirname,'../../Content/Textures/Yunjianzi/Buildings/ListeningRoom');
fs.mkdirSync(out,{recursive:true});
function save(dest,image){fs.writeFileSync(dest+'.png',image.toBuffer('image/png'));}
function bake(map,kind){
  let rows=Object.keys(map).length;
  if(!rows)return;
  const bounds=dirs.map(()=>({low:1,high:0}));
  let sheet=createCanvas(4*246,rows*238),ctx=sheet.getContext('2d');
  ctx.fillStyle='#6d5542';ctx.fillRect(0,0,sheet.width,sheet.height);
  for(let [i,[key,fn]] of Object.entries(map).entries()){
    let wall=kind==='wall',seat=kind==='cushion';
    if(kind!=='floor'&&kind!=='daily')model(fn);
    for(let [j,dir] of dirs.entries()){
      let rot=wall?['north','west','south','east'][j]:dir;
      // The foreshortened shelf still has to fit between adjacent wall cells.
      // The nearest rabbit ear otherwise overhangs the next ledge by 0.08 tile.
      let sideShelf=wall && j%2===1 && key!=='Lamp' && key!=='Pendant';
      const hangingOffset=(j%2===0 && (key==='Slips'||key==='Gourd')) ? .188 : .233;
      let im=kind==='floor'||kind==='daily'?fn(j):seat?render(rot,1,.06,320):
        wall?render(rot,sideShelf?1.325:1.15,hangingOffset,256):render(rot,1.7,.405,340);
      if(wall){
        const {width:w}=im,data=im.getContext('2d').getImageData(0,0,w,w).data;
        for(let k=3;k<data.length;k+=4){
          if(data[k]<100)continue;
          const y=Math.floor(k/(4*w));
          bounds[j].low=Math.min(bounds[j].low,y/w);
          bounds[j].high=Math.max(bounds[j].high,(y+1)/w);
        }
      }
      let dest=seat?path.join(out,'../Meditation'):out;
      save(path.join(dest,key+'_'+dir),im);
      if(seat&&j===0)save(path.join(dest,key),im);
      let x=j*246,y=i*238;
      ctx.fillStyle=(i+j)%2?'#ad8967':'#987457';ctx.fillRect(x+1,y+1,244,236);
      ctx.drawImage(im,x+7,y+3,232,232);
    }
    console.log(key);
  }
  if(kind==='wall'){
    for(const [i,b] of bounds.entries()){
      const span=1.15*(b.high-b.low);
      if(span>.96)throw Error('Neighbouring wall decorations too close: '+dirs[i]+' '+span);
    }
    const shared=1.15*(bounds[0].high-bounds[2].low)*.68;
    if(shared>=2-.724-.68)throw Error('Shared wall faces overlap');
  }
  if(process.argv[2])save(path.join(process.argv[2],kind),sheet);
}
const sets={wall:require('./wall.cjs'),cushion:require('./cushion.cjs'),studio,floor};
const requested=process.argv[3]==='legacy'?'floor':process.argv[3];
for(const [kind,parts] of Object.entries(sets))if(!requested||requested===kind)bake(parts,kind);
if(!requested||requested==='daily')require('./daily.cjs')().then(parts=>bake(parts,'daily'));
