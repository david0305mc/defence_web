# 두두레 리마스터 개발 재개 가이드

기준일: 2026-12-09 KST. [마무리 보고서](PROJECT_HOLD_REPORT.md)의 구현 기준을 복구하고, [미완료 작업 목록](PROJECT_HOLD_BACKLOG.md)에서 승인된 범위를 이어가기 위한 절차다. 명령은 별도 표시가 없으면 저장소 루트의 PowerShell에서 실행한다. 개인 경로·비밀정보는 커밋하지 않는 `AGENTS.local.md`에 둔다.

## 먼저 읽을 문서

1. 루트 [AGENTS.md](../AGENTS.md)와 존재하는 경우 `AGENTS.local.md`.
2. [마무리 보고서](PROJECT_HOLD_REPORT.md): 소스 기준, 로컬 설정 차이, 현재 기능, 검증 범위.
3. [웹 안내](../kingdom/README.md), [Unity 포팅 현황](../unity/PORTING.md), [SimParity 안내](../unity/tools/SimParity/README.md).
4. [미완료 작업 목록](PROJECT_HOLD_BACKLOG.md), [게임 설계](GAME_DESIGN.md), [전체 원안](ORIGINAL_REQUIREMENTS.md). 초기 설계·과거 테스트 수치를 최신 구현과 혼동하지 않는다.

## 보존할 파일과 환경

| 항목 | 기준 및 복구 방법 |
|---|---|
| 웹 | JavaScript ES modules, Node 22 이상. 이번 검사 Node 22.17.1 / npm 10.9.2. `kingdom/dist`·`tests`·`package.json` 보존 |
| 정적 서버 | Python 3. 이번 PC Python 3.14.0. Windows에서 `python3` 앱 별칭 대신 실행되는 `python`을 확인 |
| Three.js | 0.180.0, `kingdom/dist/vendor/`의 코드·라이선스 포함. npm 설치·번들 빌드는 필요 없음 |
| Unity | **6000.3.21f1 (c02631ffc030)**. Hub에서 같은 버전 설치. Windows 빌드 지원과 정식 라이선스 필요 |
| Unity 패키지 | URP 17.3.0, Input System 1.20.0, uGUI 2.0.0, Test Framework 1.6.0. 전체 기준은 `Packages/manifest.json`과 `packages-lock.json` |
| C# 대조 검사 | .NET SDK 8.0.404로 실행 확인, target `net8.0`, C# 9. SDK 10 기본 선택 시 net8 참조 팩 문제를 구분 |
| Unity 원본 | `Assets`와 모든 `.meta`, `Packages`, `ProjectSettings` 보존. 씬·Resources·셰이더·설정 에셋 포함 |
| 자동 생성물 | Library·Temp·obj·Logs·IDE 프로젝트는 Git 제외. 기존 Library가 없어도 원본에서 재생성할 수 있어야 함 |
| 로컬 증거 | `.sites-runtime/hold-20261209/`, 기존 `tuning-*.xml/log`, `tuning-player/` 전체. Git 제외이므로 별도 보관 필요 |
| 작업 중 설정 | 카메라 에셋 원본과 패치. 기준 커밋에 없는 변경이므로 담당자 결정 후 적용 |
| 실행 저장 | 웹 도메인별 localStorage, Unity `Application.persistentDataPath/saves`. 소스 저장소에 자동 포함되지 않음 |

패키지는 재개 직후 일괄 업그레이드하지 않는다. 설치된 AI Navigation·Multiplayer Center 등의 패키지 이름만으로 해당 게임 기능이 구현됐다고 판단하지 않는다. 웹 글꼴은 외부 Google Fonts를 사용하며 연결 실패 시 시스템 글꼴로 대체된다.

## 소스와 작업 상태 복구

```powershell
git status --short --branch
git log -5 --oneline
git remote -v
git branch -avv
git worktree list
git -C kingdom status --short --branch
git -C kingdom log -3 --oneline
```

