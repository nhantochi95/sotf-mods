// Lists how linked structures sit relative to each other: node rules.js [-t type,type] files...
const L = require('./lib'); const a = process.argv.slice(2); const only = a[0] === '-t' ? a.splice(0, 2)[1].split(',') : null;
const R = v => Math.round(v * 20) / 20 + 0; const V = p => `[${R(p.x)},${R(p.y)},${R(p.z)}]`; const T = {}, E = {}, N = {};
for (const f of a) { const d = L.load(f); L.each(d, (s, t) => {
  const pat = s.Elements.map(e => e.ProfileID).join(','); (E[t] ??= {})[pat] = (E[t][pat] || 0) + 1; (N[t] ??= {})[s.LinkedStructures.length] = 1;
  s.LinkedStructures.forEach((k, i) => { const o = k && d.Structures[k.TypeID]?.[k.InstanceID]; if (!o) return; const r = L.inv(s.Rotation);
    const key = `${t}->${k.TypeID} ${V(L.rot(r, L.sub(o.Position, s.Position)))} f${V(L.rot(r, L.fwd(o.Rotation)))}`; ((T[key] ??= {})[i] ??= 0); T[key][i]++; }); }); }
for (const t in E) if (!only || only.includes(t)) console.log('E', t, 'slots', Object.keys(N[t]).join('/'), Object.entries(E[t]).sort((x, y) => y[1] - x[1]).slice(0, 10).map(x => x.join(' x')).join(' | '));
for (const k of Object.keys(T).sort()) if (!only || only.includes(k.split('->')[0])) console.log(k, JSON.stringify(T[k]));
