import * as THREE from './vendor/three.module.js';
import {CONFIG as C} from './config.js';
import {upgradeStyle} from './growth-style.js';
const world=v=>(v-12)*C.cellSize;
export class InfantryView {
  constructor(scene){
    this.root=new THREE.Object3D();this.part=new THREE.Object3D();this.matrix=new THREE.Matrix4();this.color=new THREE.Color();this.batches={};
    const specs={body:[new THREE.BoxGeometry(.29,.4,.23),0xffffff],head:[new THREE.IcosahedronGeometry(.17,0),0xd8c2a0],helmet:[new THREE.CylinderGeometry(.19,.2,.14,6),0xffffff],legs:[new THREE.BoxGeometry(.1,.24,.12),0x465344],sword:[new THREE.BoxGeometry(.055,.65,.055),0xdce3d5],shield:[new THREE.BoxGeometry(.25,.32,.07),0x6b8b6d],healthBack:[new THREE.PlaneGeometry(.65,.075),0x354634],health:[new THREE.PlaneGeometry(.62,.05),0xa3df86]};
    for(const [name,[geometry,color]] of Object.entries(specs)){const health=name.startsWith('health'),material=health?new THREE.MeshBasicMaterial({color,depthTest:false}):new THREE.MeshStandardMaterial({color,roughness:.9});const m=new THREE.InstancedMesh(geometry,material,C.infantry.capacity*(name==='legs'?2:1));m.count=0;m.frustumCulled=false;m.instanceMatrix.setUsage(THREE.DynamicDrawUsage);if(health)m.renderOrder=9;scene.add(m);this.batches[name]=m;}
    this.points=new Float32Array(C.infantry.capacity*C.size*C.size*6);const geometry=new THREE.BufferGeometry();geometry.setAttribute('position',new THREE.BufferAttribute(this.points,3).setUsage(THREE.DynamicDrawUsage));this.path=new THREE.LineSegments(geometry,new THREE.LineBasicMaterial({color:0xffedab,transparent:true,opacity:.8,depthTest:false}));this.path.frustumCulled=false;this.path.renderOrder=6;scene.add(this.path);
  }
  put(name,index,x,y,z,rx=0,scaleX=1){this.part.position.set(x,y,z);this.part.rotation.set(rx,0,0);this.part.scale.set(scaleX,1,1);this.part.updateMatrix();this.matrix.multiplyMatrices(this.root.matrix,this.part.matrix);this.batches[name].setMatrixAt(index,this.matrix);}
  update(sim,camera){let count=0,healthCount=0;const f=sim.infantry;
    for(const a of f.soldiers){if(!a.barracksId)continue;const dead=a.hp<=0,deathAge=sim.time-a.deathAt;if(dead&&deathAge>.8)continue;
      const b=sim.buildingLookup.get(a.barracksId);if(!b)continue;const phase=sim.time*13+a.slot,bob=a.moving?Math.abs(Math.sin(phase))*.045:0,age=sim.time-a.lastAttack,swing=age>=0&&age<.4?Math.sin(age/.4*Math.PI):0,hit=sim.time-a.lastHit<.18;
      this.root.position.set(world(a.x),.35+bob-(dead?Math.min(.3,deathAge*.4):0),world(a.z));this.root.rotation.set(dead?Math.min(Math.PI/2,deathAge*5):hit?.15:0,a.facing,0);this.root.scale.setScalar(dead?Math.max(.1,1-deathAge*.6):1);this.root.updateMatrix();
      this.put('body',count,0,.4,0);this.put('head',count,0,.74,0);this.put('helmet',count,0,.86,0);
      this.put('legs',count*2,-.09,.12,0,a.moving?Math.sin(phase)*.55:0);this.put('legs',count*2+1,.09,.12,0,a.moving?-Math.sin(phase)*.55:0);
      this.put('sword',count,.24,.53-swing*.09,swing*.28,-swing*1.4);this.put('shield',count,-.23,.46,.15);
      this.color.setHex(hit?0xffe5c1:upgradeStyle(b.level).color);this.batches.helmet.setColorAt(count,this.color);this.color.setHex(hit?0xffe5c1:0x526f68);this.batches.body.setColorAt(count,this.color);
      if(!dead&&(a.hp<a.maxHp||sim.time-a.lastHit<2)){this.part.position.set(world(a.x),1.58,world(a.z));this.part.quaternion.copy(camera.quaternion);this.part.scale.set(1,1,1);this.part.updateMatrix();this.batches.healthBack.setMatrixAt(healthCount,this.part.matrix);this.part.scale.x=a.hp/a.maxHp;this.part.updateMatrix();this.batches.health.setMatrixAt(healthCount++,this.part.matrix);}
      count++;
    }
    for(const [name,m] of Object.entries(this.batches)){m.count=name.startsWith('health')?healthCount:name==='legs'?count*2:count;m.instanceMatrix.needsUpdate=true;if(m.instanceColor)m.instanceColor.needsUpdate=true;}
    this.path.visible=sim.time<f.pathUntil;let points=0;if(this.path.visible){for(const [id] of f.squads){const a=f.soldiers.find(a=>a.barracksId===id&&a.hp>0);if(!a)continue;let i=Math.round(a.z)*C.size+Math.round(a.x);for(let steps=0;steps<C.size*C.size&&f.field[i]>0;steps++){const x=i%C.size,z=Math.floor(i/C.size);let next=i;for(const [dx,dz] of [[1,0],[-1,0],[0,1],[0,-1]]){const nx=x+dx,nz=z+dz,j=nz*C.size+nx;if(nx>=0&&nz>=0&&nx<C.size&&nz<C.size&&f.field[j]>=0&&f.field[j]<f.field[next])next=j;}if(next===i)break;this.points.set([world(x),.68,world(z),world(next%C.size),.68,world(Math.floor(next/C.size))],points*3);points+=2;i=next;}}this.path.geometry.setDrawRange(0,points);this.path.geometry.attributes.position.needsUpdate=true;this.path.material.opacity=Math.min(.85,(f.pathUntil-sim.time)*.5);}
  }
}
