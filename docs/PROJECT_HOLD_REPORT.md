# 두두레 리마스터 프로젝트 홀딩 마무리 보고서

기준일: 2026-12-09 KST. 대상은 현재 `Defence_web` 저장소의 Three.js 웹 게임과 Unity 포팅이다. 저장소 내 표시명 `Verdant Keep`, `작은 왕국`, `Defence_web`은 변경하지 않았다.

현재 상태는 **20웨이브를 갖춘 플레이 프로토타입과 Unity 포팅**이다. 전체 기획의 MVP 완료나 모바일 출시 완료로 판정하지 않는다. 홀딩 시점의 소스 기준, 기능 현황, 검증 결과와 재사용 후보를 보존한다. 후속 작업은 [미완료 작업 목록](PROJECT_HOLD_BACKLOG.md), 환경 복구와 실행은 [재개 가이드](PROJECT_RESUME_GUIDE.md)를 따른다.

## 소스와 브랜치 기준

| 구분 | 확인 결과 |
|---|---|
| 프로젝트 원격 | `git@github.com:david0305mc/defence_web.git` |
| 구현 기준 커밋 | `b42694856dd0b5a6967e34014544a727ee56abf5` |
| 루트 브랜치 | 로컬 `main`, 추적 `origin/main`이 기준 커밋과 일치. 동일 GitHub 저장소의 HTTPS 원격 조회에서도 `main`만 확인 |
| 작업 트리와 태그 | 작업 트리 1개, 로컬 태그 없음. 로컬 작업 브랜치 추가·삭제·병합 없음 |
| Sites 소스 | `kingdom/`의 별도 Git 저장소, 로컬 `main` = `331f5457434c6d450009c60b505356b52e40e1e7` |
| 웹 소스 일치 | 루트 `kingdom/dist/`와 Sites `dist/`의 추적 파일 34개 Git blob이 모두 일치 |
| 저장 방식 | 루트도 웹 파일을 실제 파일로 추적한다. `kingdom/`을 gitlink로 대체하지 않는다 |
| 문서 커밋 | 구현 기준 이후 문서만 추가한다. 문서 이력은 `git log -- docs/PROJECT_HOLD_REPORT.md`로 확인 |

GitHub SSH 조회는 `Permission denied (publickey)`로 실패했고 HTTPS 조회는 성공했다. Sites의 최신 저장 버전 소스는 서비스 API로 확인했다. 원격 브랜치를 삭제하거나 홀딩용 태그를 임의로 만들지 않았다.

### 보존한 미커밋 사용자 설정

작업 시작 전부터 아래 파일이 수정돼 있었다. 이번 문서 커밋에는 포함하지 않는다.

`unity/Defence_web/Defence_web/Assets/Resources/DefenceWeb/CameraInputSettings.asset`

| 필드 | 기준 커밋 | 작업 시작 시 로컬 값 |
|---|---:|---:|
| WheelSensitivity | 0.2 | 0.6 |
| TapSlop | 9 | 15.2 |
| MinZoom | 0.65 | 2.43 |
| MaxZoom | 2.5 | 4.81 |
| DefaultZoom | 1 | 2.43 |

이 값은 미확정 조정값이며, 기존 Unity 빌드의 기본값과 구분한다. 원본 복사와 차이 패치는 Git 제외 경로 `.sites-runtime/hold-20261209/`에 보존했다. 다른 PC에서 기준 커밋만 받으면 이 로컬 변경은 복원되지 않는다.

## 기능별 구현 현황

여기서 ‘구현’은 해당 프로토타입 기능의 코드가 있다는 뜻이다. 표의 검증 범위와 별개로 전체 기획 충족이나 실기기 합격을 뜻하지 않는다. Unity는 원본 규칙을 포팅했으며 제한된 시나리오의 대조 검사를 통과했다.

