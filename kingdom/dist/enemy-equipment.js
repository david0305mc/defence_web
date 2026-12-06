import * as THREE from './vendor/three.module.js';
import {CONFIG as C} from './config.js';
import {ENEMY_TIERS,enemyTier} from './growth-style.js';

// Two reusable instance batches, independent of enemy count and combat state colors.
export class EnemyEquipment {
  constructor(scene){
    this.armor=new THREE.InstancedMesh(new THREE.BoxGeometry(.62,.19,.32),new THREE.MeshStandardMaterial({color:0xffffff,roughness:.65}),C.capacity);
    this.horns=new THREE.InstancedMesh(new THREE.ConeGeometry(.095,.42,4),new THREE.MeshStandardMaterial({color:0xffffff,roughness:.5}),C.capacity*2);
    this.temp=new THREE.Object3D();this.armorCount=0;this.hornCount=0;this.tier=-1;
    for(const m of [this.armor,this.horns]){m.count=0;m.frustumCulled=false;m.instanceMatrix.setUsage(THREE.DynamicDrawUsage);scene.add(m);}
  }
  begin(wave){this.armorCount=0;this.hornCount=0;this.tier=enemyTier(wave);const style=ENEMY_TIERS[this.tier];this.armor.material.color.setHex(style.armor);this.horns.material.color.setHex(style.trim);}
  add(x,z,scale,facing,bob){if(this.tier===0)return;const t=this.temp;t.position.set(x,(.77+bob)*scale,z);t.rotation.set(0,facing,0);t.scale.setScalar(scale);t.updateMatrix();this.armor.setMatrixAt(this.armorCount++,t.matrix);
    const horns=ENEMY_TIERS[this.tier].horns;
    for(let j=0;j<horns;j++){const side=horns===1?0:(j?1:-1);t.position.set(x+Math.cos(facing)*side*.22*scale,(1.38+bob)*scale,z-Math.sin(facing)*side*.22*scale);t.rotation.set(0,facing,-side*.35);t.updateMatrix();this.horns.setMatrixAt(this.hornCount++,t.matrix);}
  }
  end(){this.armor.count=this.armorCount;this.horns.count=this.hornCount;this.armor.instanceMatrix.needsUpdate=true;this.horns.instanceMatrix.needsUpdate=true;}
}
