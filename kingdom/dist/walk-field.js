import {CONFIG as C} from './config.js';
export const WALK_DIRS=[[1,0],[-1,0],[0,1],[0,-1]];
export function walkable(sim,x,z){return Number.isInteger(x)&&Number.isInteger(z)&&x>=0&&z>=0&&x<C.size&&z<C.size&&!sim.occupancy[z*C.size+x];}
export function fillWalkField(sim,field,queue,x,z){
  field.fill(-1);if(!walkable(sim,x,z))return;let read=0,write=0;const start=z*C.size+x;field[start]=0;queue[write++]=start;
  while(read<write){const i=queue[read++],cx=i%C.size,cz=Math.floor(i/C.size);for(const [dx,dz] of WALK_DIRS){const nx=cx+dx,nz=cz+dz,j=nz*C.size+nx;if(walkable(sim,nx,nz)&&field[j]<0){field[j]=field[i]+1;queue[write++]=j;}}}
}
export function clearWalkSegment(sim,x,z,tx,tz){const steps=Math.max(1,Math.ceil(Math.hypot(tx-x,tz-z)/.18));for(let j=0;j<=steps;j++)if(!walkable(sim,Math.round(x+(tx-x)*j/steps),Math.round(z+(tz-z)*j/steps)))return false;return true;}
