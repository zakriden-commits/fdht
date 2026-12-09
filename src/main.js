import * as THREE from 'three';
import './style.css';

const root = document.querySelector('#game');
const scene = new THREE.Scene();
scene.background = new THREE.Color(0x080a0b);
scene.fog = new THREE.FogExp2(0x080b0c, 0.038);

const camera = new THREE.PerspectiveCamera(74, innerWidth / innerHeight, 0.08, 90);
camera.rotation.order = 'YXZ';
const renderer = new THREE.WebGLRenderer({ antialias: true, powerPreference: 'high-performance' });
renderer.setPixelRatio(Math.min(devicePixelRatio, 1.65));
renderer.setSize(innerWidth, innerHeight);
renderer.shadowMap.enabled = true;
renderer.shadowMap.type = THREE.PCFSoftShadowMap;
renderer.outputColorSpace = THREE.SRGBColorSpace;
renderer.toneMapping = THREE.ACESFilmicToneMapping;
renderer.toneMappingExposure = 1.12;
root.appendChild(renderer.domElement);

const ui = document.createElement('div');
ui.className = 'interface';
ui.innerHTML = `
  <div class="topline"><div class="brand"><span class="sigil">✳</span><span><b>TLW</b>&nbsp; / &nbsp; THE LAST WARD</span></div><div class="status"><span class="live-dot"></span> НОЧНАЯ СМЕНА&nbsp; / &nbsp;03:17</div></div>
  <div class="objective"><span class="eyebrow">ЗАДАНИЕ</span><div id="goal">Найди предохранители <b>0 / 3</b></div><div class="objective-line"><i></i></div></div>
  <div class="crosshair"><i></i><b></b></div>
  <div class="hint" id="hint"></div>
  <div class="bottomline"><div class="controls">W A S D <span>— ДВИЖЕНИЕ</span>&nbsp;&nbsp; E <span>— ВЗЯТЬ</span>&nbsp;&nbsp; SHIFT <span>— БЕГ</span></div><div class="battery"><span>ФОНАРЬ</span><div class="battery-shell"><i id="batteryFill"></i></div><b id="batteryPct">100%</b></div></div>
  <div class="vignette"></div><div class="grain"></div><div class="flash" id="flash"></div>
  <section class="screen" id="screen"><div class="screen-card lobby-card"><div class="screen-mark">✳</div><div class="screen-kicker">ЛОББИ&nbsp; / &nbsp;АРХИВ № 09 — 14.11.1998</div><h1 id="screenTitle">T<span class="title-mark">L</span>W</h1><p id="screenText">Ты заперт в заброшенном корпусе санатория «Север».<br>Восстанови питание и найди выход.</p><div class="rules"><div><b>ЦЕЛЬ</b><span>Найди 3 предохранителя и открой аварийный выход.</span></div><div><b>УПРАВЛЕНИЕ</b><span>WASD — движение · мышь — осмотр · E — действие · Shift — бег.</span></div><div><b>ВЫЖИВАНИЕ</b><span>Избегай существа. Следи за зарядом фонаря — в темноте оно ближе.</span></div></div><button id="startButton">НАЧАТЬ ИГРУ <span>→</span></button><div class="screen-foot">ОДИН ВЫХОД&nbsp;&nbsp;·&nbsp;&nbsp;НИКОГО НЕ ОСТАЛОСЬ</div></div></section>
  <div class="toast" id="toast"></div>`;
root.appendChild(ui);

const $ = (id) => document.getElementById(id);
const material = (color, roughness = 0.88, metalness = 0) => new THREE.MeshStandardMaterial({ color, roughness, metalness });
const mats = {
  concrete: material(0x343737), dark: material(0x171a19), floor: material(0x282b29, 0.65), rust: material(0x4d3326, 0.75, 0.35), trim: material(0x55544b), glass: new THREE.MeshStandardMaterial({ color: 0x243034, roughness: 0.15, metalness: 0.65, emissive: 0x0d1719, emissiveIntensity: 0.55 }),
};
function box(w, h, d, mat, x, y, z, shadow = true) {
  const mesh = new THREE.Mesh(new THREE.BoxGeometry(w, h, d), mat); mesh.position.set(x, y, z); mesh.castShadow = shadow; mesh.receiveShadow = true; scene.add(mesh); return mesh;
}
function cylinder(r1, r2, h, mat, x, y, z, rotX = 0, rotZ = 0) {
  const mesh = new THREE.Mesh(new THREE.CylinderGeometry(r1, r2, h, 12), mat); mesh.position.set(x, y, z); mesh.rotation.set(rotX, 0, rotZ); mesh.castShadow = true; scene.add(mesh); return mesh;
}

