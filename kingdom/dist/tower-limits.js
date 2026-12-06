import {CONFIG as C} from './config.js';
import {rankOf} from './tower-growth.js';

export function towerLimit(type,level){return C.towerLimits[Math.min(2,Math.max(1,level))][type]??Infinity;}
export function demolitionRefund(b){return Object.fromEntries(Object.entries(C.buildings[b.type].cost).map(([r,v])=>[r,Math.floor(v*.5*2**(rankOf(b)-1))]));}
// Deterministic migration: keep fusion growth, then upgrade investment, then health.
export function trimTowerExcess(buildings,resources,level){
  const removed=[],refund={gold:0,wood:0,stone:0};
  for(const type of Object.keys(C.towerLimits[1])){
    const sorted=buildings.filter(b=>b.type===type).sort((a,b)=>rankOf(b)-rankOf(a)||b.level-a.level||b.hp/b.maxHp-a.hp/a.maxHp||a.id-b.id);
    for(const b of sorted.slice(towerLimit(type,level))){removed.push(b);for(const [r,v] of Object.entries(demolitionRefund(b)))refund[r]+=v;}
  }
  for(const r of Object.keys(refund))refund[r]=Math.min(refund[r],Math.max(0,Number.MAX_SAFE_INTEGER-resources[r]));
  const ids=new Set(removed.map(b=>b.id));
  return {buildings:buildings.filter(b=>!ids.has(b.id)),removed,refund};
}
