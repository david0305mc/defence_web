import * as THREE from './vendor/three.module.js';
import {CONFIG as C} from './config.js';
import {DUELIST_PARTS as DUELIST,RANGER_PARTS as RANGER,DUELIST_LENSES,heroBodyGeometry} from './hero-models.js';
import {HeroEffects} from './hero-effects.js';
const H=C.hero,world=v=>(v-12)*C.cellSize;
// Code-native original stone guardian, rendered in bounded instance batches.
const PARTS=[
  [-.17,.38,0,.19,.26,.22,0x394b50,'leftThigh'],[.17,.38,0,.19,.26,.22,0x394b50,'rightThigh'],
  [-.17,.15,0,.18,.24,.2,0x394b50,'leftShin'],[.17,.15,0,.18,.24,.2,0x394b50,'rightShin'],
  [-.17,.055,.07,.23,.11,.34,0x31434a,'leftBoot'],[.17,.055,.07,.23,.11,.34,0x31434a,'rightBoot'],
  [0,.74,0,.53,.58,.32,0x425d61],[0,.65,.18,.35,.16,.08,0xc79950],
  [-.4,1.04,0,.28,.24,.4,0xc79950],[.4,1.04,0,.28,.24,.4,0xc79950],
  [-.4,.79,0,.19,.4,.2,0x607371,'leftArm'],[.4,.79,0,.19,.4,.2,0x607371,'rightArm'],
  [0,1.28,0,.38,.38,.34,0x7e918a],[0,1.21,.21,.25,.21,.17,0xd1b678],
  [-.11,1.33,.19,.1,.055,.035,0x9affdf],[.11,1.33,.19,.1,.055,.035,0x9affdf],
  [0,1.52,0,.48,.12,.4,0x3b5057],[0,.95,.21,.17,.19,.07,0x73d9c2],
  [-.49,.78,.16,.27,.36,.09,0xab864d,'leftArm'],
  [.58,.84,.17,.07,1.55,.07,0x6d5340,'weapon'],[.58,1.5,.17,.65,.2,.16,0xd4b267,'weapon'],[.8,1.59,.17,.16,.27,.15,0xe4c786,'weapon']
];
export class HeroView {
  constructor(scene){this.root=new THREE.Object3D();this.part=new THREE.Object3D();this.matrix=new THREE.Matrix4();this.color=new THREE.Color();
    this.torso=new THREE.Object3D();this.arm=new THREE.Object3D();this.leg=new THREE.Object3D();this.knee=new THREE.Object3D();this.jointMatrix=new THREE.Matrix4();this.limbMatrix=new THREE.Matrix4();this.poseTime=0;this.gait=0;this.walkBlend=0;this.displayX=NaN;this.displayZ=NaN;this.displayFacing=0;this.displayScale=1.45;this.previousDead=false;this.bladeBase=new THREE.Vector3();this.bladeTip=new THREE.Vector3();this.echoMatrix=new THREE.Matrix4();
    const batch=(g,count)=>{const m=new THREE.InstancedMesh(g,new THREE.MeshStandardMaterial({color:0xffffff,roughness:.8}),count);m.count=0;m.frustumCulled=false;m.instanceMatrix.setUsage(THREE.DynamicDrawUsage);scene.add(m);return m;};
    const capacity=Math.max(PARTS.length,DUELIST.length,RANGER.length);this.body=batch(heroBodyGeometry(),capacity);this.body.material.roughness=.58;this.body.material.metalness=.25;this.lenses=batch(new THREE.SphereGeometry(1,8,6),7);this.lenses.material=new THREE.MeshBasicMaterial({color:0x7fff9f});this.echoes=batch(this.body.geometry,capacity*3);this.echoes.material=new THREE.MeshBasicMaterial({transparent:true,opacity:.13,blending:THREE.AdditiveBlending,depthWrite:false});this.effects=new HeroEffects(scene);this.horns=batch(new THREE.ConeGeometry(.13,.48,5),2);this.flames=batch(new THREE.ConeGeometry(.1,.35,4),24);
    const ring=(color,opacity,disc=false)=>{const m=new THREE.Mesh(disc?new THREE.CircleGeometry(1,64):new THREE.RingGeometry(.94,1,64),new THREE.MeshBasicMaterial({color,transparent:true,opacity,side:THREE.DoubleSide,depthWrite:false}));m.rotation.x=-Math.PI/2;m.visible=false;scene.add(m);return m;};
    this.feet=ring(0x87f0d4,.9);this.zone=ring(0x9d67cb,.23,true);this.zoneEdge=ring(0xddd1ff,.9);this.aura=ring(0xe8c567,.32,true);this.wither=ring(0xbb74e0,.9);this.impact=ring(0xffe39c,.95);
    const bar=(color,w,h)=>{const m=new THREE.Mesh(new THREE.PlaneGeometry(w,h),new THREE.MeshBasicMaterial({color,depthTest:false}));m.renderOrder=11;scene.add(m);return m;};this.healthBack=bar(0x203e39,1.2,.12);this.health=bar(0x8ce6b9,1.16,.075);
    this.pathPoints=new Float32Array(C.size*C.size*6);const geometry=new THREE.BufferGeometry();geometry.setAttribute('position',new THREE.BufferAttribute(this.pathPoints,3).setUsage(THREE.DynamicDrawUsage));this.path=new THREE.LineSegments(geometry,new THREE.LineBasicMaterial({color:0x95f3d3,transparent:true,opacity:.8,depthTest:false}));this.path.frustumCulled=false;this.path.renderOrder=6;scene.add(this.path);
  }
  place(m,x,z,r){m.position.set(world(x),.7,world(z));m.scale.setScalar(r*C.cellSize);}
  update(sim,camera,dt=1/60){const h=sim.hero,u=sim.units,dead=h.hp<=0,H=h.config,parts=h.id==='duelist'?DUELIST:h.id==='ranger'?RANGER:PARTS;dt=Math.max(0,Math.min(.1,dt));
    const qAge=sim.time-h.skillCasts.q.at,wAge=sim.time-h.skillCasts.w.at,eAge=sim.time-h.skillCasts.e.at,rAge=sim.time-h.skillCasts.r.at,duelistQ=!dead&&!h.marching&&h.id==='duelist'&&qAge>=0&&qAge<C.heroPresentation.duelistQ,rangerQ=!dead&&!h.marching&&h.id==='ranger'&&qAge>=0&&qAge<C.heroPresentation.rangerQ,meditate=!dead&&h.id==='duelist'&&h.wTime>0,heavy=!dead&&!h.marching&&h.id==='ranger'&&eAge>=0&&eAge<.4;
    const castPulse=!dead&&!h.marching&&eAge>=0&&eAge<.5?Math.sin(eAge/.5*Math.PI):0,reloadPulse=!dead&&!h.marching&&wAge>=0&&wAge<.55?Math.sin(wAge/.55*Math.PI):0,awakenPulse=!dead&&!h.marching&&rAge>=0&&rAge<.7?Math.sin(rAge/.7*Math.PI):0;
    const reset=this.heroId!==h.id||!Number.isFinite(this.displayX)||this.previousDead&&!dead||Math.hypot(h.x-this.displayX,h.z-this.displayZ)>3;
    if(reset){this.displayX=h.x;this.displayZ=h.z;this.displayFacing=h.facing;this.poseTime=sim.time;this.gait=0;this.walkBlend=0;}
    this.heroId=h.id;this.previousDead=dead;this.poseTime=Math.max(sim.time,Math.min(sim.time+C.tick,this.poseTime+dt));const time=this.poseTime,age=time-h.deathAt,visible=h.enabled&&(!dead||age<.9),blend=1-Math.exp(-18*dt),oldX=this.displayX,oldZ=this.displayZ;
    this.displayX+=(h.x-this.displayX)*blend;this.displayZ+=(h.z-this.displayZ)*blend;
    const strike=time-h.lastAttack,windup=h.attackWindup||H.windup,recovery=C.heroPresentation.recovery,attackPose=!dead&&!h.marching&&strike>=0&&strike<windup+recovery;
    let desired=attackPose?h.attackFacing:h.facing;if(duelistQ||rangerQ)desired=h.skillCasts.q.facing;if(heavy)desired=h.skillCasts.e.facing;
    const turn=Math.atan2(Math.sin(desired-this.displayFacing),Math.cos(desired-this.displayFacing)),limit=C.heroPresentation.turnRate*dt;this.displayFacing+=Math.max(-limit,Math.min(limit,turn*(1-Math.exp(-14*dt))));
    if(rangerQ){const p=Math.min(1,qAge/.28),t=p*p*(3-2*p);this.displayX=h.skillCasts.q.x+(h.skillCasts.q.endX-h.skillCasts.q.x)*t;this.displayZ=h.skillCasts.q.z+(h.skillCasts.q.endZ-h.skillCasts.q.z)*t;}
    this.displayScale+=(1.45*(h.id==='guardian'&&h.rTime>0?1.5:1)-this.displayScale)*(1-Math.exp(-12*dt));const scale=this.displayScale;
    this.gait+=Math.hypot(this.displayX-oldX,this.displayZ-oldZ)*C.cellSize*4;this.walkBlend+=((h.moving&&!dead?1:0)-this.walkBlend)*(1-Math.exp(-16*dt));const phase=this.gait;
    this.body.count=visible?parts.length:0;this.lenses.count=visible&&h.id==='duelist'?7:0;this.echoes.count=0;this.horns.count=visible&&h.id==='guardian'?2:0;this.feet.visible=h.enabled&&!dead;this.health.visible=this.healthBack.visible=this.feet.visible;
    if(visible){const hit=time-h.lastHit<.18,smooth=v=>{v=Math.max(0,Math.min(1,v));return v*v*(3-2*v);};
      let swing=0;if(attackPose){if(strike<windup*.72)swing=-1.1*smooth(strike/(windup*.72));else if(strike<windup)swing=-1.1+2.4*smooth((strike-windup*.72)/(windup*.28));else swing=1.3*(1-smooth((strike-windup)/recovery));}
      if(h.id==='ranger')swing=-.12+(attackPose?.22*Math.sin(Math.min(1,strike/(windup+recovery))*Math.PI):0);
      if(h.id==='duelist'&&castPulse)swing=-1.2*castPulse;
      if(h.id==='guardian'&&castPulse)swing=-.8+1.8*castPulse;
      if(awakenPulse)swing-=.5*awakenPulse;
      if(heavy)swing=-.25+.35*Math.sin(eAge/.4*Math.PI);if(duelistQ)swing=-.65+Math.sin(qAge/C.heroPresentation.duelistQ*Math.PI)*1.6;if(meditate)swing=-1.05;
      const stride=meditate||rangerQ?0:Math.sin(phase)*.52*this.walkBlend,bob=(1-Math.cos(phase*2))*.018*this.walkBlend,roll=rangerQ?-Math.PI*2*smooth(qAge/C.heroPresentation.rangerQ):0;
      this.root.position.set(world(this.displayX),.34+bob+(dead?0:Math.sin(time*2)*.008)+(meditate?-.13:0)+.8*scale*(1-Math.cos(roll))+(rangerQ?Math.sin(Math.PI*qAge/C.heroPresentation.rangerQ)*.15:0),world(this.displayZ));
      // Rotate around the torso center so the tumble never drives the head underground.
      this.root.position.x-=Math.sin(this.displayFacing)*.8*scale*Math.sin(roll);this.root.position.z-=Math.cos(this.displayFacing)*.8*scale*Math.sin(roll);
      this.root.rotation.set(dead?smooth(age/.65)*Math.PI/2:roll,this.displayFacing,0,'YXZ');this.root.scale.setScalar(scale*(dead?Math.max(.2,1-age*.5):1));this.root.updateMatrix();
      this.torso.position.set(0,.6,0);this.torso.rotation.set(meditate?0:hit?-.1:Math.max(0,swing)*.12+(h.rTime>0&&h.moving?.15:0),duelistQ?qAge/C.heroPresentation.duelistQ*Math.PI*2:-swing*.13,Math.sin(phase)*.035*this.walkBlend);this.torso.updateMatrix();this.jointMatrix.multiplyMatrices(this.root.matrix,this.torso.matrix);
      for(let i=0;i<parts.length;i++){const [x,y,z,w,height,d,c,kind='']=parts[i];let parent=this.jointMatrix,px=x,py=y-.6,pz=z;
        if(/Thigh|Shin|Boot/.test(kind)){const left=kind.startsWith('left'),angle=left?stride:-stride;this.leg.position.set(x,.5,0);this.leg.rotation.set(meditate?-.85:angle,0,meditate?(left?-.8:.8):0);this.leg.updateMatrix();this.limbMatrix.multiplyMatrices(this.root.matrix,this.leg.matrix);px=0;py=y-.5;parent=this.limbMatrix;
          if(!kind.endsWith('Thigh')){this.knee.position.set(0,-.24,0);this.knee.rotation.set(meditate?1.65:-Math.max(0,Math.sin(phase+(left?0:Math.PI)))*.65*this.walkBlend,0,0);this.knee.updateMatrix();this.limbMatrix.multiply(this.knee.matrix);py=y-.26;}
        }else if(kind==='weapon'||kind==='rightArm'||kind==='leftArm'){const right=kind!=='leftArm';this.arm.position.set(right?.4:-.4,.44,0);this.arm.rotation.set(right?swing-stride*.3:reloadPulse?-1.25*reloadPulse:-swing*.25+stride*.45,0,meditate?(right?-.55:.55):duelistQ?(right?-.9:.5):(right?-.08:.08)+(right?-1:1)*awakenPulse*.4);this.arm.updateMatrix();this.limbMatrix.multiplyMatrices(this.jointMatrix,this.arm.matrix);parent=this.limbMatrix;px=x-(right?.4:-.4);py=y-1.04;}
        this.part.position.set(px,py,pz);this.part.rotation.set((parts[i][8]||0)+(kind.startsWith('cape')?-.15-this.walkBlend*.25-awakenPulse*.5+Math.sin(time*5+x*3)*.1:0),parts[i][9]||0,(parts[i][10]||0)+(kind==='hair'?Math.sin(time*4)*.07:0));this.part.scale.set(w,height,d);this.part.updateMatrix();this.matrix.multiplyMatrices(parent,this.part.matrix);this.body.setMatrixAt(i,this.matrix);if(i===19)this.bladeBase.setFromMatrixPosition(this.matrix);if(i===20)this.bladeTip.set(0,.5,0).applyMatrix4(this.matrix);this.color.setHex(hit?0xffe9d0:kind==='weapon'&&(h.qReady>0||h.eTime>0||h.id==='ranger'&&h.wTime>0||time-h.lastEmpowered<.3)?0xffe999:c);this.body.setColorAt(i,this.color);}
      for(let j=0;j<this.lenses.count;j++){const p=DUELIST_LENSES[j];this.part.position.set(p[0],p[1]-.6,p[2]);this.part.rotation.set(0,0,0);this.part.scale.set(.047,.047,.035);this.part.updateMatrix();this.matrix.multiplyMatrices(this.jointMatrix,this.part.matrix);this.lenses.setMatrixAt(j,this.matrix);}
      if(duelistQ||rangerQ||h.rTime>0&&h.moving){const c=h.id==='ranger'?0xafb8e9:0xffe080;this.color.setHex(c);for(let echo=0;echo<3;echo++)for(let j=0;j<parts.length;j++){this.body.getMatrixAt(j,this.echoMatrix);const back=.28*(echo+1);this.echoMatrix.elements[12]-=Math.sin(this.displayFacing)*back;this.echoMatrix.elements[14]-=Math.cos(this.displayFacing)*back;this.echoes.setMatrixAt(this.echoes.count,this.echoMatrix);this.echoes.setColorAt(this.echoes.count++,this.color);}}
      for(let i=0;i<2;i++){this.part.position.set(i? .29:-.29,1.1,0);this.part.rotation.set(0,0,i?-.3:.3);this.part.scale.setScalar(1);this.part.updateMatrix();this.matrix.multiplyMatrices(this.jointMatrix,this.part.matrix);this.horns.setMatrixAt(i,this.matrix);this.color.setHex(0xc99d54);this.horns.setColorAt(i,this.color);}
    }
    for(const m of [this.body,this.horns,this.lenses,this.echoes]){m.instanceMatrix.needsUpdate=true;if(m.instanceColor)m.instanceColor.needsUpdate=true;}
    if(visible)this.body.computeBoundingSphere();
    this.place(this.feet,this.displayX,this.displayZ,h.rTime>0?.85:.6);for(const m of [this.healthBack,this.health]){m.position.set(world(this.displayX),.35+2.05*scale,world(this.displayZ));m.quaternion.copy(camera.quaternion);}this.health.scale.x=Math.max(0,h.hp/h.maxHp);
    this.zone.visible=this.zoneEdge.visible=h.enabled&&h.id==='guardian'&&h.zone.remaining>0;this.place(this.zone,h.zone.x,h.zone.z,H.e.radius??1);this.place(this.zoneEdge,h.zone.x,h.zone.z,H.e.radius??1);this.zoneEdge.rotation.z=time*.35;
    this.aura.visible=h.enabled&&!dead&&(h.rTime>0||h.wTime>0||h.eTime>0);this.aura.material.color.setHex(h.id==='duelist'&&h.wTime>0?0x78e5ac:h.id==='ranger'?0xb5a1ed:0xe8c567);this.place(this.aura,h.x,h.z,H.r.radius??.85);this.aura.material.opacity=.18+Math.sin(time*8)*.04;
    const wi=h.wTarget;this.wither.visible=h.enabled&&wi>=0&&u.active[wi]&&u.generation[wi]===h.wGeneration&&u.wither[wi]>0;if(this.wither.visible){this.place(this.wither,u.x[wi],u.z[wi],u.boss[wi]?.9:.5);this.wither.rotation.z=time*2;}
    const impactAge=time-h.lastEmpowered;this.impact.visible=h.enabled&&h.id==='guardian'&&impactAge>=0&&impactAge<.5;if(this.impact.visible){this.place(this.impact,h.impactX??h.x,h.impactZ??h.z,h.id==='duelist'?H.q.radius*(.4+impactAge):.3+impactAge*2);this.impact.material.opacity=1-impactAge*2;}
    let count=0;for(let group=0;group<2;group++){if(group===0&&(!this.aura.visible||h.id!=='guardian')||group===1&&!this.zone.visible)continue;const x=group?h.zone.x:h.x,z=group?h.zone.z:h.z,r=group?H.e.radius:H.r.radius??.85;for(let j=0;j<12;j++){const angle=j*Math.PI/6+time*(group?-.5:1.8),lift=(time*1.6+j*.27)%1;this.part.position.set(world(x+Math.sin(angle)*r*.82),.7+lift,world(z+Math.cos(angle)*r*.82));this.part.rotation.set(0,angle,.2);this.part.scale.setScalar(1-lift*.5);this.part.updateMatrix();this.flames.setMatrixAt(count,this.part.matrix);this.color.setHex(group?0xc3a1f5:0xf1cc78);this.flames.setColorAt(count++,this.color);}}
    const shotAge=time-h.lastShot;
    if(h.id==='ranger'&&h.enabled&&shotAge>=0&&shotAge<.22){const t=Math.min(1,shotAge/.22),dx=h.shotX-h.shotStartX,dz=h.shotZ-h.shotStartZ;this.part.position.set(world(h.shotStartX+dx*t),1.65,world(h.shotStartZ+dz*t));this.part.rotation.set(Math.PI/2,0,-Math.atan2(dx,dz));this.part.scale.set(.65,2.3,.65);this.part.updateMatrix();this.flames.setMatrixAt(count,this.part.matrix);this.color.setHex(0xdfd5ff);this.flames.setColorAt(count++,this.color);}
    this.flames.count=count;this.flames.instanceMatrix.needsUpdate=true;if(this.flames.instanceColor)this.flames.instanceColor.needsUpdate=true;
    this.effects.update(sim,time,this.displayX,this.displayZ,this.displayFacing,this.bladeBase,this.bladeTip);
    this.path.visible=h.enabled&&!dead&&time<h.pathUntil;let points=0;if(this.path.visible){let i=Math.round(h.z)*C.size+Math.round(h.x);for(let steps=0;steps<C.size*C.size&&h.field[i]>0;steps++){const x=i%C.size,z=Math.floor(i/C.size);let next=i;for(const [dx,dz] of [[1,0],[-1,0],[0,1],[0,-1]]){const nx=x+dx,nz=z+dz,j=nz*C.size+nx;if(nx>=0&&nz>=0&&nx<C.size&&nz<C.size&&h.field[j]>=0&&h.field[j]<h.field[next])next=j;}if(next===i)break;this.pathPoints.set([world(x),.72,world(z),world(next%C.size),.72,world(Math.floor(next/C.size))],points*3);points+=2;i=next;}this.path.geometry.setDrawRange(0,points);this.path.geometry.attributes.position.needsUpdate=true;}
  }
}
