// Geometry helpers for the game's free form construction format (Unity: left handed, y up, metres).
const fs = require('fs');
const mul = (a, b) => ({ x: a.w*b.x+a.x*b.w+a.y*b.z-a.z*b.y, y: a.w*b.y-a.x*b.z+a.y*b.w+a.z*b.x, z: a.w*b.z+a.x*b.y-a.y*b.x+a.z*b.w, w: a.w*b.w-a.x*b.x-a.y*b.y-a.z*b.z });
const inv = r => ({ x: -r.x, y: -r.y, z: -r.z, w: r.w });
const rot = (r, v) => { const p = mul(mul(r, { ...v, w: 0 }), inv(r)); return { x: p.x, y: p.y, z: p.z }; };
const sub = (a, b) => ({ x: a.x-b.x, y: a.y-b.y, z: a.z-b.z });
const add = (a, b) => ({ x: a.x+b.x, y: a.y+b.y, z: a.z+b.z });
const fwd = r => rot(r, { x: 0, y: 0, z: 1 });
// Saves omit zero fields, so fill them in. Accepts a raw export or a ConstructionsSaveData.json.
function load(file) {
  const raw = JSON.parse(fs.readFileSync(file)); const d = raw.Data?.Constructions ? JSON.parse(raw.Data.Constructions) : raw;
  const v = (o, ks) => { o ??= {}; for (const k of ks) o[k] ??= 0; return o; };
  d.Structures = d.Structures.map(l => (l || []).map(s => {
    if (!s) return s;
    s.Position = v(s.Position, 'xyz'); s.Rotation = v(s.Rotation, 'xyzw');
    s.LinkedStructures = (s.LinkedStructures || []).map(k => k && v(k, ['TypeID', 'InstanceID']));
    s.Elements = (s.Elements || []).map(e => ({ ...e, Position: v(e.Position, 'xyz'), Rotation: v(e.Rotation, 'xyzw') }));
    return s;
  }));
  return d;
}
const each = (d, f) => d.Structures.forEach((l, t) => l.forEach((s, i) => s && f(s, t, i)));
module.exports = { mul, inv, rot, sub, add, fwd, load, each };
