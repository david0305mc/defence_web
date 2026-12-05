import * as THREE from './vendor/three.module.js';

// Presentation-only experimental values, independent of damage and save data.
export const COMBAT_FX = Object.freeze({hitSeconds:.18,recoilSeconds:.26,flashCapacity:192,smokeCapacity:64,ringCapacity:32,projectileCapacity:64,flightMin:.28,flightMax:.48,projectileSize:.24});
export function hitStrength(time,lastHit){return Math.max(0,Math.min(1,1-(time-lastHit)/COMBAT_FX.hitSeconds));}
export function recoilDistance(elapsed){return elapsed>=0&&elapsed<COMBAT_FX.recoilSeconds?.22*Math.sin(Math.PI*Math.min(1,elapsed/.045)/2)*Math.max(0,1-elapsed/COMBAT_FX.recoilSeconds):0;}

// Each batch has fixed storage and one draw call; emissions never create meshes.
class Batch {
  constructor(scene,geometry,material,capacity,ring=false){
    this.capacity=capacity;this.ring=ring;this.mesh=new THREE.InstancedMesh(geometry,material,capacity);
    this.mesh.instanceMatrix.setUsage(THREE.DynamicDrawUsage);this.mesh.frustumCulled=false;this.mesh.count=0;this.mesh.renderOrder=ring?2:3;scene.add(this.mesh);
    this.items=Array.from({length:capacity},()=>({life:0,total:0,x:0,y:0,z:0,vx:0,vy:0,vz:0,size:0,growth:0,color:0,gravity:0,newborn:false}));
    this.free=Uint16Array.from({length:capacity},(_,i)=>capacity-1-i);this.active=new Uint16Array(capacity);this.freeCount=capacity;this.count=0;
    this.transform=new THREE.Object3D();this.color=new THREE.Color();this.dropped=0;this.peak=0;
    // Allocate the color buffer before combat, including otherwise empty batches.
    this.mesh.setColorAt(0,this.color);
  }
  emit(x,y,z,vx,vy,vz,size,life,color,growth=0,gravity=0){
    if(!this.freeCount){this.dropped++;return false;}
    const slot=this.free[--this.freeCount],p=this.items[slot];
    p.x=x;p.y=y;p.z=z;p.vx=vx;p.vy=vy;p.vz=vz;p.size=size;p.life=life;p.total=life;p.color=color;p.growth=growth;p.gravity=gravity;p.newborn=true;
    this.active[this.count++]=slot;this.peak=Math.max(this.peak,this.count);return true;
  }
  update(dt){
    let n=0;
    for(let a=0;a<this.count;){const slot=this.active[a],p=this.items[slot];const step=p.newborn?0:dt;p.newborn=false;p.life-=step;
      if(p.life<=0){this.free[this.freeCount++]=slot;this.active[a]=this.active[--this.count];continue;}
      p.x+=p.vx*step;p.y+=p.vy*step;p.z+=p.vz*step;p.vy-=p.gravity*step;
      const t=1-p.life/p.total,scale=Math.max(.001,p.size*(1+p.growth*t)*(this.ring?1:Math.min(1,(1-t)*3)));
      this.transform.position.set(p.x,Math.max(.08,p.y),p.z);this.transform.rotation.set(this.ring?-Math.PI/2:0,t*2,0);if(this.ring)this.transform.rotation.y=0;
      this.transform.scale.setScalar(scale);this.transform.updateMatrix();this.mesh.setMatrixAt(n,this.transform.matrix);
      this.color.setHex(p.color);if(this.mesh.material.blending===THREE.AdditiveBlending)this.color.multiplyScalar((1-t)**2);
      this.mesh.setColorAt(n++,this.color);a++;
    }
    this.mesh.count=n;this.mesh.visible=n>0;
    if(n){this.mesh.instanceMatrix.needsUpdate=true;this.mesh.instanceColor.needsUpdate=true;}
  }
  clear(){this.count=0;this.freeCount=this.capacity;for(let i=0;i<this.capacity;i++)this.free[i]=this.capacity-1-i;this.mesh.count=0;this.mesh.visible=false;}
}

