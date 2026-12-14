// 웹 원본(kingdom/dist) 시뮬레이션으로 시나리오를 실행해 상태 기록을 JSON으로 출력한다.
// 사용: node run-js.mjs [scenarios.json] [출력.json]
import {readFileSync, writeFileSync} from 'node:fs';
import {fileURLToPath, pathToFileURL} from 'node:url';
import path from 'node:path';

const here = path.dirname(fileURLToPath(import.meta.url));
const dist = path.resolve(here, '../../../kingdom/dist');
const {Kingdom} = await import(pathToFileURL(path.join(dist, 'simulation.js')));
const {CONFIG: C} = await import(pathToFileURL(path.join(dist, 'config.js')));

const FIXED_NOW = 1700000000000;
Date.now = () => FIXED_NOW;

function seededRandom(seed) {
  let state = seed >>> 0;
  return () => {state = (state + 0x6D2B79F5) >>> 0; let t = state; t = Math.imul(t ^ (t >>> 15), t | 1); t ^= t + Math.imul(t ^ (t >>> 7), t | 61); return ((t ^ (t >>> 14)) >>> 0) / 4294967296;};
}

const ORDINAL = {first: 0, second: 1, third: 2, fourth: 3};
function ref(s, text) {
  const [ord, type] = text.split(':');
  const list = s.buildings.filter(b => b.type === type);
  return list[ORDINAL[ord]]?.id ?? 0;
}

function snapshot(s, tick) {
  const u = s.units, h = s.hero;
  const units = [];
  for (let i = 0; i < C.capacity; i++) if (u.active[i]) units.push([i, u.x[i], u.z[i], u.hp[i], u.slow[i], u.slowFactor[i], u.attack[i], u.cast[i], u.stun[i], u.wither[i], u.retaliateTarget[i], u.generation[i], u.role[i], u.charge[i], u.chargeX[i], u.chargeZ[i], u.specialCooldown[i], u.healedAt[i], u.bossKind[i], u.bossStage[i], u.bossTargets[i], u.bossDX[i], u.bossDZ[i], u.bossX2[i], u.bossZ2[i], u.castX[i], u.castZ[i]]);
  return {
    t: tick, time: s.time, state: s.state, wave: s.wave, res: [s.resources.gold, s.resources.wood, s.resources.stone],
    alive: s.alive, kills: s.kills, waveKills: s.waveKills, spawned: s.spawned, spawnTimer: s.spawnTimer, pending: s.pendingStones, splits: s.tactics.pending,
    version: s.version, occRev: s.occupancyRevision, free: s.free.length, events: s.events.length, lastEvent: s.events.at(-1)?.type ?? null,
    rally: [s.rally.x, s.rally.z], auto: s.auto, complete: s.campaignComplete, territory: s.territory,
    buildings: s.buildings.map(b => [b.id, b.type, b.x, b.z, b.level, b.rank ?? 1, b.specialization ?? null, b.hp, b.maxHp, b.cooldown, b.target]),
    hero: [h.id, h.x, h.z, h.hp, h.maxHp, h.stacks, h.target, h.qReady, h.rTime, h.wTime, h.eTime, h.cooldowns.q, h.cooldowns.w, h.cooldowns.e, h.cooldowns.r, h.zone.remaining, h.revive, h.marching],
    soldiers: s.infantry.soldiers.filter(a => a.barracksId).map(a => [a.slot, a.barracksId, a.x, a.z, a.hp, a.target]),
    units,
  };
}

function nearestEnemy(s) {
  const u = s.units, h = s.hero;
  let best = Infinity, target = -1;
  for (let i = 0; i < C.capacity; i++) if (u.active[i]) {const d = (u.x[i] - h.x) ** 2 + (u.z[i] - h.z) ** 2; if (d < best) {best = d; target = i;}}
  return target;
}