// Concrete corridor shell, repeating ceiling bays, worn tile floor and service details.
box(9, 0.45, 68, mats.floor, 0, -1.56, -8, false);
box(9, 0.45, 68, mats.dark, 0, 4.5, -8, false);
box(0.5, 6.1, 68, mats.concrete, -4.55, 1.48, -8, false);
box(0.5, 6.1, 68, mats.concrete, 4.55, 1.48, -8, false);
for (let z = 23; z > -42; z -= 5) {
  box(8.55, 0.15, 0.2, mats.trim, 0, 3.32, z, false);
  for (const x of [-4.1, 4.1]) box(0.16, 4.9, 0.18, mats.trim, x, 1, z, false);
  // floor seams
  box(8.7, 0.012, 0.025, material(0x40413d), 0, -1.322, z - 2.45, false);
}
// Wall fixtures, numbered doors, conduit runs and lamps.
const lamps = [];
for (let i = 0, z = 19; z > -39; z -= 7.5, i++) {
  for (const side of [-1, 1]) {
    const x = side * 4.23;
    box(0.08, 2.7, 1.8, mats.dark, x, 0, z - 1.2, false);
    box(0.035, 2.35, 1.57, i % 2 ? mats.concrete : mats.trim, x + side * 0.048, 0.08, z - 1.2, false);
    box(0.04, 0.09, 0.18, mats.rust, x + side * 0.085, 0.12, z - 0.48, false);
    box(0.035, 0.025, 0.28, mats.glass, x + side * 0.09, 0.87, z - 0.55, false);
    // door number plate
    const plate = box(0.04, 0.28, 0.48, mats.dark, x + side * 0.09, 1.93, z - 1.2, false);
  }
  // cold ceiling fluorescents, some broken/flickering
  const fixture = box(1.6, 0.08, 0.38, material(0x98a09a, 0.4, 0.2), 0, 4.22, z - 1.6, false);
  const light = new THREE.PointLight(i % 3 === 1 ? 0x9f5545 : 0xa9c4c2, i % 3 === 1 ? 2.1 : 2.7, 9, 2);
  light.position.set(0, 3.88, z - 1.6); scene.add(light); lamps.push({ light, fixture, base: light.intensity, phase: i * 2.13 });
}
// Exposed pipes down both sides and overhead cables.
// Heavy exit door at the end of the wing.
const exitMat = new THREE.MeshStandardMaterial({ color: 0x252b29, roughness: 0.6, metalness: 0.58 });
box(2.35, 4.1, 0.22, exitMat, 0, 0.72, -29.4);
box(0.08, 3.9, 0.12, mats.rust, -1.02, 0.72, -29.25, false);
box(0.08, 3.9, 0.12, mats.rust, 1.02, 0.72, -29.25, false);
box(2.1, 0.09, 0.12, mats.rust, 0, 2.67, -29.25, false);
box(0.24, 0.52, 0.12, mats.trim, 0.78, 0.72, -29.22, false);
const exitSignMat = new THREE.MeshStandardMaterial({ color: 0x89a68a, emissive: 0x285c35, emissiveIntensity: 1.8, roughness: 0.35 });
box(1.15, 0.25, 0.08, exitSignMat, 0, 3.05, -29.2, false);
const exitLight = new THREE.PointLight(0x5d9b67, 1.3, 6, 2); exitLight.position.set(0, 3.1, -28); scene.add(exitLight);
for (const side of [-1, 1]) {
  cylinder(0.065, 0.065, 64, mats.rust, side * 3.95, 3.55, -8, Math.PI / 2);
  cylinder(0.04, 0.04, 64, mats.trim, side * 3.72, 3.48, -8, Math.PI / 2);
  for (let z = 20; z > -40; z -= 4) {
    cylinder(0.1, 0.1, 0.16, mats.rust, side * 3.95, 3.55, z, 0, Math.PI / 2);
  }
}

