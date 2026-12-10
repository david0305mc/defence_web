import * as THREE from './vendor/three.module.js';
import {FEEDBACK,DamageFeedback,trailRatio} from './damage-feedback.js';
import {CONFIG as C} from './config.js';

// One canvas, fixed pools: no DOM element or texture per enemy/hit.
export class CombatOverlay {
  constructor(canvas){this.canvas=canvas;this.ctx=canvas.getContext('2d');this.model=new DamageFeedback();this.point=new THREE.Vector3();this.width=0;this.height=0;this.numberCells=new Uint8Array(0);this.barCells=new Uint8Array(0);this.buildingX=new Float32Array(24);this.buildingY=new Float32Array(24);this.drawnBars=0;this.drawnNumbers=0;}
  resize(width,height,dpr=1){
    this.width=width;this.height=height;this.dpr=Math.min(1.6,dpr);this.canvas.width=Math.round(width*this.dpr);this.canvas.height=Math.round(height*this.dpr);
    this.columns=Math.ceil(width/80);this.rows=Math.ceil(height/32);this.numberCells=new Uint8Array(this.columns*this.rows);
    this.barColumns=Math.ceil(width/48);this.barCells=new Uint8Array(this.barColumns*Math.ceil(height/14));
  }
  project(x,z,y,camera){this.point.set((x-12)*C.cellSize,y,(z-12)*C.cellSize).project(camera);if(this.point.z< -1||this.point.z>1||Math.abs(this.point.x)>1||Math.abs(this.point.y)>1)return false;this.point.x=(this.point.x*.5+.5)*this.width;this.point.y=(-this.point.y*.5+.5)*this.height;return true;}
  render(sim,camera,now){
    this.model.update(sim,now);this.drawnBars=0;this.drawnNumbers=0;
    const ctx=this.ctx;if(!ctx)return;ctx.setTransform(this.dpr,0,0,this.dpr,0,0);ctx.clearRect(0,0,this.width,this.height);this.numberCells.fill(0);this.barCells.fill(0);
    // Building bars share the canvas; recent hits and critical structures only.
    // Reserve cells first so enemy bars do not hide the threatened defence.
    let buildingBars=0;ctx.textAlign='center';ctx.textBaseline='bottom';ctx.font='600 12px system-ui,sans-serif';
    for(const b of sim.buildings){
      const age=sim.time-(b.lastHit??-1e6),ratio=b.hp/b.maxHp;
      if(b.hp<=0||ratio>=1||(age>3&&ratio>=.3)||buildingBars>=24)continue;
      const size=C.buildings[b.type].size,x=b.x+(size-1)/2,z=b.z+(size-1)/2;
      if(!this.project(x,z,b.type==='keep'?5:b.type==='wall'?2.2:3.8,camera))continue;
      const px=this.point.x,py=this.point.y,cell=Math.floor(py/14)*this.barColumns+Math.min(this.barColumns-1,Math.floor(px/48));if(this.barCells[cell])continue;this.barCells[cell]=1;
      let crowded=false;for(let j=0;j<buildingBars;j++)if(Math.abs(px-this.buildingX[j])<76&&Math.abs(py-this.buildingY[j])<28){crowded=true;break;}if(crowded)continue;
      this.buildingX[buildingBars]=px;this.buildingY[buildingBars]=py;
      const width=b.type==='keep'?64:42;ctx.globalAlpha=1;ctx.fillStyle='#342b26';ctx.fillRect(px-width/2-2,py-2,width+4,9);ctx.fillStyle=ratio<.3?'#e34c36':'#e7a44b';ctx.fillRect(px-width/2,py,width*ratio,5);
      ctx.strokeStyle='#fff9e8';ctx.lineWidth=3;ctx.fillStyle='#672d20';const label=age<.3?'피격!':C.buildings[b.type].name;ctx.strokeText(label,px,py-4);ctx.fillText(label,px,py-4);buildingBars++;
    }
    this.drawnBuildingBars=buildingBars;
    // Boss warnings take label priority over ordinary ranged windups.
    let warningLabels=0;ctx.textBaseline='middle';ctx.font='700 14px system-ui,sans-serif';ctx.lineWidth=4;
    if(sim.state==='battle')for(let pass=0;pass<2;pass++)for(let i=0;i<C.capacity&&warningLabels<8;i++){
      const u=sim.units;if(!u.active[i]||u.cast[i]<=0||Number(!u.boss[i])!==pass||!this.project(u.castX[i],u.castZ[i],2.8,camera))continue;
      const x=Math.max(54,Math.min(this.width-54,this.point.x)),y=this.point.y,cell=Math.floor(y/32)*this.columns+Math.min(this.columns-1,Math.floor(x/80));if(this.numberCells[cell])continue;this.numberCells[cell]=1;
      const label=u.boss[i]?`강타 ${u.cast[i].toFixed(1)}초`:u.role[i]===1?'회복 시전':u.role[i]===2?'돌진 준비':'투석 준비';ctx.strokeStyle='#fff5df';ctx.fillStyle=u.boss[i]?'#a52013':'#86460d';ctx.strokeText(label,x,y);ctx.fillText(label,x,y);warningLabels++;
    }
    for(const b of this.model.bars){
      if(!b.active||!this.project(b.x,b.z,b.boss?3.3:1.65,camera))continue;
      const x=this.point.x,y=this.point.y,cell=Math.floor(y/14)*this.barColumns+Math.min(this.barColumns-1,Math.floor(x/48));if(this.barCells[cell])continue;this.barCells[cell]=1;
      const w=b.boss?56:32,h=b.boss?6:4,left=x-w/2;
      ctx.globalAlpha=Math.min(1,(FEEDBACK.barSeconds-(now-b.hitAt))/.3);ctx.fillStyle='#17231d';ctx.fillRect(left-1,y-1,w+2,h+2);
      ctx.fillStyle='#edbf68';ctx.fillRect(left,y,w*trailRatio(b,now),h);ctx.fillStyle=b.ratio<.3?'#f17861':'#91d578';ctx.fillRect(left,y,w*b.ratio,h);this.drawnBars++;
    }
    ctx.textAlign='center';ctx.textBaseline='middle';ctx.lineJoin='round';ctx.lineWidth=3;
    for(const n of this.model.numbers){
      if(!n.active||!this.project(n.x,n.z,n.boss?3.6:1.95,camera))continue;
      const t=(now-n.born)/FEEDBACK.numberSeconds,x=Math.max(32,Math.min(this.width-32,this.point.x));let y=this.point.y-24*t,placed=false;
      for(let lane=0;lane<3;lane++,y-=28){if(y<12||y>=this.height)break;const cell=Math.floor(y/32)*this.columns+Math.min(this.columns-1,Math.floor(x/80));if(!this.numberCells[cell]){this.numberCells[cell]=1;placed=true;break;}}
      if(!placed)continue;ctx.globalAlpha=Math.min(1,(1-t)*3);ctx.font=`700 ${n.boss?20:16}px system-ui,sans-serif`;ctx.strokeStyle='#253021';ctx.fillStyle='#fff2be';
      const text=String(Math.max(1,Math.round(n.amount)));ctx.strokeText(text,x,y);ctx.fillText(text,x,y);this.drawnNumbers++;
    }
    ctx.globalAlpha=1;
  }
  clear(){this.model.clear();this.ctx?.clearRect(0,0,this.canvas.width,this.canvas.height);}
  stats(){return {...this.model.stats(),drawnBars:this.drawnBars,drawnNumbers:this.drawnNumbers,drawnBuildingBars:this.drawnBuildingBars||0};}
}
