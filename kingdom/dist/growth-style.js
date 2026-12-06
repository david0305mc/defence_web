// Visual tiers describe five-wave bands; stats still scale each wave.
export const ENEMY_TIERS=Object.freeze([
  {name:'산병',range:'1–5',armor:0x9ca8a0,trim:0xc8d0c7,horns:0},
  {name:'청동병',range:'6–10',armor:0xb77a40,trim:0xe2b16d,horns:0},
  {name:'중갑병',range:'11–15',armor:0x394b60,trim:0xb8c9d8,horns:1},
  {name:'정예병',range:'16–20',armor:0x842f43,trim:0xf1c75c,horns:2}
]);
export const UPGRADE_STYLES=Object.freeze([
  {name:'기본',color:0x8b7350},
  {name:'은장',color:0xd7e3ed},
  {name:'금장',color:0xf1c75c}
]);
export const enemyTier=wave=>Math.max(0,Math.min(3,Math.floor((wave-1)/5)));
export const upgradeStyle=level=>UPGRADE_STYLES[level>=4?2:level>=2?1:0];
