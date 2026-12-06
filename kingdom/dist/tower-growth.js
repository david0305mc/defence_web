import {CONFIG as C} from './config.js';

export const isFusionTower=type=>Object.hasOwn(C.fusion.branches,type);
export const rankOf=b=>b.rank??1;
export const branchOf=b=>C.fusion.branches[b.type]?.[b.specialization];
export function maxHealth(b){return Math.round(C.buildings[b.type].hp*(1+(b.level-1)*.4)*(isFusionTower(b.type)?C.fusion.hpMultiplier**(rankOf(b)-1):1));}
export function towerStats(b){
  const d=C.buildings[b.type],rank=isFusionTower(b.type)?rankOf(b):1,s=branchOf(b);
  return {damage:(d.damage||0)*(1+(b.level-1)*.45)*C.fusion.damageMultiplier**(rank-1)*(s?.damage??1),
    range:(d.range||0)+(d.range?(rank-1)*C.fusion.rangePerRank:0),interval:d.interval*(s?.interval??1),
    splash:s?.single?0:(d.splash||0)*(s?.splash??1),slow:s?.slow??d.slow,slowDuration:d.slowDuration,
    pierce:s?.pierce||0,pierceWidth:s?.pierceWidth||0};
}
// All historical upgrade prices are deterministic in the current prototype.
export function upgradeInvestment(type,level){
  const total={gold:0,wood:0,stone:0};
  for(let n=1;n<level;n++)for(const [r,v] of Object.entries(C.buildings[type].cost))total[r]+=Math.ceil(v*(.8+n*.45));
  return total;
}
