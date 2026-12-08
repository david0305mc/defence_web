# Unity 포팅 현황

원본: `kingdom/dist/` (Three.js 웹 버전). Unity 프로젝트: `unity/Defence_web/Defence_web/` (Unity 6000.3.21f1, URP).

## 단계

| 단계 | 내용 | 상태 |
|---|---|---|
| 1 | 규칙·전투 시뮬레이션을 순수 C#으로 포팅, 테스트 | 완료 (Unity 에디터 컴파일·Test Runner 실행은 미확인) |
| 2 | 3D 화면(GPU 인스턴싱)·카메라·터치 입력·저장(JSON) | 코드 완료 · Unity 에디터 실행과 실제 기기 성능 측정은 미확인 |
| 3 | uGUI HUD·메뉴, 영웅 연출, 이펙트, 사운드 | 대기 |

## 1단계 구성

`Assets/Scripts/Simulation/` — `DefenceWeb.Simulation` 어셈블리(`noEngineReferences`).

| 파일 | 웹 원본 |
|---|---|
| `GameConfig.cs` | `config.js` |
| `Kingdom.cs` · `Kingdom.Combat.cs` · `Kingdom.Save.cs` | `simulation.js` |
| `Hero.cs` | `hero.js` |
| `Infantry.cs` | `infantry.js` |
| `TowerRules.cs` | `tower-growth.js` · `tower-limits.js` · `recovery.js` |
| `WaveSpawns.cs` | `wave-spawns.js` |
| `Navigation.cs` | `walk-field.js` · `retaliation-routes.js` · `MinHeap` |
| `EnemyUnits.cs` | 적 SoA 배열 · `DamageFeed` · 투석 |
| `JsMath.cs` | JS `Math.round`·`Math.hypot`·Float32Array·seededRandom 동작 재현 |

`Assets/Tests/EditMode/` — 웹 테스트 중 시뮬레이션·저장 부분(simulation·fusion·wave-pressure·retaliation·enemy-attacks·save-store)과 성능 측정 부하 검사, 67개.

## 2단계 구성

플레이 버튼을 누르면 `KingdomRunner`가 자동으로 만들어진다(씬 편집 불필요, SampleScene에서 바로 실행).

| 위치 | 내용 |
|---|---|
| `Scripts/Persistence/` (`DefenceWeb.Persistence`, 엔진 무관) | 웹과 같은 저장 JSON(`SaveCodec`), 저장·백업·초기화 규칙(`SaveStore`, 웹 save-store.js) |
| `Scripts/Game/KingdomRunner.cs` | 구성 루트. 30Hz 고정 Tick(프레임당 최대 5회), 7초마다·백그라운드 전환 시 저장 |
| `Scripts/Game/Rendering/` | 지형·건물(웹 모델 치수·색), 적 GPU 인스턴싱(`Graphics.RenderMeshInstanced`, 적마다 GameObject 없음), 보병·영웅 임시 모델, 최소 이펙트 |
| `Scripts/Game/CameraRig.cs` | 웹과 같은 고정 시점 직교 카메라, 줌 0.65~2.5, 이동 ±15 |
| `Scripts/Game/Input/` | 터치(한 손가락 이동·두 손가락 확대·탭), 마우스(끌기·휠·클릭·오른쪽 클릭 영웅 이동), 단축키 |
| `Scripts/Game/GameController.cs` | 건설·이동·합성·집결지·메테오·영웅 이동/스킬 명령. 터치는 미리보기 후 확정 |
| `Scripts/Game/UI/Hud.cs` | 임시 조작 UI(uGUI, 코드 생성). 3단계에서 정식 UI로 바꾼다 |
| `Scripts/Game/Benchmark.cs` | 적 500/1000/2000 지속 부하 성능 측정(2초 예열 + 20초). 결과는 화면·Console에 표시 |

- 저장 위치: `Application.persistentDataPath/saves/*.json`. 형식은 웹 localStorage 값과 같아 웹 저장을 그대로 넣어도 읽힌다.
- Unity 좌표는 웹(Three.js)과 같은 화면이 되도록 Z축을 뒤집는다(`Coords`).

## 검증

- `unity/tools/SimParity`: 같은 시드·명령으로 웹 원본과 C#을 돌려 Tick 단위 상태를 비교. 12개 시나리오(영웅 3종, 합성 특화 6종, 보복, 공성·투석·보스 웨이브, 저장 왕복) 모두 **완전 일치**.
- 일부러 규칙을 틀리게 바꾸면 테스트와 대조 검사가 모두 실패함을 확인.
- 저장 JSON: 대조 검사의 저장 왕복에서 웹 `JSON.stringify` 결과와 글자 단위로 같음. 저장소 테스트(초기화·백업·손상 저장) 포함 EditMode 테스트 67개 통과.
- 2단계 Unity 코드는 Unity API 대체 선언으로 컴파일만 확인했다. 실제 Unity 에디터 실행·화면 확인은 아직 하지 않았다.
- 시뮬레이션만 잰 Tick 시간(클라우드 Xeon 2.1GHz, 렌더링 제외): 적 500/1000/2000 모두 p95 0.5ms 미만. 실제 모바일 30FPS 여부는 기기에서 `성능` 버튼으로 재야 한다.

## 원본과 다른 점

- 영웅 테스트(hero·hero-roster·hero-skills·hero-motion)와 보병·회복·전술 테스트 중 화면(Three.js)이 섞인 항목은 아직 옮기지 않았다. 영웅·보병 규칙은 대조 검사로 확인한다.
- 웹 저장소의 "다른 탭에서 초기화" 보호는 같은 규칙으로 옮겼지만, Unity에서는 한 번에 한 앱만 실행되므로 거의 쓰이지 않는다.
- v2 이상 저장에서 `specialization` 키가 아예 없으면 웹은 거부하지만 C#은 `null`로 읽는다.
- `Date.now()` 대신 `KingdomOptions.NowMs`로 시각을 주입한다.
- 범위 탐색 콜백(`Nearby`)이 람다를 쓰므로 Tick마다 작은 할당이 생긴다. 기기 성능 측정 후 필요하면 정리한다.
- 2단계 화면은 웹을 단순화했다: 섬은 다각기둥, 보병·영웅은 임시 모델, 이펙트는 공 모양 표시, 체력바·피해 숫자·인트로·사운드 없음(3단계).
- 반투명 재질은 실행 중 URP Lit 설정을 바꿔 만든다. 빌드에서 투명 변형이 빠지면 불투명하게 보일 수 있어 3단계에서 재질 에셋으로 바꾼다.