| 기능 | 웹 | Unity | 구현 범위와 남은 한계 |
|---|---|---|---|
| 실행·입력·카메라 | 구현 | 구현 | 쿼터뷰, 드래그·핀치·휠, 영웅 선택·이동. Unity 감도·표현 설정 에셋 제공. 실제 휴대폰 검증 필요 |
| 건설·점유 | 구현 | 구현 | 배치·회전·무료 이동·철거·강화, 준비 단계 제한, 전투 중 수리. 현재 정사각형 풋프린트 |
| 타워·성장 | 구현 | 구현 | 궁수·대포·빙결, 합성 3등급·2갈래 특화, 표적 우선순위, 본부별 타워 제한 |
| 생산·영토 | 부분 구현 | 부분 구현 | Gold/Wood/Stone, 자동 생산·처치 보상·확장·본부 강화. 시간 작업·일꾼·연구 없음 |
| 적·경로·공성 | 구현 | 구현 | 배열 풀, 공유 Flow Field, Spatial Grid, 공성병·투석병·반격 경로. 군중 회피·비동기 경로 계산은 없음 |
| 웨이브·보스 | 구현 | 구현 | 20웨이브, 5·10·15·20 보스, 후반 복수 방향, 강타 예고. 승리 조건은 보스 처치만이 아닌 잔여 적·투사체 소진 |
| 보병 | 부분 구현 | 부분 구현 | 병영당 3명, 개별 이동·공격·피격·사망, 18초 무료 보충. 유료 생산·작업 큐 없음 |
| 영웅 | 구현 | 구현 | 카룬·세온·리아 중 1명, QWER·자동/수동·선택 저장·카룬 영혼 성장 |
| 폐허·복구 | 구현 | 구현 | 준비 중 개별/전체 복구, 강화·합성·특화 보존. 복구 비용 25% 등은 시험 밸런스 |
| UI·연출·오디오 | 구현 | 구현 | 반응형 메뉴, 인트로·초기화, 제한된 효과 풀·체력바·피해 숫자, 자체 합성 음악·효과음. 청취 품질·실기기 가독성 미검증 |
| 저장·오프라인 | 부분 구현 | 부분 구현 | 저장 v6, 이전 형식 수용·로컬 백업·초기화 충돌 방지, 기기 시각으로 최대 2시간 생산. 서버 저장 아님 |
| 계정·동기화 | 미구현 | 미구현 | 게임 인증·서버 시간·저장 Revision·중복 요청 계약·기기 간 동기화 없음 |
| 성능 계측 | 구현 | 구현 | 웹 500마리 시험 모드, Unity 500/1,000/2,000 지속 부하 계측. 모바일 30FPS 합격은 미검증 |
| 출시 산출물 | 정적 웹 배포 존재 | Windows 개발 빌드 존재 | Android/iOS 설치 빌드와 출시 검증은 남음 |

주요 근거: [웹 안내](../kingdom/README.md), [Unity 포팅 현황](../unity/PORTING.md), [웹 설정](../kingdom/dist/config.js), [웹 규칙](../kingdom/dist/simulation.js), [Unity 시뮬레이션](../unity/Defence_web/Defence_web/Assets/Scripts/Simulation/Kingdom.cs).

기존 [구현 점검](IMPLEMENTATION_STATUS.md), [아키텍처](ARCHITECTURE.md), [개발 계획](DEVELOPMENT_PLAN.md)은 초기 설계·과거 점검을 포함한다. 10웨이브, 개별 병력·보스 패턴·VFX 풀 미구현 등의 과거 설명을 현재 상태로 읽지 않는다. [원안](ORIGINAL_REQUIREMENTS.md)의 장기 기능은 구현 완료나 신규 개발 승인으로 해석하지 않는다.

## 주요 시스템 구조와 기술적 특이사항

