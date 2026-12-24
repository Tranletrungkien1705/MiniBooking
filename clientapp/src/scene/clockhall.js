// Evening station hall with one big skeleton clock. Every two working hours share a pair of lantern bars on the rim: length and glow follow the bookings of those hours.
// data: { hours: [10 counts for 08h..17h], total, next: 'HH:MM' | '' }
import {
  AdditiveBlending, BoxGeometry, BufferAttribute, BufferGeometry, CanvasTexture, CircleGeometry, Color, CylinderGeometry, DoubleSide, ExtrudeGeometry, Group, InstancedMesh, LatheGeometry, Mesh,
  MeshBasicMaterial, MeshPhysicalMaterial, MeshStandardMaterial, Object3D, Path, PlaneGeometry, PointLight, Points, PointsMaterial, RingGeometry, Shape, ShapeGeometry, SphereGeometry, SRGBColorSpace, TorusGeometry, Vector2,
} from 'three';
import { mergeGeometries } from 'three/examples/jsm/utils/BufferGeometryUtils.js';
import { RoundedBoxGeometry } from 'three/examples/jsm/geometries/RoundedBoxGeometry.js';
import { box, clamp, noise, normalsOf, paint, pixels, rnd } from './stage.js';

const CY = 5.55; const R = 3.05; const TURN = Math.PI * 2;
const angle = (h) => (Math.PI / 2) - (h / 12) * TURN; // hour to the angle on the dial

function gearGeo(r, teeth, depth, arms) {
  const s = new Shape(); const step = TURN / teeth;
  for (let i = 0; i < teeth; i++) for (const [k, q] of [[0, -0.07], [0.18, -0.06], [0.3, 0.07], [0.52, 0.07], [0.66, -0.06], [0.82, -0.07]]) { const a = (i + k) * step; const p = [Math.cos(a) * (r + q), Math.sin(a) * (r + q)]; if (i || k) s.lineTo(...p); else s.moveTo(...p); }
  s.closePath();
  for (let i = 0; i < arms; i++) {
    const a0 = (i / arms) * TURN + 0.2; const a1 = ((i + 1) / arms) * TURN - 0.2; const h = new Path();
    h.absarc(0, 0, r * 0.76, a0, a1, false); h.absarc(0, 0, r * 0.3, a1, a0, true); h.closePath(); s.holes.push(h);
  }
  return new ExtrudeGeometry(s, { depth, bevelEnabled: true, bevelSize: 0.018, bevelThickness: 0.018, bevelSegments: 1, curveSegments: 10 }).translate(0, 0, -depth / 2);
}

function arch(w, h) { const s = new Shape(); s.moveTo(-w / 2, 0); s.lineTo(-w / 2, h - w / 2); s.absarc(0, h - w / 2, w / 2, Math.PI, 0, true); s.lineTo(w / 2, 0); s.closePath(); return s; }

