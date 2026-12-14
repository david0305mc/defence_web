import * as THREE from './vendor/three.module.js';
import {CONFIG as C, BUILD_TYPES} from './config.js';
import {Kingdom} from './simulation.js';
import {createSaveStore,RESET_KEY} from './save-store.js';
import {IntroSequence,INTRO_SHOTS} from './intro-sequence.js';
import {createBenchmarkUI} from './benchmark-ui.js';
import {CombatEffects,hitStrength,recoilDistance} from './combat-effects.js';
import {CannonAudio} from './combat-audio.js';
import {BackgroundMusic} from './background-music.js';
import {CombatOverlay} from './combat-overlay.js';
import {EnemyEffects} from './enemy-effects.js';
import {EnemyRoleView} from './enemy-role-view.js';
import {EnemyEquipment} from './enemy-equipment.js';
import {InfantryView} from './infantry-view.js';
import {HeroView} from './hero-view.js';
import {createRuin} from './ruin-view.js';
import {TouchGesture} from './touch-gesture.js';
import {ENEMY_TIERS,enemyTier,upgradeStyle} from './growth-style.js';
import {isFusionTower,rankOf,branchOf,towerStats} from './tower-growth.js';

const $=id=>document.getElementById(id), icon=(name,cls='')=>`<svg class="${cls}"><use href="#i-${name}"/></svg>`;
const compactMedia=matchMedia('(max-width:900px), (max-height:550px) and (orientation:landscape), (pointer:coarse) and (max-width:1200px)');
let buildDrawerOpen=false,waveDetailsOpen=false,lastHudPhase=null;
function setBuildDrawer(open){
  buildDrawerOpen=compactMedia.matches&&open;$('game').classList.toggle('build-open',buildDrawerOpen);
  $('build-toggle').setAttribute('aria-expanded',String(buildDrawerOpen));
  if(!buildDrawerOpen&&compactMedia.matches&&$('build-drawer').contains(document.activeElement))$('build-toggle').focus({preventScroll:true});
}
function setWaveDetails(open){
  waveDetailsOpen=compactMedia.matches&&open;$('game').classList.toggle('wave-open',waveDetailsOpen);
  $('wave-toggle').setAttribute('aria-expanded',String(waveDetailsOpen));$('wave-toggle-label').textContent=waveDetailsOpen?'접기':'상세';
  if(!waveDetailsOpen&&compactMedia.matches&&$('wave-details').contains(document.activeElement))$('wave-toggle').focus({preventScroll:true});
}
function closeCompactPanels(){const wasOpen=buildDrawerOpen||waveDetailsOpen;setBuildDrawer(false);setWaveDetails(false);return wasOpen;}
compactMedia.addEventListener('change',()=>{closeCompactPanels();resize();});
const benchmarkMode=new URLSearchParams(location.search).get('benchmark')==='500';
const saveStore=createSaveStore({enabled:!benchmarkMode,validate:save=>new Kingdom(save)});
const {saved,warning:loadWarning}=saveStore.load();let saveFailed=false,benchmark=null;
let sim=new Kingdom(saved);let running=false,paused=false,mode=null,selectedId=0,rotation=0,lastBuildSignature='',lastSelectedSignature='',toastTimer,soundEnabled=false,audioCtx=null,cannonAudio=null;
let music=null,audioRequest=0,pageHidden=false,resetting=false;
const introSequence=new IntroSequence(),reduceMotion=matchMedia('(prefers-reduced-motion: reduce)');let introFinished=benchmarkMode,introShot=-1;
let fusionChoice=null,pendingPlacement=null,demolishConfirm=0,heroPanelOpen=false,lastHeroStacks=sim.hero.stacks;
let migrationBackedUp=!sim.towerMigration;
let frame=0,last=performance.now(),accumulator=0,lastUI=0,lastSave=0,renderedVersion=-1,lastResult=null;
const canvas=$('world'),scene=new THREE.Scene();scene.background=new THREE.Color(0xc8d9bd);scene.fog=new THREE.Fog(0xc8d9bd,65,145);
let renderer;
try{renderer=new THREE.WebGLRenderer({canvas,antialias:true,powerPreference:'high-performance'});}catch(e){$('loading').hidden=true;$('fatal').hidden=false;throw e;}
renderer.setPixelRatio(Math.min(devicePixelRatio,1.6));renderer.shadowMap.enabled=true;renderer.shadowMap.type=THREE.PCFSoftShadowMap;renderer.outputColorSpace=THREE.SRGBColorSpace;renderer.toneMapping=THREE.ACESFilmicToneMapping;renderer.toneMappingExposure=1.15;
const camera=new THREE.OrthographicCamera(-25,25,25,-25,.1,250),cameraFocus=new THREE.Vector3(0,0,0);let zoom=1,frustum=25;
scene.add(new THREE.HemisphereLight(0xf8f4d9,0x617b56,2.5));const sun=new THREE.DirectionalLight(0xfff1ce,3.2);sun.position.set(-18,35,17);sun.castShadow=true;sun.shadow.mapSize.set(1024,1024);Object.assign(sun.shadow.camera,{left:-29,right:29,top:29,bottom:-29,near:1,far:90});sun.shadow.normalBias=.06;sun.shadow.bias=-.0002;scene.add(sun);
const groundMat=new THREE.MeshStandardMaterial({color:0x8fae6a,roughness:1}),mats=new Map(),buildingViews=new Map(),flags=[],effects=[];
const temp=new THREE.Object3D(),color=new THREE.Color(),raycaster=new THREE.Raycaster(),plane=new THREE.Plane(new THREE.Vector3(0,1,0),0),pointer=new THREE.Vector2(),intersection=new THREE.Vector3();
const world=v=>(v-12)*C.cellSize;
const combatOverlay=new CombatOverlay($('combat-overlay'));
const enemyFx=new EnemyEffects(scene);
const combatFx=new CombatEffects(scene),muzzlePoint=new THREE.Vector3();let visualTime=0;
function mat(c){if(!mats.has(c))mats.set(c,new THREE.MeshStandardMaterial({color:c,roughness:.88}));return mats.get(c);}
function mesh(parent,geo,c,x=0,y=0,z=0,shadow=true){const m=new THREE.Mesh(geo,typeof c==='number'?mat(c):c);m.position.set(x,y,z);m.castShadow=shadow;m.receiveShadow=true;parent.add(m);return m;}
function box(parent,w,h,d,c,x=0,y=h/2,z=0){return mesh(parent,new THREE.BoxGeometry(w,h,d),c,x,y,z);}
function cyl(parent,r1,r2,h,c,x=0,y=h/2,z=0,segments=8){return mesh(parent,new THREE.CylinderGeometry(r1,r2,h,segments),c,x,y,z);}
function cone(parent,r,h,c,x=0,y=h/2,z=0,segments=4){const m=mesh(parent,new THREE.ConeGeometry(r,h,segments),c,x,y,z);if(segments===4)m.rotation.y=Math.PI/4;return m;}
function flag(parent,x,y,z,c=0xd8ae52){cyl(parent,.025,.025,1.65,0x72654a,x,y,z,5);const f=box(parent,.65,.38,.025,c,x+.3,y+.45,z);f.userData.banner=true;flags.push(f);}
function battlements(parent,x,y,z,size=1){for(const [dx,dz]of [[-.4,-.4],[.4,-.4],[-.4,.4],[.4,.4]])box(parent,.25*size,.32*size,.25*size,0xd9d2b3,x+dx*size,y,z+dz*size);}
function roof(parent,x,y,z,w=1.5,h=.8,c=0x60785c){return cone(parent,w*.74,h,c,x,y,z,4);}
function windowAt(parent,x,y,z){box(parent,.16,.33,.035,0x4b5747,x,y,z);}
function tree(x,z,scale=1,type=0){const g=new THREE.Group();g.position.set(x,0,z);g.scale.setScalar(scale);cyl(g,.12,.18,1.2,0x72624a,0,.6,0,5);if(type%3===0){cone(g,.93,1.7,0x486f4a,0,1.7,0,7);cone(g,.7,1.35,0x628353,0,2.5,0,7);}else{mesh(g,new THREE.IcosahedronGeometry(1.1,0),type%2?0x6c8b4f:0x7e9b58,0,1.9,0);mesh(g,new THREE.IcosahedronGeometry(.75,0),0x88a45a,.45,2.35,.12);}scene.add(g);}
function makeWorld(){
  const shape=new THREE.Shape();const pts=[[-20,-17],[-18,-19],[-12,-20],[-5,-19],[2,-20],[11,-19],[18,-17],[20,-12],[19,-5],[20,3],[19,12],[16,18],[8,19],[1,20],[-8,19],[-16,18],[-20,13],[-19,4],[-20,-5]];pts.forEach(([x,z],i)=>i?shape.lineTo(x,z):shape.moveTo(x,z));shape.closePath();
  const g=new THREE.ExtrudeGeometry(shape,{depth:2.6,bevelEnabled:true,bevelThickness:.7,bevelSize:.65,bevelSegments:1,steps:1});g.rotateX(-Math.PI/2);g.translate(0,-2.7,0);const island=mesh(scene,g,[mat(0x91ac6b),mat(0x8d9170)]);island.receiveShadow=true;
  box(scene,36,.12,36,groundMat,0,-.03,0);
  const random=(seed)=>{let a=Math.sin(seed*127.1+311.7)*43758.5453;return a-Math.floor(a);};
  for(let i=0;i<110;i++){const x=(random(i+1)-.5)*38,z=(random(i+201)-.5)*38;if(Math.abs(x)<14.2&&Math.abs(z)<14.2)continue;tree(x,z,.7+random(i+500)*.7,i);}
  for(let i=0;i<32;i++){const x=(random(i+800)-.5)*38,z=(random(i+900)-.5)*38;if(Math.abs(x)<14&&Math.abs(z)<14)continue;mesh(scene,new THREE.DodecahedronGeometry(.3+random(i+1000)*.4,0),0xa3ac8b,x,.18,z);}
  // Meadow patches and the old path into the kingdom.
  for(let i=0;i<95;i++){const x=(random(i+1200)-.5)*34,z=(random(i+1400)-.5)*34;const patch=mesh(scene,new THREE.CircleGeometry(.25+random(i+1700)*.65,5),mat(i%2?0x9bb775:0x88a566),x,.045,z,false);patch.rotation.x=-Math.PI/2;}
  for(let z=-17;z<17;z+=.7){const road=box(scene,1.8,.03,.75,0xbab68b,.1+Math.sin(z*.4)*.12,.055,z);road.castShadow=false;}
  // Distant low-poly landforms give the diorama a horizon.
  for(let i=0;i<9;i++){const m=cone(scene,9+(i%3)*2,9+(i%4)*3,i%2?0xb3c5a6:0xbccbad,-57+i*15,-10,-50-(i%2)*9,5);m.castShadow=false;}
}
makeWorld();
const gridGeo=new THREE.BufferGeometry(),gridVertices=[];
for(let i=0;i<=C.size;i++){const v=(i-12.5)*C.cellSize;gridVertices.push(v,.08,-18.125,v,.08,18.125,-18.125,.08,v,18.125,.08,v);}gridGeo.setAttribute('position',new THREE.Float32BufferAttribute(gridVertices,3));const grid=new THREE.LineSegments(gridGeo,new THREE.LineBasicMaterial({color:0xf1efc9,transparent:true,opacity:.15,depthWrite:false}));scene.add(grid);grid.visible=false;
const territory=new THREE.LineLoop(new THREE.BufferGeometry(),new THREE.LineDashedMaterial({color:0xd8e6ab,dashSize:.35,gapSize:.25,transparent:true,opacity:.8}));scene.add(territory);let lastTerritory=-1;
const entranceZone=new THREE.Group();scene.add(entranceZone);entranceZone.visible=false;
const entranceMaterial=new THREE.MeshBasicMaterial({color:0xc54e3e,transparent:true,opacity:.25,depthWrite:false});
const border=C.entranceBorder,inner=C.size-border*2;
for(const [x,z,w,h] of [[(C.size-1)/2,(border-1)/2,C.size,border],[(C.size-1)/2,C.size-(border+1)/2,C.size,border],[(border-1)/2,(C.size-1)/2,border,inner],[C.size-(border+1)/2,(C.size-1)/2,border,inner]]){
  // The island's beveled cap reaches y=.6; keep the guide above that surface.
  const strip=new THREE.Mesh(new THREE.PlaneGeometry(w*C.cellSize,h*C.cellSize),entranceMaterial);strip.rotation.x=-Math.PI/2;strip.position.set(world(x),.63,world(z));entranceZone.add(strip);
}
function updateTerritory(){const r=(sim.territory+.5)*C.cellSize;territory.geometry.dispose();territory.geometry=new THREE.BufferGeometry().setFromPoints([new THREE.Vector3(-r,.09,-r),new THREE.Vector3(r,.09,-r),new THREE.Vector3(r,.09,r),new THREE.Vector3(-r,.09,r)]);territory.computeLineDistances();lastTerritory=sim.territory;}
updateTerritory();
function buildingModel(b){
  const d=C.buildings[b.type],g=new THREE.Group(),s=d.size*C.cellSize;
  const p=sim.center(b);g.position.set(world(p.x),0,world(p.z));g.rotation.y=b.rotation*Math.PI/2;
  if(b.hp<=0){g.add(createRuin(b));return g;}
  box(g,s*.88,.16,s*.88,0xa6aa85,0,.08,0);
  if(b.type==='keep'){
    box(g,3.1,1.5,2.8,0xd5cba7,0,.85,0);box(g,2.2,1.4,2,0xe1d5b4,0,2.1,0);roof(g,0,3.15,0,2.7,1.1,0x516f5c);
    box(g,.72,1.1,.1,0x5d5c47,0,.69,1.44);box(g,.52,.77,.14,0x393f31,0,.55,1.5);
    for(const [x,z]of [[-1.55,-1.35],[1.55,-1.35],[-1.55,1.35],[1.55,1.35]]){cyl(g,.58,.65,2.2,0xded2ad,x,1.2,z,8);cyl(g,.65,.6,.2,0xc7c4a4,x,2.3,z,8);cone(g,.86,1.25,0x486f58,x,2.99,z,8);}
    windowAt(g,-.7,2.2,1.02);windowAt(g,.7,2.2,1.02);flag(g,.8,4,0,0xc4a04a);
    box(g,.32,.8,.07,0x476d54,-.8,1.2,1.46);box(g,.32,.8,.07,0x476d54,.8,1.2,1.46);
    // Doorstep and garden beds.
    box(g,1,.12,.4,0xc6c4a0,0,.08,1.72);for(const x of [-1.15,1.15]){box(g,.5,.25,.5,0x788b4c,x,.2,1.9);}
  }else if(b.type==='archer'){
    box(g,.94,1.5,.94,0xd0c6a5,0,.83,0);box(g,1.22,.18,1.22,0xa59670,0,1.62,0);battlements(g,0,1.88,0,1.15);box(g,.7,.75,.7,0xb18c58,0,1.99,0);roof(g,0,2.7,0,1.1,.65,0x6e7d50);windowAt(g,0,1.2,.48);flag(g,.5,3.2,.2);
  }else if(b.type==='cannon'){
    cyl(g,.64,.68,.7,0xaaa68a,0,.5,0,8);battlements(g,0,1,0,1.25);const turret=new THREE.Group();g.add(turret);box(turret,.6,.35,.8,0x70674e,0,1.05,0);const barrel=cyl(turret,.19,.25,1.15,0x45544c,0,1.25,-.25,8);barrel.rotation.x=-Math.PI/2+.25;const muzzle=new THREE.Object3D();muzzle.position.set(0,.58,0);barrel.add(muzzle);g.userData.cannon={turret,barrel,muzzle,firedAt:-Infinity};cyl(g,.31,.31,.15,0x665d44,-.4,.95,0).rotation.z=Math.PI/2;cyl(g,.31,.31,.15,0x665d44,.4,.95,0).rotation.z=Math.PI/2;
  }else if(b.type==='frost'){
    cyl(g,.55,.67,.55,0xb3c4b3,0,.35,0,6);cyl(g,.34,.45,1.1,0x809f9c,0,1.12,0,6);cyl(g,.55,.36,.16,0xbad6c7,0,1.7,0,6);const crystal=mesh(g,new THREE.OctahedronGeometry(.58,0),new THREE.MeshStandardMaterial({color:0xa2eeea,emissive:0x4da8a6,emissiveIntensity:.5,roughness:.3}),0,2.17,0);crystal.scale.y=1.45;for(let i=0;i<3;i++){const a=i*2.094;const m=cone(g,.16,.5,0x8fd2ce,Math.cos(a)*.45,1.8,Math.sin(a)*.45,4);m.rotation.z=.4;}
  }else if(b.type==='wall'){
    box(g,1.26,1.05,1.26,0xbcb89b,0,.6,0);box(g,1.39,.17,1.39,0xd0c6a5,0,1.19,0);battlements(g,0,1.47,0,1.28);
    for(const [dx,dz]of [[1,0],[-1,0],[0,1],[0,-1]]){const other=sim.byId(sim.occupancy[(b.z+dz)*C.size+b.x+dx]);if(other?.type==='wall'&&other.hp>0)box(g,dx?.45:1,.85,dz?.45:1,0xbcb89b,dx*.65,.65,dz*.65);}
  }else if(b.type==='mine'){
    for(let i=0;i<5;i++){const rock=mesh(g,new THREE.DodecahedronGeometry(.75,0),0x8e998b,(i%3-1)*.6,.6,Math.floor(i/3)*.6-.4);rock.scale.y=1.3;}
    box(g,.85,.8,.18,0x4b5845,0,.55,1.05);box(g,.12,1.15,.25,0xa07e4b,-.55,.62,.96);box(g,.12,1.15,.25,0xa07e4b,.55,.62,.96);box(g,1.3,.14,.25,0xac8952,0,1.2,.96);
    for(let i=0;i<6;i++)box(g,.23,.2,.25,0xd5b255,.75+(i%2)*.2,.25+Math.floor(i/2)*.15,.7);
    box(g,.1,.08,1,0x7d7760,-.25,.14,1.25);box(g,.1,.08,1,0x7d7760,.25,.14,1.25);
  }else if(b.type==='lumber'){
    box(g,1.55,.8,1.3,0xad8a59,-.2,.57,-.3);roof(g,-.2,1.42,-.3,1.95,.7,0x746b47);for(let i=0;i<5;i++){const log=cyl(g,.19,.19,1.3,0xb69661,.75,.3+(i>2?.32:0),(i%3)*.35-.2,7);log.rotation.x=Math.PI/2;}
    box(g,.5,.65,.4,0x6b6146,-.2,.5,.6);box(g,.06,.6,.1,0x665b42,-.15,.9,.75);const axe=box(g,.4,.23,.08,0xa2ada0,0,.99,.75);axe.rotation.z=-.3;
  }else if(b.type==='quarry'){
    for(let i=0;i<6;i++){const rock=box(g,.62,.45+(i%3)*.2,.58,i%2?0xabb4a5:0x929f94,(i%3-1)*.65,.35,Math.floor(i/3)*.7-.3);rock.rotation.y=(i%3)*.2;}
    for(const x of [-.7,.7])box(g,.12,1.8,.12,0x9d8054,x,.95,.9);box(g,1.7,.15,.2,0x9d8054,0,1.82,.9);cyl(g,.025,.025,1,0x5b6558,0,1.2,.9,4);box(g,.4,.3,.35,0x7c8374,0,.65,.9);
  }else if(b.type==='barracks'){
    box(g,1.75,1.1,1.5,0xcbbd98,0,.7,0);roof(g,0,1.85,0,2.15,.85,0x9a6549);box(g,.5,.8,.05,0x5c6048,0,.6,.78);box(g,.12,1.4,.12,0x8c7b4e,1,.8,.5);flag(g,1,2.2,.5,0x4c7658);for(const x of [-.62,.62]){windowAt(g,x,.9,.77);box(g,.2,.6,.08,0x47694f,x,1.12,.8);}
  }
  if(isFusionTower(b.type)&&rankOf(b)>1){
    const accent=branchOf(b)?.color??0xe2b85a;
    cyl(g,.77,.77,.12,accent,0,.28,0,8);
    for(let i=0;i<rankOf(b);i++)mesh(g,new THREE.OctahedronGeometry(.14,0),accent,(i-(rankOf(b)-1)/2)*.33,3.3,0);
    if(b.specialization){const crest=mesh(g,new THREE.TorusGeometry(.32,.045,4,8),accent,0,3.3,0);crest.rotation.y=Math.PI/4;}
  }
  if(b.level>1){
    const accent=upgradeStyle(b.level).color,y=b.type==='keep'?3.1:b.type==='wall'?1.1:1.55;
    g.traverse(o=>{if(o.userData.banner)o.material=mat(accent);});
    // Raised trim stays above the island cap; marks give a non-color level cue.
    box(g,s*.87,.13,s*.87,accent,0,.83,0);
    box(g,.9,.35,.08,0x364637,0,y,s*.46);
    for(let i=0;i<b.level;i++)box(g,.09,.22,.09,accent,(i-(b.level-1)/2)*.15,y,s*.49);
    if(isFusionTower(b.type)&&b.type!=='archer')flag(g,.52,2.65,.2,accent);
  }
  return g;
}
function syncBuildings(){
  for(const b of sim.buildings){let v=buildingViews.get(b.id);const signature=`${b.type}:${b.x}:${b.z}:${b.rotation}:${b.level}:${b.hp<=0}:${sim.version}`;
    if(v?.userData.signature===signature)continue;if(v){scene.remove(v);v.traverse(o=>{if(o.geometry&&!o.isSprite)o.geometry.dispose();});}v=buildingModel(b);v.userData.signature=signature;v.userData.buildingId=b.id;scene.add(v);buildingViews.set(b.id,v);
  }
  for(const [id,v]of buildingViews)if(!sim.byId(id)){scene.remove(v);v.traverse(o=>{if(o.geometry&&!o.isSprite)o.geometry.dispose();});buildingViews.delete(id);}
  for(let i=flags.length-1;i>=0;i--)if(!flags[i].parent?.parent)flags.splice(i,1);
  renderedVersion=sim.version;if(lastTerritory!==sim.territory)updateTerritory();
}
const rangeRing=mesh(scene,new THREE.RingGeometry(.98,1,96),new THREE.MeshBasicMaterial({color:0xe9efc1,transparent:true,opacity:.5,side:THREE.DoubleSide,depthWrite:false}),0,.13,0,false);rangeRing.rotation.x=-Math.PI/2;rangeRing.visible=false;
const fusionRings=new THREE.InstancedMesh(new THREE.RingGeometry(.75,.93,24).rotateX(-Math.PI/2),new THREE.MeshBasicMaterial({color:0xffd064,side:THREE.DoubleSide,depthTest:false,transparent:true,opacity:.9}),625);
fusionRings.count=0;fusionRings.frustumCulled=false;fusionRings.renderOrder=5;scene.add(fusionRings);
function highlightFusion(id){const candidates=sim.fusionCandidates(id);fusionRings.count=candidates.length;for(let i=0;i<candidates.length;i++){const p=sim.center(candidates[i]);temp.position.set(world(p.x),.2,world(p.z));temp.rotation.set(0,0,0);temp.scale.setScalar(1);temp.updateMatrix();fusionRings.setMatrixAt(i,temp.matrix);}fusionRings.instanceMatrix.needsUpdate=true;}
const marker=mesh(scene,new THREE.PlaneGeometry(C.cellSize*.95,C.cellSize*.95),new THREE.MeshBasicMaterial({color:0xe7edb5,transparent:true,opacity:.3,side:THREE.DoubleSide,depthWrite:false}),0,.12,0,false);marker.rotation.x=-Math.PI/2;marker.visible=false;
const ghost=new THREE.Group();scene.add(ghost);ghost.visible=false;const ghostBox=mesh(ghost,new THREE.BoxGeometry(1,1,1),new THREE.MeshBasicMaterial({color:0xceeda3,transparent:true,opacity:.35,depthWrite:false}),0,.65,0,false);const ghostEdges=new THREE.LineSegments(new THREE.EdgesGeometry(new THREE.BoxGeometry(1,1,1)),new THREE.LineBasicMaterial({color:0xeff7ca}));ghostEdges.position.y=.65;ghost.add(ghostEdges);
const rallyFlag=new THREE.Group();cyl(rallyFlag,.025,.025,1.45,0x8d794a,0,.72,0,5);box(rallyFlag,.5,.3,.03,0xe4bb5c,.23,1.2,0);scene.add(rallyFlag);
const infantryView=new InfantryView(scene),heroView=new HeroView(scene);
const heroRange=mesh(scene,new THREE.RingGeometry(.985,1,64).rotateX(-Math.PI/2),new THREE.MeshBasicMaterial({color:0xa4e8d7,transparent:true,opacity:.5,depthWrite:false}),0,.72,0,false);heroRange.visible=false;
const capacity=C.capacity;
const unitBody=new THREE.InstancedMesh(new THREE.ConeGeometry(.29,.65,5),mat(0x69763b),capacity),unitHead=new THREE.InstancedMesh(new THREE.IcosahedronGeometry(.25,0),mat(0x9ca558),capacity),unitHat=new THREE.InstancedMesh(new THREE.ConeGeometry(.26,.3,5),mat(0xffffff),capacity),unitWeapon=new THREE.InstancedMesh(new THREE.BoxGeometry(.055,.76,.055),mat(0x74664f),capacity);
const enemyEquipment=new EnemyEquipment(scene),enemyRoleView=new EnemyRoleView(scene);
const siegeHammer=new THREE.InstancedMesh(new THREE.BoxGeometry(.5,.28,.3),mat(0x48565c),capacity);
const damageSmoke=new THREE.InstancedMesh(new THREE.IcosahedronGeometry(1,0),new THREE.MeshBasicMaterial({color:0x5a5b51,transparent:true,opacity:.35,depthWrite:false}),1250);
damageSmoke.count=0;damageSmoke.frustumCulled=false;damageSmoke.instanceMatrix.setUsage(THREE.DynamicDrawUsage);scene.add(damageSmoke);
for(const m of [unitBody,unitHead,unitHat,unitWeapon,siegeHammer]){m.instanceMatrix.setUsage(THREE.DynamicDrawUsage);m.frustumCulled=false;m.castShadow=m===unitBody;scene.add(m);}
function renderUnits(t,dt){const u=sim.units,equipmentColor=ENEMY_TIERS[enemyTier(sim.wave)].armor;enemyEquipment.begin(sim.wave);enemyRoleView.update(sim);let count=0,hammerCount=0;for(let i=0;i<capacity;i++)if(u.active[i]&&!u.role[i]){
    const scale=u.boss[i]?2.25:u.siege[i]?1.55:1,phase=u.phase[i]+sim.time*9,bob=u.attacking[i]?0:Math.sin(phase)*.035,age=sim.time-u.lastAttack[i],strike=u.cast[i]>0?-.55:u.attacking[i]&&age>=0&&age<.38?Math.sin(Math.PI*(1-age/.38)):0,facing=u.facing[i],sin=Math.sin(facing),cos=Math.cos(facing),px=world(u.x[i])+sin*strike*.13,pz=world(u.z[i])+cos*strike*.13;
    temp.position.set(px,(.45+bob)*scale,pz);const hit=combatFx.enabled?hitStrength(sim.time,u.lastHit[i]):0;temp.rotation.set(strike*.25+hit*.16,facing,(u.attacking[i]?0:Math.sin(phase)*.04)+hit*.12);temp.scale.set(scale*(u.siege[i]?1.25:1),scale,scale);temp.updateMatrix();unitBody.setMatrixAt(count,temp.matrix);
    temp.scale.setScalar(scale);
    temp.position.y=(.91+bob)*scale;temp.updateMatrix();unitHead.setMatrixAt(count,temp.matrix);temp.position.y=(1.14+bob)*scale;temp.updateMatrix();unitHat.setMatrixAt(count,temp.matrix);
    temp.position.set(px+(cos*.3+sin*strike*.35)*scale,(.73+bob-strike*.12)*scale,pz+(-sin*.3+cos*strike*.35)*scale);temp.rotation.set(-strike*1.1,facing,-.2);temp.updateMatrix();unitWeapon.setMatrixAt(count,temp.matrix);
    if(u.siege[i]||u.ranged[i]){if(u.ranged[i])temp.scale.set(.55*scale,.7*scale,1.8*scale);temp.translateY(.36*scale);temp.updateMatrix();siegeHammer.setMatrixAt(hammerCount++,temp.matrix);}
    color.setHex(hit>0?0xffe6ae:u.boss[i]?C.bossPatterns[u.bossKind[i]||1].color:u.slow[i]>0?0x81c7c5:u.siege[i]?0x994c32:u.ranged[i]?0x466796:u.retaliateTarget[i]?0xc07a39:0x6f7d42);unitBody.setColorAt(count,color);color.setHex(equipmentColor);unitHat.setColorAt(count,color);enemyEquipment.add(px,pz,scale,facing,bob);count++;
  }for(const m of [unitBody,unitHead,unitHat,unitWeapon]){m.count=count;m.instanceMatrix.needsUpdate=true;}if(unitBody.instanceColor)unitBody.instanceColor.needsUpdate=true;
  siegeHammer.count=hammerCount;siegeHammer.instanceMatrix.needsUpdate=true;if(unitHat.instanceColor)unitHat.instanceColor.needsUpdate=true;
  enemyEquipment.end();
  infantryView.update(sim,camera);heroView.update(sim,camera,dt);heroView.feet.material.opacity=heroPanelOpen?.95:.4;heroRange.visible=mode?.type==='hero-w'||mode?.type==='hero-e';if(heroRange.visible){heroRange.position.set(world(sim.hero.x),.72,world(sim.hero.z));heroRange.scale.setScalar(sim.hero.config[mode.type.slice(5)].range*C.cellSize);}
  rallyFlag.position.set(world(sim.rally.x),0,world(sim.rally.z));
}
// Bounded shared smoke instances; damage does not rebuild building geometry.
function renderBuildingDamage(){let count=0;for(const b of sim.buildings){const view=buildingViews.get(b.id);if(!view)continue;
  const age=sim.time-(b.lastHit??-1e6),shake=b.hp>0&&age>=0&&age<.3?Math.sin(age*65)*(1-age/.3)*.075:0;
  const size=C.buildings[b.type].size;view.position.x=world(b.x+(size-1)/2)+shake;view.position.z=world(b.z+(size-1)/2)-shake*.5;
  if(b.hp<=0||b.hp>=b.maxHp*.5)continue;
  for(let j=0;j<2&&count<1250;j++){const p=(sim.time*.5+b.id*.37+j*.5)%1;temp.position.set(view.position.x+Math.sin(b.id+p*3)*.2, (b.type==='keep'?3.7:b.type==='wall'?1.6:2.5)+p*1.4,view.position.z);temp.rotation.set(p,p,0);temp.scale.setScalar(.12+Math.sin(p*Math.PI)*.28);temp.updateMatrix();damageSmoke.setMatrixAt(count++,temp.matrix);}
}damageSmoke.count=count;damageSmoke.instanceMatrix.needsUpdate=true;}
function updateCannons(){for(const view of buildingViews.values()){const c=view.userData.cannon;if(c)c.barrel.position.z=-.25+recoilDistance(visualTime-c.firedAt);}}
function spawnEffect(e){
  if(e.type==='shot'&&e.kind==='archer'){combatFx.arrow(world(e.from.x),2.3,world(e.from.z),world(e.x),world(e.z));return;}
  if(e.type==='shot'&&e.kind==='cannon'){
    const view=buildingViews.get(e.buildingId),c=view?.userData.cannon;
    if(c){c.turret.rotation.y=Math.atan2(world(e.x)-view.position.x,world(e.z)-view.position.z)-Math.PI-view.rotation.y;c.firedAt=visualTime;c.barrel.position.z=-.25;view.updateMatrixWorld(true);c.muzzle.getWorldPosition(muzzlePoint);}
    else muzzlePoint.set(world(e.from.x),1.4,world(e.from.z));
    combatFx.cannon(muzzlePoint.x,muzzlePoint.y,muzzlePoint.z,world(e.x),world(e.z),(e.splash??C.buildings.cannon.splash)*C.cellSize);sfx('cannon');return;
  }
  if(e.type==='stoneImpact'){if(combatFx.enabled)combatFx.impact(world(e.x),world(e.z),.6);return;}
  if(e.type==='slam'){if(combatFx.enabled)combatFx.impact(world(e.x),world(e.z),(e.radius??C.bossSlam.radius)*C.cellSize);sfx('meteor');return;}
  if(e.type==='death'){combatFx.death(world(e.x),world(e.z),e.boss);return;}
  if(effects.length>100)return;let obj,life=.45;
  if(e.type==='shot'){
    const c=e.kind==='frost'?0xb3f2e7:e.kind==='cannon'?0x6f6b49:0xf4d68f;
    const points=[new THREE.Vector3(world(e.from.x),e.kind==='barracks'?.5:2.3,world(e.from.z)),new THREE.Vector3(world(e.x),.65,world(e.z))];obj=new THREE.Line(new THREE.BufferGeometry().setFromPoints(points),new THREE.LineBasicMaterial({color:c,transparent:true,opacity:.9}));life=e.kind==='cannon'?.28:.2;
    if(e.kind==='cannon'||e.kind==='frost')spawnEffect({type:'burst',x:e.x,z:e.z,color:c});
  }else if(e.type==='meteor'){
    obj=new THREE.Group();const core=mesh(obj,new THREE.IcosahedronGeometry(.5,0),new THREE.MeshBasicMaterial({color:0xffb248}),0,6,0,false);const trail=cone(obj,.4,2.5,new THREE.MeshBasicMaterial({color:0xf2cb69,transparent:true,opacity:.6}),0,7.4,0,6);obj.position.set(world(e.x),0,world(e.z));obj.userData.core=core;obj.userData.trail=trail;life=1.1;sfx('meteor');
  }else if(e.type==='repair'||e.type==='upgrade'){
    obj=mesh(new THREE.Group(),new THREE.RingGeometry(.95,1,64),new THREE.MeshBasicMaterial({color:e.color??0xc5efb3,transparent:true,opacity:.8,side:THREE.DoubleSide,depthWrite:false}),0,.2,0,false);obj.rotation.x=-Math.PI/2;obj.position.set(world(e.x),e.type==='upgrade'?.68:.15,world(e.z));life=1.2;sfx('repair');
  }else if(e.type==='burst'){
    obj=mesh(new THREE.Group(),new THREE.RingGeometry(.5,.8,24),new THREE.MeshBasicMaterial({color:e.color||0xe4d48e,transparent:true,opacity:.75,side:THREE.DoubleSide,depthWrite:false}),0,0,0,false);obj.rotation.x=-Math.PI/2;obj.position.set(world(e.x),.2,world(e.z));life=.6;
  }else{
    obj=mesh(new THREE.Group(),new THREE.IcosahedronGeometry(e.boss?.7:.23,0),new THREE.MeshBasicMaterial({color:e.type==='ruin'?0xc6ba94:0xb2c385,transparent:true,opacity:.7}),0,0,0,false);obj.position.set(world(e.x),.5,world(e.z));life=.4;
  }scene.add(obj);effects.push({obj,life,total:life,type:e.type});
}
function updateEffects(dt){for(let i=effects.length-1;i>=0;i--){const e=effects[i];e.life-=dt;const t=1-e.life/e.total;if(e.type==='meteor'){e.obj.userData.core.position.y=6*(1-Math.min(1,t*2));e.obj.userData.trail.position.y=7.4*(1-Math.min(1,t*2));if(t>.48&&!e.exploded){e.exploded=true;spawnEffect({type:'burst',x:e.obj.position.x/C.cellSize+12,z:e.obj.position.z/C.cellSize+12,color:0xffcb78});}e.obj.scale.setScalar(t>.5?Math.max(0,1-(t-.5)*2):1);}else if(e.type==='repair'||e.type==='burst'){e.obj.scale.setScalar(1+t*(e.type==='repair'?12:3));e.obj.material.opacity=(1-t)*.8;}else if(e.obj.material){e.obj.material.opacity=(1-t)*.7;}if(e.life<=0){scene.remove(e.obj);e.obj.traverse(o=>{o.geometry?.dispose();if(o.material&&!Array.isArray(o.material)&&!Array.from(mats.values()).includes(o.material))o.material.dispose();});effects.splice(i,1);}}}
function resize(){const w=$('game').clientWidth,h=$('game').clientHeight,aspect=w/Math.max(1,h);renderer.setSize(w,h,false);combatOverlay.resize(w,h,devicePixelRatio);frustum=aspect<.8?25:aspect>1.6?23:25;camera.left=-frustum*aspect;camera.right=frustum*aspect;camera.top=frustum;camera.bottom=-frustum;camera.zoom=zoom;camera.updateProjectionMatrix();positionCamera();}
function positionCamera(){camera.position.copy(cameraFocus).add(new THREE.Vector3(30,37,34));camera.lookAt(cameraFocus);camera.updateMatrixWorld();}
resize();window.addEventListener('resize',resize);window.visualViewport?.addEventListener('resize',resize);
function groundAt(clientX,clientY){const r=canvas.getBoundingClientRect();pointer.set((clientX-r.left)/r.width*2-1,-(clientY-r.top)/r.height*2+1);raycaster.setFromCamera(pointer,camera);if(!raycaster.ray.intersectPlane(plane,intersection))return null;return {x:intersection.x/C.cellSize+12,z:intersection.z/C.cellSize+12};}
function toast(message){$('toast').textContent=message;$('toast').classList.add('show');clearTimeout(toastTimer);toastTimer=setTimeout(()=>$('toast').classList.remove('show'),3000);}
function updateSoundButton(){const label=soundEnabled?'소리 끄기':'소리 켜기';$('sound').querySelector('span').hidden=soundEnabled;$('sound').setAttribute('aria-label',label);$('sound').setAttribute('aria-pressed',String(soundEnabled));$('sound').title=`${label} · 배경음과 효과음`;}
async function syncAudio(){
  const request=++audioRequest;
  try{
    if(!soundEnabled||document.hidden||pageHidden){music?.stop();cannonAudio?.stop();if(audioCtx)await audioCtx.suspend();return;}
    if(!audioCtx){
      audioCtx=new (window.AudioContext||window.webkitAudioContext)();music=new BackgroundMusic(audioCtx);music.setVolume(Number($('music-volume').value)/100);
      audioCtx.addEventListener('statechange',()=>{if(audioCtx.state==='running'&&soundEnabled&&!document.hidden&&!pageHidden)music.start();else music.stop();});
    }
    await audioCtx.resume();
    if(request===audioRequest&&soundEnabled&&!document.hidden&&!pageHidden)music.start();
  }catch{if(request===audioRequest){soundEnabled=false;music?.stop();cannonAudio?.stop();updateSoundButton();toast('소리를 재생하지 못했어요. 소리 버튼을 다시 눌러 주세요.');}}
}
function sfx(type){if(!soundEnabled||document.hidden||pageHidden||audioCtx?.state!=='running')return;try{if(type==='cannon'){cannonAudio??=new CannonAudio(audioCtx);cannonAudio.play();return;}const o=audioCtx.createOscillator(),g=audioCtx.createGain();o.connect(g);g.connect(audioCtx.destination);const t=audioCtx.currentTime;o.type=type==='meteor'?'sawtooth':'sine';o.frequency.setValueAtTime(type==='build'?440:type==='repair'?660:type==='win'?523:120,t);o.frequency.exponentialRampToValueAtTime(type==='meteor'?40:type==='win'?1046:240,t+.16);g.gain.setValueAtTime(.035,t);g.gain.exponentialRampToValueAtTime(.001,t+.25);o.onended=()=>{o.disconnect();g.disconnect();};o.start();o.stop(t+.3);}catch{}}
function setMode(next){closeCompactPanels();$('game').classList.remove('selection-open');mode=next;pendingPlacement=null;demolishConfirm=0;$('confirm-placement').hidden=true;rotation=0;selectedId=0;lastSelectedSignature='';$('selected').hidden=true;grid.visible=!!next;ghost.visible=false;rangeRing.visible=false;marker.visible=false;$('mode-banner').hidden=!next;
  entranceZone.visible=next?.type==='build'||next?.type==='move';
  fusionRings.count=0;if(next?.type==='fusion')highlightFusion(next.id);
  if(next){$('mode-text').textContent=next.type==='fusion'?'남길 위치 선택 완료 · 금빛 원의 재료 타워를 탭하세요':next.type==='build'?`${C.buildings[next.building].name} · 지을 곳을 탭하세요`:next.type==='move'?'이동할 빈 땅을 탭하세요':next.type==='meteor'?'메테오를 떨어뜨릴 곳을 탭하세요':'보병 집결지를 탭하세요';$('rotate').hidden=!['build','move'].includes(next.type);}
  for(const el of document.querySelectorAll('.build-item'))el.classList.toggle('active',next?.type==='build'&&next.building===el.dataset.type);
  if(next?.type==='hero-move')$('mode-text').textContent='영웅이 이동할 빈 땅을 선택하세요';
  if(next?.type==='hero-w')$('mode-text').textContent='W · 사거리 안의 적을 선택하세요';
  if(next?.type==='hero-e')$('mode-text').textContent=sim.hero.skillTarget('e')==='enemy'?'E · 밀쳐낼 적을 선택하세요':'E · 불꽃 장판을 펼칠 지점을 선택하세요';
  if(entranceZone.visible)$('mode-text').textContent+=' · 붉은 진입로는 건설 불가';
}
function selectBuilding(b){if(heroPanelOpen)setHeroPanel(false);setMode(null);selectedId=b?.id||0;lastSelectedSignature='';updateSelected();}
function openFusion(id,materialId){
  const b=sim.byId(id),m=sim.byId(materialId);if(!b||!m)return;
  fusionChoice={id,materialId,specialization:null};
  $('fusion-title').textContent=`${C.buildings[b.type].name} · ${rankOf(b)+1}등급 합성`;
  $('fusion-summary').textContent=`남길 자리 (${b.x}, ${b.z}) · 재료 자리 (${m.x}, ${m.z})`;
  const final=rankOf(b)+1===C.fusion.maxRank;$('fusion-branches').hidden=!final;
  $('fusion-options').innerHTML=final?Object.entries(C.fusion.branches[b.type]).map(([key,d])=>`<label class="fusion-option"><input type="radio" name="fusion-branch" value="${key}"><span><b>${d.name}</b><small>${d.desc}</small></span></label>`).join(''):'';
  renderFusionPreview();$('fusion-dialog').showModal();
}
function renderFusionPreview(){
  if(!fusionChoice)return;const {id,materialId,specialization}=fusionChoice,p=sim.fusionPreview(id,materialId,specialization);
  $('confirm-fusion').disabled=!!p.error;
  if(p.error){$('fusion-preview').textContent=p.error;return;}
  const a=towerStats(sim.byId(id)),b=towerStats(sim.byId(materialId)),r=p.result,refund=Object.entries(p.refund).filter(([,v])=>v).map(([k,v])=>`${C.resources[k]} ${v}`).join(' · ');
  $('fusion-preview').innerHTML=`<dl><div><dt>합성 후 강화 레벨</dt><dd>Lv.${r.level}</dd></div><div><dt>초당 피해 · 두 타워 합계 / 합성 후</dt><dd>${(a.damage/a.interval+b.damage/b.interval).toFixed(1)} / ${(p.stats.damage/p.stats.interval).toFixed(1)}</dd></div><div><dt>합성 후 사거리</dt><dd>${p.stats.range.toFixed(1)}</dd></div><div><dt>합성 후 체력</dt><dd>${r.hp.toLocaleString()} / ${r.maxHp.toLocaleString()}</dd></div><div><dt>반환 자원</dt><dd>${refund||'없음'}</dd></div></dl><p class="fusion-note">초당 피해는 단일 적 기준입니다. 광역·관통의 추가 명중은 제외합니다. 두 곳의 방어 범위는 한 곳으로 줄어듭니다.</p>`;
}
$('fusion-options').onchange=e=>{if(fusionChoice&&e.target.name==='fusion-branch'){fusionChoice.specialization=e.target.value;renderFusionPreview();}};
$('close-fusion').onclick=$('cancel-fusion').onclick=()=>$('fusion-dialog').close();
$('fusion-dialog').addEventListener('close',()=>{const id=fusionChoice?.id;fusionChoice=null;if(sim.state==='preparation')selectBuilding(sim.byId(id));else setMode(null);});
$('confirm-fusion').onclick=()=>{if(!fusionChoice)return;const {id,materialId,specialization}=fusionChoice,r=sim.fuse(id,materialId,specialization);if(r.error){toast(r.error);renderFusionPreview();return;}$('fusion-dialog').close();selectBuilding(r.building);saveGame();sfx('win');spawnEffect({type:'repair',...sim.center(r.building)});toast(`${rankOf(r.building)}등급 ${branchOf(r.building)?.name||'타워'} 합성 완료`);};
function costLabel(cost){return Object.entries(cost).filter(([,v])=>v>0).map(([r,v])=>C.resources[r]+' '+v.toLocaleString()).join(' · ')||'무료';}
function updateRecoveryEntry(){const count=sim.buildings.filter(b=>b.hp<=0&&b.type!=='keep').length,button=$('recovery-open');button.hidden=!count;button.textContent='폐허 '+count;button.title='파괴된 시설 '+count+'개 · 전체 복구 비용 확인';button.disabled=sim.state!=='preparation';$('game').classList.toggle('has-ruins',!!count);}
function renderRecovery(){const p=sim.recoveryPlan();$('recovery-summary').textContent='파괴된 시설 '+p.buildings.length+'개 · 강화·합성·특화 유지';$('recovery-list').replaceChildren();for(const b of p.buildings){const li=document.createElement('li');li.textContent=C.buildings[b.type].name+' · Lv.'+b.level+(isFusionTower(b.type)?' · '+rankOf(b)+'등급':'')+' — '+costLabel(sim.repairCost(b));$('recovery-list').append(li);}$('recovery-cost').textContent='전체 복구 비용: '+costLabel(p.cost);$('recovery-error').textContent=p.error||'일부만 고치려면 닫고 해당 폐허를 탭하세요.';$('recovery-confirm').disabled=!!p.error;}
function openRecovery(){if(sim.state!=='preparation'){toast('준비 단계에 복구할 수 있어요');return;}closeCompactPanels();renderRecovery();$('recovery-dialog').showModal();paused=true;}
$('recovery-open').onclick=openRecovery;$('recovery-close').onclick=()=>$('recovery-dialog').close();$('recovery-dialog').addEventListener('close',()=>{paused=false;last=performance.now();});
$('recovery-confirm').onclick=()=>{const r=sim.recoverAll();if(r.error){renderRecovery();return;}$('recovery-dialog').close();saveGame();ui();sfx('build');toast('시설 '+r.count+'개를 복구했습니다');};
function updateSelected(){const b=sim.byId(selectedId);$('selected').hidden=!b;$('game').classList.toggle('selection-open',!!b);if(!b){if(!mode)rangeRing.visible=false;return;}const d=C.buildings[b.type],signature=`${b.id}:${b.level}:${rankOf(b)}:${b.specialization}:${sim.version}:${Math.ceil(b.hp)}:${sim.state}`;if(signature===lastSelectedSignature)return;lastSelectedSignature=signature;const focusPriority=$('selected').contains(document.activeElement)?document.activeElement?.dataset.priority:null,scrollTop=$('selected').scrollTop,priorityOpen=$('selected').querySelector('details')?.open||false;
  const cost=sim.upgradeCost(b),costText=Object.entries(cost).map(([r,v])=>`${C.resources[r]} ${v}`).join(' · '),repairCost=costLabel(sim.repairCost(b));
  $('selected').innerHTML=`<div class="selected-top">${icon(d.icon||'castle')}<h3>${d.name}</h3><small>${upgradeStyle(b.level).name} · Lv.${b.level}</small><button data-action="close" aria-label="닫기">${icon('close')}</button></div><div class="selected-hp">${b.hp<=0?'파괴됨 · 복구가 필요해요':`체력 ${Math.ceil(b.hp).toLocaleString()} / ${b.maxHp.toLocaleString()}`}</div><div class="health-track"><div style="width:${b.hp/b.maxHp*100}%"></div></div><div class="selected-actions"><button data-action="upgrade">${icon('up')}강화</button><button data-action="repair">${icon('repair')}${b.hp<=0?'복구':'수리'}</button>${b.type!=='keep'?`<button data-action="move">${icon('move')}이동</button><button data-action="demolish" aria-label="철거">${icon('trash')}</button>`:''}</div><div class="selected-cost">강화 ${costText||'—'}<br>${b.hp<=0?'복구':'수리'} ${repairCost} · 철거 시 합성 재료 포함 건설 비용 50% 반환</div>`;
  if(isFusionTower(b.type)){
    const stats=towerStats(b),candidates=sim.fusionCandidates(b.id),branch=branchOf(b);
    $('selected').querySelector('h3').textContent=branch?`${branch.name} ${d.name}`:d.name;
    $('selected').querySelector('small').textContent=`${rankOf(b)}등급 · ${upgradeStyle(b.level).name} Lv.${b.level}`;
    $('selected').querySelector('.selected-hp').insertAdjacentHTML('afterend',`<div class="tower-stats">피해 ${stats.damage.toFixed(1)} · 간격 ${stats.interval.toFixed(2)}초 · 사거리 ${stats.range.toFixed(1)}${branch?`<br>${branch.desc}`:''}</div>`);
    $('selected').querySelector('.selected-actions').insertAdjacentHTML('afterend',`<details class="priority-details" ${priorityOpen?'open':''}><summary>표적: ${C.targeting[b.targetPriority||'keep']}</summary><div class="target-priority" role="group" aria-label="표적 우선순위"><b>표적 우선순위</b>${Object.entries(C.targeting).map(([key,label])=>`<button type="button" data-priority="${key}" aria-pressed="${(b.targetPriority||'keep')===key}" ${b.hp<=0||sim.state==='result'?'disabled':''}>${label}</button>`).join('')}<small>사거리 안에서 선택 · 다음 공격부터 적용</small></div></details>`);
    $('selected').querySelector('.selected-actions').insertAdjacentHTML('afterbegin',`<button class="fusion-button" data-action="fusion" ${!candidates.length?'disabled':''}>${rankOf(b)===3?'최대 등급':`합성${candidates.length?` (${candidates.length})`:''}`}</button>`);
    $('selected').querySelector('.selected-cost').insertAdjacentHTML('afterbegin',`<span class="fusion-help">${rankOf(b)===3?'3등급 특화 완료':sim.state!=='preparation'?'합성은 준비 중에 가능':b.hp<=0?'복구 후 합성 가능':candidates.length?'같은 등급 2개 합성 · 이 위치에 결과 유지':'같은 종류·등급의 살아 있는 타워가 필요해요'}</span><br>`);
  }
  if(b.type==='keep')$('selected').querySelector('.selected-cost').insertAdjacentHTML('beforebegin',`<p class="tower-stats">건설 한도 · 궁수 ${sim.towerLimit('archer')} / 대포 ${sim.towerLimit('cannon')} / 빙결 ${sim.towerLimit('frost')}<br>${b.level<2?'성 Lv.2: 4 / 3 / 3개 · 5웨이브 보스 처치 후 강화':'현재 최대 건설 한도'}</p>`);
  if(b.type==='barracks')$('selected').querySelector('.selected-cost').insertAdjacentHTML('beforebegin',`<p class="tower-stats">보병 ${sim.infantry.soldiers.filter(a=>a.barracksId===b.id&&a.hp>0).length}/3명 · 개별 체력·근접 공격<br>살아 있는 병영에서 18초마다 1명 보충</p>`);
  for(const action of ['upgrade','move','demolish']){const button=$('selected').querySelector(`[data-action="${action}"]`);if(button)button.disabled=sim.state!=='preparation';}
  if(b.hp<=0){const actions=$('selected').querySelector('.selected-actions');actions.querySelector('[data-action=upgrade]')?.remove();actions.querySelector('[data-action=move]')?.remove();actions.querySelector('[data-action=fusion]')?.remove();$('selected').querySelector('.priority-details')?.remove();$('selected').querySelector('.tower-stats')?.remove();const repair=actions.querySelector('[data-action=repair]');repair.classList.add('restore-primary');repair.textContent='복구 · '+repairCost;repair.disabled=sim.state!=='preparation';$('selected').querySelector('.selected-cost').innerHTML='<strong>강화 Lv.'+b.level+(isFusionTower(b.type)?' · 합성 '+rankOf(b)+'등급'+(branchOf(b)?' · '+branchOf(b).name:''):'')+' 유지</strong><br>복구 '+repairCost+'<br>폐허도 건설 한도에 포함됩니다. 종류를 바꾸려면 철거하세요.'+(sim.state!=='preparation'?'<br>전투 종료 후 준비 단계에 복구할 수 있어요.':'');}
  if(focusPriority)$('selected').querySelector(`[data-priority="${focusPriority}"]`)?.focus({preventScroll:true});$('selected').scrollTop=scrollTop;
  const p=sim.center(b);rangeRing.visible=!!d.range;rangeRing.position.set(world(p.x),.67,world(p.z));rangeRing.scale.setScalar((towerStats(b).range||1)*C.cellSize);rangeRing.material.color.setHex(0xe8edb6);
}
$('selected').addEventListener('click',e=>{const priority=e.target.closest('[data-priority]')?.dataset.priority;if(!priority)return;const r=sim.setTargetPriority(selectedId,priority);if(r.error)toast(r.error);else{saveGame();updateSelected();toast(`${C.targeting[priority]} · 다음 공격부터 적용`);}});
$('selected').addEventListener('click',e=>{const a=e.target.closest('[data-action]')?.dataset.action;if(!a)return;const b=sim.byId(selectedId);if(a==='close'){selectBuilding(null);return;}if(!b)return;if(a==='fusion'){if(!sim.fusionCandidates(b.id).length){toast('합성할 같은 종류·등급의 타워가 필요해요');return;}setMode({type:'fusion',id:b.id});return;}if(a==='move'){if(sim.state!=='preparation'){toast('준비 중에 이동할 수 있어요');return;}setMode({type:'move',id:b.id,building:b.type});return;}if(a==='demolish'&&demolishConfirm!==b.id){demolishConfirm=b.id;const button=e.target.closest('button');button.textContent='철거 확인';button.setAttribute('aria-label','철거 확인');toast('철거 확인을 한 번 더 누르면 비용 50%를 돌려받고 제거합니다');return;}demolishConfirm=0;const r=a==='upgrade'?sim.upgrade(b.id):a==='repair'?sim.repair(b.id):sim.demolish(b.id);if(r.error)toast(r.error);else{toast(a==='upgrade'?'건물이 강화되었습니다':a==='repair'?'건물이 복구되었습니다':'건물을 철거했습니다');sfx('build');if(a==='upgrade')spawnEffect({type:'upgrade',color:upgradeStyle(b.level).color,...sim.center(b)});saveGame();updateSelected();}});
function hover(p){if(!p){ghost.visible=false;marker.visible=false;return;}
  const x=Math.round(p.x),z=Math.round(p.z);if(mode?.type==='build'||mode?.type==='move'){const d=C.buildings[mode.building],s=d.size;ghost.visible=true;ghost.position.set(world(x+(s-1)/2),0,world(z+(s-1)/2));ghostBox.scale.set(s*C.cellSize*.93,1.3,s*C.cellSize*.93);ghostEdges.scale.copy(ghostBox.scale);const error=mode.type==='build'?sim.buildError(mode.building,x,z):sim.validate(mode.building,x,z,mode.id||0);const valid=!error&&(mode.type==='move'||sim.affordable(d.cost));ghostBox.material.color.setHex(valid?0xcce7a3:0xd78869);ghostEdges.material.color.setHex(valid?0xeff7ca:0xe9a083);rangeRing.visible=!!d.range;rangeRing.position.set(ghost.position.x,.67,ghost.position.z);rangeRing.scale.setScalar((mode.type==='move'?towerStats(sim.byId(mode.id)).range:(d.range||1))*C.cellSize);rangeRing.material.color.setHex(valid?0xd5e9a3:0xd58c71);
  }else if(mode?.type==='hero-e'&&sim.hero.skillTarget('e')==='point'){rangeRing.visible=true;rangeRing.position.set(world(p.x),.72,world(p.z));rangeRing.scale.setScalar(C.hero.e.radius*C.cellSize);rangeRing.material.color.setHex(sim.hero.skillError('e',p)?0xd58c71:0xb699e0);
  }else if(mode?.type==='meteor'){rangeRing.visible=true;rangeRing.position.set(world(p.x),.67,world(p.z));rangeRing.scale.setScalar(C.skills.meteor.radius*C.cellSize);rangeRing.material.color.setHex(0xf1b66d);}else {marker.visible=x>=0&&x<C.size&&z>=0&&z<C.size;marker.position.set(world(x),.67,world(z));}}
