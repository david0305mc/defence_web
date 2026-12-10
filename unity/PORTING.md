# Unity 포팅 현황

## 전술 적 4종 — 2026-12-10

웹과 함께 주술사·돌격 늑대·방패병·분열 슬라임의 규칙, GPU 인스턴싱 외형·회복 연결선·돌진 예고, 이번 침공 편성과 대응 안내를 추가했다. 원형 적은 총 8종이며 작은 슬라임은 파생 개체다. 순수 C# 시뮬레이션 경계·저장 v6를 유지하며 추가 패키지는 없다. [최신 규칙·검증 결과](../docs/ENEMY_ROSTER_EXPANSION.md)를 기준으로 읽는다. 아래 기존 포팅 기록은 해당 날짜의 검증 결과다.

원본은 `kingdom/dist/`의 Three.js 웹 버전이며, Unity 프로젝트는 `unity/Defence_web/Defence_web/`이다. Unity **6000.3.21f1 / URP**를 사용한다. 웹 버전은 유지한다.

## 구현 범위

| 단계 | 현재 내용 |
|---|---|
| 1 · 규칙 | 엔진 참조 없는 C# 시뮬레이션, JS 의미 보존, 저장 코덱, 웹 대조 검사 |
| 2 · 화면·입력 | 지형·건물, GPU 인스턴싱 적, 터치·마우스, 카메라, 로컬 파일 저장 |
| 3 · 표현·UI | 전투 효과, 체력바·피해 숫자, 영웅 관절 모델·QWER 연출, 반응형 uGUI 메뉴, 보병·적 장비, 인트로·음악·효과음 |

SampleScene에서 Play를 누르면 `KingdomRunner`가 자동 생성된다. 10초 인트로는 건너뛸 수 있고, **나의 왕국 시작하기**를 눌러 진행한다. 처음에는 소리가 꺼져 있다.

## 이번 표현·UI 포팅

- 검객 세온: 노란 갑옷, 일곱 렌즈, 긴 검. Q 회전·잔상·연쇄 참격, W 명상·회복 입자, E 칼날 발광, R 각성·속도 궤적.
- 사냥꾼 리아: 붉은 안경·망토, 손목 석궁·등 석궁. Q 구르기·잔상, W 재장전·은화살 표식, E 반동·밀치기·벽 기절 표시, R 각성 궤적.
- 카룬: 황금 장식·뿔·무기, Q 강화 타격, W 연결선·쇠약, E 장판·룬, R 확대·오라.
- 공격 후 0.18초 회복 동안 공격 방향 유지. 그 후 최단 각도로 최대 7rad/s 회전. 수동 이동은 잠금을 해제한다. 판정과 피해 시점은 바꾸지 않는다.
- 포탄·화살·메테오·수리·타격·사망·투석·보스 예고, 대포 포신 회전·반동, 제한된 풀의 체력바·피해 숫자.
- 하단 건설/영웅/지휘/설정 메뉴, 한 명 출전 선택, QWER 설명·재사용 시간, 합성, 폐허별 복구, 초기화 동의 화면.
- 세로/가로와 `Screen.safeArea`에 맞춰 UI 배치. 메뉴를 열면 전투를 일시정지하고 닫으면 이전 정지 상태로 돌아간다.
- 보병 갑옷·투구·방패·검·걷기·타격·사망·경로·체력바. 적은 등급별 갑옷·뿔을 인스턴싱으로 추가한다.
- 웹 자체 테마의 20초 PCM 루프와 최대 네 개 효과음 음원. 소리·음악 볼륨·피해 숫자 설정은 기기에 저장한다.
- 새 외부 패키지나 원작 게임의 바이너리 모델/음원을 추가하지 않았다. 외형은 웹의 자체 저폴리 모델을 포팅했다.

## 조작감·연출 수치 조정

Project 창에서 `Assets/Resources/DefenceWeb/`의 다음 에셋을 선택해 Inspector에서 편집한다. `KingdomRunner`가 기본 에셋을 불러와 각 화면·입력 객체에 전달한다. 씬에 Runner를 직접 놓는 경우 Inspector의 설정 참조를 지정할 수도 있다. 전역 설정 Singleton이나 새 패키지는 사용하지 않는다.

