// Input classification only. Commands remain in the application layer.
export class TouchGesture {
  constructor(){this.points=new Map();this.start=null;this.consumed=false;}
  down(id,x,y,consumed=false){this.points.set(id,{x,y});if(this.points.size===1){this.start={x,y};this.consumed=consumed;}else this.consumed=true;}
  move(id,x,y){const old=this.points.get(id);if(!old)return null;const before=[...this.points.values()];this.points.set(id,{x,y});
    if(this.points.size===2){this.consumed=true;const after=[...this.points.values()],distance=p=>Math.hypot(p[0].x-p[1].x,p[0].y-p[1].y),mid=p=>({x:(p[0].x+p[1].x)/2,y:(p[0].y+p[1].y)/2});return {type:'pinch',from:mid(before),to:mid(after),ratio:distance(after)/Math.max(1,distance(before))};}
    if(this.points.size!==1)return null;if(Math.hypot(x-this.start.x,y-this.start.y)>9)this.consumed=true;return this.consumed?{type:'pan',from:old,to:{x,y}}:null;
  }
  up(id,x,y,cancel=false){if(!this.points.has(id))return false;const tap=!cancel&&!this.consumed&&this.points.size===1&&Math.hypot(x-this.start.x,y-this.start.y)<=9;this.points.delete(id);if(cancel)this.consumed=true;if(!this.points.size)this.start=null;return tap;}
}
