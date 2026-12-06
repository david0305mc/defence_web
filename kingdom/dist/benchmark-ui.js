import {CONFIG as C} from './config.js';
import {BattleFixture,Measurements,SCENARIOS,DEFAULT_SEED,BENCHMARK_VERSION} from './benchmark.js';

export async function createBenchmarkUI({replaceSimulation,environment}) {
  document.body.classList.add('benchmark-mode');
  const panel=document.createElement('section');panel.id='benchmark-panel';panel.setAttribute('aria-label','500마리 전투 성능 시험');
  panel.innerHTML=`<header><div><small>PERFORMANCE LAB · 실험용</small><h1>동시 500마리 전투</h1></div><a href="./">일반 게임으로</a></header>
    <p>일반 저장을 읽거나 쓰지 않습니다. 처치한 적은 보충하고 시험 건물은 높은 체력을 사용합니다.</p>
    <div class="benchmark-controls"><label>시나리오<select id="bench-scenario"><option value="all">4개 모두</option>${Object.entries(SCENARIOS).map(([v,n])=>`<option value="${v}">${n}</option>`).join('')}</select></label>
    <label>측정 길이<select id="bench-duration"><option value="60">첫 측정 · 30초 준비 + 60초 기록</option><option value="180">상세 측정 · 30초 준비 + 180초 기록</option><option value="10">동작 확인 · 5초 준비 + 10초 기록</option></select></label>
    <label>시드<input id="bench-seed" type="number" min="0" max="4294967295" value="${DEFAULT_SEED}"></label>
    <label class="bench-toggle"><input id="bench-timing" type="checkbox" checked>세부 시간 계측</label>
    <button id="bench-start">측정 시작</button><button id="bench-stop" disabled>중단</button><button id="bench-export" disabled>결과 JSON 저장</button></div>
    <output id="bench-status" aria-live="polite">준비됨 · 같은 화면 크기와 카메라로 측정하세요</output>
    <div class="benchmark-results"><table><thead><tr><th>시나리오</th><th>평균 FPS</th><th>프레임 p95</th><th>Tick p95</th><th>활성 적</th><th>판정</th></tr></thead><tbody id="bench-results"></tbody></table></div>
    <details><summary>측정 조건과 한계</summary><p>30Hz 고정 Tick · 500마리 유지 · 시나리오별 새 왕국 · 건물 체력 10억 · 이동 시험은 본부 도착 전 재순환 · 실제 타워 피해·감속·보상·VFX·그림자 사용. 카메라는 고정하며 플레이 입력은 잠깁니다. 탭 숨김·창 크기 변경·그래픽 연결 손실 시 중단합니다.</p><p>프레임 간격은 제한 전 값입니다. Tick은 시뮬레이션, 보충 비용은 별도 기록합니다. 렌더 시간은 CPU 제출 시간이며 GPU 시간이 아닙니다. 세부 계측을 끄면 프레임만 기록해 비용을 비교할 수 있습니다. 결과는 탐색용이며 모바일 30FPS 합격 판정이 아닙니다.</p></details>`;
  document.getElementById('game').append(panel);
  const $=id=>document.getElementById(id);
  let fixture=null,metrics=null,phase='idle',queue=[],results=[],start=0,lastFrame=0,lastStatus=0;
  let recordSeconds=60,warmSeconds=30,seed=DEFAULT_SEED,detailed=true,initialPathMs=null,baselineKills=0,baselineReplenished=0,baselineRecycled=0,startedAt=null;
  let env=null,drawCalls={min:Infinity,max:0},triangles={min:Infinity,max:0},pathBase=null,originalTick=null;
  $('bench-start').disabled=true;
  const sourceHashes={};
  try{await Promise.all(['config.js','simulation.js','game.js','benchmark.js','benchmark-ui.js','save-store.js','combat-effects.js','combat-audio.js','damage-feedback.js','combat-overlay.js','style.css','index.html'].map(async file=>{const response=await fetch(new URL(file,import.meta.url),{cache:'no-store'});if(!response.ok)throw Error(file);const digest=await crypto.subtle.digest('SHA-256',await response.arrayBuffer());sourceHashes[file]=Array.from(new Uint8Array(digest),b=>b.toString(16).padStart(2,'0')).join('');}));}
  catch{$('bench-status').textContent='소스 지문을 읽지 못했습니다. 새로고침 후 다시 시도하세요';return {active:false,detailed:false,beforeFrame(){},rendered(){},snapshot(){return {phase:'error',results:[]};}};}
  $('bench-start').disabled=false;
  const active=()=>phase==='warmup'||phase==='recording';
  const setLocked=locked=>{for(const id of ['bench-start','bench-scenario','bench-duration','bench-seed','bench-timing'])$(id).disabled=locked;$('bench-stop').disabled=!locked;};
  function next(now){
    const scenario=queue.shift();if(!scenario){phase='complete';setLocked(false);$('bench-status').textContent='측정 완료 · JSON에 원시 샘플과 실행 조건이 포함됩니다';return;}
    fixture=new BattleFixture(scenario,seed);metrics=new Measurements();
    const s=fixture.sim;
    pathBase=s.updateField.bind(s);originalTick=s.tick.bind(s);
    const t=performance.now();s.updateField();initialPathMs=performance.now()-t;
    if(detailed){
      s.updateField=()=>{const before=performance.now();pathBase();if(phase==='recording')metrics.path.add(performance.now()-before);};
      s.tick=dt=>{const before=performance.now();originalTick(dt);if(phase==='recording')metrics.tick.add(performance.now()-before);};
    }
    replaceSimulation(s);phase='warmup';start=now;lastFrame=0;lastStatus=0;startedAt=new Date().toISOString();
    env={...environment(),sourceHashes};drawCalls={min:Infinity,max:0};triangles={min:Infinity,max:0};
  }
  function finish(now,reason=null){
    const check=fixture.inspect();metrics.invalid+=check.invalid;metrics.overlaps+=check.overlaps;
    const stats=metrics.report(true),overflow=Object.values(stats.distributions).some(x=>x.overflow);
    const valid=!reason&&!overflow&&stats.activeMin===500&&stats.activeMax===500&&!stats.invalidPositions&&!stats.liveBuildingOverlaps&&fixture.sim.state==='battle';
    // Diagnostic threshold only, not the unapproved mobile acceptance criterion.
    const timeLimited=phase==='recording'&&metrics.droppedSeconds>recordSeconds*.05;
    results.push({schemaVersion:BENCHMARK_VERSION,scenario:fixture.scenario,seed,targetActive:500,startedAt,environment:env,detailedTiming:detailed,warmupSeconds:warmSeconds,requestedRecordSeconds:recordSeconds,actualRecordSeconds:phase==='recording'?(now-start)/1000:0,simulationSeconds:metrics.ticks*C.tick,initialPathMs:detailed?initialPathMs:null,drawCalls:stats.distributions.frame.count?drawCalls:null,triangles:stats.distributions.frame.count?triangles:null,kills:phase==='recording'?fixture.sim.kills-baselineKills:0,replenished:phase==='recording'?fixture.replenished-baselineReplenished:0,recycled:phase==='recording'?fixture.recycled-baselineRecycled:0,buildingCount:fixture.sim.buildings.length,towerCount:fixture.sim.buildings.filter(b=>C.buildings[b.type].range).length,fixtureBuildingHp:1e9,status:valid?'completed':'invalid',reason:reason||(valid?null:'활성 수·위치·점유·샘플 용량 검증 실패'),gpuTimeMs:null,heapBytes:performance.memory?.usedJSHeapSize??null,...stats});
    const result=results[results.length-1];result.timingWarning=timeLimited?'시간 손실이 기록 길이의 5%를 초과함(진단용 시험 기준). 실제 진행 시간이 짧아 정상 실시간 전투와 구분해야 함.':null;
    if(valid&&timeLimited)result.status='timing-limited';
    $('bench-results').innerHTML=results.map(r=>{const fmt=x=>x==null?'미측정':x.toFixed(2);return `<tr><td>${SCENARIOS[r.scenario]}</td><td>${fmt(r.averageFps)}</td><td>${fmt(r.distributions.frame.p95)} ms</td><td>${fmt(r.distributions.tick.p95)} ms</td><td>${r.activeMin??'—'}–${r.activeMax}</td><td>${r.status==='completed'?'기록 완료':r.status==='timing-limited'?'시간 손실':'무효'}</td></tr>`;}).join('');
    $('bench-export').disabled=false;
  }
  function stop(reason){if(!active())return;finish(performance.now(),reason);phase='stopped';queue=[];setLocked(false);$('bench-status').textContent=`중단 · ${reason} · 다시 시작하면 새 조건으로 측정합니다`;}
  $('bench-start').onclick=()=>{
    seed=Number($('bench-seed').value);if(!Number.isInteger(seed)||seed<0||seed>4294967295){$('bench-status').textContent='시드는 0~4294967295 정수여야 합니다';return;}
    recordSeconds=Number($('bench-duration').value);warmSeconds=recordSeconds===10?5:30;detailed=$('bench-timing').checked;
    const selected=$('bench-scenario').value;queue=selected==='all'?Object.keys(SCENARIOS):[selected];results=[];$('bench-results').replaceChildren();$('bench-export').disabled=true;setLocked(true);next(performance.now());
  };
  $('bench-stop').onclick=()=>stop('사용자가 중단함');
  $('bench-export').onclick=()=>{
    const blob=new Blob([JSON.stringify({benchmarkVersion:BENCHMARK_VERSION,scope:'Exploratory desktop/browser measurement, not mobile acceptance',results},null,2)],{type:'application/json'});
    const url=URL.createObjectURL(blob),a=document.createElement('a');a.href=url;a.download=`verdant-keep-500-${Date.now()}.json`;a.click();setTimeout(()=>URL.revokeObjectURL(url),1000);
  };
  document.addEventListener('visibilitychange',()=>{if(document.hidden)stop('탭이 숨겨짐');});
  window.addEventListener('resize',()=>stop('화면 크기가 변경됨'));
  document.getElementById('world').addEventListener('webglcontextlost',()=>stop('그래픽 연결 손실'));
  return {
    get active(){return active();},
    get fixture(){return fixture;},
    get detailed(){return detailed&&phase==='recording';},
    beforeFrame(now){
      if(!active())return;
      if(phase==='warmup'&&now-start>=warmSeconds*1000){phase='recording';start=now;lastFrame=0;metrics=new Measurements();baselineKills=fixture.sim.kills;baselineReplenished=fixture.replenished;baselineRecycled=fixture.recycled;}
      if(phase==='recording'&&lastFrame){metrics.addFrame(now-lastFrame,fixture.sim.alive);if(now-start>=recordSeconds*1000){finish(now);next(now);return;}}
      lastFrame=now;
      if(now-lastStatus>=1000){lastStatus=now;const check=fixture.inspect();if(phase==='recording'){metrics.invalid+=check.invalid;metrics.overlaps+=check.overlaps;}
        $('bench-status').textContent=`${SCENARIOS[fixture.scenario]} · ${phase==='warmup'?'준비':'기록'} ${Math.floor((now-start)/1000)} / ${phase==='warmup'?warmSeconds:recordSeconds}초 · 동시 ${fixture.sim.alive}마리 · 처치 ${fixture.sim.kills}`;}
    },
    tick(dt){const before=detailed?performance.now():0;const prior=metrics.tick.length;fixture.tick(dt);if(phase==='recording'){metrics.ticks++;if(detailed){const total=performance.now()-before,simulation=metrics.tick.length>prior?metrics.tick.values[metrics.tick.length-1]:0;metrics.harness.add(Math.max(0,total-simulation));}}},
    dropped(seconds){if(phase==='recording')metrics.droppedSeconds+=seconds;},
    rendered(ms,info){if(phase!=='recording')return;if(detailed)metrics.render.add(ms);drawCalls.min=Math.min(drawCalls.min,info.calls);drawCalls.max=Math.max(drawCalls.max,info.calls);triangles.min=Math.min(triangles.min,info.triangles);triangles.max=Math.max(triangles.max,info.triangles);},
    snapshot(){return {phase,scenario:fixture?.scenario??null,active:fixture?.sim.alive??0,results};}
  };
}
