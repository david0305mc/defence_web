export const INTRO_DURATION=10;
export const INTRO_SHOTS=[
  {label:'THE BORDERLANDS',title:'숲 끝에서 시작된 작은 왕국',copy:'고요한 변경에, 당신의 성이 깨어납니다.'},
  {label:'HOLD THE LINE',title:'다가오는 침공에 맞서',copy:'성벽을 세우고, 영웅과 함께 방어선을 지키세요.'},
  {label:'VERDANT KEEP',title:'이제, 당신의 왕국으로',copy:'짓고, 지키고, 다시 일어서는 이야기.'}
];
export class IntroSequence {
  constructor(){this.elapsed=0;this.active=true;}
  advance(seconds,visible=true){if(this.active&&visible&&Number.isFinite(seconds)&&seconds>0){this.elapsed=Math.min(INTRO_DURATION,this.elapsed+seconds);if(this.elapsed>=INTRO_DURATION-1e-9){this.elapsed=INTRO_DURATION;this.active=false;}}return this.active;}
  skip(){this.elapsed=INTRO_DURATION;this.active=false;}
  get progress(){return this.elapsed/INTRO_DURATION;}
  get shot(){return Math.min(2,Math.floor(this.elapsed/(INTRO_DURATION/3)));}
}