function heroEnemyMode(){return mode?.type?.startsWith('hero-')&&sim.hero.skillTarget(mode.type.slice(5))==='enemy';}
function placementError(p){if(!mode)return '명령을 다시 선택하세요';const x=Math.round(p.x),z=Math.round(p.z);if(mode.type==='hero-move')return sim.hero.moveError(x,z);if(mode.type==='hero-w')return sim.hero.skillError('w',p);if(mode.type==='hero-e')return sim.hero.skillError('e',p);return mode.type==='build'?sim.buildError(mode.building,x,z):mode.type==='move'?sim.validate(mode.building,x,z,mode.id):mode.type==='rally'?sim.infantry.rallyError(x,z):sim.state!=='battle'?'전투 중에 사용할 수 있어요':sim.cooldowns.meteor>0?'메테오가 준비 중이에요':null;}
function previewPlacement(p){pendingPlacement={...p};const error=placementError(p);hover(p);$('confirm-placement').hidden=false;$('confirm-placement').disabled=!!error;$('confirm-placement').textContent=mode.type==='hero-move'?'영웅 이동':mode.type==='hero-w'?'W 사용':mode.type==='hero-e'?'E 사용':mode.type==='rally'?'집결 확정':mode.type==='meteor'?'메테오 사용':mode.type==='move'?'이동 확정':'건설 확정';$('mode-text').textContent=error||'선택한 위치를 확인하고 확정하세요';$('mode-banner').classList.toggle('invalid',!!error);}
$('confirm-placement').onclick=()=>{if(!pendingPlacement)return;const p={...pendingPlacement},error=placementError(p);if(error){previewPlacement(p);return;}tap(p,true);if(mode&&pendingPlacement){pendingPlacement=null;$('confirm-placement').hidden=true;$('mode-text').textContent='다음 위치를 탭하거나 ×로 마치세요';}};
function tap(p,confirmed=false){if(benchmarkMode||!p||!running||paused)return;const x=Math.round(p.x),z=Math.round(p.z);if(x<0||z<0||x>=C.size||z>=C.size){if(mode)toast('지도 안의 빈 땅을 선택해 주세요');return;}
  if(heroEnemyMode()&&!confirmed&&p.target===undefined)p={...p,...sim.hero.targetAt(p.x,p.z)};
  if(!confirmed&&compactMedia.matches&&['build','move','rally','meteor','hero-w','hero-e'].includes(mode?.type)){previewPlacement(p);return;}
  if(mode?.type?.startsWith('hero-')){const r=mode.type==='hero-move'?sim.moveHero(x,z):sim.heroSkill(mode.type==='hero-w'?'w':'e',p);if(r.error){toast(r.error);return;}setMode(null);saveGame();return;}
  if(mode?.type==='build'||mode?.type==='move'){const r=mode.type==='build'?sim.build(mode.building,x,z,rotation):sim.move(mode.id,x,z,rotation);if(r.error){toast(r.error);return;}sfx('build');saveGame();if(mode.type==='move'){selectBuilding(r.building);toast('건물을 이동했습니다');}else{toast(`${C.buildings[mode.building].name} 건설 완료`);hover(p);}return;}
  if(mode?.type==='fusion'){const source=mode.id,id=sim.occupancy[z*C.size+x];if(!sim.fusionCandidates(source).some(b=>b.id===id)){toast('금빛 원이 표시된 다른 타워를 선택해 주세요');return;}requestAnimationFrame(()=>{if(mode?.type==='fusion'&&mode.id===source&&sim.state==='preparation')openFusion(source,id);});return;}
  if(mode?.type==='meteor'){const r=sim.skill('meteor',p.x,p.z);if(r.error)toast(r.error);else {setMode(null);saveGame();}return;}
  if(mode?.type==='rally'){const r=sim.setRally(x,z);if(r.error){toast(r.error);return;}setMode(null);toast('보병이 집결지까지 걸어갑니다');saveGame();return;}
  const id=sim.occupancy[z*C.size+x]||sim.buildings.find(b=>b.hp<=0&&x>=b.x&&x<b.x+C.buildings[b.type].size&&z>=b.z&&z<b.z+C.buildings[b.type].size)?.id;if(id)selectBuilding(sim.byId(id));else if(heroPanelOpen){const r=sim.moveHero(x,z);if(r.error)toast(r.error);}else selectBuilding(null);
}
const gestures=new TouchGesture();
function panBetween(from,to){const a=groundAt(from.x,from.y),b=groundAt(to.x,to.y);if(a&&b){cameraFocus.x=Math.max(-15,Math.min(15,cameraFocus.x+(a.x-b.x)*C.cellSize));cameraFocus.z=Math.max(-15,Math.min(15,cameraFocus.z+(a.z-b.z)*C.cellSize));positionCamera();}}
function pickBuilding(x,y){groundAt(x,y);const hit=raycaster.intersectObjects([...buildingViews.values()],true)[0];if(!hit)return null;let object=hit.object;while(object&&!object.userData.buildingId)object=object.parent;return sim.byId(object?.userData.buildingId);}
canvas.addEventListener('pointerdown',e=>{if(!running||paused)return;const dismissed=closeCompactPanels();canvas.setPointerCapture(e.pointerId);gestures.down(e.pointerId,e.clientX,e.clientY,dismissed);});
canvas.addEventListener('pointermove',e=>{if(!running||paused)return;const change=gestures.move(e.pointerId,e.clientX,e.clientY);if(change?.type==='pinch'){const anchor=groundAt(change.from.x,change.from.y);zoom=Math.max(.65,Math.min(2.5,zoom*change.ratio));camera.zoom=zoom;camera.updateProjectionMatrix();const after=groundAt(change.to.x,change.to.y);if(anchor&&after){cameraFocus.x=Math.max(-15,Math.min(15,cameraFocus.x+(anchor.x-after.x)*C.cellSize));cameraFocus.z=Math.max(-15,Math.min(15,cameraFocus.z+(anchor.z-after.z)*C.cellSize));positionCamera();}}else if(change?.type==='pan')panBetween(change.from,change.to);else if(!pendingPlacement&&!compactMedia.matches)hover(groundAt(e.clientX,e.clientY));});
const pickPoint=new THREE.Vector3();
function screenEnemyAt(x,y){const rect=canvas.getBoundingClientRect(),u=sim.units;let target=-1,best=24**2;for(let i=0;i<C.capacity;i++)if(u.active[i]){pickPoint.set(world(u.x[i]),u.boss[i]?1.8:.8,world(u.z[i])).project(camera);const dx=rect.left+(pickPoint.x+1)*rect.width/2-x,dy=rect.top+(1-pickPoint.y)*rect.height/2-y,d=dx*dx+dy*dy;if(d<best){best=d;target=i;}}return target>=0?{target,generation:u.generation[target],x:u.x[target],z:u.z[target]}:null;}
function screenHeroAt(x,y){if(sim.hero.hp<=0)return false;if(raycaster.intersectObject(heroView.body).length)return true;const rect=canvas.getBoundingClientRect();pickPoint.set(world(heroView.displayX),1.8,world(heroView.displayZ)).project(camera);return Math.hypot(rect.left+(pickPoint.x+1)*rect.width/2-x,rect.top+(1-pickPoint.y)*rect.height/2-y)<=22;}
function release(e,cancel=false){if(gestures.up(e.pointerId,e.clientX,e.clientY,cancel)){const p=groundAt(e.clientX,e.clientY);if(!mode&&screenHeroAt(e.clientX,e.clientY)){setHeroPanel(true);return;}const b=!mode&&pickBuilding(e.clientX,e.clientY);if(b)selectBuilding(b);else if(!mode&&heroPanelOpen&&screenEnemyAt(e.clientX,e.clientY)){toast('빈 땅을 탭하면 이동합니다');}else tap(heroEnemyMode()?{...p,...(screenEnemyAt(e.clientX,e.clientY)||{})}:p);}}
canvas.addEventListener('pointerup',e=>release(e));canvas.addEventListener('pointercancel',e=>release(e,true));canvas.addEventListener('lostpointercapture',e=>release(e,true));
canvas.addEventListener('wheel',e=>{e.preventDefault();const before=groundAt(e.clientX,e.clientY);changeZoom(Math.exp(-e.deltaY*.001));const after=groundAt(e.clientX,e.clientY);if(before&&after){cameraFocus.x=Math.max(-15,Math.min(15,cameraFocus.x+(before.x-after.x)*C.cellSize));cameraFocus.z=Math.max(-15,Math.min(15,cameraFocus.z+(before.z-after.z)*C.cellSize));positionCamera();}},{passive:false});canvas.addEventListener('contextmenu',e=>{e.preventDefault();if(heroPanelOpen&&running&&!paused&&!compactMedia.matches){const p=groundAt(e.clientX,e.clientY);if(p){const r=sim.moveHero(Math.round(p.x),Math.round(p.z));if(r.error)toast(r.error);else setMode(null);}}});
function changeZoom(amount){zoom=Math.max(.65,Math.min(2.5,zoom*amount));camera.zoom=zoom;camera.updateProjectionMatrix();}
$('zoom-in').onclick=()=>changeZoom(1.2);$('zoom-out').onclick=()=>changeZoom(1/1.2);$('recenter').onclick=()=>{cameraFocus.set(0,0,0);zoom=1;resize();};$('cancel-mode').onclick=()=>setMode(null);$('rotate').onclick=()=>{rotation=(rotation+1)%4;toast(`회전 ${rotation*90}°`);};
$('build-list').innerHTML=BUILD_TYPES.map((type,i)=>{const d=C.buildings[type];return `<button class="build-item" data-type="${type}" title="${d.name} · ${d.desc} · ${Object.entries(d.cost).map(([r,v])=>`${C.resources[r]} ${v}`).join(' / ')}"><span class="hotkey">${i+1}</span>${icon(d.icon)}<span>${d.name}</span><small class="build-limit"></small><small>${d.cost.gold?`${d.cost.gold} G`:`${d.cost.wood} W · ${d.cost.stone} S`}</small></button>`;}).join('');
$('build-list').addEventListener('click',e=>{const type=e.target.closest('[data-type]')?.dataset.type;if(!type)return;if(sim.state!=='preparation'){toast('전투가 끝나면 건설할 수 있어요');return;}if(mode?.type==='build'&&mode.building===type)setMode(null);else {setMode({type:'build',building:type});toast(`${C.buildings[type].desc}\n${Object.entries(C.buildings[type].cost).map(([r,v])=>`${C.resources[r]} ${v}`).join(' · ')}`);}});
$('build-toggle').onclick=()=>{if(sim.state!=='preparation')return;const open=!buildDrawerOpen;setMode(null);setBuildDrawer(open);};
$('close-build').onclick=()=>setBuildDrawer(false);
$('wave-toggle').onclick=()=>{const open=!waveDetailsOpen;setMode(null);setWaveDetails(open);};
$('expand').onclick=()=>{const r=sim.expand();toast(r.error||'왕국의 영토가 넓어졌습니다');if(!r.error){sfx('build');saveGame();}};
$('start-wave').onclick=()=>{if(sim.startWave()){setMode(null);toast(`${sim.direction}에서 침공이 시작됩니다`);sfx('meteor');saveGame();}};
$('auto').checked=sim.auto;$('auto').onchange=e=>{sim.auto=e.target.checked;saveGame();};
$('meteor').onclick=()=>{if(sim.state!=='battle'){toast('메테오는 전투 중에 사용할 수 있어요');return;}if(sim.cooldowns.meteor>0){toast('메테오가 준비 중입니다');return;}setMode(mode?.type==='meteor'?null:{type:'meteor'});};
$('repair').onclick=()=>{const r=sim.skill('repair');if(r.error)toast(r.error);else{toast('왕국의 건물 체력을 회복했습니다');saveGame();}};
function setHeroPanel(open){setMode(null);heroPanelOpen=open;$('game').classList.toggle('hero-open',open);$('hero-panel').hidden=!open;$('hero-toggle').setAttribute('aria-expanded',String(open));}
function useHeroSkill(key){if(!sim.hero.skillKeys.includes(key))return;setHeroPanel(true);if(sim.hero.autoSkills){toast('자동 스킬을 끄면 직접 사용할 수 있어요');return;}if(sim.hero.skillTarget(key)!=='self'){const h=sim.hero;if(h.hp<=0||sim.state!=='battle'||h.cooldowns[key]>0){toast(h.hp<=0?'영웅이 부활 중입니다':sim.state!=='battle'?'영웅 스킬은 전투 중에 사용하세요':'스킬이 아직 준비 중이에요');return;}setMode({type:'hero-'+key});return;}const r=sim.heroSkill(key);if(r.error)toast(r.error);else saveGame();}
function openHeroRoster(){
  setMode(null);selectBuilding(null);setHeroPanel(true);paused=true;
  $('hero-roster').innerHTML=Object.entries(C.heroRoster).map(([id,h])=>`<button class="hero-card" data-select-hero="${id}" aria-pressed="${id===sim.hero.id}"><span class="hero-card-icon" aria-hidden="true">${id==='guardian'?'◆':id==='duelist'?'⚔':'➶'}</span><strong>${h.name}<small>${h.title}</small></strong><span class="hero-role">${h.role}</span><span>${h.description}</span><small>${['q','w','e','r'].map(key=>key.toUpperCase()+' '+(h[key]||C.hero[key]).name).join(' · ')}</small><b>${id===sim.hero.id?'출전 중':sim.state==='preparation'?'이 영웅 출전':'전투 중 교체 불가'}</b></button>`).join('');
  for(const button of $('hero-roster').querySelectorAll('button'))button.disabled=sim.state!=='preparation'||button.dataset.selectHero===sim.hero.id;
  $('hero-roster-dialog').showModal();
}
$('hero-change').onclick=openHeroRoster;
$('close-hero-roster').onclick=()=>$('hero-roster-dialog').close();
$('hero-roster-dialog').addEventListener('close',()=>{paused=false;last=performance.now();});
$('hero-roster').addEventListener('click',e=>{const id=e.target.closest('[data-select-hero]')?.dataset.selectHero;if(!id)return;const result=sim.selectHero(id);if(result.error){toast(result.error);return;}saveGame();ui();$('hero-roster-dialog').close();cameraFocus.set(world(sim.hero.x),0,world(sim.hero.z));positionCamera();toast(sim.hero.config.name+' 출전 · 본부 옆에서 시작합니다');});
$('hero-toggle').onclick=()=>{setHeroPanel(true);cameraFocus.set(world(sim.hero.x),0,world(sim.hero.z));positionCamera();};
$('hero-back').onclick=()=>setHeroPanel(false);$('hero-auto').onclick=()=>{sim.setHeroAutoSkills(!sim.hero.autoSkills);setMode(null);saveGame();ui();};
$('hero-skills').addEventListener('click',e=>{const key=e.target.closest('[data-hero-skill]')?.dataset.heroSkill;if(key)useHeroSkill(key);});
$('rally').onclick=()=>setMode(mode?.type==='rally'?null:{type:'rally'});
$('sound').onclick=()=>{soundEnabled=!soundEnabled;updateSoundButton();toast(soundEnabled?'배경음 · 효과음 켜짐':'배경음 · 효과음 꺼짐');void syncAudio();};
$('music-volume').oninput=()=>{const value=Number($('music-volume').value);$('music-volume-value').textContent=`${value}%`;music?.setVolume(value/100);};
updateSoundButton();
$('damage-numbers').onchange=()=>combatOverlay.model.setNumbersEnabled($('damage-numbers').checked);
$('help').onclick=()=>{closeCompactPanels();$('help-dialog').showModal();paused=true;};$('mobile-help').onclick=$('help').onclick;$('close-help').onclick=()=>$('help-dialog').close();$('help-dialog').addEventListener('close',()=>{paused=false;last=performance.now();});
$('begin').onclick=()=>{$('intro').hidden=true;running=true;sim.running=true;last=performance.now();if(sim.offlineReward)toast(`다시 오신 것을 환영합니다\n오프라인 생산: ${Object.entries(sim.offlineReward).map(([r,v])=>`${C.resources[r]} +${Math.floor(v)}`).join(' · ')}`);else toast(loadWarning||'건물을 탭해 강화하거나 새 방어선을 준비하세요');saveGame();if(sim.towerMigration){const m=sim.towerMigration;$('migration-summary').textContent=`성 레벨별 한도를 초과한 타워 ${m.removed.length}개를 정리했습니다. 합성 등급·강화 레벨·남은 체력이 높은 순서로 유지했습니다.`;$('migration-list').textContent=m.removed.map(b=>`${C.buildings[b.type].name} ${b.rank}등급 Lv.${b.level} (${b.x}, ${b.z})`).join(' · ');$('migration-refund').textContent='반환: '+Object.entries(m.refund).map(([r,v])=>`${C.resources[r]} ${v}`).join(' · ');$('migration-backup-note').textContent=migrationBackedUp?'정리 전 저장본을 이 브라우저에 별도 보관했습니다.':'백업 저장 실패: 기존 저장본을 덮어쓰지 않았습니다. 저장 공간을 확보해 주세요.';$('migration-dialog').showModal();paused=true;}};
$('continue').onclick=()=>{combatOverlay.clear();sim.damageFeed.clear();sim.continue();lastResult=null;$('result').hidden=true;setMode(null);saveGame();if(sim.recoveryPlan().buildings.length)openRecovery();};
$('close-migration').onclick=()=>$('migration-dialog').close();
$('migration-dialog').addEventListener('close',()=>{paused=false;last=performance.now();});
$('download-migration').onclick=()=>{try{const raw=saveStore.migrationBackup()||JSON.stringify(saved);const url=URL.createObjectURL(new Blob([raw],{type:'application/json'})),a=document.createElement('a');a.href=url;a.download='verdant-keep-before-tower-limits.json';a.click();setTimeout(()=>URL.revokeObjectURL(url),1000);}catch{toast('백업을 내보내지 못했어요');}};
window.addEventListener('keydown',e=>{if($('reset-dialog').open||$('hero-roster-dialog').open||$('recovery-dialog').open||$('help-dialog').open||$('fusion-dialog').open||$('migration-dialog').open||!running||paused||e.repeat||e.ctrlKey||e.metaKey||e.altKey||/INPUT|TEXTAREA|SELECT/.test(e.target.tagName))return;const key=e.key.toLowerCase();if(e.key==='Escape'){setMode(null);selectBuilding(null);}if(['q','w','e','r'].includes(key)){e.preventDefault();useHeroSkill(key);}if(key==='m')$('meteor').click();if(key==='f')$('repair').click();if(key==='t'&&mode)$('rotate').click();if(/^[1-8]$/.test(e.key))document.querySelector(`[data-type="${BUILD_TYPES[Number(e.key)-1]}"]`).click();});
function saveGame(){if(benchmarkMode||resetting)return;try{if(!migrationBackedUp){saveStore.preserveMigration(saved);migrationBackedUp=true;}saveStore.save(()=>sim.serialize());$('save-status').textContent='이 브라우저에 저장됨';saveFailed=false;lastSave=performance.now();}catch(e){$('save-status').textContent='저장 실패 · 브라우저 저장 공간을 확인하세요';if(!saveFailed){toast('진행 상황을 저장하지 못했어요. 브라우저 저장 공간을 확인해 주세요.');saveFailed=true;}}}
document.addEventListener('visibilitychange',()=>{if(document.hidden){if(running)saveGame();}else {last=performance.now();accumulator=0;}void syncAudio();});window.addEventListener('pagehide',()=>{pageHidden=true;void syncAudio();if(running)saveGame();});window.addEventListener('pageshow',()=>{pageHidden=false;void syncAudio();});
canvas.addEventListener('webglcontextlost',e=>{e.preventDefault();if(running)saveGame();paused=true;$('fatal').hidden=false;$('fatal-message').textContent='그래픽 연결이 중단되었습니다. 저장한 왕국을 다시 불러와 주세요.';});canvas.addEventListener('webglcontextrestored',()=>location.reload());
function updateHeroUI(){const h=sim.hero,dead=h.hp<=0;$('hero-name').textContent=h.config.name+(h.id==='guardian'?' · 영혼 '+h.stacks:' · '+(h.id==='duelist'?'검객':'사냥꾼'));$('hero-panel').setAttribute('aria-label',h.config.name+' 영웅 조작');$('hero-change').disabled=sim.state!=='preparation';$('hero-change').title=sim.state==='preparation'?'영웅 1명 선택':'전투 중 교체할 수 없어요';$('hero-health').textContent=dead?(h.revive>0?'부활 '+Math.ceil(h.revive)+'초':'본부 출구가 막혔어요'):Math.ceil(h.hp)+' / '+h.maxHp;$('hero-health-bar').style.width=Math.max(0,h.hp/h.maxHp)*100+'%';$('hero-entry-status').textContent=h.config.name+' · '+(dead?Math.ceil(h.revive)+'초':Math.ceil(h.hp)+' HP');$('hero-auto').textContent='자동 '+(h.autoSkills?'ON':'OFF');$('hero-auto').setAttribute('aria-pressed',String(h.autoSkills));$('hero-auto').setAttribute('aria-label','자동 스킬 '+(h.autoSkills?'켜짐':'꺼짐'));
  $('hero-feedback').textContent=dead?'본부에서 복귀 대기 · 출구가 막히면 빈칸이 필요해요.':sim.time-h.lastStackAt<2?'영혼 +'+h.lastStackGain+' · Q 추가 피해 '+(C.hero.q.bonus+h.stacks):h.id==='duelist'&&h.wTime>0?'명상 '+Math.ceil(h.wTime)+'초 · 회복·피해 감소 · 이동하면 중단':h.rTime>0?h.config.r.name+' '+Math.ceil(h.rTime)+'초 · Q 회복 2배':h.eTime>0?h.config.e.name+' '+Math.ceil(h.eTime)+'초 · 기본 공격 강화':h.wTime>0?h.config.w.name+' '+Math.ceil(h.wTime)+'초 · 2타마다 추가 피해':h.qReady>0?'Q 강화 '+Math.ceil(h.qReady)+'초 · 다음 공격으로 마무리하세요':h.blocked?'길이 막혔어요. 이동할 곳을 다시 선택하세요':h.marching?'지정한 곳으로 이동 중 · 교전보다 이동 우선':'빈 땅 탭으로 이동 · '+(h.autoSkills?'스킬 자동 사용':'스킬 직접 사용');
  for(const key of ['q','w','e','r']){const button=$('hero-'+key);button.hidden=!h.skillKeys.includes(key);if(button.hidden)continue;button.querySelector('small').textContent=h.config[key].name;button.title=h.config[key].description||h.config[key].name;const active=h.skillRemaining(key)>0,remaining=active?h.skillRemaining(key):h.cooldowns[key];button.disabled=h.autoSkills||dead||sim.state!=='battle'||h.cooldowns[key]>1e-6||active;button.classList.toggle('active-skill',!!active);button.classList.toggle('auto-ready',h.autoSkills&&!dead&&sim.state==='battle'&&!remaining);button.querySelector('b').textContent=remaining>0?(active&&key==='q'?'강화 중':Math.ceil(remaining)+'s'):'';button.setAttribute('aria-label',key.toUpperCase()+' '+h.config[key].name+(remaining>0?' '+Math.ceil(remaining)+'초':h.autoSkills?' 자동 대기':''));}
  if(mode?.type.startsWith('hero-')&&(dead||sim.state==='result'||mode.type!=='hero-move'&&sim.state!=='battle'))setMode(null);
  if(lastHeroStacks!==h.stacks){lastHeroStacks=h.stacks;saveGame();}
}
function ui(){updateRecoveryEntry();updateHeroUI();$('auto').checked=sim.auto;$('auto').disabled=sim.campaignComplete;for(const r of Object.keys(C.initialResources))$(r).textContent=Math.floor(sim.resources[r]).toLocaleString();$('keep-hp').textContent=Math.ceil(sim.keep.hp).toLocaleString();$('keep-bar').style.width=`${sim.keep.hp/sim.keep.maxHp*100}%`;$('keep-bar').style.background=sim.keep.hp/sim.keep.maxHp<.3?'#bb7755':'#6a8b54';$('keep-level').textContent=`Lv.${sim.keep.level}`;
  const w=sim.waveConfig,battle=sim.state==='battle';if(lastHudPhase!==sim.state){closeCompactPanels();if(sim.state!=='preparation'){if($('fusion-dialog').open)$('fusion-dialog').close();if(['fusion','build','move'].includes(mode?.type))setMode(null);}lastHudPhase=sim.state;}$('build-toggle').disabled=sim.state!=='preparation';$('build-toggle').title=battle?'전투가 끝나면 건설할 수 있어요':'건설 목록 열기';$('wave-summary').textContent=`${String(sim.wave).padStart(2,'0')} / ${C.maxWaves} · ${sim.direction}`;$('wave-summary-status').textContent=ENEMY_TIERS[enemyTier(sim.wave)].name+' · '+(sim.campaignComplete?'완료':battle?`${sim.alive}마리`:w.boss?'보스 준비':sim.auto?`${Math.ceil(sim.preparation)}초`:'준비');$('wave-number').innerHTML=`${String(sim.wave).padStart(2,'0')} <small>/ ${C.maxWaves}</small>`;$('phase-label').textContent=sim.campaignComplete?'왕국의 수호자':battle?'침공 진행 중':w.boss?'보스가 기다립니다':'왕국의 아침';$('wave-tier').textContent=ENEMY_TIERS[enemyTier(sim.wave)].name+' · '+ENEMY_TIERS[enemyTier(sim.wave)].range+'웨이브 장비';$('wave-tier').style.borderColor='#'+ENEMY_TIERS[enemyTier(sim.wave)].armor.toString(16).padStart(6,'0');$('wave-description').textContent=`${sim.direction}에서 ${w.boss?'보스와 적이':'적이'} 다가옵니다 · 3~4마리씩 무리 진입`;$('siege-warning').hidden=!(w.siegeCount||w.rangedCount||w.boss||Object.values(w.roles).some(Boolean));$('siege-warning').textContent=[w.roles[1]?`주술사 ${w.roles[1]} · 보라색 지팡이부터 제거하세요.`:'',w.roles[2]?`돌격 늑대 ${w.roles[2]} · 노란 돌진선을 성벽·빙결·보병으로 막으세요.`:'',w.roles[3]?`방패병 ${w.roles[3]} · 측후방 공격·메테오가 효과적입니다.`:'',w.roles[4]?`분열 슬라임 ${w.roles[4]} · 분열 후 광역 공격을 쓰세요.`:'',w.siegeCount?`공성병 ${w.siegeCount} · 빙결로 늦추세요.`:'',w.rangedCount?`투석병 ${w.rangedCount} · 원거리 우선 설정과 메테오로 투석 준비를 끊으세요.`:'',w.boss?C.bossPatterns[Math.ceil(sim.wave/5)].name+' · '+C.bossPatterns[Math.ceil(sim.wave/5)].hint:''].filter(Boolean).join(' ');$('wave-panel').classList.toggle('has-siege',!!w.siegeCount);$('wave-count').textContent=sim.campaignComplete?'모든 침공 완료':battle?`${sim.alive}마리 남음`:`${w.count}${w.boss?' + 보스':''}마리`;$('wave-status').textContent=sim.campaignComplete?'왕국을 정비하세요':battle?`${sim.waveKills}마리 처치`:'방어선을 준비하세요';$('wave-progress').style.width=`${battle?Math.min(100,sim.waveKills/(w.count+(w.boss?1:0)+2*w.roles[4])*100):0}%`;$('prep-time').textContent=battle?'전투 중':w.boss?'수동 도전':`${Math.ceil(sim.preparation)}초`;$('start-wave').disabled=sim.state!=='preparation'||sim.campaignComplete;$('start-wave').innerHTML=`${icon(battle?'shield':'play')}<span>${sim.campaignComplete?'20웨이브 완료':battle?'왕국 방어 중':w.boss?'보스 도전':'침공 시작'}<small>WAVE ${String(sim.wave).padStart(2,'0')}</small></span>`;
  $('hint').textContent=battle?'타워가 왕국을 지키고 있습니다. 지휘관 스킬을 사용하세요.':'당신의 작은 왕국이 자라고 있어요';for(const type of ['meteor','repair']){$(`${type}-cd`).textContent=sim.cooldowns[type]>0?`${Math.ceil(sim.cooldowns[type])}s`:'';$(type).disabled=!battle;}
  for(const el of document.querySelectorAll('.build-item')){const type=el.dataset.type,cap=sim.towerLimit(type),count=sim.towerCount(type);el.classList.toggle('unaffordable',!sim.affordable(C.buildings[type].cost)||battle);el.disabled=battle||count>=cap;el.querySelector('.build-limit').textContent=Number.isFinite(cap)?`${count}/${cap}${count>=cap?(sim.keep.level<2?' · 성 Lv.2':' · 최대'):''}`:'';}
  const troops=sim.infantry.status();$('troop-status').textContent=`${troops.alive}/${troops.total}${troops.blocked?' · 길 막힘':Number.isFinite(troops.next)?' · '+Math.ceil(troops.next)+'초':''}`;if(pendingPlacement&&mode)previewPlacement(pendingPlacement);
  updateSelected();if(sim.result&&lastResult!==sim.result){lastResult=sim.result;const r=sim.result;setMode(null);$('result').hidden=false;$('result-label').textContent=r.win?'VICTORY':'THE KINGDOM ENDURES';$('result-title').textContent=r.complete?'변경의 수호자가 되었습니다':r.win?'왕국을 지켜냈습니다':'왕국은 다시 일어섭니다';$('result-copy').textContent=r.complete?'20개의 침공을 모두 막아냈습니다. 왕국으로 돌아가 건물을 정비하고 성장시킬 수 있습니다.':r.win?(r.wave===10?'10웨이브 방어 성공! 다음 구간은 자동 시작되지 않습니다. 두 방향 침공에 대비하고 직접 시작하세요.':`웨이브 ${r.wave} 방어 성공. 자원을 모으고 다음 침공을 준비하세요.`):'성장과 건물은 유지됩니다. 본부를 무료로 복구하고 같은 침공에 다시 도전합니다.';const ruins=sim.buildings.filter(b=>b.hp<=0&&b.type!=='keep').length;if(ruins)$('result-copy').textContent+=' 파괴된 시설 '+ruins+'개 · 준비 단계에서 전체 복구할 수 있어요.';$('result-kills').textContent=r.kills;$('result-gold').textContent=`+${r.reward} G`;$('continue').textContent=r.complete?'왕국으로 돌아가기':r.win?'다음 방어 준비하기':'복구하고 다시 준비하기';saveGame();sfx(r.win?'win':'meteor');}
}
function finishIntro(){if(introFinished)return;introSequence.skip();introFinished=true;$('prologue').hidden=true;$('game').classList.remove('cinematic');$('intro').hidden=false;cameraFocus.set(0,0,0);zoom=1;camera.zoom=1;camera.updateProjectionMatrix();positionCamera();renderer.toneMappingExposure=1.15;last=performance.now();accumulator=0;$('begin').focus({preventScroll:true});}
function updateIntro(dt){if(introFinished)return;introSequence.advance(dt,!document.hidden);if(!introSequence.active){finishIntro();return;}const p=introSequence.progress,ease=p*p*(3-2*p),angle=.96+(.723-.96)*ease;
  if(!reduceMotion.matches){cameraFocus.set(-2*(1-ease),0,-3*(1-ease));camera.position.set(cameraFocus.x+Math.sin(angle)*45,37+7*(1-ease),cameraFocus.z+Math.cos(angle)*45);camera.lookAt(cameraFocus);camera.zoom=.72+.28*ease+.13*Math.sin(Math.PI*p);camera.updateProjectionMatrix();camera.updateMatrixWorld();renderer.toneMappingExposure=1.02+.13*ease;}
  if(introShot!==introSequence.shot){introShot=introSequence.shot;const shot=INTRO_SHOTS[introShot];$('prologue-label').textContent=shot.label;$('prologue-title').textContent=shot.title;$('prologue-copy').textContent=shot.copy;$('prologue-caption').classList.remove('arrive');void $('prologue-caption').offsetWidth;$('prologue-caption').classList.add('arrive');}
  $('prologue-progress').style.transform='scaleX('+p+')';$('prologue-time').textContent=Math.ceil(10-introSequence.elapsed)+'초';
}
$('prologue-skip').onclick=finishIntro;$('prologue-sound').onclick=()=>{$('sound').click();$('prologue-sound').textContent=soundEnabled?'소리 끄기':'소리 켜기';};
window.addEventListener('keydown',e=>{if(!introFinished&&e.key==='Escape'){e.preventDefault();finishIntro();}});
let resetWasPaused=false;
$('reset-open').onclick=()=>{if(benchmarkMode||!introFinished)return;closeCompactPanels();resetWasPaused=paused;paused=true;$('reset-agree').checked=false;$('reset-confirm').disabled=true;$('reset-error').textContent='';$('reset-dialog').showModal();};
$('reset-agree').onchange=()=>{$('reset-confirm').disabled=!$('reset-agree').checked;};$('reset-cancel').onclick=()=>$('reset-dialog').close();
$('reset-dialog').addEventListener('close',()=>{if(!resetting){paused=resetWasPaused;last=performance.now();accumulator=0;}});
$('reset-confirm').onclick=()=>{if(resetting||!$('reset-agree').checked||benchmarkMode)return;resetting=true;$('reset-confirm').disabled=true;try{const fresh=new Kingdom(),result=saveStore.reset(()=>fresh.serialize());if(!result)throw Error('이 모드에서는 초기화할 수 없어요');running=false;sim.running=false;paused=true;migrationBackedUp=true;$('reset-error').textContent='초기화했습니다. 새 왕국을 불러옵니다.';location.reload();}catch(error){resetting=false;$('reset-confirm').disabled=false;$('reset-error').textContent='초기화하지 못했습니다. 기존 진행은 유지됩니다. 저장 공간과 브라우저 권한을 확인하세요.';}};
window.addEventListener('storage',e=>{if(!benchmarkMode&&e.key===RESET_KEY&&e.newValue){resetting=true;running=false;sim.running=false;paused=true;location.reload();}});
function animate(now){requestAnimationFrame(animate);if(document.hidden){last=now;return;}benchmark?.beforeFrame(now);const rawDt=Math.max(0,(now-last)/1000),dt=Math.min(.15,rawDt);last=now;updateIntro(rawDt);if(!paused&&(benchmarkMode?benchmark?.active:running)){benchmark?.dropped(Math.max(0,rawDt-dt));accumulator+=dt;let ticks=0;while(accumulator>=C.tick&&ticks<5){if(benchmarkMode)benchmark.tick(C.tick);else sim.tick(C.tick);accumulator-=C.tick;ticks++;}if(ticks>=5){benchmark?.dropped(accumulator);accumulator=0;}}
  const renderStart=benchmark?.detailed?performance.now():0;
  if(sim.version!==renderedVersion)syncBuildings();if(sim.events.length){for(const e of sim.events)spawnEffect(e);sim.events.length=0;}visualTime+=paused?0:dt;updateCannons();renderBuildingDamage();renderUnits(now/1000,paused||!running?0:dt);enemyFx.update(sim);updateEffects(paused?0:dt);combatFx.update(paused?0:dt);for(const f of flags)f.rotation.y=Math.sin(now*.0018+f.position.x)*.12;
  if(!benchmarkMode&&now-lastUI>160){ui();lastUI=now;}if(running&&now-lastSave>7000)saveGame();renderer.render(scene,camera);combatOverlay.render(sim,camera,visualTime);benchmark?.rendered(renderStart?performance.now()-renderStart:0,renderer.info.render);frame++;
}
if(benchmarkMode){
  benchmark=await createBenchmarkUI({replaceSimulation(next){combatFx.clear();combatOverlay.clear();sim=next;accumulator=0;last=performance.now();renderedVersion=-1;cameraFocus.set(0,0,0);zoom=1;resize();},environment(){const gl=renderer.getContext();return {userAgent:navigator.userAgent,platform:navigator.platform,hardwareConcurrency:navigator.hardwareConcurrency,viewport:{width:innerWidth,height:innerHeight},devicePixelRatio,renderPixelRatio:renderer.getPixelRatio(),canvas:{width:canvas.width,height:canvas.height},threeRevision:THREE.REVISION,webglRenderer:gl.getParameter(gl.RENDERER),webglVendor:gl.getParameter(gl.VENDOR),quality:{antialias:true,shadows:'PCFSoftShadowMap',shadowMap:1024,vfx:true,healthBars:true,damageNumbers:combatOverlay.model.numbersEnabled},tickHz:30,camera:{zoom,frustum},mobileAcceptance:false};}});
  window.kingdomBenchmark=()=>benchmark.snapshot();
}
syncBuildings();ui();$('loading').hidden=true;if(!benchmarkMode){$('intro').hidden=true;$('prologue').hidden=false;$('game').classList.add('cinematic');updateIntro(0);$('prologue-skip').focus({preventScroll:true});}requestAnimationFrame(animate);
// Read-only inspection hook for the local acceptance checks.
window.kingdomStatus=()=>({state:sim.state,wave:sim.wave,alive:sim.alive,buildings:sim.buildings.length,resources:{...sim.resources},keepHp:sim.keep.hp,troops:sim.infantry.status(),hero:{id:sim.hero.id,hp:sim.hero.hp,stacks:sim.hero.stacks,x:sim.hero.x,z:sim.hero.z,revive:sim.hero.revive},running,mode:mode?.type||null,saveFailed,threeRevision:THREE.REVISION,renderCalls:renderer.info.render.calls,combatEffects:combatFx.stats(),combatOverlay:combatOverlay.stats(),droppedDamageRecords:sim.damageFeed.dropped});
