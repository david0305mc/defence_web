// out-js.json(웹 원본)과 out-cs.json(Unity C#)을 비교해 처음 달라지는 지점을 보고한다.
// 사용: node compare.mjs [out-js.json] [out-cs.json] [허용오차=0]
import {readFileSync} from 'node:fs';
import {fileURLToPath} from 'node:url';
import path from 'node:path';

const here = path.dirname(fileURLToPath(import.meta.url));
const js = JSON.parse(readFileSync(process.argv[2] ?? path.join(here, 'out-js.json'), 'utf8'));
const cs = JSON.parse(readFileSync(process.argv[3] ?? path.join(here, 'out-cs.json'), 'utf8'));
const tolerance = Number(process.argv[4] ?? 0);

function diff(a, b, where) {
  if (typeof a === 'number' && typeof b === 'number') {
    if (a === b || (Number.isNaN(a) && Number.isNaN(b))) return null;
    const scale = Math.max(1, Math.abs(a), Math.abs(b));
    return Math.abs(a - b) / scale <= tolerance ? null : `${where}: js=${a} cs=${b}`;
  }
  if (Array.isArray(a) && Array.isArray(b)) {
    if (a.length !== b.length) return `${where}: length js=${a.length} cs=${b.length}`;
    for (let i = 0; i < a.length; i++) {const d = diff(a[i], b[i], `${where}[${i}]`); if (d) return d;}
    return null;
  }
  if (a && b && typeof a === 'object' && typeof b === 'object') {
    for (const k of new Set([...Object.keys(a), ...Object.keys(b)])) {const d = diff(a[k], b[k], `${where}.${k}`); if (d) return d;}
    return null;
  }
  return a === b ? null : `${where}: js=${JSON.stringify(a)} cs=${JSON.stringify(b)}`;
}

let failed = 0;
for (let n = 0; n < js.length; n++) {
  const a = js[n], b = cs[n];
  if (!b || a.name !== b.name) {console.log(`✗ ${a.name}: C# 결과 없음`); failed++; continue;}
  const logDiff = diff(a.log, b.log, 'log');
  let first = null;
  const count = Math.min(a.snapshots.length, b.snapshots.length);
  for (let i = 0; i < count && !first; i++) {const d = diff(a.snapshots[i], b.snapshots[i], `snapshot#${i}(t=${a.snapshots[i].t})`); if (d) first = d;}
  if (!first && a.snapshots.length !== b.snapshots.length) first = `snapshot count js=${a.snapshots.length} cs=${b.snapshots.length}`;
  const last = a.snapshots.at(-1);
  const summary = `wave ${last.wave} · ${last.state} · kills ${last.kills} · ticks ${last.t}`;
  if (first || logDiff) {failed++; console.log(`✗ ${a.name} (${summary})\n   ${first ?? ''}${logDiff ? '\n   ' + logDiff : ''}`);}
  else console.log(`✓ ${a.name} (${summary}, snapshots ${count})`);
}
console.log(failed ? `\n${failed}개 시나리오 불일치` : '\n모든 시나리오 일치');
process.exit(failed ? 1 : 0);
