// Generated locally; no external audio files. Voice limits protect dense combat.
export class CannonAudio {
  constructor(context){
    this.context=context;this.last=-Infinity;this.active=0;this.voices=new Set();
    this.noise=context.createBuffer(1,Math.ceil(context.sampleRate*.2),context.sampleRate);
    const samples=this.noise.getChannelData(0);let seed=7;
    for(let i=0;i<samples.length;i++){seed=(Math.imul(seed,1664525)+1013904223)>>>0;samples[i]=seed/2147483648-1;}
  }
  play(){
    const c=this.context,t=c.currentTime;if(c.state!=='running'||this.active>=4||t-this.last<.09)return false;
    this.last=t;this.active++;
    const bass=c.createOscillator(),gain=c.createGain(),noise=c.createBufferSource(),filter=c.createBiquadFilter(),noiseGain=c.createGain();
    bass.type='triangle';bass.frequency.setValueAtTime(145,t);bass.frequency.exponentialRampToValueAtTime(38,t+.22);
    gain.gain.setValueAtTime(.0001,t);gain.gain.exponentialRampToValueAtTime(.11,t+.008);gain.gain.exponentialRampToValueAtTime(.0001,t+.25);
    noise.buffer=this.noise;filter.type='lowpass';filter.frequency.setValueAtTime(1800,t);filter.frequency.exponentialRampToValueAtTime(220,t+.16);
    noiseGain.gain.setValueAtTime(.085,t);noiseGain.gain.exponentialRampToValueAtTime(.0001,t+.19);
    bass.connect(gain);gain.connect(c.destination);noise.connect(filter);filter.connect(noiseGain);noiseGain.connect(c.destination);
    const voice={bass,noise,gain,filter,noiseGain};this.voices.add(voice);
    bass.onended=()=>{for(const node of [bass,noise,gain,filter,noiseGain])node.disconnect();this.voices.delete(voice);this.active--;};
    bass.start(t);bass.stop(t+.26);noise.start(t);noise.stop(t+.2);return true;
  }
  stop(){for(const v of this.voices){v.gain.gain.cancelScheduledValues(this.context.currentTime);v.gain.gain.setValueAtTime(0,this.context.currentTime);v.noiseGain.gain.cancelScheduledValues(this.context.currentTime);v.noiseGain.gain.setValueAtTime(0,this.context.currentTime);}}
}
