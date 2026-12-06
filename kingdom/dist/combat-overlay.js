import * as THREE from './vendor/three.module.js';
import {FEEDBACK,DamageFeedback,trailRatio} from './damage-feedback.js';
import {CONFIG as C} from './config.js';

// One canvas, fixed pools: no DOM element or texture per enemy/hit.
export class CombatOverlay {
  constructor(canvas){this.canvas=canvas;this.ctx=canvas.getContext('2d');this.model=new DamageFeedback();this.point=new THREE.Vector3();this.width=0;this.height=0;this.numberCells=new Uint8Array(0);this.barCells=new Uint8Array(0);this.drawnBars=0;this.drawnNumbers=0;}
  resize(width,height,dpr=1){
    this.width=width;this.height=height;this.dpr=Math.min(1.6,dpr);this.canvas.width=Math.round(width*this.dpr);this.canvas.height=Math.round(height*this.dpr);
    this.columns=Math.ceil(width/80);this.rows=Math.ceil(height/32);this.numberCells=new Uint8Array(this.columns*this.rows);
    this.barColumns=Math.ceil(width/48);this.barCells=new Uint8Array(this.barColumns*Math.ceil(height/14));
  }
  project(x,z,y,camera){this.point.set((x-12)*C.cellSize,y,(z-12)*C.cellSize).project(camera);if(this.point.z< -1||this.point.z>1||Math.abs(this.point.x)>1||Math.abs(this.point.y)>1)return false;this.point.x=(this.point.x*.5+.5)*this.width;this.point.y=(-this.point.y*.5+.5)*this.height;return true;}
  render(sim,camera,now){
    this.model.update(sim,now);this.drawnBars=0;this.drawnNumbers=0;
    const ctx=this.ctx;if(!ctx)return;ctx.setTransform(this.dpr,0,0,this.dpr,0,0);ctx.clearRect(0,0,this.width,this.height);this.numberCells.fill(0);this.barCells.fill(0);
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
  stats(){return {...this.model.stats(),drawnBars:this.drawnBars,drawnNumbers:this.drawnNumbers};}
}
