// Floors and storeys of every size, for the design tool.  node parts.js  -> SotfHouseBlueprints/Designs/Parts.txt.gz
// One line per part: name, tab, design. The long side is always x.
// Unfinished blueprints in saves refer to these designs: do not change one after a release.
const fs = require('fs'), path = require('path'), zlib = require('zlib'), { build, toJson } = require('./house');
const lines = [];
for (let nx = 1; nx <= 8; nx++) for (let nz = 1; nz <= nx; nz++) {
  const a = build({ nx, nz }), put = (kind, all) => lines.push(kind + nx + 'x' + nz + '\t' + JSON.stringify(toJson(all)));
  put('Floor', a.ground); if (a.storey) { put('Storey', a.storey); put('StoreyTurned', build({ nx, nz, turn: true }).storey); }
}
const packed = zlib.gzipSync(lines.join('\n'), { level: 9 }); fs.writeFileSync(path.join(__dirname, '../../SotfHouseBlueprints/Designs/Parts.txt.gz'), packed);
console.log(lines.length, 'parts', packed.length, 'bytes');
if (process.argv[2]) for (const l of lines) { const [n, j] = l.split('\t'); if (/4x3|3x2/.test(n)) fs.writeFileSync(path.join(process.argv[2], n + '.json'), j); }
