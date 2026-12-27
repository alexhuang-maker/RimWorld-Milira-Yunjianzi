// Import framed 2×2 character sheets at the same square resolution as SummonZhuxie.
const fs = require('node:fs');
const path = require('node:path');
const {createCanvas,loadImage} = require('@napi-rs/canvas');
const dst = path.resolve(__dirname, '../../Content/Textures/Yunjianzi/UI/Abilities');
const sheets = {
    Personal: ['SpiritTransfer','ThreeStars','LeaveRetreat','RestCamp'],
    Vows: ['TenWishes','WishExchange','WishMend',null],
    GourdPour: ['GourdPour'],
    Tides: ['WindWard','WindRiposte','CallWaters','SpiritSurge']
};

async function exportSkills(selected = Object.keys(sheets)) {
    const ready = new Map();
    for (const file of selected) {
        const src = await loadImage(path.join(__dirname, file + '.png'));
        const grid = Math.sqrt(sheets[file].length);
        const side = src.width / grid;
        if (!Number.isInteger(side) || side < 512 || src.height !== src.width)
            throw Error('Check panel size: ' + file);
        for (const [index, name] of sheets[file].entries()) {
            if (!name) continue;
            const canvas = createCanvas(512, 512);
            const g = canvas.getContext('2d');
            g.imageSmoothingQuality = 'high';
            g.drawImage(src, index % grid * side, Math.floor(index/grid) * side, side, side, 0, 0, 512, 512);
            // Object cutouts have transparent edges. A skill must fill the square.
            const pixels = g.getImageData(0,0,512,512).data;
            for (let i = 3; i < pixels.length; i += 4)
                if (pixels[i] < 255) throw Error('Non-opaque skill panel: ' + name);
            if (ready.has(name)) throw Error('Duplicate skill panel: ' + name);
            ready.set(name, canvas.toBuffer('image/png'));
        }
    }
    for (const [name, buffer] of ready)
        fs.writeFileSync(path.join(dst, name + '.png'), buffer);
    console.log('Framed skills:', [...ready.keys()].join(', '));
}
module.exports = exportSkills;
if (require.main === module) exportSkills(process.argv.length > 2 ? process.argv.slice(2) : undefined);
