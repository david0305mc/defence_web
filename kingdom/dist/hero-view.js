import * as THREE from './vendor/three.module.js';
import {CONFIG as C} from './config.js';
const H=C.hero,world=v=>(v-12)*C.cellSize;
// Code-native original stone guardian, rendered in bounded instance batches.
const PARTS=[
  [-.17,.24,0,.19,.46,.22,0x394b50,'leftLeg'],[.17,.24,0,.19,.46,.22,0x394b50,'rightLeg'],
  [0,.74,0,.53,.58,.32,0x425d61],[0,.65,.18,.35,.16,.08,0xc79950],
  [-.4,1.04,0,.28,.24,.4,0xc79950],[.4,1.04,0,.28,.24,.4,0xc79950],
  [-.4,.79,0,.19,.4,.2,0x607371],[.4,.79,0,.19,.4,.2,0x607371],
  [0,1.28,0,.38,.38,.34,0x7e918a],[0,1.21,.21,.25,.21,.17,0xd1b678],
  [-.11,1.33,.19,.1,.055,.035,0x9affdf],[.11,1.33,.19,.1,.055,.035,0x9affdf],
  [0,1.52,0,.48,.12,.4,0x3b5057],[0,.95,.21,.17,.19,.07,0x73d9c2],
  [-.49,.78,.16,.27,.36,.09,0xab864d],
  [.58,.84,.17,.07,1.55,.07,0x6d5340,'weapon'],[.58,1.5,.17,.65,.2,.16,0xd4b267,'weapon'],[.8,1.59,.17,.16,.27,.15,0xe4c786,'weapon']
];
export class HeroView {
  constructor(scene){this.root=new THREE.Object3D();this.part=new THREE.Object3D();this.matrix=new THREE.Matrix4();this.color=new THREE.Color();
    const batch=(g,count)=>{const m=new THREE.InstancedMesh(g,new THREE.MeshStandardMaterial({color:0xffffff,roughness:.8}),count);m.count=0;m.frustumCulled=false;m.instanceMatrix.setUsage(THREE.DynamicDrawUsage);scene.add(m);return m;};
    this.body=batch(new THREE.BoxGeometry(1,1,1),PARTS.length);this.horns=batch(new THREE.ConeGeometry(.13,.48,5),2);this.flames=batch(new THREE.ConeGeometry(.1,.35,4),24);
    const ring=(color,opacity,disc=false)=>{const m=new THREE.Mesh(disc?new THREE.CircleGeometry(1,64):new THREE.RingGeometry(.94,1,64),new THREE.MeshBasicMaterial({color,transparent:true,opacity,side:THREE.DoubleSide,depthWrite:false}));m.rotation.x=-Math.PI/2;m.visible=false;scene.add(m);return m;};
    this.feet=ring(0x87f0d4,.9);this.zone=ring(0x9d67cb,.23,true);this.zoneEdge=ring(0xddd1ff,.9);this.aura=ring(0xe8c567,.32,true);this.wither=ring(0xbb74e0,.9);this.impact=ring(0xffe39c,.95);
    const bar=(color,w,h)=>{const m=new THREE.Mesh(new THREE.PlaneGeometry(w,h),new THREE.MeshBasicMaterial({color,depthTest:false}));m.renderOrder=11;scene.add(m);return m;};this.healthBack=bar(0x203e39,1.2,.12);this.health=bar(0x8ce6b9,1.16,.075);
    this.pathPoints=new Float32Array(C.size*C.size*6);const geometry=new THREE.BufferGeometry();geometry.setAttribute('position',new THREE.BufferAttribute(this.pathPoints,3).setUsage(THREE.DynamicDrawUsage));this.path=new THREE.LineSegments(geometry,new THREE.LineBasicMaterial({color:0x95f3d3,transparent:true,opacity:.8,depthTest:false}));this.path.frustumCulled=false;this.path.renderOrder=6;scene.add(this.path);
  }
  place(m,x,z,r){m.position.set(world(x),.7,world(z));m.scale.setScalar(r*C.cellSize);}
  update(sim,camera){const h=sim.hero,u=sim.units,time=sim.time,dead=h.hp<=0,age=time-h.deathAt,visible=h.enabled&&(!dead||age<.9),scale=1.45*(h.rTime>0?1.5:1),phase=time*11;
    this.body.count=visible?PARTS.length:0;this.horns.count=visible?2:0;this.feet.visible=h.enabled&&!dead;this.health.visible=this.healthBack.visible=this.feet.visible;
    if(visible){const strike=time-h.lastAttack,swing=strike>=0&&strike<.5?Math.sin(strike/.5*Math.PI):0,hit=time-h.lastHit<.18;
      this.root.position.set(world(h.x),.34+(h.moving?Math.abs(Math.sin(phase))*.07:0),world(h.z));this.root.rotation.set(dead?Math.min(Math.PI/2,age*4):hit?.12:0,h.facing,0);this.root.scale.setScalar(scale*(dead?Math.max(.2,1-age*.5):1));this.root.updateMatrix();
      for(let i=0;i<PARTS.length;i++){const [x,y,z,w,height,d,c,kind]=PARTS[i];this.part.position.set(x,y,z+(kind==='weapon'?swing*.3:0));this.part.rotation.set(kind==='weapon'?-swing*1.25:kind==='leftLeg'&&h.moving?Math.sin(phase)*.5:kind==='rightLeg'&&h.moving?-Math.sin(phase)*.5:0,0,0);this.part.scale.set(w,height,d);this.part.updateMatrix();this.matrix.multiplyMatrices(this.root.matrix,this.part.matrix);this.body.setMatrixAt(i,this.matrix);this.color.setHex(hit?0xffe9d0:kind==='weapon'&&(h.qReady>0||time-h.lastEmpowered<.3)?0xffe999:c);this.body.setColorAt(i,this.color);}
      for(let i=0;i<2;i++){this.part.position.set(i? .29:-.29,1.7,0);this.part.rotation.set(0,0,i?-.3:.3);this.part.scale.setScalar(1);this.part.updateMatrix();this.matrix.multiplyMatrices(this.root.matrix,this.part.matrix);this.horns.setMatrixAt(i,this.matrix);this.color.setHex(0xc99d54);this.horns.setColorAt(i,this.color);}
    }
    for(const m of [this.body,this.horns]){m.instanceMatrix.needsUpdate=true;if(m.instanceColor)m.instanceColor.needsUpdate=true;}
    this.place(this.feet,h.x,h.z,h.rTime>0?.85:.6);for(const m of [this.healthBack,this.health]){m.position.set(world(h.x),.35+2.05*scale,world(h.z));m.quaternion.copy(camera.quaternion);}this.health.scale.x=Math.max(0,h.hp/h.maxHp);
    this.zone.visible=this.zoneEdge.visible=h.enabled&&h.zone.remaining>0;this.place(this.zone,h.zone.x,h.zone.z,H.e.radius);this.place(this.zoneEdge,h.zone.x,h.zone.z,H.e.radius);this.zoneEdge.rotation.z=time*.35;
    this.aura.visible=h.enabled&&!dead&&h.rTime>0;this.place(this.aura,h.x,h.z,H.r.radius);this.aura.material.opacity=.18+Math.sin(time*8)*.04;
    const wi=h.wTarget;this.wither.visible=h.enabled&&wi>=0&&u.active[wi]&&u.generation[wi]===h.wGeneration&&u.wither[wi]>0;if(this.wither.visible){this.place(this.wither,u.x[wi],u.z[wi],u.boss[wi]?.9:.5);this.wither.rotation.z=time*2;}
    const impactAge=time-h.lastEmpowered;this.impact.visible=h.enabled&&impactAge>=0&&impactAge<.5;if(this.impact.visible){this.place(this.impact,h.impactX??h.x,h.impactZ??h.z,.3+impactAge*2);this.impact.material.opacity=1-impactAge*2;}
    let count=0;for(let group=0;group<2;group++){if(group===0&&!this.aura.visible||group===1&&!this.zone.visible)continue;const x=group?h.zone.x:h.x,z=group?h.zone.z:h.z,r=group?H.e.radius:H.r.radius;for(let j=0;j<12;j++){const angle=j*Math.PI/6+time*(group?-.5:1.8),lift=(time*1.6+j*.27)%1;this.part.position.set(world(x+Math.sin(angle)*r*.82),.7+lift,world(z+Math.cos(angle)*r*.82));this.part.rotation.set(0,angle,.2);this.part.scale.setScalar(1-lift*.5);this.part.updateMatrix();this.flames.setMatrixAt(count,this.part.matrix);this.color.setHex(group?0xc3a1f5:0xf1cc78);this.flames.setColorAt(count++,this.color);}}
    this.flames.count=count;this.flames.instanceMatrix.needsUpdate=true;if(this.flames.instanceColor)this.flames.instanceColor.needsUpdate=true;
    this.path.visible=h.enabled&&!dead&&time<h.pathUntil;let points=0;if(this.path.visible){let i=Math.round(h.z)*C.size+Math.round(h.x);for(let steps=0;steps<C.size*C.size&&h.field[i]>0;steps++){const x=i%C.size,z=Math.floor(i/C.size);let next=i;for(const [dx,dz] of [[1,0],[-1,0],[0,1],[0,-1]]){const nx=x+dx,nz=z+dz,j=nz*C.size+nx;if(nx>=0&&nz>=0&&nx<C.size&&nz<C.size&&h.field[j]>=0&&h.field[j]<h.field[next])next=j;}if(next===i)break;this.pathPoints.set([world(x),.72,world(z),world(next%C.size),.72,world(Math.floor(next/C.size))],points*3);points+=2;i=next;}this.path.geometry.setDrawRange(0,points);this.path.geometry.attributes.position.needsUpdate=true;}
  }
}