function run(scenario) {
  const random = seededRandom(scenario.seed);
  let s = new Kingdom(null, {random, heroEnabled: scenario.hero});
  const out = {name: scenario.name, log: [], snapshots: []};
  let tick = 0;
  const every = scenario.snapshotEvery;
  const step = (play) => {
    if (play) {
      if (s.state === 'result') s.continue();
      if (s.state === 'preparation' && !s.campaignComplete && (play === 'now' || s.waveConfig.boss || !s.auto)) s.startWave();
    }
    s.tick(C.tick); tick++;
    if (tick % every === 0) out.snapshots.push(snapshot(s, tick));
  };
  const record = (cmd, r) => out.log.push([cmd[0], r && r.error ? r.error : null]);
  for (const cmd of scenario.commands) {
    const [op, ...a] = cmd;
    switch (op) {
      case 'running': s.running = a[0]; break;
      case 'resources': s.resources = {gold: a[0], wood: a[1], stone: a[2]}; break;
      case 'build': record(cmd, s.build(a[0], a[1], a[2])); break;
      case 'upgrade': record(cmd, s.upgrade(ref(s, a[0]))); break;
      case 'expand': record(cmd, s.expand()); break;
      case 'selectHero': record(cmd, s.selectHero(a[0])); break;
      case 'setRally': record(cmd, s.setRally(a[0], a[1])); break;
      case 'moveHero': record(cmd, s.moveHero(a[0], a[1])); break;
      case 'clearType': s.buildings = s.buildings.filter(b => b.type !== a[0]); s.rebuildOccupancy(); break;
      case 'fuse': record(cmd, s.fuse(ref(s, a[0]), ref(s, a[1]), a[2])); break;
      case 'targetPriority': record(cmd, s.setTargetPriority(ref(s, a[0]), a[1])); break;
      case 'spawnRole': {const i=s.free.at(-1);s.spawn(false,false,false,12,'북쪽',a[0]);s.units.x[i]=a[1];s.units.z[i]=a[2];s.units.hp[i]=a[3];break;}
      case 'bossAttack': {const i=s.free.at(-1);s.spawn(true);s.units.x[i]=a[0];s.units.z[i]=a[1];s.units.specialCooldown[i]=0;s.bosses.start(i,a[2],a[3],s.keep.id);break;}
      case 'damageUnit': s.damageUnit(a[0],a[1]);break;
      case 'wave': s.wave = a[0]; break;
      case 'meteor': record(cmd, s.skill('meteor', a[0], a[1])); break;
      case 'repairSkill': record(cmd, s.skill('repair')); break;
      case 'heroAuto': record(cmd, s.setHeroAutoSkills(a[0])); break;
      case 'startWave': out.log.push([op, s.startWave()]); break;
      case 'heroSkill': {
        const key = a[0];let p = {};
        if (a[1] === 'nearest') {const i = nearestEnemy(s); if (i >= 0) p = s.hero.skillTarget(key) === 'point' ? {x: s.units.x[i], z: s.units.z[i]} : {target: i, generation: s.units.generation[i]};}
        record(cmd, s.heroSkill(key, p)); break;
      }
      case 'roundtrip': {
        const raw = JSON.stringify(s.serialize());
        out.log.push([op, raw]);
        s = new Kingdom(JSON.parse(raw), {random, heroEnabled: scenario.hero}); break;
      }
      case 'ticks': for (let n = 0; n < a[0]; n++) step(false); break;
      case 'play': for (let n = 0; n < a[0]; n++) step('now'); break;
      case 'playAuto': for (let n = 0; n < a[0]; n++) step('auto'); break;
      default: throw Error('unknown command ' + op);
    }
    out.snapshots.push({...snapshot(s, tick), after: op});
  }
  return out;
}

const scenarioFile = process.argv[2] ?? path.join(here, 'scenarios.json');
const outFile = process.argv[3] ?? path.join(here, 'out-js.json');
const {scenarios} = JSON.parse(readFileSync(scenarioFile, 'utf8'));
const results = scenarios.map(run);
writeFileSync(outFile, JSON.stringify(results));
console.log(`JS: ${results.length} scenarios, ${results.reduce((n, r) => n + r.snapshots.length, 0)} snapshots -> ${outFile}`);