// Abandoned hospital trolley and a fallen equipment case break up the long sight lines.
const bedFrame = material(0x56534a, 0.58, 0.62), stainedCanvas = material(0x55574d, 0.98), caseMat = material(0x343a36, 0.7, 0.35);
box(1.05, 0.14, 2.05, bedFrame, -2.72, -0.66, 12.4);
box(0.92, 0.14, 1.83, stainedCanvas, -2.72, -0.53, 12.4);
for (const x of [-3.12, -2.32]) for (const z of [11.65, 13.15]) {
  cylinder(0.035, 0.035, 0.55, bedFrame, x, -0.91, z);
  const wheel = new THREE.Mesh(new THREE.CylinderGeometry(0.1, 0.1, 0.045, 12), mats.dark); wheel.rotation.z = Math.PI / 2; wheel.position.set(x, -1.24, z); wheel.castShadow = true; scene.add(wheel);
}
box(0.9, 0.58, 0.72, caseMat, 2.82, -1.02, -12.6);
box(0.94, 0.06, 0.76, bedFrame, 2.82, -0.72, -12.6);
box(0.08, 0.18, 0.09, mats.rust, 2.82, -0.89, -12.21, false);

// A subtle haze gives the beam depth without expensive post-processing.
const ambient = new THREE.HemisphereLight(0x87918f, 0x121413, 0.23); scene.add(ambient);
const fill = new THREE.PointLight(0x60716d, 0.5, 17, 2); fill.position.set(0, 2, -9); scene.add(fill);

// Flashlight mounted to camera. Target points into the view direction.
const flashlight = new THREE.SpotLight(0xe0e8db, 72, 31, Math.PI / 7.2, 0.52, 1.45);
flashlight.position.set(0.16, -0.13, -0.1); flashlight.castShadow = true; flashlight.shadow.mapSize.set(1024, 1024); flashlight.shadow.camera.near = 0.4; flashlight.shadow.camera.far = 25;
const beamTarget = new THREE.Object3D(); beamTarget.position.set(0, 0, -10); camera.add(flashlight, beamTarget); flashlight.target = beamTarget; scene.add(camera);

// Fuse objects with a warm glow and a simple animated, physical-looking carrier.
const pickups = [];
const pickupMat = new THREE.MeshStandardMaterial({ color: 0xc49257, metalness: 0.78, roughness: 0.22, emissive: 0x66391a, emissiveIntensity: 1.1 });
const pickupPositions = [{ x: 2.15, z: 10 }, { x: -2.05, z: -4.5 }, { x: 2.1, z: -19.2 }];
for (const [index, p] of pickupPositions.entries()) {
  const group = new THREE.Group(); group.position.set(p.x, -0.7, p.z); scene.add(group);
  const body = new THREE.Mesh(new THREE.BoxGeometry(0.22, 0.64, 0.18), pickupMat); body.castShadow = true; group.add(body);
  const capMat = new THREE.MeshStandardMaterial({ color: 0x9c9d8c, metalness: 0.86, roughness: 0.25 });
  for (const y of [-0.35, 0.35]) { const cap = new THREE.Mesh(new THREE.BoxGeometry(0.27, 0.08, 0.22), capMat); cap.position.y = y; group.add(cap); }
  const glow = new THREE.PointLight(0xf49c47, 2.3, 4.3, 2); glow.position.y = 0.22; group.add(glow);
  const halo = new THREE.Mesh(new THREE.TorusGeometry(0.35, 0.012, 6, 24), new THREE.MeshBasicMaterial({ color: 0xd48f50, transparent: true, opacity: 0.42 })); halo.rotation.x = Math.PI / 2; halo.position.y = -0.57; group.add(halo);
  const tag = document.createElement('canvas'); tag.width = 128; tag.height = 64;
  const ctx = tag.getContext('2d'); ctx.fillStyle = '#d8b278'; ctx.font = 'bold 25px monospace'; ctx.textAlign = 'center'; ctx.fillText(`FUSE 0${index + 1}`, 64, 39);
  const label = new THREE.Mesh(new THREE.PlaneGeometry(0.9, 0.42), new THREE.MeshBasicMaterial({ map: new THREE.CanvasTexture(tag), transparent: true, depthWrite: false })); label.position.y = 0.75; group.add(label);
  pickups.push({ group, halo, taken: false, z: p.z, x: p.x });
}