export function build({ scene, key, lamp, redraw }) {
  key.color.set('#ffc9a0'); key.intensity = 1.9; key.position.set(-9, 13, 11);
  scene.environmentIntensity = 0.55;
  const S = 512; const grain = noise(S, 8, 5); const fine = noise(S, 64, 2);
  const solid = (geo, mat, parent = scene) => { const m = new Mesh(geo, mat); m.castShadow = m.receiveShadow = true; parent.add(m); return m; };

  /* materials with wear */
  const blocks = (i, x, y) => { const row = (y / 64) | 0; const u = (x + (row % 2) * 64) % 128; const v = y % 64; return u < 3 || v < 3 ? 0 : 1; };
  const wallMap = pixels(S, (i, x, y) => { const m = blocks(i, x, y); const row = (y / 64) | 0; const col = ((x + (row % 2) * 64) / 128) | 0; const tone = ((row * 7 + col * 13) % 5) * 4; const k = (m ? 118 + tone : 62) + grain[i] * 74 + fine[i] * 22; return [k * 0.94, k * 0.88, k * 1.06]; }, { repeat: [5, 3] });
  const wallBump = normalsOf(Float32Array.from({ length: S * S }, (_, i) => blocks(i, i % S, (i / S) | 0) * 0.8 + grain[i] * 0.5 + fine[i] * 0.2), S, 1.6, { repeat: [5, 3] });
  const stone = new MeshStandardMaterial({ map: wallMap, normalMap: wallBump, roughness: 0.9 });
  const carved = new MeshStandardMaterial({ color: '#b9aecb', roughness: 0.78, normalMap: normalsOf(grain, S, 5, { repeat: [2, 2] }) });
  const marble = pixels(S, (i, x, y) => { const dark = (((x / 128) | 0) + ((y / 128) | 0)) % 2; const vein = Math.pow(1 - Math.abs(grain[i] - 0.5) * 2, 14) * 60; const seam = x % 128 < 2 || y % 128 < 2 ? -34 : 0; const k = (dark ? 74 : 168) + (dark ? vein : -vein) + fine[i] * 16 + seam; return [k * 0.93, k * 0.88, k * 1.07]; }, { repeat: [7, 7] });
  const floor = new Mesh(new PlaneGeometry(70, 46).rotateX(-Math.PI / 2).translate(0, -0.012, 4), new MeshPhysicalMaterial({ map: marble, roughness: 0.26, metalness: 0.05, clearcoat: 0.6, clearcoatRoughness: 0.22 })); floor.receiveShadow = true; scene.add(floor);
  const scratch = paint(512, 512, (g, w, h) => { g.fillStyle = '#d8b26a'; g.fillRect(0, 0, w, h); for (let i = 0; i < 2400; i++) { const v = rnd(); g.fillStyle = v > 0.5 ? 'rgba(255,236,190,.16)' : 'rgba(70,40,10,.15)'; g.fillRect(rnd() * w - 40, rnd() * h, 20 + rnd() * 180, 1); } for (let i = 0; i < 60; i++) { g.fillStyle = `rgba(58,44,30,${rnd() * 0.22})`; g.beginPath(); g.ellipse(rnd() * w, rnd() * h, 4 + rnd() * 30, 3 + rnd() * 12, rnd() * 3, 0, 7); g.fill(); } });
  const brass = new MeshStandardMaterial({ map: scratch, metalness: 0.95, roughness: 0.3, envMapIntensity: 1.5 });
  const copper = new MeshStandardMaterial({ color: '#c77a55', map: scratch, metalness: 0.95, roughness: 0.34, envMapIntensity: 1.5 });
  const steel = new MeshStandardMaterial({ color: '#c4c8dc', metalness: 0.95, roughness: 0.24, envMapIntensity: 1.5 });
  const iron = new MeshStandardMaterial({ color: '#2a2a4c', metalness: 0.75, roughness: 0.42, normalMap: normalsOf(fine, S, 1.2, { repeat: [3, 3] }) });

  /* evening sky behind the glass */
  const sky = paint(1024, 1024, (g, w, h) => {
    const gr = g.createLinearGradient(0, 0, 0, h); gr.addColorStop(0, '#312c6e'); gr.addColorStop(0.4, '#6d5fb4'); gr.addColorStop(0.68, '#d893b4'); gr.addColorStop(0.86, '#ffc48e'); gr.addColorStop(1, '#ffe2ac'); g.fillStyle = gr; g.fillRect(0, 0, w, h);
    for (let i = 0; i < 230; i++) { const y = h * (0.2 + rnd() * 0.68); const x = rnd() * w; const r = 30 + rnd() * 110; const c = g.createRadialGradient(x, y, 0, x, y, r); c.addColorStop(0, y > h * 0.55 ? 'rgba(255,226,196,.2)' : 'rgba(170,150,220,.17)'); c.addColorStop(1, 'rgba(255,220,200,0)'); g.fillStyle = c; g.save(); g.translate(0, y * 0.74); g.scale(1, 0.26); g.fillRect(x - r, y - r, r * 2, r * 2); g.restore(); }
    for (let x = 0; x < w; x += 18 + rnd() * 34) { const t = 40 + rnd() * 110; g.fillStyle = 'rgba(66,52,112,.82)'; g.fillRect(x, h - t, 16 + rnd() * 34, t); for (let k = 0; k < 5; k++) { g.fillStyle = 'rgba(255,214,140,.75)'; g.fillRect(x + 3 + rnd() * 18, h - t + 8 + rnd() * (t - 14), 3, 4); } }
  });
  const glass = (w, h) => { const geo = new ShapeGeometry(arch(w, h), 24); const p = geo.attributes.position; const uv = geo.attributes.uv; for (let i = 0; i < p.count; i++) uv.setXY(i, 0.5 + p.getX(i) / Math.max(w, h), p.getY(i) / h); return new Mesh(geo, new MeshBasicMaterial({ map: sky, toneMapped: false, color: '#e7dcf4' })); };

  /* wall with three arched windows, ribs, pillars and cornice */
  const wall = new Shape(); wall.moveTo(-24, 0); wall.lineTo(24, 0); wall.lineTo(24, 14); wall.lineTo(-24, 14); wall.closePath();
  const windows = [[0, 9.4, 11.2], [-11.2, 5, 8.6], [11.2, 5, 8.6]];
  for (const [x, w, h] of windows) { const p = new Path(); arch(w, h).getPoints(24).reverse().forEach((q, i) => (i ? p.lineTo(q.x + x, q.y + 1) : p.moveTo(q.x + x, q.y + 1))); wall.holes.push(p); }
  const wallGeo = new ExtrudeGeometry(wall, { depth: 1.1, bevelEnabled: false }).translate(0, 0, -6.6); const uv = wallGeo.attributes.uv; for (let i = 0; i < uv.count; i++) uv.setXY(i, uv.getX(i) / 10, uv.getY(i) / 6); solid(wallGeo, stone);
  const ribs = []; const frames = [];
  for (const [x, w, h] of windows) {
    const pane = glass(w, h); pane.position.set(x, 1, -6.4); scene.add(pane);
    const n = w > 6 ? 7 : 4; for (let i = 1; i < n; i++) { const px = -w / 2 + (i * w) / n; const top = h - w / 2 + Math.sqrt((w / 2) ** 2 - px * px); ribs.push(box(0.1, top, 0.16, x + px, 1 + top / 2, -6.2)); }
    for (let y = 1.7; y < h - 0.5; y += 1.7) { const half = y < h - w / 2 ? w / 2 : Math.sqrt(Math.max(0, (w / 2) ** 2 - (y - h + w / 2) ** 2)); ribs.push(box(half * 2, 0.08, 0.14, x, 1 + y, -6.2)); }
    ribs.push(new TorusGeometry(w * 0.3, 0.06, 8, 40, Math.PI).translate(x, 1 + h - w / 2, -6.18));
    const trim = arch(w + 0.9, h + 0.45); trim.holes.push(new Path(arch(w, h).getPoints(24).reverse())); frames.push(new ExtrudeGeometry(trim, { depth: 0.28, bevelEnabled: true, bevelSize: 0.06, bevelThickness: 0.06, bevelSegments: 2, curveSegments: 24 }).translate(x, 1, -5.5));
    frames.push(new RoundedBoxGeometry(0.7, 1, 0.5, 2, 0.08).toNonIndexed().translate(x, 1 + h + 0.35, -5.2));
  }
  solid(mergeGeometries(ribs.map((g) => (g.index ? g.toNonIndexed() : g))), iron); solid(mergeGeometries(frames.map((g) => { const q = g.index ? g.toNonIndexed() : g; return q; })), carved);
  const pillar = new LatheGeometry([[0, 0], [0.98, 0], [0.98, 0.5], [0.82, 0.62], [0.86, 0.8], [0.68, 0.95], [0.62, 1.2], [0.56, 9.6], [0.66, 9.75], [0.62, 9.95], [0.9, 10.5], [1, 10.55], [1, 11], [0, 11]].map((p) => new Vector2(...p)), 40);
  const flute = pillar.attributes.position; for (let i = 0; i < flute.count; i++) { const y = flute.getY(i); if (y > 1.1 && y < 9.65) { const a = Math.atan2(flute.getZ(i), flute.getX(i)); const k = 1 - 0.05 * Math.abs(Math.sin(a * 10)); flute.setX(i, flute.getX(i) * k); flute.setZ(i, flute.getZ(i) * k); } } pillar.computeVertexNormals();
  const o = new Object3D(); const spots = [-15.6, -6.7, 6.7, 15.6]; const pillars = new InstancedMesh(pillar, carved, spots.length); spots.forEach((x, i) => { o.position.set(x, 0, -4.7); o.updateMatrix(); pillars.setMatrixAt(i, o.matrix); }); pillars.castShadow = pillars.receiveShadow = true; scene.add(pillars);
  solid(mergeGeometries([box(48, 0.5, 1.9, 0, 11.3, -4.9), box(48, 0.35, 1.5, 0, 11.72, -4.9), box(48, 0.8, 0.5, 0, 0.4, -5.3)]), carved);
  // wall lamps beside the pillars
  for (const x of [-6.7, 6.7]) { solid(new CylinderGeometry(0.05, 0.05, 0.8, 10).rotateX(Math.PI / 2).translate(x, 5.3, -3.8), brass); solid(new SphereGeometry(0.24, 20, 14).translate(x, 5.3, -3.3), new MeshBasicMaterial({ color: '#ffe3ab' })); lamp(x, 5.3, -2.95, 2.4, '#c9762c'); }

  /* clock */
  const plinth = new Group(); scene.add(plinth);
  solid(new RoundedBoxGeometry(4.3, 0.42, 2.5, 3, 0.06).translate(0, 0.21, 0), carved, plinth); solid(new RoundedBoxGeometry(3.6, 0.34, 2, 3, 0.05).translate(0, 0.58, 0), carved, plinth);
  solid(new RoundedBoxGeometry(2.9, 1.3, 1.5, 3, 0.07).translate(0, 1.4, 0), iron, plinth); solid(new RoundedBoxGeometry(3.25, 0.2, 1.8, 3, 0.06).translate(0, 2.13, 0), brass, plinth);
  const scroll = []; for (const s of [-1, 1]) { scroll.push(new TorusGeometry(0.42, 0.09, 12, 40, 4.6).rotateZ(s > 0 ? -0.6 : 2.2).translate(s * 1.62, 2.62, 0.2), new SphereGeometry(0.16, 18, 12).translate(s * 1.62, 2.62, 0.2)); } solid(mergeGeometries(scroll), brass, plinth);

  const clock = new Group(); clock.position.set(0, CY, 0); scene.add(clock);
  const lathe = (pts) => new LatheGeometry(pts.map((p) => new Vector2(...p)), 128).rotateX(Math.PI / 2);
  solid(lathe([[R - 0.02, -0.45], [R - 0.02, 0.28], [R + 0.08, 0.4], [R + 0.22, 0.42], [R + 0.28, 0.3], [R + 0.4, 0.26], [R + 0.46, 0.1], [R + 0.46, -0.3], [R + 0.3, -0.5], [R - 0.02, -0.45]]), brass, clock);
  const bolts = []; for (let i = 0; i < 48; i++) { const a = (i / 48) * TURN; bolts.push(new SphereGeometry(0.045, 10, 8).translate(Math.cos(a) * (R + 0.34), Math.sin(a) * (R + 0.34), 0.29)); } solid(mergeGeometries(bolts), steel, clock);
  solid(new CircleGeometry(R, 96).translate(0, 0, -0.42), new MeshStandardMaterial({ color: '#1d1a3f', metalness: 0.5, roughness: 0.5, side: DoubleSide, normalMap: normalsOf(fine, S, 1.5, { repeat: [4, 4] }) }), clock);
  const dial = paint(1024, 1024, (g) => {
    g.fillStyle = '#f6efe2'; g.fillRect(0, 0, 1024, 1024); for (let i = 0; i < 260; i++) { g.strokeStyle = `rgba(110,88,60,${rnd() * 0.12})`; g.beginPath(); let x = rnd() * 1024; let y = rnd() * 1024; g.moveTo(x, y); for (let k = 0; k < 5; k++) g.lineTo(x += rnd() * 50 - 25, y += rnd() * 50 - 25); g.stroke(); }
    g.translate(512, 512); const age = g.createRadialGradient(0, 0, 300, 0, 0, 512); age.addColorStop(0, 'rgba(120,86,40,.18)'); age.addColorStop(0.35, 'rgba(120,86,40,0)'); age.addColorStop(0.9, 'rgba(120,86,40,.05)'); age.addColorStop(1, 'rgba(90,62,30,.34)'); g.fillStyle = age; g.fillRect(-512, -512, 1024, 1024);
    g.strokeStyle = g.fillStyle = '#2c2a63'; g.lineWidth = 3; for (const r of [498, 470]) { g.beginPath(); g.arc(0, 0, r, 0, 7); g.stroke(); }
    for (let i = 0; i < 60; i++) { g.save(); g.rotate((i / 60) * TURN); g.fillRect(i % 5 ? -2 : -6, -496, i % 5 ? 4 : 12, 25); g.restore(); }
    g.font = '600 104px "Josefin Sans Variable", Georgia'; g.textAlign = 'center'; g.textBaseline = 'middle'; for (let h = 1; h <= 12; h++) { const a = (h / 12) * TURN; g.fillText(h, Math.sin(a) * 398, -Math.cos(a) * 398 + 9); }
  });
  const ring = new Mesh(new RingGeometry(1.66, R, 128, 1).translate(0, 0, 0.12), new MeshPhysicalMaterial({ map: dial, roughness: 0.32, clearcoat: 0.8, clearcoatRoughness: 0.15, side: DoubleSide })); ring.receiveShadow = ring.castShadow = true; clock.add(ring);
  solid(new TorusGeometry(1.66, 0.07, 12, 90).translate(0, 0, 0.13), brass, clock);
  // gear train seen through the open centre
  const gears = [[0, 0, 0.86, 36, 5, brass, 1, 0], [0.98, 0.72, 0.36, 15, 4, steel, -2.4, 0], [-1.02, 0.58, 0.31, 13, 4, copper, -2.77, 0.01], [-0.52, -1.06, 0.33, 14, 4, steel, -2.57, -0.02], [0.74, -0.86, 0.28, 12, 3, copper, -3, 0.02], [0.2, 0.12, 1.32, 56, 6, copper, -0.55, -0.24]].map(([x, y, r, teeth, arms, mat, sp, z]) => { const g = solid(gearGeo(r, teeth, 0.1, arms), mat, clock); g.position.set(x, y, z - 0.08); g.userData.sp = sp; solid(new CylinderGeometry(0.07, 0.09, 0.2, 18).rotateX(Math.PI / 2).translate(x, y, z), steel, clock); return g; });
  // blued steel hands
  const blued = new MeshStandardMaterial({ color: '#2b2f8f', metalness: 0.9, roughness: 0.24, envMapIntensity: 1.8 });
  const hand = (len, wide, z, ringAt) => { const s = new Shape(); s.moveTo(-wide * 0.6, -0.45); s.lineTo(wide * 0.6, -0.45); s.lineTo(wide, len * 0.62); s.lineTo(wide * 1.9, len * 0.72); s.lineTo(0, len); s.lineTo(-wide * 1.9, len * 0.72); s.lineTo(-wide, len * 0.62); s.closePath(); const h = new Path(); h.absarc(0, len * 0.72, wide * 0.7, 0, TURN, true); s.holes.push(h); const m = solid(new ExtrudeGeometry(s, { depth: 0.05, bevelEnabled: true, bevelSize: 0.014, bevelThickness: 0.02, bevelSegments: 2 }), blued, clock); m.position.z = z; if (ringAt) m.add(new Mesh(new TorusGeometry(0.17, 0.045, 10, 30).translate(0, ringAt, 0.03), blued)); return m; };
  const hourHand = hand(1.95, 0.085, 0.24); const minuteHand = hand(2.72, 0.062, 0.33); const second = solid(mergeGeometries([box(0.028, 3.3, 0.03, 0, 1.05, 0), new CylinderGeometry(0.13, 0.13, 0.05, 24).rotateX(Math.PI / 2).translate(0, -0.45, 0).toNonIndexed()].map((g) => (g.index ? g.toNonIndexed() : g))), new MeshStandardMaterial({ color: '#e08a4d', metalness: 0.6, roughness: 0.3 }), clock); second.position.z = 0.42;
  solid(new CylinderGeometry(0.16, 0.2, 0.2, 30).rotateX(Math.PI / 2).translate(0, 0, 0.44), brass, clock);

  /* lantern bars: five groups of two hours, 08h..17h */
  const barGeo = new RoundedBoxGeometry(0.42, 1, 0.34, 3, 0.07).translate(0, 0.5, 0); const capGeo = new RoundedBoxGeometry(0.56, 0.12, 0.46, 2, 0.04);
  const reach = new MeshBasicMaterial({ transparent: true, opacity: 0, depthWrite: false }); // easy target for mouse and finger
  const slots = Array.from({ length: 5 }, (_, i) => {
    const g = new Group(); g.userData.i = i; clock.add(g);
    const bars = [8 + i * 2, 9 + i * 2].map((h) => {
      const arm = new Group(); arm.position.set(Math.cos(angle(h)) * (R + 0.5), Math.sin(angle(h)) * (R + 0.5), 0); arm.rotation.z = angle(h) - Math.PI / 2; g.add(arm);
      const mat = new MeshPhysicalMaterial({ color: '#cfc8f2', roughness: 0.18, metalness: 0, clearcoat: 1, emissive: '#ff5a00', emissiveIntensity: 0, transparent: true, opacity: 0.94 });
      const bar = solid(barGeo, mat, arm); arm.add(new Mesh(new BoxGeometry(1.4, 2.7, 0.7).translate(0, 0.4, 0), reach)); solid(capGeo, brass, arm); const cap = solid(capGeo, brass, arm); const halo = lamp(0, 0.6, 0.3, 1, '#ffb05a', arm); halo.material.opacity = 0; return { arm, bar, cap, halo, mat, want: 0.16, now: 0.16, lit: 0 };
    });
    return { g, bars, out: 0 };
  });
  for (const h of [6, 7]) { const a = angle(h); const stub = solid(capGeo, brass, clock); stub.position.set(Math.cos(a) * (R + 0.5), Math.sin(a) * (R + 0.5), 0); stub.rotation.z = a - Math.PI / 2; }

  /* split-flap board on the plinth */
  const face = document.createElement('canvas'); face.width = 768; face.height = 288; const board = new CanvasTexture(face); board.colorSpace = SRGBColorSpace; board.anisotropy = 8;
  const panel = new Mesh(new PlaneGeometry(2.5, 0.94), new MeshStandardMaterial({ map: board, emissiveMap: board, emissive: '#ffffff', emissiveIntensity: 0.55, roughness: 0.5 })); panel.position.set(0, 1.42, 0.765); plinth.add(panel);
  let shown = ''; let info = { total: 0, next: '' };
  const flap = () => {
    const now = new Date(); const time = now.toTimeString().slice(0, 5); const line = `${time}|${info.total}|${info.next}`; if (line === shown) return; shown = line; const g = face.getContext('2d'); g.fillStyle = '#17153a'; g.fillRect(0, 0, 768, 288); g.textAlign = 'center'; g.textBaseline = 'middle';
    [...time].forEach((c, k) => { const x = 92 + k * 88 - (k > 2 ? 34 : k === 2 ? 17 : 0); if (c !== ':') { g.fillStyle = '#2b2860'; g.fillRect(x - 39, 24, 78, 128); } g.fillStyle = '#ffe9c4'; g.font = '700 112px "Josefin Sans Variable", Arial'; g.fillText(c, x, 96); if (c !== ':') { g.fillStyle = 'rgba(10,8,30,.75)'; g.fillRect(x - 39, 86, 78, 4); } });
    g.fillStyle = '#ffb96a'; g.font = '700 104px "Josefin Sans Variable", Arial'; g.fillText(info.total, 590, 82); g.font = '500 40px "Be Vietnam Pro", Arial'; g.fillStyle = '#cfcaf2'; g.fillText('lịch hôm nay', 590, 146); g.fillText(info.next ? `Khách kế tiếp ${info.next}` : 'Không còn khách chờ', 384, 226); board.needsUpdate = true;
  };

  /* benches, light shafts and dust */
  const slats = []; for (const x of [-7.6, 7.6]) { for (let k = 0; k < 4; k++) slats.push(new RoundedBoxGeometry(3.6, 0.07, 0.2, 2, 0.02).translate(x, 0.78, 1.1 + k * 0.24)); for (let k = 0; k < 3; k++) slats.push(new RoundedBoxGeometry(3.6, 0.2, 0.07, 2, 0.02).translate(x, 1.02 + k * 0.27, 0.95 - k * 0.05)); }
  const wood = paint(256, 256, (g) => { g.fillStyle = '#8a5a3c'; g.fillRect(0, 0, 256, 256); for (let i = 0; i < 400; i++) { g.fillStyle = `rgba(${40 + rnd() * 90},${20 + rnd() * 45},14,.22)`; g.fillRect(0, rnd() * 256, 256, rnd() * 3); } });
  solid(mergeGeometries(slats), new MeshStandardMaterial({ map: wood, roughness: 0.5 })); const legs = []; for (const x of [-7.6, 7.6]) for (const s of [-1.5, 1.5]) legs.push(box(0.1, 0.76, 0.1, x + s, 0.38, 1.1), box(0.1, 0.76, 0.1, x + s, 0.38, 1.85), box(0.1, 0.09, 0.95, x + s, 0.72, 1.46), box(0.1, 1, 0.08, x + s, 1.2, 0.9)); solid(mergeGeometries(legs), iron);
  const beam = paint(64, 256, (g, w, h) => { const v = g.createLinearGradient(0, 0, 0, h); v.addColorStop(0, 'rgba(255,205,160,.5)'); v.addColorStop(1, 'rgba(255,190,160,0)'); g.fillStyle = v; g.fillRect(0, 0, w, h); const e = g.createLinearGradient(0, 0, w, 0); e.addColorStop(0, '#000'); e.addColorStop(0.5, 'rgba(0,0,0,0)'); e.addColorStop(1, '#000'); g.fillStyle = e; g.fillRect(0, 0, w, h); });
  const beams = [[-10.6, 3.2], [-3.4, 3.4], [2.8, 3], [10, 3.2]].map(([x, w], i) => { const m = new Mesh(new PlaneGeometry(w, 13), new MeshBasicMaterial({ map: beam, blending: AdditiveBlending, transparent: true, depthWrite: false, opacity: 0.2, side: DoubleSide })); m.position.set(x, 5.2, -2.6 + (i % 2) * 0.5); m.rotation.set(-0.42, 0, 0.3); scene.add(m); return m; });
  const N = 420; const at = new Float32Array(N * 3); for (let i = 0; i < N; i++) at.set([(rnd() - 0.5) * 26, rnd() * 10, (rnd() - 0.5) * 11 + 1], i * 3); const dustGeo = new BufferGeometry(); dustGeo.setAttribute('position', new BufferAttribute(at, 3));
  const dust = new Points(dustGeo, new PointsMaterial({ size: 0.05, color: '#ffe0b8', transparent: true, opacity: 0.55, blending: AdditiveBlending, depthWrite: false })); scene.add(dust);
  const warm = new PointLight('#ff9f58', 9, 13, 2); warm.position.set(0, CY, 3.6); scene.add(warm); const cool = new PointLight('#8f86ff', 50, 24, 2); cool.position.set(9, 8, 5); scene.add(cool);
  const base = new Color('#cfc8f2'); const hot = new Color('#d9650a');

  return {
    eye: [0, 5.3, 18.8], look: [0, 5.6, 0], fov: 33, aspect: 1.35, sway: 2.6, hot: slots.map((s) => s.g),
    setData(d) {
      const list = d?.hours || []; info = { total: d?.total ?? 0, next: d?.next || '' }; const max = Math.max(1, ...list);
      slots.forEach((s, i) => s.bars.forEach((b, k) => { const n = list[i * 2 + k] || 0; b.lit = n / max; b.want = n ? 0.42 + (n / max) * 1.12 : 0.16; }));
    },
    update(t, dt, { open, mouse }) {
      const now = new Date(); const s = now.getSeconds() + now.getMilliseconds() / 1000; const m = now.getMinutes() + s / 60; const h = (now.getHours() % 12) + m / 60; const e = (r) => 1 - Math.pow(1 - r, dt);
      const wind = clamp(1.6 - t, 0, 1.6); const ease = wind * wind * 1.4; second.rotation.z = -(s / 60) * TURN; minuteHand.rotation.z = -(m / 60) * TURN + ease; hourHand.rotation.z = -(h / 12) * TURN + ease * 0.4;
      for (const g of gears) g.rotation.z = (t * 0.32 + mouse.x * 0.7) * g.userData.sp; flap();
      slots.forEach((q, i) => {
        q.out += ((open === i ? 1 : 0) - q.out) * e(0.14); q.g.position.z = q.out * 0.5;
        q.bars.forEach((b, k) => { b.now += (b.want - b.now) * e(t > 0.4 + i * 0.18 ? 0.07 : 0); const breathe = 0.86 + Math.sin(t * 1.5 - i * 0.9 - k * 0.45) * 0.14; b.bar.scale.set(1 + q.out * 0.12, b.now, 1 + q.out * 0.12); b.cap.position.y = b.now; const glow = b.lit * breathe + q.out * 0.6; b.mat.emissiveIntensity = b.lit ? 0.3 + glow * 0.75 : q.out * 0.4; b.mat.color.copy(base).lerp(hot, b.lit); b.halo.position.y = b.now * 0.6; b.halo.scale.setScalar(0.8 + b.now * 0.9); b.halo.material.opacity = b.lit ? 0.05 + glow * 0.16 : q.out * 0.1; });
      });
      const p = dustGeo.attributes.position; for (let i = 0; i < N; i++) { let y = p.getY(i) + (0.0035 + (i % 7) * 0.0007) * dt; if (y > 10) y = 0; p.setY(i, y); p.setX(i, p.getX(i) + (Math.sin(t * 0.4 + i) * 0.002 + mouse.x * 0.004) * dt); } p.needsUpdate = true;
      beams.forEach((b, i) => { b.material.opacity = 0.15 + Math.sin(t * 0.35 + i * 1.7) * 0.05; }); warm.intensity = 9 + Math.sin(t * 1.5) * 2; cool.position.x = 9 + mouse.x * 5;
      if (t < 6 || q2(t)) redraw();
    },
  };
}
const q2 = (t) => (t * 10 | 0) % 2 === 0; // moving hands need fresh shadows, but not on every frame
