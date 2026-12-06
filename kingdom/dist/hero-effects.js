import * as THREE from './vendor/three.module.js';
import {CONFIG as C} from './config.js';
const world=v=>(v-12)*C.cellSize,TAU=Math.PI*2;
// Four fixed GPU batches; effects are sampled from cast snapshots, not spawned objects.
export class HeroEffects {
 constructor(scene){
  this.part=new THREE.Object3D();this.color=new THREE.Color();this.direction=new THREE.Vector3();this.up=new THREE.Vector3(0,1,0);
  const batch=(geometry,capacity,opacity)=>{const m=new THREE.InstancedMesh(geometry,new THREE.MeshBasicMaterial({transparent:true,opacity,blending:THREE.AdditiveBlending,depthWrite:false,side:THREE.DoubleSide}),capacity);m.count=0;m.frustumCulled=false;m.instanceMatrix.setUsage(THREE.DynamicDrawUsage);scene.add(m);return m;};
  this.lines=batch(new THREE.BoxGeometry(1,1,1),64,.8);this.rings=batch(new THREE.TorusGeometry(1,.023,4,40),32,.75);this.arcs=batch(new THREE.RingGeometry(.84,1,48,1,0,Math.PI*1.35),24,.65);this.sparks=batch(new THREE.OctahedronGeometry(1,0),96,.85);
  this.batches=[this.lines,this.rings,this.arcs,this.sparks];
 }
 put(batch,x,y,z,sx,sy,sz,color,light=1,rx=0,ry=0,rz=0){if(batch.count>=batch.instanceMatrix.count||light<=0)return;this.part.position.set(x,y,z);this.part.rotation.set(rx,ry,rz);this.part.scale.set(sx,sy,sz);this.part.updateMatrix();batch.setMatrixAt(batch.count,this.part.matrix);this.color.setHex(color).multiplyScalar(Math.max(0,light));batch.setColorAt(batch.count++,this.color);}
 ring(x,y,z,r,color,light=1,tilt=0){this.put(this.rings,world(x),y,world(z),r,r,r,color,light,Math.PI/2+tilt);}
 line(x,y,z,tx,ty,tz,width,color,light=1){const d=this.direction.set(tx-x,ty-y,tz-z),length=d.length();if(length<.001||this.lines.count>=64||light<=0)return;this.part.position.set((x+tx)/2,(y+ty)/2,(z+tz)/2);this.part.quaternion.setFromUnitVectors(this.up,d.multiplyScalar(1/length));this.part.scale.set(width,length,width);this.part.updateMatrix();this.lines.setMatrixAt(this.lines.count,this.part.matrix);this.color.setHex(color).multiplyScalar(light);this.lines.setColorAt(this.lines.count++,this.color);}
 burst(x,z,age,color,size=1){if(age<0||age>.55)return;const p=age/.55,fade=(1-p)**2;this.ring(x,.85,z,.25+p*size,color,fade);for(let n=0;n<10;n++){const a=n*TAU/10,r=(.12+p*.8)*size;this.put(this.sparks,world(x)+Math.sin(a)*r,1.1+Math.sin(p*Math.PI)*.6,world(z)+Math.cos(a)*r,.045*(1-p),.13*(1-p),.045*(1-p),color,fade,0,a,a);}}
 update(s,time,x,z,facing,bladeBase,bladeTip){
  for(const m of this.batches)m.count=0;const h=s.hero,u=s.units,H=h.config,v=h.skillCasts,alive=h.enabled&&h.hp>0;
  if(alive){
   const qAge=time-v.q.at,wAge=time-v.w.at,eAge=time-v.e.at,rAge=time-v.r.at,hitAge=time-h.lastImpact;
   // Every physical hit has a brief directional impact, even after its victim despawns.
   if(hitAge>=0&&hitAge<.22){const p=hitAge/.22,c=h.id==='duelist'?0xffe785:h.id==='ranger'?0xe5d8ff:0x9effdd;this.burst(h.impactX,h.impactZ,hitAge,c,.55);if(h.id!=='ranger')this.put(this.arcs,world(x),1.1,world(z),1.7,1.7,1.7,c,1-p,Math.PI/2-.25,0,-h.attackFacing-p*1.5);}
   if(h.id==='duelist'){
    if(qAge>=0&&qAge<.75){const p=qAge/.75;this.put(this.arcs,world(v.q.x),1.2,world(v.q.z),2.4,2.4,2.4,0xffdc59,1-p,Math.PI/2,0,-qAge*16);this.put(this.arcs,world(v.q.x),1.35,world(v.q.z),1.8,1.8,1.8,0xdbffe0,1-p,Math.PI/2+.22,0,qAge*20);
     for(let j=0;j<v.q.count;j++){const age=qAge-j*.055;if(age<0||age>.4)continue;const px=v.q.points[j*2],pz=v.q.points[j*2+1],fade=1-age/.4;this.line(world(px)-.55,1,world(pz)-.2,world(px)+.55,1.9,world(pz)+.2,.055,0xffffbd,fade);this.line(world(px)-.4,1.7,world(pz)+.2,world(px)+.4,1,world(pz)-.2,.035,0x8cf5b1,fade);if(j){this.line(world(v.q.points[(j-1)*2]),1.2,world(v.q.points[(j-1)*2+1]),world(px),1.2,world(pz),.025,0xedffb7,fade);}}
    }
    if(h.wTime>0){this.ring(x,.8,z,.8,0x77f7b0,.8);this.ring(x,1.3+Math.sin(time*3)*.12,z,.65,0xc5ffbe,.55);for(let j=0;j<8;j++){const a=time*1.5+j*TAU/8,lift=(time*.6+j*.13)%1,px=world(x)+Math.sin(a)*.85,pz=world(z)+Math.cos(a)*.85,y=.8+lift*2;this.line(px-.07,y,pz,px+.07,y,pz,.025,0xb4ffb0,1-lift);this.line(px,y-.07,pz,px,y+.07,pz,.025,0xb4ffb0,1-lift);}}
    if(h.eTime>0){this.line(bladeBase.x,bladeBase.y,bladeBase.z,bladeTip.x,bladeTip.y,bladeTip.z,.075,0xd6ff8f,.85);for(let j=0;j<6;j++){const t=(time*2+j/6)%1;this.put(this.sparks,bladeBase.x+(bladeTip.x-bladeBase.x)*t,bladeBase.y+(bladeTip.y-bladeBase.y)*t,bladeBase.z+(bladeTip.z-bladeBase.z)*t,.045,.08,.045,0xffe45e,.8,0,time*4);}}
    if(eAge>=0&&eAge<.5)this.burst(x,z,eAge,0xe9ff77,1.5);
   }else if(h.id==='ranger'){
    if(qAge>=0&&qAge<.45){const fade=1-qAge/.45;for(let j=0;j<5;j++){const t=j/4,px=v.q.x+(v.q.endX-v.q.x)*t,pz=v.q.z+(v.q.endZ-v.q.z)*t;this.put(this.arcs,world(px),.85,world(pz),.5,.5,.5,0x9bbcfb,fade*(1-t*.5),Math.PI/2,0,v.q.facing+j*.4);}}
    if(h.wTime>0){this.ring(x,1.35,z,.75,0xd4dfff,.65,.35);for(let j=0;j<3;j++){const a=time*3+j*TAU/3;this.put(this.sparks,world(x)+Math.sin(a)*.7,1.55,world(z)+Math.cos(a)*.7,.09,.14,.09,0xd9e5ff,.9,0,time*3);}}
    const i=h.comboTarget;if(i>=0&&u.active[i]&&u.generation[i]===h.comboGeneration&&h.comboHits>0){const px=u.x[i],pz=u.z[i],hits=h.wTime>0?H.w.hits:H.passive.hits;this.ring(px,.76,pz,.65,0xd8dcff,.65);for(let j=0;j<hits;j++){const a=j*TAU/hits;this.put(this.sparks,world(px)+Math.sin(a)*.65,1.35,world(pz)+Math.cos(a)*.65,.1,.16,.1,j<h.comboHits?0xf4edff:0x5d6891,j<h.comboHits?1:.35,0,time*2);}}
    this.burst(h.procX,h.procZ,time-h.lastProc,0xe9dcff,1.7);
    if(eAge>=0&&eAge<.7){const p=Math.min(1,eAge/.18),sx=world(v.e.x),sz=world(v.e.z),ex=world(v.e.endX),ez=world(v.e.endZ);if(p<1)this.line(sx+(ex-sx)*Math.max(0,p-.3),1.65,sz+(ez-sz)*Math.max(0,p-.3),sx+(ex-sx)*p,1.65,sz+(ez-sz)*p,.12,0xffdceb,1);this.burst(v.e.endX,v.e.endZ,eAge-.16,v.e.wall?0xffc474:0xf0dfff,1.3);}
    const ei=v.e.target;if(v.e.wall&&ei>=0&&u.active[ei]&&u.generation[ei]===v.e.generation&&u.stun[ei]>0)for(let j=0;j<3;j++){const a=time*5+j*TAU/3;this.put(this.sparks,world(u.x[ei])+Math.sin(a)*.35,1.65,world(u.z[ei])+Math.cos(a)*.35,.08,.08,.08,0xffda7b,1,0,0,time*4);}
    if(wAge>=0&&wAge<.6)this.burst(x,z,wAge,0xd6dbff,1.1);
   }else{
    if(h.qReady>0)this.line(bladeBase.x,bladeBase.y,bladeBase.z,bladeTip.x,bladeTip.y,bladeTip.z,.1,0xa1ffe0,.6+.3*Math.sin(time*10));
    if(wAge>=0&&wAge<.5){const p=Math.min(1,wAge/.3);this.line(world(v.w.x),1.6,world(v.w.z),world(v.w.x+(v.w.endX-v.w.x)*p),1.3,world(v.w.z+(v.w.endZ-v.w.z)*p),.07,0xc795ff,1-wAge/.5);}
    if(eAge>=0&&eAge<.8)this.burst(v.e.endX,v.e.endZ,eAge,0xbf8bff,2.4);
   }
   if(rAge>=0&&rAge<.9){const p=rAge/.9,c=h.id==='ranger'?0xdf95f7:0xffdc72;this.ring(v.r.x,.8,v.r.z,.3+p*2.8,c,1-p);this.ring(v.r.x,1+p*1.6,v.r.z,.9,c,(1-p)*.65);}
   if(h.rTime>0){const c=h.id==='ranger'?0xd495ef:0xffe69b;for(let j=0;j<5;j++){const side=(j-2)*.17,back=.3+j*.12,px=world(x)+Math.cos(facing)*side-Math.sin(facing)*back,pz=world(z)-Math.sin(facing)*side-Math.cos(facing)*back;this.line(px,.9+j*.2,pz,px-Math.sin(facing)*(.6+this.walkLength(h)),.95+j*.2,pz-Math.cos(facing)*(.6+this.walkLength(h)),.025,c,.55);}this.put(this.arcs,world(x),.82,world(z),1.2,1.2,1.2,c,.45,Math.PI/2,0,time*3);}
  }
  // The guardian's field can survive its caster; sample it independently.
  if(h.enabled&&h.id==='guardian'&&h.zone.remaining>0)for(let j=0;j<6;j++){const a=j*TAU/6+time*.2,px=h.zone.x+Math.sin(a)*H.e.radius*.8,pz=h.zone.z+Math.cos(a)*H.e.radius*.8;this.put(this.sparks,world(px),.8,world(pz),.12,.045,.22,0xd7afff,.7,0,a);}
  for(const m of this.batches){m.instanceMatrix.needsUpdate=true;if(m.instanceColor)m.instanceColor.needsUpdate=true;}
 }
 walkLength(h){return h.moving?.65:0;}
}