| 경계 | 실제 위치와 책임 |
|---|---|
| 웹 구성 | `kingdom/dist/game.js`: 루프·Three.js 화면·입력·DOM UI·저장 연결 |
| 웹 규칙 | `simulation.js`, `config.js`, `tower-growth.js`, `hero.js`, `infantry.js`, `wave-spawns.js`, `retaliation-routes.js` |
| 웹 저장·표현 | `save-store.js`; `combat-effects.js`, `damage-feedback.js`, `combat-overlay.js`, `hero-view.js`, `hero-effects.js` 등 |
| Unity 규칙 | `Assets/Scripts/Simulation/`: `Kingdom` partial 클래스, `Navigation`, `EnemyUnits`, `JsMath`, `Hero`, `Infantry` |
| Unity 독립 계층 | `Scripts/Persistence/`: JSON·저장 정책. `Scripts/Presentation/`: 피해 표시·영웅 자세·세션 흐름. 세 어셈블리 모두 엔진 참조 금지 |
| Unity 연결 | `Scripts/Game/KingdomRunner.cs`: 자동 부팅·30Hz Tick·수명주기·저장. `GameController.cs`: 화면 명령 연결 |
| Unity 엔진 계층 | `Game/Rendering/`, `Game/UI/`, `Game/Input/`, `FileStorage.cs`, `GameAudio.cs` |
| 대조 검증 | `unity/tools/SimParity/`: 동일 시드·명령으로 웹과 C# 스냅샷 비교 |

- 시뮬레이션은 30Hz, 25×25 그리드, 적 최대 2,048슬롯이다. 적 배열은 Float32 저장과 double 계산을 구분하며 C#의 `JsMath.Round/Hypot`을 일반 `Math.Round` 등으로 대체하면 동일성에 영향을 줄 수 있다.
- 적은 웹 `InstancedMesh`, Unity `Graphics.RenderMeshInstanced`로 묶어서 그린다. Unity 적마다 GameObject를 만들지 않는다. 모든 풀을 무할당 구현으로 간주하지 않는다. 람다·콜백과 임시 데이터의 Tick 할당은 후속 측정 대상이다.
- Flow Field의 유한 공성 비용은 건물 통과 권한이 아니다. 최신 점유 검사·공격·파괴 이후 갱신을 함께 유지한다. 슬롯 재사용 시 세대 번호로 이전 타깃과 표시 데이터를 구분한다.
- 대포·화살의 비행은 시각 연출이며 피해는 즉시 적용된다. 투석병의 지연 투사체와 동일한 판정 방식으로 일반화하지 않는다.
- 저장 키 `verdant-keep-save-v1`과 데이터 `saveVersion: 6`은 서로 다른 개념이다. 웹은 도메인별 localStorage, Unity는 `Application.persistentDataPath/saves`를 쓴다. 초기화용 revision은 서버 저장 Revision의 구현이 아니다.
- 웹은 저장/복원에서 `Date.now()`를 직접 사용한다. C#은 `NowMs` 주입 경계가 있다. 전투 중 종료 후에는 같은 웨이브의 준비 상태로 복원하며 피해·처치 수입 유지와 쿨타임 초기화 정책을 함께 검토해야 한다.
- Unity의 파일 교체는 임시 파일 작성 후 `File.Replace`를 사용한다. 플랫폼이 이를 지원하지 않으면 이전 파일을 삭제하지 않고 실패 처리한다. 백업 내용의 정상성은 별도 개선 대상이다.
- Unity `Resources/DefenceWeb`의 재질·인스턴싱 셰이더와 GraphicsSettings의 인스턴싱 변형 보존을 함께 유지한다. 에디터에서 보인다는 이유만으로 Player 빌드의 셰이더 포함을 보장할 수 없다.

## 이번 최종 검사

실행 환경: Windows, Node `v22.17.1`, npm `10.9.2`, Python `3.14.0`, 대조 검사에 .NET SDK `8.0.404` 사용. 게임 코드·패키지·기획 수치는 변경하지 않았다.

