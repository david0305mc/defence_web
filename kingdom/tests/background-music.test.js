import test from 'node:test';
import assert from 'node:assert/strict';
import {BackgroundMusic,createMusicBuffer} from '../dist/background-music.js';

function context(){
  const c={state:'running',currentTime:0,destination:{},buffers:0,sources:[]};
  c.createBuffer=(channels,length,rate)=>{c.buffers++;const data=new Float32Array(length);return {duration:length/rate,getChannelData:()=>data};};
  c.createGain=()=>({connect(){},disconnect(){},gain:{setValueAtTime(){},linearRampToValueAtTime(){},cancelScheduledValues(){},setTargetAtTime(){}}});
  c.createBufferSource=()=>{const source={connect(){},disconnect(){},start(time,offset){this.offset=offset;},stop(){this.stopped=true;this.onended?.();}};c.sources.push(source);return source;};
  return c;
}
test('original music is finite, audible, bounded and seamless at the loop boundary',()=>{
  const buffer=createMusicBuffer(context()),samples=buffer.getChannelData(0);
  let peak=0,energy=0,maxStep=0;
  for(let i=0;i<samples.length;i++){assert.ok(Number.isFinite(samples[i]));peak=Math.max(peak,Math.abs(samples[i]));energy+=samples[i]**2;maxStep=Math.max(maxStep,Math.abs(samples[i]-samples[(i+1)%samples.length]));}
  assert.equal(buffer.duration,20);assert.equal(samples.byteLength,1764000);
  assert.ok(peak>.1&&peak<.8);assert.ok(Math.sqrt(energy/samples.length)>.02);assert.ok(maxStep<.1);
});
test('repeat starts and toggles reuse the buffer, release old nodes, and resume position',()=>{
  const c=context(),music=new BackgroundMusic(c);music.start();music.start();
  assert.equal(c.sources.length,1);assert.equal(c.sources[0].loop,true);
  c.currentTime=7;music.stop();music.stop();assert.equal(c.sources[0].stopped,true);
  c.currentTime=30;music.start();assert.equal(c.sources[1].offset,7);assert.equal(c.buffers,1);
  c.currentTime=55;music.stop();music.start();assert.equal(c.sources[2].offset,12);
});
test('suspended audio stays idle and volume accepts only finite values within bounds',()=>{
  const c=context(),music=new BackgroundMusic(c);c.state='suspended';music.start();assert.equal(c.buffers,0);
  music.setVolume(-1);assert.equal(music.volume,0);music.setVolume(2);assert.equal(music.volume,1);
  music.setVolume(NaN);assert.equal(music.volume,1);music.setVolume(.2);c.state='running';music.start();assert.equal(music.volume,.2);
});