구현 기준은 루트 `b42694856dd0b5a6967e34014544a727ee56abf5`, Sites 소스 `331f5457434c6d450009c60b505356b52e40e1e7`이다. 이후 문서 커밋이 붙는 것은 정상이다. 미커밋 변경을 확인하기 전 `reset --hard`, `clean`, 브랜치 강제 전환을 실행하지 않는다.

새 PC는 접근 가능한 프로젝트 원격에서 clone한다. 루트 clone에는 실제 `kingdom/` 파일이 포함되지만 **중첩 `kingdom/.git` 메타데이터는 복원되지 않는다**. 이 상태의 `git -C kingdom`은 부모 저장소를 찾을 수 있으므로 반드시 아래 명령으로 두 저장소의 최상위 경로가 다른지 확인한다.

```powershell
git rev-parse --show-toplevel
git -C kingdom rev-parse --show-toplevel
```

Sites 배포를 재개할 때만 기존 프로젝트 ID로 소스 자격을 갱신하고 Sites 공식 소스 열기 절차로 중첩 저장소를 복구한다. 기존 폴더에 무조건 `git init`하거나 루트 원격을 Sites 원격으로 바꾸지 않는다. `.openai/hosting.json`과 실제 게임 파일을 보존한다.

이 PC의 GitHub SSH는 공개키 인증 실패, 같은 저장소 HTTPS 읽기는 성공했다. SSH 키 또는 기존 HTTPS 인증을 복구하고 `git ls-remote`로 확인한다. 토큰을 원격 URL·문서·로그에 넣지 않는다.

카메라 로컬 변경을 이어받을 때는 [마무리 보고서의 값 비교](PROJECT_HOLD_REPORT.md)를 먼저 검토한다. 로컬 보존 패치를 사용할 경우 다음처럼 적용 가능 여부만 먼저 검사한다.

```powershell
git apply --check .sites-runtime/hold-20261209/camera-input-user-change.patch
```

이미 같은 변경이 적용된 작업 트리에는 다시 적용하지 않는다. 기존 카메라 설정을 임의로 덮어쓰지 않는다. Play Mode의 ScriptableObject 수정도 디스크에 남을 수 있다.

## 웹 실행과 자동 검사

```powershell
Set-Location kingdom
node --version
npm.cmd run check
npm.cmd test
python -m http.server 4173 --bind 127.0.0.1 --directory dist
```