// Procedural silhouette entity: long-limbed, hunched and animated from articulated pieces.
const monster = new THREE.Group(); scene.add(monster);
const creatureMat = new THREE.MeshStandardMaterial({ color: 0x161b1a, roughness: 0.96, metalness: 0.03 });
const skinMat = new THREE.MeshStandardMaterial({ color: 0x393d38, roughness: 0.94 });
const eyeMat = new THREE.MeshStandardMaterial({ color: 0xc43c24, emissive: 0xa82212, emissiveIntensity: 4, roughness: 0.16 });
function ellipsoid(parent, material0, position, scale) { const m = new THREE.Mesh(new THREE.SphereGeometry(1, 16, 12), material0); m.position.set(...position); m.scale.set(...scale); m.castShadow = true; m.receiveShadow = true; parent.add(m); return m; }
ellipsoid(monster, creatureMat, [0, 1.15, 0], [0.39, 0.77, 0.3]);
ellipsoid(monster, skinMat, [0, 2.01, -0.06], [0.28, 0.34, 0.29]);
ellipsoid(monster, creatureMat, [0, 2.13, -0.28], [0.25, 0.19, 0.2]);
for (const s of [-1, 1]) {
  ellipsoid(monster, eyeMat, [s * 0.105, 2.13, -0.46], [0.035, 0.027, 0.018]);
  const upper = new THREE.Group(); upper.position.set(s * 0.25, 1.62, 0);
  const arm = new THREE.Mesh(new THREE.CylinderGeometry(0.105, 0.065, 0.84, 9), creatureMat); arm.position.y = -0.42; arm.rotation.z = s * -0.17; arm.castShadow = true; upper.add(arm);
  const hand = ellipsoid(upper, skinMat, [s * -0.1, -0.86, -0.02], [0.09, 0.25, 0.09]); hand.rotation.z = s * 0.2; monster.add(upper); monster.userData[s < 0 ? 'armL' : 'armR'] = upper;
  const leg = new THREE.Group(); leg.position.set(s * 0.17, 0.58, 0);
  const shin = new THREE.Mesh(new THREE.CylinderGeometry(0.075, 0.1, 0.75, 9), creatureMat); shin.position.y = -0.37; shin.castShadow = true; leg.add(shin);
  const foot = ellipsoid(leg, skinMat, [0, -0.76, -0.12], [0.12, 0.09, 0.25]); monster.add(leg); monster.userData[s < 0 ? 'legL' : 'legR'] = leg;
}
monster.scale.setScalar(0.95); monster.visible = false;
const monsterAura = new THREE.PointLight(0x50150e, 1.5, 5, 2); monsterAura.position.set(0, 1.8, -0.5); monster.add(monsterAura);

