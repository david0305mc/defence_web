import {CONFIG as C} from './config.js';

// Prepared once per wave; no per-Tick planning or additional enemies.
export function planWave(wave,random){
  const groups=Math.ceil(wave.count/C.spawnGroup.maxSize),base=Math.floor(wave.count/groups),extra=wave.count%groups;
  const plan=[],starts=[];
  for(let group=0;group<groups;group++){
    const size=base+(group<extra?1:0),lane=7+random()*10;starts.push(plan.length);
    for(let member=0;member<size;member++)plan.push({group,member,size,front:wave.fronts[group%wave.fronts.length],lane:lane+(member-(size-1)/2)*C.spawnGroup.laneSpacing,boss:false,siege:false,ranged:false,delay:member===size-1?wave.groupGap:C.spawnGroup.memberInterval});
  }
  // Spread siege units across groups, behind an ordinary front member.
  for(let k=0;k<wave.siegeCount;k++){const group=Math.floor((k+.5)*groups/wave.siegeCount);plan[starts[group]+1].siege=true;}
  // Keep ranged quotas independent of siege slots and leave each group's leader ordinary.
  const rangedSlots=plan.filter(p=>!p.siege&&(wave.staggerRanged?p.member===p.size-1:p.member>0));
  for(let k=0;k<wave.rangedCount;k++)rangedSlots[Math.floor((k+.5)*rangedSlots.length/wave.rangedCount)].ranged=true;
  // Replace ordinary slots, preserving wave totals and the existing siege/ranged quotas.
  for(const role of [1,2,3,4]){const slots=plan.filter(p=>!p.siege&&!p.ranged&&!p.role&&(role!==1||p.member>0)),count=Math.min(wave.roles?.[role]||0,slots.length);for(let k=0;k<count;k++)slots[Math.floor((k+.5)*slots.length/count)].role=role;}
  if(wave.staggerRanged)for(let i=1;i<plan.length;i++)if(plan[i].ranged)plan[i-1].delay=C.spawnGroup.rangedDelay;
  if(wave.boss)plan.push({group:groups,member:0,size:1,front:wave.fronts[0],lane:12,boss:true,siege:false,ranged:false,delay:wave.groupGap});
  return plan;
}
