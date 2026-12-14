# SimParity — 웹 원본과 Unity 시뮬레이션 대조 검사

Unity 포팅 시뮬레이션(`Assets/Scripts/Simulation/`)이 웹 원본(`kingdom/dist/`)과 같은 결과를 내는지 확인한다.
Unity 에디터 없이 Node와 .NET SDK만으로 실행된다.

## 실행

```bash
cd unity/tools/SimParity
node run-js.mjs                                   # 웹 원본 실행 → out-js.json
dotnet run --project Runner -- scenarios          # C# 포팅 실행 → out-cs.json
node compare.mjs                                  # 처음 달라지는 값 보고
dotnet run --project Runner -- tests              # EditMode 테스트를 NUnit 없이 실행
dotnet run --project Runner -c Release -- bench   # 시뮬레이션 Tick 시간(렌더링 제외)
```

- `scenarios.json`의 각 시나리오는 같은 시드·같은 명령으로 두 구현을 돌리고, `snapshotEvery` Tick마다 상태(자원·건물·영웅·보병·모든 적)를 비교한다.
- 허용 오차 기본값은 0이다(완전 일치). `node compare.mjs out-js.json out-cs.json 1e-9`처럼 지정할 수 있다.
- `Runner/NUnitShim.cs`는 오프라인 빌드용 최소 NUnit 대체다. Unity에서는 실제 NUnit을 쓰므로 테스트 코드는 이 파일에 있는 API만 사용한다.

## 명령

| 명령 | 의미 |
|---|---|
| `running b` | 시뮬레이션 진행 여부 |
| `resources g w s` | 자원 설정 |
| `build type x z` · `upgrade ref` · `fuse ref ref spec` · `targetPriority ref p` | 건설·강화·합성·우선순위. `ref`는 `first:archer`처럼 종류별 순번 |
| `clearType type` | 해당 종류 건물 제거 |
| `expand` · `wave n` · `selectHero id` · `heroAuto b` | 영토 확장·웨이브 지정·영웅 선택·자동 스킬 |
| `setRally x z` · `moveHero x z` | 집결지·영웅 이동 |
| `heroSkill key [nearest]` · `meteor x z` · `repairSkill` | 스킬 사용 |
| `startWave` · `ticks n` | 웨이브 시작·Tick 진행 |
| `play n` | 결과 후 즉시 다음 웨이브 시작하며 진행 |
| `playAuto n` | 준비 시간을 지키며 진행(보스·수동 웨이브만 즉시 시작) |
| `roundtrip` | 저장 JSON으로 썼다가 다시 불러오기(JSON 글자도 비교) |

보스 대조 시나리오는 `bossAttack x z targetX targetZ`로 해당 웨이브 보스를 만들고 예고를 시작한다. 공격 종류·단계·방향·고정 표적 좌표를 매 Tick 비교하며 사망 취소와 저장 재접속도 확인한다.
