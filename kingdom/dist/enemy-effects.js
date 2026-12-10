import * as THREE from './vendor/three.module.js';
import {CONFIG as C} from './config.js';

// Simulation owns warnings and flights. Three fixed batches only read their state.
export class EnemyEffects {
  constructor(scene){
    const material=new THREE.MeshBasicMaterial({color:0xffffff,transparent:true,opacity:.85,depthWrite:false,depthTest:false,side:THREE.DoubleSide});
    this.rings=new THREE.InstancedMesh(new THREE.RingGeometry(.9,1,32).rotateX(-Math.PI/2),material,C.capacity);
    this.fill=new THREE.InstancedMesh(new THREE.CircleGeometry(1,32).rotateX(-Math.PI/2),material.clone(),C.capacity);this.fill.material.opacity=.22;
    this.stones=new THREE.InstancedMesh(new THREE.DodecahedronGeometry(.23,0),new THREE.MeshStandardMaterial({color:0x676058,roughness:1}),C.enemyProjectileCapacity);
    this.temp=new THREE.Object3D();this.color=new THREE.Color();
    for(const mesh of [this.rings,this.fill,this.stones]){mesh.count=0;mesh.frustumCulled=false;mesh.instanceMatrix.setUsage(THREE.DynamicDrawUsage);scene.add(mesh);}
    this.rings.renderOrder=6;this.fill.renderOrder=5;
    this.rings.setColorAt(0,this.color);this.fill.setColorAt(0,this.color);
  }
  update(sim){const u=sim.units,t=this.temp;let warnings=0,stones=0;
    if(sim.state==='battle')for(let i=0;i<C.capacity;i++)if(u.active[i]&&!u.role[i]&&u.cast[i]>0){
      const boss=!!u.boss[i],duration=boss?C.bossSlam.windup:C.rangedMonster.windup,r=(boss?C.bossSlam.radius:.8)*C.cellSize,progress=Math.max(0,Math.min(1,1-u.cast[i]/duration));
      t.position.set((u.castX[i]-12)*C.cellSize,.16,(u.castZ[i]-12)*C.cellSize);t.rotation.set(0,0,0);t.scale.setScalar(r);t.updateMatrix();this.rings.setMatrixAt(warnings,t.matrix);
      t.scale.setScalar(r*(.15+.85*progress));t.updateMatrix();this.fill.setMatrixAt(warnings,t.matrix);this.color.setHex(boss?0xe63d24:0xc67718);this.rings.setColorAt(warnings,this.color);this.fill.setColorAt(warnings++,this.color);
    }
    if(sim.state==='battle')for(const p of sim.stones)if(p.active){const progress=Math.min(1,p.age/C.rangedMonster.flight);t.position.set((p.fromX+(p.x-p.fromX)*progress-12)*C.cellSize,1.3+Math.sin(progress*Math.PI)*2.6,(p.fromZ+(p.z-p.fromZ)*progress-12)*C.cellSize);t.rotation.set(progress*6,progress*4,0);t.scale.setScalar(1);t.updateMatrix();this.stones.setMatrixAt(stones++,t.matrix);}
    this.rings.count=this.fill.count=warnings;this.stones.count=stones;
    for(const mesh of [this.rings,this.fill,this.stones])mesh.instanceMatrix.needsUpdate=true;
    this.rings.instanceColor.needsUpdate=true;this.fill.instanceColor.needsUpdate=true;
  }
}