| 검사 | 이번 결과 | 해석 범위 |
|---|---|---|
| `npm run check` | 통과 | package.json에 등록된 JS 구문 검사 |
| `npm test` | 202/202 통과 | 웹 규칙·저장·입력·표현 자동 테스트 |
| SimParity `tests` | 84/84 통과 | 엔진 없는 C# 검사. 실제 Unity EditMode 실행과 구분 |
| SimParity JS/C#/compare | 12개 시나리오·1,496개 스냅샷 일치, 허용 오차 0 | 포함된 시나리오에서의 동일성 |
| 현재 동작 확인 | 본부 Lv.1 확장 7→9, 메테오 쿨타임 복원 25→0, 보스 사망 후 일반 적 1명에서 battle 유지 | 정책 검토 항목으로 기록, 이번에 변경하지 않음 |
| 문서 검증 | 상대 파일 링크·명령·소스 경로 및 문서 변경 공백 검사 | 문서 작성 후 수행 |
| 새 Unity 빌드·EditMode·PlayMode | 이번에는 미실행 | 아래의 보존된 기존 결과와 구분 |
| 브라우저·Windows 수동 플레이·모바일 | 이번에는 미실행 | 소스 분석·자동 검사로 가독성·실기기 조작감을 보장하지 않음 |

웹에는 별도 빌드·TypeScript 검사 명령이 없다. `dist/` 자체가 직접 실행 소스이자 배포 산출물이다.

### 보존된 Unity 검증 결과

2026-12-09의 기존 `.sites-runtime/tuning-editmode.xml`은 **84/84**, `tuning-playmode.xml`은 **13/13** 통과다. `tuning-build.log`에는 Windows Development Player 빌드 보고서와 정상 종료가 남아 있고 `tuning-player/DefenceWeb.exe`가 존재한다. 이는 이번 신규 실행 결과가 아니다.

기존 검증 복사본과 현재 Unity 추적 파일 220개를 비교했으며 누락은 없고 차이는 4개다: 카메라 사용자 설정, `PC_RPAsset.asset`, `UniversalRenderPipelineGlobalSettings.asset`, `UnityConnectSettings.asset`. 뒤의 설정 이력은 [Unity 포팅 현황](../unity/PORTING.md)의 2026-12-09 설정 검토를 참고한다. 따라서 기존 빌드를 현재 로컬 설정 전체의 최종 검증으로 간주하지 않는다.

기존 실행 파일 SHA-256: `C8B0D73DC40E4F2CDDBF656CFB7257FCB8273DA22E44E12A8694CD8E275C6FB2`. 실행에는 exe 외 데이터 폴더·UnityPlayer 등 전체 빌드 폴더가 필요하다.

기존 성능 기록은 Ryzen 5 3600 / GTX 1660 / Unity 6000.3.21f1 / Editor 640×480 / PC 품질 / vSync 0 / 60FPS 제한 / 예열 2초 + 측정 20초에서 활성 500·1,000·2,000마리 평균 60FPS, Tick p95 1.777·3.505·6.904ms다. 상세 분포는 [Unity 포팅 현황](../unity/PORTING.md)에 있다. 이번에 재측정하지 않았고 모바일 30FPS 근거로 사용하지 않는다.

## 테스트 사이트와 보존 범위

