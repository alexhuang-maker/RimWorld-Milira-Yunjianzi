// Slice the transparent 2x2 atlases into RimWorld's four
// Graphic_Multi textures. Widths and heights are in map cells. A single scale
// is applied per sprite, keeping the illustrated proportions and a shared floor.
const {createCanvas,loadImage}=require('@napi-rs/canvas');
const path=require('path');
const side=360,span=1.45,offset=.185;
const pieces={
  Censer:[.87,.794,.232],
  SwordRest:[1.00,.755,.28],
  Herb:[.88,.785,.286],
  Cloak:[.88,.99,.258],
  Star:[.78,.954,.25],
  Basin:[.66,.793,.298],
  Pack:[.694,.721,.27]
};
async function prepare(){
  const result={};
  for(const [key,[width,height,base]] of Object.entries(pieces)){
    const atlas=await loadImage(path.join(__dirname,'Daily',key+'.png'));
    const w=atlas.width,h=atlas.height,g=createCanvas(w,h).getContext('2d');
    g.drawImage(atlas,0,0);
    const pixels=g.getImageData(0,0,w,h).data;
    // The sword tip reaches slightly beyond the centre line. Split the columns
    // inside their transparent gutter and verify the sides before packing.
    const split=Math.round(w*(key==='SwordRest' ? .558 : .5)),mid=Math.floor(h*.5);
    result[key]=dir=>{
      // In an east-facing view the front sprite's right edge recedes. Use
      // the handle, moon, sash and towel to determine the actual side shown.
      const reverse=dir%2===1&&['Pack','Star','Cloak','Basin'].includes(key);
      const bottom=reverse ? dir===1 : dir>=2;
      const x0=dir%2?split:0,x1=dir%2?w:split,y0=bottom?mid:0,y1=bottom?h:mid;
      let l=x1,r=x0,b=y0,t=y1;
      for(let y=y0;y<y1;y++)for(let x=x0;x<x1;x++){
        if(pixels[(w*y+x)*4+3]<112)continue;
        l=Math.min(l,x);r=Math.max(r,x);t=Math.min(t,y);b=Math.max(b,y);
      }
      if(l<=x0||r>=x1-1||t<=y0||b>=y1-1||r<=l||t>=b)
        throw Error('Check atlas gutter: '+key+' '+dir+' '+[l,t,r,b]);
      const size=side/span;
      const cap=dir%2?height:Math.min(height,width*(b-t)/(r-l));
      // A round, level bamboo tray must keep the same projected rim width.
      if(key==='Herb'&&Math.abs((r-l)/(b-t)-1.12)>.045)throw Error('Check herb tray perspective');
      const scale=key==='Herb'?size*width/(r-l):size*cap/(b-t);
      const left=(side-(r-l)*scale)/2,top=side/2+(offset+base)*size-(b-t)*scale;
      if(Math.min(left,top,side-(top+cap*size))<3)throw Error('Outside canvas: '+key);
      const out=createCanvas(side,side),ctx=out.getContext('2d');
      ctx.imageSmoothingQuality='high';
      ctx.drawImage(atlas,x0,y0,x1-x0,y1-y0,left-(l-x0)*scale,top-(t-y0)*scale,(x1-x0)*scale,(y1-y0)*scale);
      return out;
    };
  }
  return result;
}
module.exports=prepare;
