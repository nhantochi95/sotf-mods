// node check.js rules.txt design.json... : compares generated links with the ones found in the game's own cabins (rules.js output)
const L = require('./lib'), fs = require('fs'); const [, , rules, ...files] = process.argv; const K = {};
for (const l of fs.readFileSync(rules, 'utf8').split('\n')) {
  const a = l.split(' '); if (a.length < 4 || !a[0].includes('->')) continue;
  (K[a[0]] ??= []).push({ p: JSON.parse(a[1]), f: a[2].includes('NaN') ? [9, 9, 9] : JSON.parse(a[2].slice(1)), s: JSON.parse(a[3]) });
}
for (const file of files) {
  const d = L.load(file), bad = {}, stat = { ok: 0, odd: 0, unknown: 0 };
  L.each(d, s => s.LinkedStructures.forEach((k, i) => {
    if (!k) return; const o = d.Structures[k.TypeID][k.InstanceID], q = L.inv(s.Rotation), v = L.rot(q, L.sub(o.Position, s.Position)), f = L.rot(q, L.fwd(o.Rotation));
    const m = (K[`${s.TypeID}->${k.TypeID}`] || []).filter(r => Math.hypot(r.p[0] - v.x, r.p[1] - v.y, r.p[2] - v.z) < .13 && Math.hypot(r.f[0] - f.x, r.f[1] - f.y, r.f[2] - f.z) < .15);
    const r = !m.length ? 'unknown' : m.some(x => x.s[i]) ? 'ok' : 'odd'; stat[r]++; if (r === 'ok') return;
    const n = `${r} ${s.TypeID}->${k.TypeID} [${[v.x, v.y, v.z].map(x => x.toFixed(2))}] f[${[f.x, f.y, f.z].map(x => x.toFixed(1))}] slot ${i} game ${JSON.stringify(m.map(x => x.s))}`; bad[n] = (bad[n] || 0) + 1;
  }));
  console.log(file, stat); for (const k in bad) console.log(' ', bad[k] + 'x', k);
}
