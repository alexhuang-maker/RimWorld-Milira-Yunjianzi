// Building commands and book navigation only. Character actions use framed panels.
const path = require('path'), fs = require('fs');
const { createCanvas, loadImage } = require('@napi-rs/canvas');
const target = path.join(__dirname, '../../Content/Textures/Yunjianzi/UI/Abilities');
async function bake(sheet, names, pixels) {
    const atlas = await loadImage(path.join(__dirname, sheet+'.png'));
    const grid = Math.sqrt(names.length), step = atlas.width/grid;
    const rows = grid===3 ? [0,418,816,atlas.height] : [0,atlas.height];
    const cols = Array.from({length:grid+1},(_,i)=>Math.round(i*step));
    const src = createCanvas(atlas.width, atlas.height).getContext('2d');
    src.drawImage(atlas,0,0);
    for (const [i,name] of names.entries()) {
        if (!name) continue;
        const x=cols[i%grid],row=Math.floor(i/grid),y=rows[row],height=rows[row+1]-y;
        const side=cols[i%grid+1]-x, data=src.getImageData(x,y,side,height).data;
        let l=side,t=height,r=0,b=0;
        for(let j=0;j<data.length;j+=4){
            if(data[j+3]<96)continue;
            const dx=(j/4)%side,dy=Math.floor(j/(side*4));
            l=Math.min(l,dx);r=Math.max(r,dx);t=Math.min(t,dy);b=Math.max(b,dy);
        }
        if(l<2||t<2||r>side-3||b>height-3||l>=r||t>=b)throw Error('Check margins of '+name+' '+[l,t,r,b]);
        const out=createCanvas(pixels,pixels),g=out.getContext('2d');
        g.imageSmoothingQuality='high';
        const s=pixels*.946/Math.max(r-l+1,b-t+1);
        g.drawImage(atlas,x,y,side,height,(pixels-(l+r+1)*s)/2,(pixels-(t+b+1)*s)/2,side*s,height*s);
        fs.writeFileSync(path.join(target,name+'.png'),out.toBuffer('image/png'));
        console.log(name,l,t,r,b);
    }
}
(async()=>{
    await bake('RoomZither',['RoomZither'],320);
    await bake('Commands',['WayBook','TreasureMirror','PillCase','AutoFuel','HaulFuel','BoostFire',null,'RainRescue','CourtyardMap'],256);
    await require('./export-skills.cjs')();
})();