[로컬 플레이](http://127.0.0.1:4173/)에서 시작한다. 서버는 별도 터미널에서 유지하고 종료 시 Ctrl+C를 누른다. `localhost`와 `127.0.0.1`은 저장 origin이 다를 수 있으므로 테스트 주소를 통일한다.

npm이 없다면 Node로 `package.json`의 check 명령에 나열된 모듈을 각각 `node --check`하고 `node --test tests/*.test.js`를 실행한다. 별도 `npm run build`·TypeScript 검사는 존재하지 않는다. 홀딩 시점 기준은 구문 검사 통과·202개 테스트 통과다.

웹 성능 모드는 [500마리 시험](http://127.0.0.1:4173/?benchmark=500)이다. 일반 저장을 읽거나 쓰지 않는다. 프레임 p50/p95/p99·활성 수·품질·시드·버린 시간·기기를 함께 기록한다.

## 웹과 C# 동일성 확인

루트에서 새 터미널을 열고 실행한다. 기본 SDK가 net8을 정상 지원하는 경우 [SimParity README](../unity/tools/SimParity/README.md)의 일반 `dotnet run` 명령도 사용할 수 있다. 다음은 이번에 검증한 SDK 8을 직접 선택하는 방식이다.

```powershell
Set-Location unity/tools/SimParity
$dotnetExe = (Get-Command dotnet).Source
$sdk8 = Join-Path (Split-Path $dotnetExe) 'sdk/8.0.404/dotnet.dll'
if (!(Test-Path -LiteralPath $sdk8)) { throw '검증용 .NET SDK 8.0.404 설치 경로를 확인하세요.' }

node run-js.mjs
& $dotnetExe $sdk8 run --project Runner -- tests
& $dotnetExe $sdk8 run --project Runner -- scenarios
node compare.mjs
```

각 명령의 종료 코드가 0인지 확인한 뒤 다음으로 진행한다. 기준은 C# 84개 통과, 12개 시나리오의 1,496개 스냅샷 완전 일치다. 오차를 늘려 실패를 숨기지 않는다. 이 검사는 실제 Unity 컴파일·씬·UI·렌더 검사의 대체가 아니다. `Runner/bin`, `Runner/obj`, `out-*.json`은 생성물이며 커밋하지 않는다.

## Unity 실행과 검증 빌드

Hub에서 `unity/Defence_web/Defence_web/`를 연다. `Assets/Scenes/SampleScene.unity`에서 Play하면 `KingdomRunner`가 자동 생성된다. 인트로를 넘기고 **나의 왕국 시작하기**를 누른다. 소리는 기본 꺼짐이다.

명령줄 검증은 같은 프로젝트를 연 Unity를 정상 종료한 뒤 실행한다. 작업을 유지해야 한다면 현재 소스의 `Assets`·`Packages`·`ProjectSettings`를 **별도 검증 폴더**에 복사하고 아래 `$unityProject`를 그 경로로 지정한다. 실행 중인 에디터를 강제 종료하거나 검증 목적으로 사용자 설정을 복원하지 않는다.

```powershell
$repoRoot = (Get-Location).Path
$unityExe = Read-Host 'Unity 6000.3.21f1 Editor/Unity.exe의 전체 경로'
if (!(Test-Path -LiteralPath $unityExe)) { throw 'Unity 실행 파일을 확인하세요.' }
$unityProject = Join-Path $repoRoot 'unity/Defence_web/Defence_web'
$validationOut = Join-Path $repoRoot '.sites-runtime/resume-validation'
New-Item -ItemType Directory -Force $validationOut | Out-Null

$editArgs = @('-batchmode', '-nographics', '-projectPath', $unityProject,
  '-runTests', '-testPlatform', 'EditMode',
  '-testResults', (Join-Path $validationOut 'editmode.xml'),
  '-logFile', (Join-Path $validationOut 'editmode.log'))
& $unityExe @editArgs
```

EditMode 종료와 XML 결과를 확인한 뒤 PlayMode를 실행한다. PowerShell에서 GUI 실행 파일을 시작하면 제어가 바로 돌아올 수 있으므로 프로세스 종료와 출력 파일 갱신을 확인한다. 같은 프로젝트에 검증을 중복 실행하지 않는다.

```powershell
$playArgs = @('-batchmode', '-projectPath', $unityProject,
  '-runTests', '-testPlatform', 'PlayMode',
  '-defence-save-dir', (Join-Path $validationOut 'test-saves'),
  '-testResults', (Join-Path $validationOut 'playmode.xml'),
  '-logFile', (Join-Path $validationOut 'playmode.log'))
& $unityExe @playArgs
```

PlayMode는 그래픽 장치를 사용하므로 `-nographics`를 붙이지 않는다. 기존 기준은 EditMode 84개, PlayMode 13개 통과다. `-runTests`에는 `-quit`를 추가하지 않는다. 시험 저장 경로는 실제 저장과 분리하지만 PlayerPrefs 음량·표시 설정은 별도 저장이므로 필요하면 별도 시험 계정에서 실행한다.

```powershell
$buildArgs = @('-batchmode', '-quit', '-projectPath', $unityProject,
  '-executeMethod', 'DefenceWeb.Editor.ValidationBuild.Windows',
  '-defence-build-output', (Join-Path $validationOut 'player/DefenceWeb.exe'),
  '-logFile', (Join-Path $validationOut 'build.log'))
& $unityExe @buildArgs
```

빌드 종료와 Build Report의 성공을 확인한다. 이 진입점은 SampleScene을 포함한 **Windows 64비트 Development Player**를 만든다. Android/iOS 빌드나 출시용 패키지가 아니다. Player 실행 시에도 `-defence-save-dir`로 시험 저장 경로를 전달한다. exe만 복사하지 않고 생성된 Player 폴더 전체와 소스 기준·해시를 보관한다.

## 최소 수동 확인

- 인트로 건너뛰기·시작·소리 켜기, 세로/가로 화면과 UI 스크롤.
- 준비 중 배치·회전·무료 이동·강화·합성·철거·폐허 복구. 자원 부족·겹침 실패의 상태 보존.
- 영웅 3명 교체·QWER·자동/수동·집결지, 전투 중 교체·건설 제한과 수리 허용.
- 성벽 공성·파괴 후 전진, 투석/보스 예고·피격·효과, 승패·20웨이브 완료.
- 저장·재실행·정상 백업·초기화 취소/확정. 실제 진행 데이터로 파괴적 시험을 하지 않는다.
- 포커스 상실·앱 복귀·취소 터치·메뉴 일시정지. 모바일에서는 실제 OS 종료·회전·노치까지 확인한다.

Unity 성능 시험은 도움·설정의 500/1,000/2,000마리 항목이다. 일반 저장과 분리되며 결과는 `Application.persistentDataPath/benchmarks`에 기록된다. 시드 `0x5EED`, 예열 2초·측정 20초의 Splash 부하이며 영웅은 제외된다. 시험 중 앱 전환·화면 회전은 결과를 무효화할 수 있다.

## 저장 데이터와 증거 보관

웹은 동일 도메인·기기의 브라우저 저장에 의존한다. Unity는 `Application.persistentDataPath`의 실제 값을 해당 기기에서 확인한다. 현재 companyName/productName은 `DefaultCompany`/`Defence_web`이며 변경하면 저장 경로에 영향을 줄 수 있다.

기존 저장을 보존해야 한다면 게임을 종료한 뒤 정상 저장·백업·초기화 기록·마이그레이션 백업을 함께 별도 보관한다. 개인 저장은 소스 저장소에 올리지 않는다. 기기 시각 변경과 재접속 반복은 서버 시간 기반 경제 검증을 대신하지 않는다.

현재 로컬 증거는 `.sites-runtime/hold-20261209/`에 있다. `source-manifest.json`은 281개 추적 소스의 SHA-256을 기록한다. 사용자 카메라 설정은 `CameraInputSettings.user.asset`와 `camera-input-user-change.patch`로 보존했다. 이 경로와 기존 Unity 전체 빌드 폴더는 Git에서 제외되므로 PC 이전 전에 별도 보관해야 한다. 이번 작업이 외부 백업 업로드까지 수행한 것은 아니다.

## 수정 완료와 배포

승인된 게임 수정 후에는 적용 지침에 따라 검사 → 루트 실제 파일 커밋·푸시 → Sites 소스 커밋·푸시 → 해당 커밋의 산출물 배포 → 성공·접근 상태 확인 순서로 진행한다. 문서만 수정하거나 Unity 산출물만 변경한 경우 정적 웹 게임의 새 배포와 구분한다.

기존 프로젝트 ID와 `static.directory: dist`를 유지한다. Sites 버전 24의 소스 기준은 `331f545`다. 현재 실제 접근은 **custom**이므로 소유자 전용 배포 도구를 무조건 선택하지 않는다. 루트 지침·기존 설명과 실제 권한의 차이를 재확인하고 사용자 승인 없이 접근 범위를 바꾸지 않는다.

[기존 플레이 URL](https://verdant-keep-defence-david.wemadeconnec-5602.chatgpt.site)은 허용 계정 로그인이 필요하다. 이 로그인은 게임 계정·서버 저장·기기 간 동기화를 제공하지 않는다. 배포 API 성공과 실제 브라우저·실기기 플레이 검증을 각각 기록한다.