export class CombatEffects {
  constructor(scene){
    this.scene=scene;
    this.geometry=new THREE.IcosahedronGeometry(1,0);this.ringGeometry=new THREE.RingGeometry(.82,1,24);
    this.glow=new THREE.MeshBasicMaterial({color:0xffffff,transparent:true,blending:THREE.AdditiveBlending,depthWrite:false,toneMapped:false,side:THREE.DoubleSide,forceSinglePass:true});
    this.dust=new THREE.MeshBasicMaterial({color:0xffffff,transparent:true,opacity:.32,depthWrite:false,toneMapped:false});
    this.flash=new Batch(scene,this.geometry,this.glow,COMBAT_FX.flashCapacity);
    this.smoke=new Batch(scene,this.geometry,this.dust,COMBAT_FX.smokeCapacity);
    this.ring=new Batch(scene,this.ringGeometry,this.glow,COMBAT_FX.ringCapacity,true);
    // Opaque orange cores keep their silhouette against bright grass; additive tails follow them.
    this.shellMaterial=new THREE.MeshBasicMaterial({color:0xe95b17,toneMapped:false});
    this.shells=new THREE.InstancedMesh(this.geometry,this.shellMaterial,COMBAT_FX.projectileCapacity);
    this.tails=new THREE.InstancedMesh(this.geometry,this.glow,COMBAT_FX.projectileCapacity*3);
    for(const mesh of [this.shells,this.tails]){mesh.instanceMatrix.setUsage(THREE.DynamicDrawUsage);mesh.frustumCulled=false;mesh.count=0;scene.add(mesh);}
    this.tails.renderOrder=3;this.shells.renderOrder=4;
    const tailColor=new THREE.Color(0xffd98a);for(let i=0;i<COMBAT_FX.projectileCapacity*3;i++)this.tails.setColorAt(i,tailColor);
    this.projectiles=Array.from({length:COMBAT_FX.projectileCapacity},()=>({active:false,newborn:false,age:0,duration:0,mx:0,my:0,mz:0,x:0,z:0,arc:0,radius:0}));
    this.projectileTransform=new THREE.Object3D();this.projectileCount=0;this.projectilePeak=0;this.projectileDropped=0;
    this.enabled=true;this.shots=0;this.omittedDeaths=0;
  }
  cannon(mx,my,mz,x,z,radius){
    if(!this.enabled)return;this.shots++;
    const dx=x-mx,dz=z-mz,len=Math.hypot(dx,dz)||1,ux=dx/len,uz=dz/len;
    this.flash.emit(mx,my,mz,ux*.8,.2,uz*.8,.32,.11,0xffe4a2,1.5);
    this.smoke.emit(mx,my,mz,ux*.6,.7,uz*.6,.25,.48,0xb6ac91,2);
    let p;for(const slot of this.projectiles){if(!slot.active){p=slot;break;}}
    if(!p){this.projectileDropped++;this.impact(x,z,radius);return;}
    p.active=true;p.newborn=true;p.age=0;p.duration=Math.max(COMBAT_FX.flightMin,Math.min(COMBAT_FX.flightMax,len/22));
    p.mx=mx;p.my=my;p.mz=mz;p.x=x;p.z=z;p.arc=Math.min(1.1,.35+len*.06);p.radius=radius;
    this.projectileCount++;this.projectilePeak=Math.max(this.projectilePeak,this.projectileCount);
  }
  impact(x,z,radius){
    this.flash.emit(x,.65,z,0,.3,0,.5,.16,0xffdc8a,1.8);
    this.ring.emit(x,.13,z,0,0,0,radius*.55,.34,0xe7ae55,.85);
    for(let i=0;i<6;i++){const a=i*Math.PI/3,c=Math.cos(a),s=Math.sin(a);this.flash.emit(x,.5,z,c*2,1.3+(i%2)*.5,s*2,.09,.28,0xffbd59,0,6);}
    for(let i=0;i<3;i++){const a=i*Math.PI*2/3;this.smoke.emit(x+Math.cos(a)*.22,.3,z+Math.sin(a)*.22,Math.cos(a)*.55,.6,Math.sin(a)*.55,.32,.55,0xb9ab8e,2);}
  }
  death(x,z,boss=false){
    if(!this.enabled)return;
    // Keep a reserve for cannon muzzle/impact effects during a mass kill.
    if(this.flash.freeCount<48){this.omittedDeaths++;return;}
    for(let i=0;i<3;i++){const a=i*Math.PI*2/3;this.flash.emit(x,.6,z,Math.cos(a)*.8,1.1,Math.sin(a)*.8,boss?.18:.09,.24,0xc5d391,0,5);}
  }
  updateProjectiles(dt){
    let core=0,tail=0;const transform=this.projectileTransform;
    for(const p of this.projectiles){
      if(!p.active)continue;
      p.age+=p.newborn?0:dt;p.newborn=false;
      if(p.age>=p.duration){p.active=false;this.projectileCount--;this.impact(p.x,p.z,p.radius);continue;}
      const t=p.age/p.duration;
      for(let j=0;j<4;j++){
        const u=Math.max(0,t-j*.09);
        transform.position.set(p.mx+(p.x-p.mx)*u,p.my+(.65-p.my)*u+4*p.arc*u*(1-u),p.mz+(p.z-p.mz)*u);
        transform.rotation.set(0,p.age*8,0);transform.scale.setScalar(j===0?COMBAT_FX.projectileSize:.19*(1-j*.2));transform.updateMatrix();
        if(j===0)this.shells.setMatrixAt(core++,transform.matrix);else this.tails.setMatrixAt(tail++,transform.matrix);
      }
    }
    this.shells.count=core;this.tails.count=tail;this.shells.visible=core>0;this.tails.visible=tail>0;
    if(core){this.shells.instanceMatrix.needsUpdate=true;this.tails.instanceMatrix.needsUpdate=true;}
  }
  update(dt){this.updateProjectiles(dt);this.flash.update(dt);this.smoke.update(dt);this.ring.update(dt);}
  clear(){this.flash.clear();this.smoke.clear();this.ring.clear();for(const p of this.projectiles)p.active=false;this.projectileCount=0;this.shells.count=0;this.tails.count=0;this.shells.visible=false;this.tails.visible=false;}
  stats(){return {enabled:this.enabled,shots:this.shots,active:this.flash.count+this.smoke.count+this.ring.count+this.projectileCount,peak:{flash:this.flash.peak,smoke:this.smoke.peak,ring:this.ring.peak,projectiles:this.projectilePeak},dropped:this.flash.dropped+this.smoke.dropped+this.ring.dropped+this.projectileDropped,omittedDeaths:this.omittedDeaths,capacity:COMBAT_FX.flashCapacity+COMBAT_FX.smokeCapacity+COMBAT_FX.ringCapacity+COMBAT_FX.projectileCapacity,batches:5,geometries:2,materials:3};}
  dispose(){this.clear();for(const mesh of [this.flash.mesh,this.smoke.mesh,this.ring.mesh,this.shells,this.tails]){this.scene.remove(mesh);mesh.dispose();}this.geometry.dispose();this.ringGeometry.dispose();this.glow.dispose();this.dust.dispose();this.shellMaterial.dispose();}
}