- [기존 테스트 플레이](https://verdant-keep-defence-david.wemadeconnec-5602.chatgpt.site): Sites 프로젝트 `appgprj_6b11517cbb948191a460db165cb49676`, 정적 폴더 `dist`.
- 서비스에서 최신 저장 버전 **24**, 소스 `331f5457434c6d450009c60b505356b52e40e1e7`, 기존 배포 **succeeded**를 API로 확인했다. 새 배포를 실행한 것은 아니다.
- 현재 접근 정책은 **custom**, 허용 사용자 항목 4개·외부 방문자 수 3·그룹 0이다. 공개 상태나 소유자 전용으로 표현하지 않는다. 권한 있는 계정 로그인이 필요하며 개인 식별정보는 이 문서에 남기지 않는다.
- 루트 지침의 소유자 전용 표현, README의 기존 방문자 2명 설명과 현재 정책에 차이가 있다. 이번에는 권한을 변경하지 않고 실제 상태를 기록한다. 다음 배포 전 정책을 다시 확인한다.
- 이번 변경은 루트의 기술 문서만 대상이므로 게임 소스·Sites 버전·접근 정책을 변경하거나 재배포하지 않는다. Unity Windows 실행 파일도 정적 웹 사이트 배포 대상이 아니다.
- 로컬 보존물: `.sites-runtime/hold-20261209/`의 검사 로그, 추적 소스 281개 SHA-256 목록, 사용자 설정 복사·패치. 이 경로는 Git에 올라가지 않으므로 원격 백업 완료로 간주하지 않는다.

## 신규 프로젝트 재사용 검토

아래 비용은 상대적 검토 의견이며 일정 견적이 아니다. 이번에는 코드를 추출하거나 패키지화하지 않았다.

| 후보 | 재사용성·분리 비용 | 의존성과 이관 시 확인할 것 |
|---|---|---|
| `Simulation/`의 고정 Tick·적 배열·Flow Field·Spatial Grid | 높음, 중간 | `GameConfig`, 건물 점유·공성·세대 핸들을 함께 고려. `Navigation.cs`, `EnemyUnits.cs`에서 시작 |
| `SimParity/`의 동일 시드 회귀 비교 | 높음, 중간 | 시나리오·명령·스냅샷 형식은 게임에 종속. 다중 구현 유지 시 특히 유용 |
| `Presentation/DamageFeedback.cs`, `HeroPose.cs`, `SessionFlow.cs` | 높음, 낮음~중간 | 엔진 무관 상태 처리. 타깃 ID·시간·리셋 계약과 표시 용량을 맞출 것 |
| `Game/Input/TouchGesture.cs`, `CameraRig.cs`, 설정 에셋 | 중간, 중간 | Unity Camera·화면 좌표·UI 입력 차단·safe-area 및 DPI 조건 확인 |
| 적 인스턴싱·VFX 풀 | 중간, 중간 | URP 버전·재질·셰이더·Resources 포함·좌표 변환·빌드 변형 보존 필요 |
| 저장소 인터페이스·임시 파일 교체·초기화 보호 | 중간, 중간~높음 | `SaveStore`의 게임 전용 SaveData/Codec 분리, 정상 백업 보강. 서버 동기화 엔진으로 재사용할 수 없음 |
| 성능 시험·JSON 결과 기록 | 높음, 중간 | 저장 격리·활성 적 유지·중단 무효화 유지. 부하 시나리오와 기기 기준은 새 프로젝트에 맞춤 |
| 음악·효과음 합성과 재생 제한 | 중간, 낮음~중간 | 사용자 음량·앱 복귀·소리 활성화, 샘플 메모리·실청 품질 확인 |

웹 vendor의 Three.js 0.180.0은 MIT 라이선스 파일과 함께 보존한다. Unity 패키지 라이선스와 프로젝트 자체 코드·에셋의 사용 권한은 새 프로젝트로 이관할 때 확인한다. `LICENSE` 부재나 코드 접근 가능성을 외부 재배포 허가로 간주하지 않는다.

## 재개 시 우선 결정

먼저 기준 커밋과 로컬 카메라 값을 선택하고 검증을 재현한다. 그다음 승리·중단 복원·정상 백업 정책, 목표 모바일 기기와 합격 기준을 정한다. 일꾼·연구·서버 개발이나 엔진 전환은 별도의 범위 승인 뒤 진행한다. 이번 홀딩 문서 작성은 그 구현을 시작하는 승인이 아니다.
