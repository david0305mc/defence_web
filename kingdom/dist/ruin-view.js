import * as THREE from './vendor/three.module.js';
import {CONFIG as C} from './config.js';
const material=new THREE.MeshStandardMaterial({color:0xffffff,roughness:1});
const pixels=new Uint8Array(32*32*4);
for(let y=0;y<32;y++)for(let x=0;x<32;x++){const dx=x-15.5,dy=y-15.5,i=(y*32+x)*4,inside=dx*dx+dy*dy<225,plus=Math.abs(dx)<2.6&&Math.abs(dy)<9||Math.abs(dy)<2.6&&Math.abs(dx)<9;if(inside)pixels.set(plus?[255,255,238,255]:[174,83,32,255],i);}
const texture=new THREE.DataTexture(pixels,32,32);texture.colorSpace=THREE.SRGBColorSpace;texture.needsUpdate=true;
const badgeMaterial=new THREE.SpriteMaterial({map:texture,depthTest:false,depthWrite:false});
export function createRuin(b){const root=new THREE.Group(),size=C.buildings[b.type].size*C.cellSize,ground=C.recovery.groundHeight;
  const rubble=new THREE.InstancedMesh(new THREE.BoxGeometry(1,1,1),material,8),part=new THREE.Object3D(),color=new THREE.Color();rubble.castShadow=true;root.add(rubble);let count=0;
  const box=(w,h,d,x,y,z,tint=0x847a68,rx=0,ry=0,rz=0)=>{part.position.set(x,ground+y,z);part.rotation.set(rx,ry,rz);part.scale.set(w,h,d);part.updateMatrix();rubble.setMatrixAt(count,part.matrix);rubble.setColorAt(count++,color.setHex(tint));};
  box(size*.86,.18,size*.86,0,.12,0);box(.2,.55,size*.65,-size*.3,.36,0);box(size*.45,.4,.2,0,.3,-size*.3);
  for(let i=0;i<5;i++){const seed=(b.id*17+i*29)%97,x=((seed%7)/6-.5)*size*.6,z=((seed%11)/10-.5)*size*.6;box(.3,.22+(i%3)*.07,.35,x,.28,z,i%2?0xc19b60:0x847a68,i*.18,i*1.3,i*.12);}
  rubble.instanceMatrix.needsUpdate=true;rubble.instanceColor.needsUpdate=true;
  const marker=new THREE.Sprite(badgeMaterial);marker.position.set(0,ground+1.55,0);marker.scale.set(1.15,1.15,1);marker.renderOrder=5;marker.userData.recoveryBadge=true;root.add(marker);return root;
}