| 에셋 | 조정 항목 |
|---|---|
| `CameraInputSettings.asset` | 드래그·핀치·휠 감도, 탭 허용 거리, 최소/최대/기본 줌, 카메라 이동 한계, 일반/가로 시야 크기, 가로 화면 기준 비율, 영웅 초점 높이 |
| `PresentationSettings.asset` | 영웅 공격 후 방향 유지 시간·회전 속도·이동/회전/걷기 보간·크기, 체력바/꼬리/피해 숫자 유지·합산 시간, 전투 표시 배율·숫자 상승 거리, 붕괴/메테오/수리/강타/서리/보병 사격 효과 시간, 음악 기본 음량·효과음 음량·대포 소리 간격, 인트로 시간·메뉴 스크롤 감도 |

- 입력 시험값: 드래그 **1.5배**, 핀치 **1.5배**, 휠 로그 감도 **0.20**(기존 0.12). 휠 한 칸 확대 비율은 `exp(감도)`, 핀치는 `거리 비율 ^ 감도`다. 확대와 축소가 서로 반대 비율이며 줌 중심 보정을 유지한다. 영웅 자동 초점 이동에는 드래그 감도를 적용하지 않는다.
- 탭 허용 거리는 짧은 화면 변 **900px에서 9px**를 기준으로 해상도에 비례한다. 실제 기기 DPI에 따른 물리 길이 보정은 아니므로 휴대폰에서 추가 조정이 필요하다. 줌 한계는 기존 **0.65~2.5**를 유지한다.
- 표현의 나머지 기본값은 기존과 같다. 공격력·쿨타임·피해 범위·고정 Tick·풀 용량·모델 세부 좌표는 이번 에셋으로 옮기지 않는다. 영웅 스킬 효과의 판정 반경도 시뮬레이션 값을 유지한다.
- 재생 중 에셋의 감도·줌 한계·시야·영웅 모션·표시·음량·메뉴 값을 조정할 수 있다. 기본 줌은 카메라 재중앙 때, 효과 시간은 다음 효과 생성 때, 음악 기본 음량은 저장된 사용자 음량이 없는 새 실행 때 반영된다. 시작한 인트로를 완료한 뒤 시간을 늘려도 인트로가 다시 시작되지 않는다.
- 에셋 교체는 재생 전에 한다. Play Mode 중 **설정 에셋 편집은 디스크에 남을 수 있으므로** 최종 값을 확인하고 저장·커밋한다. 배포된 게임의 사용자 설정 저장과는 별개다. 기존 음악 볼륨 등 사용자 설정은 PlayerPrefs를 우선한다.
- 영웅·피해 표시 설정 데이터는 엔진을 참조하지 않는 순수 C# 타입이며 Presentation 어셈블리의 `noEngineReferences` 경계를 유지한다. Inspector 검증과 로드 시 검증으로 NaN·무한값·음수 시간·뒤집힌 줌 범위를 보정한다.

## 코드 경계

| 경로 (`Assets/` 기준) | 역할 |
|---|---|
| `Scripts/Simulation/` | `noEngineReferences`: 규칙·경제·경로·전투·영웅·보병·JS 계산 의미 |
| `Scripts/Persistence/` | 엔진 무관 저장 JSON·검증·백업·초기화 기록 |
| `Scripts/Presentation/` | 엔진 무관 피해 표시 상태·영웅 회복/회전·인트로/포커스 상태 |
| `Scripts/Game/KingdomRunner.cs` | 30Hz 고정 Tick, 입력·표현 연결, 저장/앱 생명주기 |
| `Scripts/Game/Rendering/` | 공유 메시, 적 GPU 인스턴싱, 제한된 전투 효과 풀, 영웅/보병 화면 |
| `Scripts/Game/UI/` | uGUI HUD·모바일 배치·스크롤 메뉴·전투 오버레이 |
| `Scripts/Game/GameAudio.cs` | 자체 음악·효과음 합성, 음원 제한, 앱 중단/복귀 |
| `Resources/DefenceWeb/InstancedColor.shader` | 빌드에 포함되는 투명·가산 인스턴싱 셰이더 |
| `Tests/EditMode/` | 규칙·저장·표현 상태 자동 검사 |
| `Tests/PlayMode/` | 실제 Unity 객체·메뉴·앱 콜백·파일 저장·렌더링 부하 검사 |
| `Editor/ValidationBuild.cs` | 검증용 Windows Development Player 빌드 진입점 |