// Player and game state.
const player = { x: 0, y: 0, z: 23, yaw: 0, pitch: 0, speed: 0, bob: 0, health: 1, battery: 100, fuses: 0, started: false, ended: false, won: false, move: false, lastStep: 0, chase: false, scare: 0 };
camera.position.set(0, 0, player.z);
const keys = new Set();
let audioCtx, masterGain, ambienceNodes = [], audioStarted = false;
function startAudio() {
  if (audioStarted) { if (audioCtx?.state === 'suspended') audioCtx.resume(); return; }
  audioStarted = true;
  audioCtx = new (window.AudioContext || window.webkitAudioContext)();
  masterGain = audioCtx.createGain(); masterGain.gain.value = 0.52; masterGain.connect(audioCtx.destination);
  const drone = audioCtx.createOscillator(); drone.type = 'sawtooth'; drone.frequency.value = 43;
  const droneFilter = audioCtx.createBiquadFilter(); droneFilter.type = 'lowpass'; droneFilter.frequency.value = 105;
  const droneGain = audioCtx.createGain(); droneGain.gain.value = 0.075;
  drone.connect(droneFilter).connect(droneGain).connect(masterGain); drone.start(); ambienceNodes.push(drone);
  const hum = audioCtx.createOscillator(); hum.type = 'sine'; hum.frequency.value = 59.8;
  const humGain = audioCtx.createGain(); humGain.gain.value = 0.024; hum.connect(humGain).connect(masterGain); hum.start(); ambienceNodes.push(hum);
  // filtered noise bed (ventilation/rain-like distant room tone)
  const length = audioCtx.sampleRate * 3; const buffer = audioCtx.createBuffer(1, length, audioCtx.sampleRate); const data = buffer.getChannelData(0);
  for (let i = 0; i < length; i++) data[i] = (Math.random() * 2 - 1) * 0.3;
  const noise = audioCtx.createBufferSource(); noise.buffer = buffer; noise.loop = true;
  const band = audioCtx.createBiquadFilter(); band.type = 'bandpass'; band.frequency.value = 380; band.Q.value = 0.45;
  const nGain = audioCtx.createGain(); nGain.gain.value = 0.11; noise.connect(band).connect(nGain).connect(masterGain); noise.start(); ambienceNodes.push(noise);
}
function tone(freq, dur, type = 'sine', volume = 0.12, endFreq = null) {
  if (!audioCtx) return;
  const now = audioCtx.currentTime; const osc = audioCtx.createOscillator(), gain = audioCtx.createGain();
  osc.type = type; osc.frequency.setValueAtTime(freq, now); if (endFreq) osc.frequency.exponentialRampToValueAtTime(Math.max(1, endFreq), now + dur);
  gain.gain.setValueAtTime(volume, now); gain.gain.exponentialRampToValueAtTime(0.001, now + dur);
  osc.connect(gain).connect(masterGain); osc.start(now); osc.stop(now + dur);
}
function noiseBurst(dur = 0.12, volume = 0.12, cutoff = 900) {
  if (!audioCtx) return;
  const n = Math.floor(audioCtx.sampleRate * dur); const b = audioCtx.createBuffer(1, n, audioCtx.sampleRate); const a = b.getChannelData(0);
  for (let i = 0; i < n; i++) a[i] = (Math.random() * 2 - 1) * (1 - i / n);
  const src = audioCtx.createBufferSource(); src.buffer = b;
  const filter = audioCtx.createBiquadFilter(); filter.type = 'lowpass'; filter.frequency.value = cutoff;
  const gain = audioCtx.createGain(); gain.gain.value = volume; src.connect(filter).connect(gain).connect(masterGain); src.start();
}
function footstep() { tone(76 + Math.random() * 22, 0.11, 'sine', 0.28, 37); noiseBurst(0.075, 0.12, 320); }
function sting() { tone(110, 0.8, 'sawtooth', 0.18, 34); tone(56, 1.3, 'sine', 0.22, 27); noiseBurst(0.42, 0.24, 1300); }
function showToast(text) { const toast = $('toast'); toast.textContent = text; toast.classList.add('show'); setTimeout(() => toast.classList.remove('show'), 2400); }
function showScreen(title, text, button) {
  $('screenTitle').innerHTML = title; $('screenText').innerHTML = text; $('startButton').innerHTML = `${button} <span>→</span>`;
  $('screen').classList.remove('hidden'); $('screen').classList.add('active');
}
function endGame(won) {
  if (player.ended) return; player.ended = true; player.won = won; document.exitPointerLock?.();
  $('screen').classList.remove('hidden'); $('screen').classList.add('active', 'ending');
  $('screenTitle').innerHTML = won ? 'ДВЕРЬ<br><em>ОТКРЫТА</em>' : 'ОНА<br><em>ЗДЕСЬ</em>';
  $('screenText').innerHTML = won ? 'Ты выбрался из корпуса. Но в темноте что-то всё ещё дышит.' : 'Тишина вернулась в коридор. На этот раз — навсегда.';
  $('startButton').innerHTML = 'НАЧАТЬ СНОВА <span>↻</span>';
  if (!won) { $('flash').classList.add('hit'); sting(); }
}
function restart() {
  player.x = 0; player.z = 23; player.yaw = 0; player.pitch = 0; player.speed = 0; player.fuses = 0; player.battery = 100; player.started = true; player.ended = false; player.won = false; player.chase = false; player.scare = 0;
  for (const p of pickups) { p.taken = false; p.group.visible = true; }
  monster.visible = false; camera.position.set(0, 0, 23); camera.rotation.set(0, 0, 0);
  $('goal').innerHTML = 'Найди предохранители <b>0 / 3</b>'; $('batteryFill').style.width = '100%'; $('batteryPct').textContent = '100%';
  $('screen').classList.remove('active', 'ending'); $('screen').classList.add('hidden');
  startAudio(); renderer.domElement.requestPointerLock?.();
}
$('startButton').addEventListener('click', () => { if (!player.started || player.ended) restart(); else renderer.domElement.requestPointerLock?.(); });
document.addEventListener('pointerlockchange', () => {
  if (!document.pointerLockElement && player.started && !player.ended && !$('screen').classList.contains('active')) {
    $('screenTitle').innerHTML = 'ПЕРЕДЫШКА'; $('screenText').innerHTML = 'Нажми, чтобы вернуться в корпус.'; $('startButton').innerHTML = 'ПРОДОЛЖИТЬ <span>→</span>'; $('screen').classList.remove('hidden'); $('screen').classList.add('active');
  } else if (document.pointerLockElement) { $('screen').classList.remove('active'); $('screen').classList.add('hidden'); }
});
document.addEventListener('mousemove', (e) => { if (!document.pointerLockElement || player.ended) return; player.yaw -= e.movementX * 0.00215; player.pitch = THREE.MathUtils.clamp(player.pitch - e.movementY * 0.0019, -1.33, 1.33); });
document.addEventListener('keydown', (e) => { keys.add(e.code); if (['KeyW','KeyA','KeyS','KeyD','Space'].includes(e.code)) e.preventDefault(); if (e.code === 'KeyE') interact(); if (e.code === 'Escape' && audioCtx?.state === 'suspended') audioCtx.resume(); });
document.addEventListener('keyup', (e) => keys.delete(e.code));
function interact() {
  if (!player.started || player.ended) return;
  if (player.fuses === 3 && player.z < -27.5) { endGame(true); return; }
  let closest = null, best = 2.1;
  for (const p of pickups) if (!p.taken) { const d = Math.hypot(p.x - player.x, p.z - player.z); if (d < best) { best = d; closest = p; } }
  if (closest) {
    closest.taken = true; closest.group.visible = false; player.fuses++; tone(660, 0.11, 'sine', 0.17); tone(920, 0.25, 'sine', 0.15, 520);
    $('goal').innerHTML = `Найди предохранители <b>${player.fuses} / 3</b>`; document.querySelector('.objective-line i').style.width = `${player.fuses / 3 * 100}%`;
    if (player.fuses === 1) { player.chase = true; monster.visible = true; monster.position.set(player.x, -1.12, player.z + 10); showToast('ГДЕ-ТО ПОЗАДИ СКРИПНУЛА ДВЕРЬ'); sting(); }
    else if (player.fuses < 3) showToast('ПРЕДОХРАНИТЕЛЬ НАЙДЕН. ИЩИ ДАЛЬШЕ.');
    else { showToast('ПИТАНИЕ ВОССТАНОВЛЕНО. К ВЫХОДУ!'); $('goal').innerHTML = 'Доберись до аварийного выхода <b>→</b>'; }
  } else if (player.fuses < 3) showToast('ЗДЕСЬ НИЧЕГО НЕТ');
}

