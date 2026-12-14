// Prototype balance. Values are intentionally editable, not final game policy.
export const CONFIG = {
  size:25, cellSize:1.45, capacity:2048, tick:1/30, preparationSeconds:60,
  initialResources:{gold:520,wood:420,stone:240}, initialTerritory:7,
  // Experimental entrance protection and ordinary-enemy retaliation balance.
  entranceBorder:3,
  towerLimits:{1:{archer:3,cannon:2,frost:2},2:{archer:4,cannon:3,frost:3}},
  recovery:{investmentRatio:.25,liveRepairGold:25,groundHeight:.6},
  infantry:{capacity:18,perBarracks:3,hp:100,hpPerLevel:.3,speed:2.2,reach:1.05,acquire:2.4,windup:.22,reinforceSeconds:18},
  // Original guardian; Nasus-inspired mechanics adapted to this prototype.
  hero:{name:'카룬',title:'황혼의 파수꾼',hp:650,damage:32,interval:1.1,windup:.28,speed:2.7,reach:1.25,leash:3.8,blockCount:3,reviveSeconds:22,lifesteal:.12,maxStacks:100000,
    auto:{interval:.2,cluster:3,surrounded:4,lowHealth:.4,zoneCandidates:8},
    q:{name:'영혼 수확',description:'다음 공격 강화. 이 공격으로 처치하면 영혼이 영구 증가합니다.',cooldown:6,duration:8,bonus:55,normalStacks:3,eliteStacks:9},
    w:{name:'쇠약의 낙인',description:'적 하나의 이동·공격 속도를 점점 낮춥니다.',cooldown:10,duration:5,range:6,moveFactor:.25,attackFactor:.5,bossStrength:.5},
    e:{name:'황혼의 불꽃',description:'5초 장판 피해와 받는 피해 20% 증가.',cooldown:12,duration:5,range:6,radius:2.3,impact:30,dps:12,vulnerability:.2},
    r:{name:'거신의 각성',description:'10초 거대화·추가 체력·피해 감소·주변 피해·Q 회복 2배.',cooldown:45,duration:10,health:350,radius:2.3,dps:16,damageReduction:.25,qRecovery:2,reachBonus:.35}},
  // Original selectable heroes; all numbers are prototype balance values.
  heroRoster:{
    guardian:{name:'카룬',title:'황혼의 파수꾼',role:'근접 수호 · 처치 성장',description:'적을 붙잡고 영혼 수확으로 성장합니다. 기존 QWER와 영혼을 유지합니다.',color:0x73d9c2},
    duelist:{name:'세온',title:'바람의 검객',role:'근접 공격 · 무리 정리',description:'검격 강화와 질풍 가속으로 돌파하고, 명상으로 회복하는 근접 검객입니다.',color:0x78cf9b,hp:420,damage:27,interval:.5,windup:.16,speed:3.5,reach:1.3,leash:3.8,blockCount:2,lifesteal:0,
      q:{name:'선풍 베기',description:'반경 2칸의 적 최대 5명에게 65 피해. 벽 너머에는 닿지 않습니다.',cooldown:8,radius:2,damage:65,maxTargets:5},
      w:{name:'고요한 명상',description:'3초간 정지해 초당 45 회복, 받는 피해 60% 감소. 이동·공격 명령이나 다른 스킬로 중단.',cooldown:16,duration:3,healPerSecond:45,damageReduction:.6},
      e:{name:'바람의 칼날',description:'6초간 기본 공격에 22 추가 피해.',cooldown:12,duration:6,bonus:22},
      r:{name:'질풍 해방',description:'8초간 공격 속도 60%·이동 속도 35% 증가, Q 회복 2배.',cooldown:40,duration:8,attackSpeed:1.6,moveSpeed:1.35,qRecovery:2}},
    ranger:{name:'리아',title:'은빛 석궁 사냥꾼',role:'원거리 공격 · 정예 사냥',description:'은화살 3연타로 정예를 사냥하고, 회피와 밀쳐내기로 거리를 확보합니다.',color:0xb5a1ed,hp:300,damage:25,interval:.8,windup:.18,speed:3.1,reach:4.5,leash:5.5,blockCount:0,lifesteal:0,
      passive:{hits:3,flat:24,healthFraction:.025,maxBonus:100},
      q:{name:'회피 사격',description:'표적 반대 방향으로 최대 1.5칸 회피하고 70 피해. 장애물 앞에서는 멈춥니다.',cooldown:7,distance:1.5,damage:70},
      w:{name:'은화살 집중',description:'기본 공격 3연타 추가 피해 유지. 사용 시 6초간 2타마다 발동하고 추가 피해 50% 증가(최대 150).',cooldown:14,duration:6,hits:2,bonusMultiplier:1.5},
      e:{name:'추방의 화살',description:'적 1명에게 60 피해, 최대 2칸 밀쳐냄. 건물 충돌 시 추가 40 피해·1.5초 기절. 보스는 밀기 대신 1초 둔화.',cooldown:12,range:5.5,damage:60,distance:2,wallDamage:40,stun:1.5,bossSlow:.5,bossSlowDuration:1},
      r:{name:'최후의 사냥',description:'8초간 공격력 +20·공격 속도 30%·이동 속도 20% 증가, Q 회복 2배.',cooldown:40,duration:8,bonus:20,attackSpeed:1.3,moveSpeed:1.2,qRecovery:2}}
  },
  // Presentation timing only: combat cadence, hit tests and cooldowns are unchanged.
  heroPresentation:{turnRate:7,recovery:.18,duelistQ:.55,rangerQ:.42},
  retaliation:{radius:7.5,duration:8,cooldown:3,maxSteps:12,cacheSize:32,buildsPerTick:2},
  offlineCap:7200, economyInterval:1, maxWaves:20,
  // Fusion is experimental balance; resource upgrade levels remain independent.
  fusion:{maxRank:3,damageMultiplier:1.7,hpMultiplier:1.5,rangePerRank:.3,
    branches:{
      archer:{rapid:{name:'연사',desc:'공격 간격 35% 감소 · 단일 적 집중',interval:.65,color:0xe0a24b},pierce:{name:'관통',desc:'일직선의 적 최대 3마리 관통',pierce:3,pierceWidth:.6,color:0x7cad70}},
      cannon:{blast:{name:'광역 포격',desc:'폭발 반경 55% 증가',splash:1.55,color:0xd9a45b},focus:{name:'집중 포격',desc:'피해 60% 증가 · 폭발 반경 55% 감소',damage:1.6,splash:.45,color:0xc77458}},
      frost:{blizzard:{name:'눈보라',desc:'둔화 반경 60% 증가',splash:1.6,color:0x91dcdd},deep:{name:'혹한',desc:'한 적의 이동 속도를 82% 감소',single:true,slow:.18,color:0x8d9fe2}}
    }},
  resources:{gold:'골드',wood:'목재',stone:'석재'},
  buildings:{
    keep:{name:'왕국 본부',size:3,hp:2200,cost:{},color:0xe4d5af, siege:30},
    archer:{name:'궁수 타워',size:1,hp:420,cost:{gold:75,wood:45},range:6,damage:22,interval:.72,color:0xc49553,siege:13,desc:'빠른 단일 공격',icon:'bow'},
    cannon:{name:'대포 타워',size:1,hp:560,cost:{gold:120,wood:35,stone:55},range:5.3,damage:38,interval:1.8,splash:1.6,color:0x66716a,siege:15,desc:'밀집한 적에게 광역 피해',icon:'cannon'},
    frost:{name:'빙결 타워',size:1,hp:360,cost:{gold:100,wood:25,stone:45},range:4.7,damage:9,interval:1.3,splash:1.9,slow:.45,slowDuration:2.5,color:0x79d7db,siege:12,desc:'주변 적의 이동 속도 감소',icon:'snow'},
    wall:{name:'성벽',size:1,hp:850,cost:{wood:15,stone:10},color:0xaaa68d,siege:7,desc:'적의 진격을 막는 방어선',icon:'wall'},
    mine:{name:'금광',size:2,hp:500,cost:{gold:90,wood:55},production:{gold:2.2},color:0xd4b25b,siege:18,desc:'매초 골드 +2.2',icon:'gold'},
    lumber:{name:'벌목장',size:2,hp:500,cost:{gold:65,wood:35},production:{wood:2},color:0x9c714e,siege:18,desc:'매초 목재 +2',icon:'wood'},
    quarry:{name:'채석장',size:2,hp:600,cost:{gold:85,wood:45},production:{stone:1.5},color:0xa8ada1,siege:18,desc:'매초 석재 +1.5',icon:'stone'},
    barracks:{name:'보병 병영',size:2,hp:650,cost:{gold:130,wood:70,stone:30},range:3.4,damage:26,interval:1.1,color:0x9d614b,siege:18,desc:'집결지에서 적을 막는 보병 3명',icon:'shield'}
  },
  skills:{meteor:{name:'메테오',cooldown:25,radius:3.4,damage:230},repair:{name:'긴급 수리',cooldown:30,heal:.45}},
  monster:{hp:120,speed:1.55,damage:15,attackInterval:1,gold:4},
  // Preserve special-enemy strength while testing tougher ordinary enemies.
  specialMonsterBase:{hp:60,speed:1.35},
  spawnGroup:{maxSize:4,memberInterval:.16,laneSpacing:.55,rangedDelay:.9},
  // Experimental siege enemy: replaces ordinary spawns, does not increase wave size.
  siegeMonster:{name:'공성병',hpMultiplier:3,speedMultiplier:.6,damageMultiplier:2,wallDamageMultiplier:6,attackInterval:1.6,goldMultiplier:3},
  rangedMonster:{name:'투석병',hpMultiplier:.8,speedMultiplier:.85,range:3.8,damage:42,windup:1.2,flight:.6,interval:2.8,goldMultiplier:2,scanInterval:.4},
  // Experimental enemy roster. Offspring carry no gold and never split again.
  enemyRoles:{1:{name:'주술사',hp:65,speed:1.15,gold:8},2:{name:'돌격 늑대',hp:85,speed:1.85,gold:4},3:{name:'방패병',hp:145,speed:1.05,gold:6},4:{name:'분열 슬라임',hp:135,speed:.95,gold:8},5:{name:'작은 슬라임',hp:34,speed:1.7,gold:0}},
  shamanMonster:{radius:3,windup:.9,cooldown:4,heal:24,fraction:.15,targets:4,lockout:2},
  wolfMonster:{windup:.8,duration:.75,chargeSpeed:4,distance:3,cooldown:5.5},
  shieldMonster:{frontDot:.5,frontDamage:.35},
  slimeMonster:{childHealth:.25,childSpread:.32},
  bossSlam:{windup:1.5,cooldown:6,initialCooldown:2,radius:1.8,damage:180},
  // Prototype boss attacks. Each beat damages a target once, even across overlapping circles.
  bossPatterns:{
    1:{name:'성문 파괴자',hint:'1.5초 뒤 붉은 원 강타. 원 밖으로 이동하세요.',windup:1.5,follow:0,beats:1,cooldown:6,radius:1.8,damage:180,color:0xe63d24},
    2:{name:'균열 추적자',hint:'직선으로 세 번 이어지는 충격파. 옆으로 피하세요.',windup:1.6,follow:.65,beats:3,cooldown:7,radius:1.15,damage:100,spacing:1.8,color:0xe89128},
    3:{name:'쌍성 포격수',hint:'두 지점을 동시에 포격합니다. 표시된 원에서 병력을 빼세요.',windup:2,follow:0,beats:1,cooldown:8,radius:1.4,damage:150,range:6,spacing:3.2,color:0xb85edb},
    4:{name:'황혼의 군주',hint:'십자 폭발 뒤 대각선 폭발. 두 번째 예고도 확인하세요.',windup:2,follow:1.2,beats:2,cooldown:9,radius:1.1,damage:100,spacing:2.3,color:0xd64b74}
  },
  enemyProjectileCapacity:256,
  targeting:{keep:'본부 가까운 적',nearest:'타워 가까운 적',strongest:'체력 높은 적',ranged:'원거리·주술사 우선'},
  // Experimental authored campaign: learn roles before splitting attention.
  // count, HP, group gap, siege, ranged, shaman, wolf, shield, slime, gold, fronts.
  // Bosses are additional; slime offspring are included in the combat pressure.
  waves:[
    [20,1,1.8,0,0,0,0,0,0,85,['북쪽']],
    [24,1.08,2.2,0,0,0,2,0,0,105,['북쪽']],
    [28,1.16,2.1,1,0,0,2,0,0,125,['북쪽']],
    [32,1.24,2.1,1,2,0,2,0,0,150,['북쪽']],
    [36,1.32,2.3,2,2,0,2,0,0,210,['북쪽']],
    [40,1.4,2.5,1,2,1,2,0,0,220,['북쪽']],
    [44,1.5,2.4,2,2,1,3,2,0,240,['북쪽']],
    [48,1.6,2.5,2,3,1,3,2,0,260,['서쪽']],
    [52,1.7,2.5,2,3,1,3,2,2,280,['서쪽']],
    [56,1.8,2.4,3,3,1,4,3,2,350,['서쪽']],
    [64,1.9,2.6,2,3,1,4,3,2,365,['동쪽']],
    [68,2.05,2.5,3,4,1,5,3,3,385,['동쪽','북쪽']],
    [76,2.2,2.3,3,4,2,5,4,3,410,['북쪽']],
    [80,2.35,2.3,4,4,2,6,4,3,435,['서쪽','북쪽']],
    [88,2.5,2.4,4,5,2,6,5,4,510,['서쪽','북쪽']],
    [96,2.65,2.6,3,5,2,6,5,4,530,['동쪽']],
    [108,2.85,2.3,4,6,2,7,6,4,555,['동쪽','북쪽']],
    [120,3.05,2.15,5,6,3,8,6,5,580,['북쪽','서쪽']],
    [132,3.3,2,5,7,3,9,7,5,610,['동쪽','북쪽']],
    [148,3.6,2.1,6,8,3,10,8,6,720,['북쪽','서쪽']],
  ].map(([count,hpScale,groupGap,siegeCount,rangedCount,shaman,wolf,shield,slime,reward,fronts],i)=>({
    count,hpScale,groupGap,siegeCount,rangedCount,roles:{1:shaman,2:wolf,3:shield,4:slime},reward,fronts,boss:(i+1)%5===0,staggerRanged:i>=15
  })),
  expansion:{gold:250,wood:180,stone:100},
};
export const BUILD_TYPES=['archer','cannon','frost','wall','mine','lumber','quarry','barracks'];