## 저장·앱 복귀

- 기본 경로: `Application.persistentDataPath/saves/*.json`. 자동 저장 7초, 명령 성공, 포커스 상실·백그라운드·종료 때 저장한다. 인트로만 본 상태나 시험 전투는 실제 왕국 저장을 덮지 않는다.
- 임시 파일에 먼저 쓰고 원자적 교체한다. 교체를 지원하지 않는 플랫폼은 이전 파일을 지우지 않고 저장 실패로 보고한다. 별도 정상 백업으로 손상 저장을 복구한다.
- 포커스/백그라운드와 사용자의 일시정지는 별도 상태다. 복귀 시 쌓인 Tick을 몰아서 실행하지 않는다. 취소된 터치를 복귀 후 탭으로 처리하지 않는다.
- 서버 계정·서버 시간·기기 간 동기화는 없다. 오프라인 생산은 기기 시각 기준 최대 2시간이다. 재실행 시 전투는 웹 규칙에 따라 준비 상태에서 다시 시작한다.
- 검증 실행에는 `-defence-save-dir <별도 폴더>`를 전달한다. Editor/Development 빌드에서만 적용되며 실제 사용자 저장과 분리한다.

## 성능 측정

도움·설정 아래의 **적 500/1000/2000마리 성능 측정**을 사용한다. 웹과 같은 Splash 지속 부하, 시드 `0x5EED`, 2초 예열 + 20초 측정이다. 영웅은 시험 부하에서 제외된다. 종료하면 실제 왕국으로 돌아온다.

- 결과: 평균 FPS, 프레임 p50/p95/p99/최대, 33.33ms 초과율, Tick p50/p95/최대, 활성 적 범위.
- 기기/CPU/GPU/해상도/플랫폼/Unity 버전/품질/vSync/프레임 제한과 시간 제한으로 버린 시뮬레이션 시간을 함께 기록한다.
- 화면·Console과 `Application.persistentDataPath/benchmarks/*.json`에 남는다. 측정 중 다른 명령은 차단하고, 앱 전환·포커스 상실·화면 회전 시 취소한다.
- 실제 Android/iOS 기기 결과 없이 모바일 30FPS 달성을 주장하지 않는다.

## 재현 명령

```powershell
# 실제 Unity EditMode
& '<Unity>/Editor/Unity.exe' -batchmode -nographics -projectPath '<프로젝트>' -runTests -testPlatform EditMode -testResults '<결과.xml>' -logFile '<로그>'

# PlayMode: 그래픽 장치 사용, 반드시 별도 저장 폴더
& '<Unity>/Editor/Unity.exe' -batchmode -projectPath '<프로젝트>' -runTests -testPlatform PlayMode -defence-save-dir '<시험 저장>' -testResults '<결과.xml>' -logFile '<로그>'

# 검증용 Windows 빌드
& '<Unity>/Editor/Unity.exe' -batchmode -quit -projectPath '<프로젝트>' -executeMethod DefenceWeb.Editor.ValidationBuild.Windows -defence-build-output '<출력.exe>' -logFile '<로그>'
```

웹과 C# 대조는 `unity/tools/SimParity/README.md`를 따른다. SDK 10의 기본 net8 참조 팩이 없는 PC에서는 설치된 SDK 8의 `dotnet.dll`로 실행할 수 있다. 최신 검증 결과와 기기 한계는 아래에 기록한다.

## 원본과 남은 차이