const clock = new THREE.Clock();
function update(dt, now) {
  for (const l of lamps) {
    const flicker = Math.sin(now * (l.phase % 1.8 + 3) + l.phase) > 0.985 ? 0.06 : 1;
    l.light.intensity = l.base * flicker * (0.94 + Math.sin(now * 6 + l.phase) * 0.035);
  }
  for (const p of pickups) if (!p.taken) { p.group.rotation.y = Math.sin(now * 0.7 + p.z) * 0.1; p.halo.material.opacity = 0.3 + Math.sin(now * 2.2 + p.z) * 0.12; }
  if (!player.started || player.ended) return;
  const forward = (keys.has('KeyW') || keys.has('ArrowUp') ? 1 : 0) - (keys.has('KeyS') || keys.has('ArrowDown') ? 1 : 0);
  const strafe = (keys.has('KeyD') || keys.has('ArrowRight') ? 1 : 0) - (keys.has('KeyA') || keys.has('ArrowLeft') ? 1 : 0);
  const moving = !!(forward || strafe); const running = keys.has('ShiftLeft') || keys.has('ShiftRight');
  const speed = running ? 4.8 : 2.8; let dx = (-Math.sin(player.yaw) * forward + Math.cos(player.yaw) * strafe), dz = (-Math.cos(player.yaw) * forward - Math.sin(player.yaw) * strafe);
  const mag = Math.hypot(dx, dz) || 1; dx /= mag; dz /= mag;
  if (moving) {
    const nx = player.x + dx * speed * dt, nz = player.z + dz * speed * dt;
    player.x = THREE.MathUtils.clamp(nx, -3.78, 3.78); player.z = THREE.MathUtils.clamp(nz, -28.3, 24.2); player.bob += dt * (running ? 13 : 9);
    if (now - player.lastStep > (running ? 0.34 : 0.53)) { footstep(); player.lastStep = now; }
  }
  player.speed = THREE.MathUtils.damp(player.speed, moving ? speed : 0, 8, dt);
  const bob = moving ? Math.sin(player.bob) * (running ? 0.037 : 0.021) : 0;
  camera.position.set(player.x, bob, player.z); camera.rotation.set(player.pitch, player.yaw, 0, 'YXZ');
  flashlight.intensity = player.battery <= 0 ? 0 : 72 * (player.battery < 24 ? 0.52 + Math.random() * 0.26 : 1);
  if (player.battery > 0) player.battery = Math.max(0, player.battery - dt * (player.chase ? 0.16 : 0.085));
  $('batteryFill').style.width = `${player.battery}%`; $('batteryPct').textContent = `${Math.ceil(player.battery)}%`;
  // Creature shadows the player, approaches after the lights go out, and staggers with uneven gait.
  if (player.chase && monster.visible) {
    const dxm = player.x - monster.position.x, dzm = player.z - monster.position.z;
    const dist = Math.hypot(dxm, dzm); const desired = player.battery < 1 ? 3.2 : 5.8;
    const approach = dist > desired ? (dist - desired) : 0;
    monster.position.x += (dxm / Math.max(dist, 0.01)) * Math.min(approach, 7.2 * dt);
    monster.position.z += (dzm / Math.max(dist, 0.01)) * Math.min(approach, 7.2 * dt);
    monster.position.y = -1.15 + Math.sin(now * 2.1) * 0.045;
    monster.lookAt(player.x, 0, player.z); monster.rotation.y += Math.PI;
    monster.userData.armL.rotation.x = Math.sin(now * 7) * 0.16; monster.userData.armR.rotation.x = Math.sin(now * 7 + 1.7) * 0.16;
    monster.userData.legL.rotation.x = Math.sin(now * 6.5) * 0.12; monster.userData.legR.rotation.x = Math.sin(now * 6.5 + Math.PI) * 0.12;
    monsterAura.intensity = 1.3 + Math.sin(now * 7) * 0.4;
    if (dist < 1.45) endGame(false);
  }
  const nearFuse = pickups.find((p) => !p.taken && Math.hypot(p.x - player.x, p.z - player.z) < 2.1);
  const hint = $('hint');
  if (nearFuse) { hint.textContent = '[ E ]  ПОДОБРАТЬ ПРЕДОХРАНИТЕЛЬ'; hint.classList.add('show'); }
  else if (player.fuses === 3 && player.z < -26.3) { hint.textContent = '[ E ]  ОТКРЫТЬ АВАРИЙНЫЙ ВЫХОД'; hint.classList.add('show'); }
  else hint.classList.remove('show');
}
function animate() {
  const dt = Math.min(clock.getDelta(), 0.04), now = clock.elapsedTime; update(dt, now); renderer.render(scene, camera); requestAnimationFrame(animate);
}
animate();
window.addEventListener('resize', () => { camera.aspect = innerWidth / innerHeight; camera.updateProjectionMatrix(); renderer.setSize(innerWidth, innerHeight); renderer.setPixelRatio(Math.min(devicePixelRatio, 1.65)); });
