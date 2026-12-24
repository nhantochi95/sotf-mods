// Generates a gabled log house in the game's own free form construction format.
//   node house.js   -> writes the designs into SotfHouseBlueprints/Designs
// Grid: x runs along the ridge, z across the gable. U = cell size, H = storey height, R = roof rise per cell.
const fs = require('fs'), path = require('path'); const L = require('./lib');
const U = 2.26, H = 2.7, R = 1.35, Y0 = 0.22;
const T = { fake: 1, pillar: 2, beam: 3, floor: 4, ramp: 5, stairs: 6, wall: 8, door: 16, apex: 40 };
const LOG = 5, WIN = 4;
const SOLID = [LOG, LOG, LOG, LOG, LOG], WINDOW = [LOG, LOG, WIN, WIN, LOG], DOORWAY = [WIN, WIN, WIN, WIN, WIN];
const V = (x, y, z) => ({ x, y, z }), scale = (a, s) => V(a.x * s, a.y * s, a.z * s), len = a => Math.hypot(a.x, a.y, a.z);
const near = (a, b, e = 0.06) => len(L.sub(a, b)) < e;
// quaternion from orthonormal axes
function basis(x, y, z) {
  const m = [[x.x, y.x, z.x], [x.y, y.y, z.y], [x.z, y.z, z.z]], t = m[0][0] + m[1][1] + m[2][2]; let q;
  if (t > 1e-6) { const s = Math.sqrt(t + 1) * 2; q = [(m[2][1] - m[1][2]) / s, (m[0][2] - m[2][0]) / s, (m[1][0] - m[0][1]) / s, s / 4]; }
  else {
    const i = m[0][0] > m[1][1] && m[0][0] > m[2][2] ? 0 : m[1][1] > m[2][2] ? 1 : 2, j = (i + 1) % 3, k = (i + 2) % 3;
    const s = Math.sqrt(1 + m[i][i] - m[j][j] - m[k][k]) * 2; q = []; q[i] = s / 4; q[j] = (m[j][i] + m[i][j]) / s; q[k] = (m[k][i] + m[i][k]) / s; q[3] = (m[k][j] - m[j][k]) / s;
  }
  return { x: q[0], y: q[1], z: q[2], w: q[3] };
}
const cross = (a, b) => V(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
const UP = V(0, 1, 0), look = d => basis(cross(UP, d), UP, d), pitch = a => ({ x: Math.sin(a / 2), y: 0, z: 0, w: Math.cos(a / 2) });
const roll = a => ({ x: 0, y: 0, z: Math.sin(a / 2), w: Math.cos(a / 2) }), ID = { x: 0, y: 0, z: 0, w: 1 }, UPRIGHT = { x: 0, y: -Math.SQRT1_2, z: -Math.SQRT1_2, w: 0 };

function build(o) {
  const all = [], cx = o.nx / 2;
  const P = (x, y, z) => V((x - cx) * U, Y0 + y, z * U);
  const el = (profile, p, r = ID, l = 1) => ({ profile, p, r, l });
  const add = (type, pos, rot, els, extra = {}) => { const s = { type, pos, rot, els, links: [], ...extra }; all.push(s); return s; };
  const flat = (x, y, z, dx, dz) => add(T.beam, P(x, y, z), look(V(dx, 0, dz)), [el(1, V(0, 0, U / 2))], { a: P(x, y, z), b: P(x + dx, y, z + dz) });
  // a sloped log, from its upper end down
  const slope = (x, y, z, dx, dz, drop) => add(T.beam, P(x, y, z), look(V(dx, 0, dz)),
    [el(1, V(0, -drop / 2, U / 2), pitch(Math.atan2(drop, U)), Math.hypot(U, drop) / U)], { a: P(x, y, z), b: P(x + dx, y - drop, z + dz), sloped: true });
  const pillar = (x, y, z, h) => add(T.pillar, P(x, y, z), ID, [el(h === H ? 2 : 41, V(0, h / 2, 0), UPRIGHT)], { base: P(x, y, z), top: P(x, y + h, z) });
  const floor = (x, y, z) => add(T.floor, L.add(P(x + .5, y, z + .5), V(0, .16, 0)), look(V(1, 0, 0)), [0, 1, -1, -2, 2].map(i => el(6, V(i * .4524, 0, 0))));
  const wall = (x, y, z, dx, dz, logs) => add(T.wall, L.add(P(x + dx / 2, y, z + dz / 2), V(0, .45, 0)), look(V(dx, 0, dz)), logs.map((p, i) => el(p, V(0, i * .45, 0))), { rows: logs.length });
  const apex = (x, y, z, dz) => add(T.apex, L.add(P(x, y, z), V(0, .45, 0)), look(V(0, 0, dz)), [el(9, V(0, 0, .75), ID, .77), el(7, V(0, .45, .38), ID, .9)]);
  const ramp = (x, y, z, dz, n, step) => {
    const l = Math.hypot(U, R), d = V(0, -R / l, dz * U / l), up = V(0, U / l, dz * R / l), rot = basis(d, up, cross(d, up));
    return add(T.ramp, L.add(P(x + .5, y, z), L.rot(rot, V(.11, .16, 0))), rot, Array.from({ length: n }, (_, i) => el(6, V(i * step, 0, 0))));
  };
  // climbs one cell towards +x (way = 1) or -x (way = -1), upper edge on that side of cell x
  const stairs = (x, y, z, way = 1) => {
    const l = Math.hypot(U, H), u = V(way * U / l, H / l, 0), n = V(-way * H / l, U / l, 0), rot = basis(u, n, cross(u, n)), top = way > 0 ? x + 1 : x;
    slope(top, y + H, z, -way, 0, H); slope(top, y + H, z + 1, -way, 0, H);
    add(T.stairs, L.sub(P(top, y + H, z + .5), L.rot(rot, V(1.64, -.1, 0))), rot, Array.from({ length: 9 }, (_, i) => el(6, V(1.56 - i * .4205, .058, 0), roll(-Math.atan2(H, U)))));
  };

  // two stackable parts of any size, linked as if they already stood on each other: the ground floor, and a storey with stairs
  if (o.nz) {
    // stairs in the middle; every other storey turns back in the neighbouring row, so it starts next to the hole of the one below
    const sx = Math.floor((o.nx - 1) / 2), sz = Math.floor(o.nz / 2) - (o.turn ? 0 : 1), withStorey = o.nx > 2 && o.nz > 1;
    // head room: the ceiling is also open over the cell in front of the stairs, and the log between the two cells is left out
    const front = o.turn ? sx + 1 : sx - 1, low = o.turn ? sx + 1 : sx;
    const z0 = -o.nz / 2, lower = new Set(), frame = y => {
      for (let x = 0; x <= o.nx; x++) for (let k = 0; k < o.nz; k++) if (!y || x !== low || k !== sz) flat(x, y, z0 + k, 0, 1);
      for (let x = 0; x < o.nx; x++) for (const z of [z0, -z0]) flat(x, y, z, 1, 0);
    };
    for (let x = 0; x <= o.nx; x++) for (let k = 0; k <= o.nz; k++) add(T.fake, P(x, 0, z0 + k), ID, [el(66, V(0, 0, 0), UPRIGHT)], { top: P(x, 0, z0 + k) });
    frame(0);
    for (let x = 0; x < o.nx; x++) for (let k = 0; k < o.nz; k++) floor(x, 0, z0 + k);
    all.forEach(s => lower.add(s));
    if (!withStorey) { link(all); return { ground: all }; }
    for (let x = 0; x <= o.nx; x++) for (let k = 0; k <= o.nz; k++) pillar(x, 0, z0 + k, H);
    frame(H);
    for (let x = 0; x < o.nx; x++) for (let k = 0; k < o.nz; k++) if (k !== sz || (x !== sx && x !== front)) floor(x, H, z0 + k);
    stairs(sx, 0, z0 + sz, o.turn ? -1 : 1);
    link(all);
    return { ground: all.filter(s => lower.has(s)), storey: all.filter(s => !lower.has(s)) };
  }

  const { nx, hz, front, loft = [] } = o, E = H, ridge = E + hz * R, zs = [];
  for (let z = -hz; z <= hz; z++) zs.push(z);
  const gables = [front, nx];
  for (let x = 0; x <= nx; x++) for (const z of zs) add(T.fake, P(x, 0, z), ID, [el(66, V(0, 0, 0), UPRIGHT)], { top: P(x, 0, z) });
  for (let x = 0; x <= nx; x++) for (let z = -hz; z < hz; z++) flat(x, 0, z, 0, 1);
  for (let x = 0; x < nx; x++) for (const z of [-hz, hz]) flat(x, 0, z, 1, 0);
  for (let x = 0; x < nx; x++) for (let z = -hz; z < hz; z++) floor(x, 0, z);
  for (const gx of gables) for (let z = -hz; z < hz; z++) {
    const logs = (gx === front ? o.frontWall : o.backWall)[z + hz], w = wall(gx, 0, z, 0, 1, logs);
    if (logs === DOORWAY) add(T.door, L.sub(w.pos, V(0, .23, 0)), w.rot, [el(23, V(0, 0, 0))], { wall: w });
  }
  for (let x = front; x < nx; x++) for (const z of [-hz, hz]) wall(x, 0, z, 1, 0, o.sideWall[x - front]);
  for (let x = 0; x <= nx; x++) for (const z of zs) if (!gables.includes(x) && (x < front || Math.abs(z) < hz)) pillar(x, 0, z, H);
  for (let x = 0; x <= nx; x++) for (let z = -hz; z < hz; z++) flat(x, E, z, 0, 1);
  for (let x = 0; x < nx; x++) for (const z of [-hz, hz]) flat(x, E, z, 1, 0);
  for (const [x, z] of loft) floor(x, E, z);
  if (o.stairs) stairs(o.stairs[0], 0, o.stairs[1]);
  // roof frame: posts, purlins, ridge, rafters
  const rise = z => (hz - Math.abs(z)) * R;
  for (let x = 0; x <= nx; x++) for (let z = 1 - hz; z < hz; z++) pillar(x, E, z, rise(z));
  for (let x = 0; x < nx; x++) for (let z = 1 - hz; z < hz; z++) flat(x, E + rise(z), z, 1, 0);
  for (let x = 0; x <= nx; x++) for (const s of [-1, 1]) for (let i = 0; i < hz; i++) slope(x, ridge - i * R, s * i, 0, s, R);
  // gable infill
  for (const gx of gables) for (const s of [-1, 1]) {
    if (hz === 2) { const z = s < 0 ? -1 : 0; wall(gx, E, z, 0, 1, o.gableWall); flat(gx, E + R, z, 0, 1); apex(gx, E + R, 0, s); apex(gx, E, s, s); }
    else apex(gx, E, 0, s);
  }
  for (let x = 0; x < nx; x++) for (const s of [-1, 1]) for (let i = 0; i < hz; i++)
    i === hz - 1 ? ramp(x, ridge - i * R, s * i, s, 7, .45) : ramp(x, ridge - i * R, s * i, s, 6, Math.hypot(U, R) / 6);
  link(all);
  return all;
}

// The game links neighbours by numbered slots; the numbers were read from its own cabins (rules.js, check.js).
function link(all) {
  const of = t => all.filter(s => s.type === t), local = (a, p) => L.rot(L.inv(a.rot), L.sub(p, a.pos)), problems = [];
  const set = (s, i, o) => { if (o && !s.links[i]) { s.links[i] = o; return true; } return false; };
  const dir = v => Math.abs(v.z) > Math.abs(v.x) ? (v.z < 0 ? 0 : 1) : v.x < 0 ? 2 : 3; // back, forward, left, right
  const beams = of(T.beam), other = (b, p) => near(b.a, p) ? b.b : b.a, level = (p, q) => V(q.x, p.y, q.z), middle = b => scale(L.add(b.a, b.b), .5);
  const ends = b => [b.a, b.b], posts = of(T.pillar), neighbour = v => Math.abs(v.x) > Math.abs(v.z) ? (v.x < 0 ? 0 : 1) : 2;
  for (const b of beams) if (!b.sloped) {
    const m = middle(b);
    b.under = of(T.wall).find(w => near(L.add(w.pos, V(0, w.rows * .45, 0)), m)); b.over = of(T.wall).find(w => near(L.sub(w.pos, V(0, .45, 0)), m));
    if (b.under) { set(b, 14, b.under); set(b.under, 14, b); }
    if (b.over) { set(b, 5, b.over); set(b.over, 15, b); }
  }
  for (const b of beams) ends(b).forEach((p, end) => {
    const post = [...of(T.fake), ...posts].find(q => near(q.top, p)), flatAt = f => beams.find(c => c !== b && !c.sloped && f(c) && ends(c).some(q => near(q, p)));
    const s = b.under || (post && set(post, dir(local(post, level(post.pos, other(b, p)))), b) && post) || flatAt(c => c.under) || (b.sloped && flatAt(() => true));
    if (!s) problems.push(`log end without support at ${JSON.stringify(p)}`);
    set(b, end, s);
    if (b.sloped) return;
    // whatever stands on this end
    const foot = posts.find(q => near(q.base, p));
    if (foot) set(foot, 5, b);
    set(b, 12 + end, foot || beams.find(c => c.sloped && near(c.b, p) && !posts.some(q => near(q.top, p))));
  });
  for (const b of beams) for (const c of beams) if (b !== c) for (const p of b.sloped ? [b.a] : ends(b)) if (ends(c).some(q => near(q, p))) {
    if (c.sloped && near(c.b, p) && !b.sloped) continue; // a rafter's foot rests on b, it is not a neighbour
    set(b, (near(b.a, p) ? 9 : 6) + neighbour(L.rot(L.inv(b.rot), L.sub(level(p, other(c, p)), p))), c);
  }
  const wallEnds = w => [-1, 1].map(k => L.add(w.pos, L.rot(w.rot, V(0, 0, k * U / 2))));
  for (const w of of(T.wall)) for (const u of of(T.wall)) if (w !== u) wallEnds(w).forEach((p, e) => {
    const k = wallEnds(u).findIndex(q => near(q, p)); if (k < 0) return;
    set(w, (e ? 6 : 9) + neighbour(L.rot(L.inv(w.rot), L.sub(wallEnds(u)[1 - k], p))), u);
  });
  for (const d of of(T.door)) { set(d, 5, d.wall); set(d.wall, 4, d); set(d.wall, 5, d); }
  // planks lie on two logs, one at each end
  const carry = (s, corners, fits) => corners.forEach((v, i) => {
    const p = L.add(s.pos, L.rot(s.rot, v)), b = beams.find(c => fits(c, p));
    if (!b) return problems.push(`type ${s.type} has no log on side ${i}`);
    set(s, i, b); if (!set(b, local(b, s.pos).x < 0 ? 3 : 4, s)) problems.push('log side taken');
  });
  const drop = b => b.a.y - b.b.y;
  for (const s of of(T.floor)) {
    carry(s, [V(0, -.16, -U / 2), V(0, -.16, U / 2)], (c, p) => near(middle(c), p));
    for (const w of of(T.wall)) { const v = local(s, w.pos); if (Math.abs(v.y - .29) < .05 && Math.abs(Math.hypot(v.x, v.z) - U / 2) < .05) set(s, [5, 3, 2, 4][dir(v)], w); }
  }
  for (const s of of(T.ramp)) carry(s, [V(-.11, -.16, -U / 2), V(-.11, -.16, U / 2)], (c, p) => near(c.a, p) && Math.abs(drop(c) - R) < .1 && L.rot(L.inv(s.rot), L.sub(c.b, c.a)).x > 1);
  for (const s of of(T.stairs)) carry(s, [V(1.64, -.1, U / 2), V(1.64, -.1, -U / 2)], (c, p) => near(c.a, p) && Math.abs(drop(c) - H) < .1);
  for (const a of of(T.apex)) {
    const base = beams.find(b => !b.sloped && near(middle(b), L.add(a.pos, L.rot(a.rot, V(0, -.45, U / 2)))));
    const raft = beams.find(b => b.sloped && near(b.a, L.add(a.pos, V(0, .9, 0))) && L.rot(L.inv(a.rot), L.sub(b.b, b.a)).z > 1);
    if (!base || !raft) problems.push('gable piece without logs');
    set(a, 5, base); set(a, 0, raft); set(base, 5, a); set(raft, 5, a);
  }
  if (problems.length) throw new Error([...new Set(problems)].join('\n'));
}

const SLOTS = { 1: 7, 2: 7, 3: 16, 4: 11, 5: 3, 6: 3, 8: 18, 16: 6, 40: 6 };
const ITEM = { 1: 78, 2: 78, 4: 406, 5: 78, 6: 395, 7: 406, 9: 409, 23: 395, 41: 408 };
function toJson(all) {
  const r = n => Math.round(n * 1e4) / 1e4 + 0, v = p => ({ x: r(p.x), y: r(p.y), z: r(p.z) }), q = p => ({ ...v(p), w: r(p.w) });
  const lists = Array.from({ length: 54 }, () => []); for (const s of all) { s.index = lists[s.type].length; lists[s.type].push(s); }
  return { Version: '0.0.16', Structures: lists.map(l => l.map(s => ({
    TypeID: s.type, Position: v(s.pos), Rotation: q(s.rot),
    LinkedStructures: Array.from({ length: SLOTS[s.type] }, (_, i) => all.includes(s.links[i]) ? { TypeID: s.links[i].type, InstanceID: s.links[i].index } : null),
    Elements: s.els.map(e => ({ ProfileID: e.profile, Position: v(L.add(s.pos, L.rot(s.rot, e.p))), Rotation: q(L.mul(s.rot, e.r)), LengthScale: r(e.l) })), Storages: [] }))) };
}
function save(name, all) {
  fs.writeFileSync(path.join(__dirname, '../../SotfHouseBlueprints/Designs', name + '.json'), JSON.stringify(toJson(all)));
  const n = {}; all.forEach(s => s.els.forEach(e => { const i = ITEM[e.profile]; if (i) n[i] = (n[i] || 0) + 1; }));
  console.log(name, 'structures', all.length, 'items', JSON.stringify(n), 'total', Object.values(n).reduce((a, b) => a + b, 0));
}

module.exports = { build, toJson };
if (require.main !== module) return;
save('LogHut', build({ nx: 2, hz: 1, front: 0, frontWall: [DOORWAY, WINDOW], backWall: [WINDOW, WINDOW], sideWall: [SOLID, WINDOW] }));
save('GrandLodge', build({
  nx: 4, hz: 2, front: 1, frontWall: [WINDOW, DOORWAY, DOORWAY, WINDOW], backWall: [SOLID, WINDOW, WINDOW, SOLID], sideWall: [WINDOW, SOLID, WINDOW],
  gableWall: [WIN, WIN], loft: [[3, -1], [3, 0], [2, -1]], stairs: [2, 0],
}));