- 렌더링은 Unity URP의 저폴리 재현이다. Three.js와 픽셀 단위 동일함을 보장하지 않으며 실제 원작 캐릭터 모델이 아니다.
- 화면이 섞인 웹 영웅·보병 테스트 전체를 옮긴 것은 아니다. 전투 규칙은 동일 시드 웹 대조 검사로, 표현은 별도 상태·런타임 검사로 확인한다.
- v2 이상 저장에서 `specialization` 키 자체가 없을 때 웹은 거부하지만 C#은 `null`로 읽는 기존 차이가 있다.
- `Nearby` 등의 람다로 Tick 할당이 남아 있다. 실기기 측정 후 최적화 여부를 결정한다.
- 실제 휴대폰의 터치·노치·발열·절전·OS 강제 종료·앱 복귀는 연결된 기기에서 추가 확인해야 한다.

## 2026-12-08 검증 결과

- Unity 6000.3.21f1 실제 EditMode **80/80**, PlayMode **8/8** 통과. PlayMode에는 메뉴/영웅 표현/파일 저장·정상 백업/앱 콜백/터치 취소/음원 제한/렌더링 부하가 포함된다.
- 엔진 없이 실행한 C# 검사 **80/80**, 웹 `npm run check` 및 `npm test` **202/202** 통과.
- 웹·C# 대조 **12개 시나리오, 1,496개 스냅샷 완전 일치**. 시뮬레이션 규칙·수치는 이번 작업에서 변경하지 않았다.
- Windows Development Player 빌드 성공. 세로 **720×960**와 가로 **1280×720**에서 인트로, 건설 목록·미리보기, 영웅 교체, 설정 스크롤, 전투 효과·체력바·피해 숫자, 저장 후 재실행을 화면으로 확인했다. 플레이어 로그에 런타임 예외 없음.
- 음악 PCM의 유한값·비무음·최대 진폭과 음원 개수/클립 재사용을 자동 검사했다. 실제 스피커 청취 품질 평가는 하지 않았다.
- 아래는 **Ryzen 5 3600 / GTX 1660**, 품질 PC, vSync 0, 60FPS 제한, 2초 예열 + 20초 지속 부하 결과다. Editor 검증 당시 다른 시험 플레이어도 열려 있었으므로 OS·다른 앱 부하가 포함될 수 있다.

| 실행 조건 | 활성 적 | 평균 FPS | 프레임 p50 / p95 / p99 / 최대(ms) | Tick p95(ms) | 33.33ms 초과 | 버린 시뮬레이션 시간 |
|---|---:|---:|---|---:|---:|---:|
| Editor 640×480 | 500 유지 | 60.0 | 16.67 / 16.73 / 16.94 / 22.38 | 1.976 | 0% | 0초 |
| Editor 640×480 | 1,000 유지 | 60.0 | 16.67 / 16.74 / 17.04 / 27.24 | 3.719 | 0% | 0초 |
| Editor 640×480 | 2,000 유지 | 59.3 | 16.67 / 19.30 / 22.01 / 168.72 | 7.488 | 0.3% | 0.019초 |
| Windows Player 1280×720 | 2,000 유지 | 59.8 | 16.67 / 17.01 / 17.07 / 17.38 | 2.227 | 0% | 0초 |

