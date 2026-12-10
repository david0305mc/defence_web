import * as THREE from './vendor/three.module.js';
import {CONFIG as C} from './config.js';

// Shared geometry and bounded instance buffers; no per-enemy scene objects.
export class EnemyRoleView {
  constructor(scene){this.t=new THREE.Object3D();this.color=new THREE.Color();this.box=this.batch(scene,new THREE.BoxGeometry(1,1,1),C.capacity*8);this.ball=this.batch(scene,new THREE.IcosahedronGeometry(1,1),C.capacity*5);this.cone=this.batch(scene,new THREE.ConeGeometry(1,1,5),C.capacity*3);this.ring=this.batch(scene,new THREE.RingGeometry(.92,1,32).rotateX(-Math.PI/2),C.capacity,true);this.line=this.batch(scene,new THREE.BoxGeometry(1,1,1),C.capacity*2,true);}
  batch(scene,geometry,capacity,overlay=false){const m=new THREE.InstancedMesh(geometry,overlay?new THREE.MeshBasicMaterial({color:0xffffff,transparent:true,opacity:.65,depthWrite:false,depthTest:false}):new THREE.MeshStandardMaterial({color:0xffffff,roughness:.7}),capacity);m.count=0;m.frustumCulled=false;m.instanceMatrix.setUsage(THREE.DynamicDrawUsage);scene.add(m);return m;}
  put(mesh,x,y,z,sx,sy,sz,yaw,color){if(mesh.count>=mesh.instanceMatrix.count)return;const t=this.t;t.position.set(x,y,z);t.rotation.set(0,yaw,0);t.scale.set(sx,sy,sz);t.updateMatrix();mesh.setMatrixAt(mesh.count,t.matrix);this.color.setHex(color);mesh.setColorAt(mesh.count++,this.color);}
  part(mesh,lx,y,lz,sx,sy,sz,col=this.base){this.put(mesh,this.x+this.cs*lx+this.sn*lz,y,this.z-this.sn*lx+this.cs*lz,sx,sy,sz,this.f,col);}
  update(sim){for(const m of [this.box,this.ball,this.cone,this.ring,this.line])m.count=0;const u=sim.units;
    for(let i=0;i<C.capacity;i++)if(u.active[i]){const role=u.role[i],x=(u.x[i]-12)*C.cellSize,z=(u.z[i]-12)*C.cellSize,f=u.facing[i],sn=Math.sin(f),cs=Math.cos(f),bob=Math.sin(sim.time*9+u.phase[i])*.035,hit=sim.time-u.lastHit[i]<.15,base=hit?0xffe6ae:u.slow[i]>0?0x81c7c5:role===1?0x8051b2:role===2?0x9cabbc:role===3?0x3b6e99:0x6fcc55;
      this.x=x;this.z=z;this.cs=cs;this.sn=sn;this.f=f;this.base=base;
      if(role===1){this.part(this.cone,0,.52+bob,0,.43,.9,.43);this.part(this.ball,0,1.04+bob,0,.22,.23,.22,0xb5ce8a);this.part(this.cone,0,1.36+bob,0,.32,.5,.32);this.part(this.box,.43,.85,0,.07,1.5,.07,0x6b4936);this.part(this.ball,.43,1.63,0,.15,.18,.15,0x6bffb3);}
      if(role===2){this.part(this.ball,0,.42+bob,0,.3,.27,.62);this.part(this.ball,0,.62+bob,.49,.23,.25,.3);this.part(this.box,0,.53+bob,.73,.22,.15,.23,0x39424c);for(const side of [-1,1]){this.part(this.cone,side*.16,.92+bob,.47,.09,.3,.12);for(const front of [-1,1])this.part(this.box,side*.23,.17+Math.sin(sim.time*13+side*front)*.04,front*.34,.1,.3,.12);}this.part(this.cone,0,.5,-.68,.12,.2,.35);}
      if(role===3){this.part(this.cone,0,.49+bob,0,.34,.7,.34);this.part(this.ball,0,.98+bob,0,.24,.25,.24,0xb5b8aa);this.part(this.cone,0,1.2+bob,0,.28,.25,.28,0x8aafc8);this.part(this.box,0,.65,.43,.83,1.03,.13,0xdcb86f);this.part(this.box,0,.65,.51,.67,.85,.06,0x325b91);this.part(this.box,0,.65,.55,.08,.7,.03,0xe7d2a0);this.part(this.box,.47,.65,0,.06,.9,.06,0xe5e7de);}
      if(role===4||role===5){const k=role===4?1:.52;this.part(this.ball,0,.38*k,.02,.64*k,(.38+bob)*k,.58*k);for(const side of [-1,1]){this.part(this.ball,side*.18*k,.49*k,.48*k,.11*k,.12*k,.065*k,0xf5ffdc);this.part(this.ball,side*.18*k,.49*k,.54*k,.045*k,.065*k,.03*k,0x1e3a32);}}
      if(sim.state==='battle'&&role===1&&u.cast[i]>0)this.put(this.ring,x,.18,z,C.shamanMonster.radius*C.cellSize,1,C.shamanMonster.radius*C.cellSize,0,0x68ffb1);
      if(sim.state==='battle'&&role===2&&u.cast[i]>0){const tx=(u.castX[i]-12)*C.cellSize,tz=(u.castZ[i]-12)*C.cellSize;this.put(this.line,(x+tx)/2,.18,(z+tz)/2,.38,.035,Math.hypot(tx-x,tz-z),f,0xffb447);}
      if(sim.state==='battle'&&sim.time-u.healedAt[i]<.55){const hx=(u.healX[i]-12)*C.cellSize,hz=(u.healZ[i]-12)*C.cellSize;this.put(this.line,(x+hx)/2,.75,(z+hz)/2,.055,.055,Math.hypot(hx-x,hz-z),Math.atan2(hx-x,hz-z),0x65ffac);this.put(this.ring,x,.19,z,.48,1,.48,0,0x65ffac);}
    }
    for(const m of [this.box,this.ball,this.cone,this.ring,this.line]){m.instanceMatrix.needsUpdate=true;if(m.instanceColor)m.instanceColor.needsUpdate=true;}
  }
}
