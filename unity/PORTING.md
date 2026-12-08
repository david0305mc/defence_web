# Unity 포팅 현황

원본: `kingdom/dist/` (Three.js 웹 버전). Unity 프로젝트: `unity/Defence_web/Defence_web/` (Unity 6000.3.21f1, URP).

## 단계

| 단계 | 내용 | 상태 |
|---|---|---|
| 1 | 규칙·전투 시뮬레이션을 순수 C#으로 포팅, 테스트 | 완료 (Unity 에디터 컴파일·Test Runner 실행은 미확인) |
| 2 | 3D 화면(GPU 인스턴싱)·카메라·터치 입력·저장(JSON) | 대기 |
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

`Assets/Tests/EditMode/` — 웹 테스트 중 시뮬레이션 부분(simulation·fusion·wave-pressure·retaliation·enemy-attacks) 52개.

## 검증

- `unity/tools/SimParity`: 같은 시드·명령으로 웹 원본과 C#을 돌려 Tick 단위 상태를 비교. 12개 시나리오(영웅 3종, 합성 특화 6종, 보복, 공성·투석·보스 웨이브, 저장 왕복) 모두 **완전 일치**.
- 일부러 규칙을 틀리게 바꾸면 테스트와 대조 검사가 모두 실패함을 확인.

## 원본과 다른 점

- 영웅 테스트(hero·hero-roster·hero-skills·hero-motion)와 보병·회복·전술 테스트 중 화면(Three.js)이 섞인 항목은 아직 옮기지 않았다. 영웅·보병 규칙은 대조 검사로 확인한다.
- 저장 형식은 웹 JSON과 같은 필드를 쓰는 `SaveData`다. 실제 파일 저장·백업(`save-store.js`)은 2단계에서 옮긴다.
- v2 이상 저장에서 `specialization` 키가 아예 없으면 웹은 거부하지만 C#은 `null`로 읽는다.
- `Date.now()` 대신 `KingdomOptions.NowMs`로 시각을 주입한다.
- 범위 탐색 콜백(`Nearby`)이 람다를 쓰므로 Tick마다 작은 할당이 생긴다. 2단계 성능 측정 후 정리한다.