- GPU 인스턴싱 변형은 Keep All로 보존한다. Lit/Emission 재질을 Resources에 포함하고, 반투명 표현은 전용 InstancedColor 셰이더로 통일했다. 실행 중만 생성되는 재질의 변형이 빌드에서 사라지는 문제를 방지한다. 근거: [Unity Graphics 설정](https://docs.unity.com/en-us/engine/6000.3/manual/unity-editor/editor-settings-reference/comp-manager-group/class-graphics-settings).
- 연결된 Android 기기가 없어 **실제 모바일 FPS·터치·노치·OS 앱 복귀는 미검증**이다. 앱 콜백 자동 검사와 PC 재실행 검증을 실기기 검증으로 간주하지 않는다. Android/iOS 설치 빌드도 이번에는 생성하지 않았다.
- 웹 소스·패키지·사이트 접근 정책은 변경하지 않았다. Unity Windows 실행 파일은 웹 테스트 사이트에 배포하는 산출물이 아니므로 기존 웹 사이트를 교체하지 않았다.

## 2026-12-09 로컬 설정 5개 검토

- `Assets/Settings/DefaultVolumeProfile.asset`: 설치된 URP에 맞는 기본값(`worldOffset = 0`, Bloom `filter = 0`)과 누락된 Outline/OasisFog 스크립트의 활성 참조 제거를 반영했다. 활성 볼륨 컴포넌트 19개의 파일 ID와 스크립트 GUID가 모두 연결됨을 검사했다.
- `ProjectSettings/ProjectSettings.asset`: Standalone 정적 배칭 활성화·동적 배칭 비활성화를 명시했다. 이 설정만으로 성능 향상을 주장하지 않는다.
- `Assets/Settings/PC_RPAsset.asset`의 변경은 URP `ShaderBuildPreprocessor`가 빌드 대상과 기능에서 다시 계산하는 `m_Prefilter*` 값이므로 기존 상태로 복원했다.
- `Assets/Settings/UniversalRenderPipelineGlobalSettings.asset`의 `m_RuntimeSettings` 목록은 Core RP `RenderPipelineGraphicsSettingsContainer`가 빌드 때 생성하고 에디터 역직렬화 때 비우는 값이므로 기존 상태로 복원했다.
- `ProjectSettings/UnityConnectSettings.asset`의 Services 활성화는 현재 로컬 게임에 필요하지 않아 비활성 상태를 유지했다. 원본 5개와 차이 파일은 Git 제외 경로 `.sites-runtime/settings-review-20261209/`에 보존했다.
- 참조·기본값·배칭·복원 상태 검사와 `git diff --check`를 통과했다. 반영한 두 설정은 앞선 Windows 빌드·플레이 검증 당시와 동일하다. 이번 설정 검토에서는 Unity 빌드·플레이 테스트를 다시 실행하지 않았으며, 웹 소스와 배포에는 변경이 없다.

## 2026-12-09 조작감·연출 설정 분리 검증

- 같은 소스·설정 에셋을 복사한 별도 Unity 프로젝트에서 실제 EditMode **84/84**, PlayMode **13/13** 통과. 열린 작업 프로젝트는 종료하지 않았다. 결과는 로컬 `.sites-runtime/tuning-editmode.xml`, `tuning-playmode.xml`에 기록했다.
- 새 검사는 커스텀 공격 후 회복·회전 속도, 피해 표시 시간, 인트로 시간 변경, 잘못된 수치 보정, Resources 에셋 로딩, 드래그 배율, 감도에 독립적인 영웅 초점, 줌 중심 유지·역방향·한계, 실행 중 시야 변경, 해상도별 탭 판정을 확인한다.
- 엔진 없는 C# 검사 **84/84**, 웹 `npm run check` 및 `npm test` **202/202** 통과. Simulation 소스·게임 규칙·웹 소스는 변경하지 않았다.
- Windows Development Player 빌드 성공. 빌드 보고서에서 두 설정 에셋의 포함을 확인했다. 로그는 `.sites-runtime/tuning-build.log`, 실행 파일은 `.sites-runtime/tuning-player/DefenceWeb.exe`다. 이번에는 별도 수동 플레이·실기기 감도 평가를 하지 않았다.
- 기존 PlayMode 지속 부하 검사도 통과했다. 아래는 **Windows Editor 640×480, Ryzen 5 3600 / GTX 1660, Unity 6000.3.21f1, PC 품질, vSync 0, 60FPS 제한**, 2초 예열 + 20초 측정이다. 세 경우 모두 활성 적 수 유지, 33.33ms 초과 0%, 버린 시뮬레이션 시간 0초다. 실제 휴대폰 성능 또는 감도 검증으로 간주하지 않는다.

| 활성 적 | 평균 FPS | 프레임 p50 / p95 / p99 / 최대(ms) | Tick p95(ms) |
|---|---:|---|---:|
| 500 | 60.0 | 16.67 / 16.78 / 17.07 / 22.32 | 1.777 |
| 1,000 | 60.0 | 16.67 / 16.73 / 16.92 / 26.20 | 3.505 |
| 2,000 | 60.0 | 16.67 / 16.90 / 21.78 / 22.34 | 6.904 |

- 이번 작업은 Unity 설정·표현 코드 변경이므로 기존 웹 테스트 사이트를 재배포하지 않는다. 감도 시험값은 실제 모바일 플레이 후 추가 조정할 수 있다.
