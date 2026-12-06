import {CONFIG as C} from './config.js';
import {isFusionTower,rankOf,upgradeInvestment} from './tower-growth.js';
// Ruins retain growth. Recovery is a fraction of replacement investment, per resource.
export function repairCost(b){
  if(b.hp>0||b.type==='keep')return {gold:Math.ceil(Math.max(0,1-b.hp/b.maxHp)*C.recovery.liveRepairGold)};
  const cost={},base=C.buildings[b.type].cost,upgrades=upgradeInvestment(b.type,b.level),materials=isFusionTower(b.type)?2**(rankOf(b)-1):1;
  for(const resource of Object.keys(C.resources)){const value=(base[resource]||0)*materials+(upgrades[resource]||0);if(value>0)cost[resource]=Math.ceil(value*C.recovery.investmentRatio);}
  return cost;
}
