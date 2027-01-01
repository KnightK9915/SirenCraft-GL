# SirenCraft-GL

[简体中文](README.md) · [繁體中文](README.zh-TW.md) · [English](README.en.md) · [日本語](README.ja.md) · **한국어**

[SirenCraft](https://github.com/extrant/SirenCraft)의 글로벌 클라이언트용 포크입니다. 인터페이스 언어 5종을 지원하며 기존 IPC를 그대로 사용합니다. 아래 벤치마크 결과는 원본 프로젝트에서 가져왔습니다.

## 게임 내 설치 및 업데이트

`/xlsettings`의 실험적 기능 탭에서 사용자 지정 플러그인 저장소 항목을 찾으세요. 아래 주소를 붙여 넣고 **+** 를 누른 뒤 활성화 상태를 확인하고 저장하세요.

```text
https://raw.githubusercontent.com/KnightK9915/AetherPlaza/main/repo.json
```

기존 SirenCraft-GL 전용 저장소 주소를 삭제하고 위의 AetherPlaza 주소를 사용하세요. 이미 등록했다면 다시 추가할 필요가 없습니다.

`/xlplugins`에서 **SirenCraft-GL** 을 검색해 설치하세요. 이후 설치된 플러그인 목록에서 업데이트를 확인할 수 있습니다.

> `SirenCraft.dll`을 직접 불러온 경우 해당 개발용 플러그인을 먼저 비활성화하세요. 원본과 GL 버전은 내부 이름이 `SirenCraft`로 같으므로 동시에 불러오지 마세요.

## 플러그인 언어

`/sirencraft`로 설정을 열고 첫 줄에서 언어를 선택하면 바로 저장됩니다. `/sirencraft lang ko` 명령으로도 전환할 수 있습니다. 지원 코드는 zh-cn, zh-tw, en, ja, ko입니다. 게임 내 창과 명령어 도움말에만 적용되며 설치 관리자 설명, 로그, 오프라인 CLI, IPC는 원문을 유지합니다.

- 중국어 간체는 원본의 명칭을 사용합니다. 영어와 일본어 기술명 및 제작 결과물 이름은 Lumina를 통해 로컬 클라이언트에서 ID로 읽습니다.
- 중국어 번체와 한국어 명칭은 [번체](https://github.com/thewakingsands/ffxiv-datamining-tc) 및 [한국어](https://github.com/Ra-Workspace/ffxiv-datamining-ko/tree/refactor/csv) 데이터의 Item, Action, CraftAction, Addon, Status 시트에서 가져옵니다. 게임 데이터와 명칭의 권리는 SQUARE ENIX에 있습니다.
- 번체 자료에 없는 결과물 이름 488개와 Action 46843, Addon 14218은 자료가 갱신될 때까지 간체를 번체로 변환해 사용합니다. 번역이 없는 신규 아이템은 영어로 표시합니다.
- 번역 파일은 `plugin/SirenCraft.Plugin/Locale`에 있습니다. `UI.txt`는 키, 간체, 번체, 영어, 일본어, 한국어 순으로 세로줄로 구분합니다. `Regional.tsv`의 열은 시트명, 행 ID, 번체, 한국어 순입니다. 두 파일 모두 DLL에 포함되므로 수정 후 다시 빌드하세요.
- `python -X utf8 -I tools/check_locale.py`로 자리 표시자, 키, 번역 누락을 검사합니다. LocalExport를 빌드한 뒤 로컬 sqpack 경로를 인수로 추가하면 영어와 일본어 제작 상태 명칭도 대조합니다.

## 로컬 빌드 및 업데이트

.NET 10 SDK, Python 3.10 이상, 글로벌 버전 Dalamud API 15를 설치하고 저장소 루트에서 PowerShell로 실행하세요.

포함된 데이터는 같은 버전의 글로벌 클라이언트에서 추출한 데이터와 일치하므로 바로 사용할 수 있습니다. 개발 라이브러리가 기본 위치에 없다면 현재 터미널에서 `DALAMUD_HOME`을 `Lumina.dll`이 있는 폴더로 설정하세요.

```powershell
python -B -X utf8 -I tools/update_gl.py --keep-net
```

XIVLauncher 설정에서 게임 경로를 읽습니다. `--game "D:\Games\FFXIV"` 옵션으로 설치 폴더나 game 폴더를 지정할 수 있습니다. `--check`는 추출과 비교만 수행하며 `--dry-run --keep-net`은 자체 테스트도 실행합니다. 일반 업데이트는 테스트를 통과한 뒤 데이터를 교체하고 플러그인을 빌드합니다. 이전 데이터는 `backup`에 보관합니다.

클라이언트의 영어 기술 설명을 레벨별로 분석해 `action_effects.tsv`에 저장합니다. 기술이 변경되면 업데이트가 중단됩니다. 변경 사항을 검토하고 필요한 규칙을 수정한 뒤 `--skills-checked`를 추가해 다시 실행하세요. 자체 테스트는 여전히 통과해야 합니다. 기술 수치와 최대 레벨이 프로그램에 포함되므로 표를 수정한 뒤 다시 빌드하세요.

- Dalamud에 포함된 Lumina로 로컬 sqpack에서 영어 시트를 읽으며 게임 언어는 바뀌지 않습니다. `tools/LocalExport/layout.json`과 구조가 다르면 중단합니다. 열을 확인한 후 구조 서명을 갱신하세요.
- 제작법, 장비, 음식, 약품, 마테리아는 아이템 ID로, 기술은 기술 ID로 기존 중국어 명칭을 찾습니다. 없으면 영어로 표시합니다. `data`의 명칭 자료, 상태 확률, 장비 세트, 테스트 자료와 모델을 유지하세요.
- `plugin/SirenCraft.Plugin/bin/Release/SirenCraft.dll`을 불러오세요. 같은 폴더의 종속 파일과 data 하위 폴더가 필요합니다. 내부 이름이 SirenCraft로 같으므로 원본과 동시에 불러오지 마세요.
- `/sirencraft demo`를 실행한 후 연습 제작으로 작업량, 품질, 내구도, 상태, 단축바 강조 표시와 복기를 확인하세요. 자동 기술 사용은 기본적으로 꺼져 있습니다.

## 공방 일지

설정에서 주간과 야간 테마를 전환할 수 있습니다. `/sirencraft records`로 로컬 제작 기록을 확인하세요. 삭제를 한 번 더 확인하면 모든 달의 기록이 삭제되고 통계가 초기화됩니다.

우주 개척 임무에서는 몇 번째 물품을 제작 중인지 확인해 우주 안정된 솜씨와 기적의 물질의 공용 사용 횟수를 이후 제작에 남겨 둡니다. 제작 수량이 유동적인 임무는 제외합니다. 임무 소장품은 최고 등급 기준에 도달하면 700점, 최대 품질이면 1,000점입니다. 대부분의 금 등급은 모든 물품에서 만점이 필요하므로 최대 품질을 목표로 하며 현재 점수와 금 등급 기준을 표시합니다.

## 프로젝트 소개

FINAL FANTASY XIV 제작 도우미입니다. 기술을 사용할 때마다 현재 상태와 남은 자원으로 다음 행동을 계산합니다. 일반 제작법, 소장품, 레벨 상승용 제작, 고난도 제작법에 같은 계산 방식을 사용합니다.

저장소에는 계산 엔진, 글로벌 버전 Dalamud 플러그인, 오프라인 시뮬레이터, 학습 및 평가 코드가 포함되어 있습니다.

![계산 설정 21종과 제작법 56개 비교](results/全景.png)

## 벤치마크

icexiv의 [craft-solver-bench](https://github.com/icexiv/craft-solver-bench)로 패치 2.0–7.55의 제작법 56개를 평가했으며 그중 19개는 고난도입니다. 모든 도구에 같은 제작 상태와 난수열을 적용했습니다.

| | 전체 56개 | 고난도 19개 | 고난도 단계당 시간 |
|---|---|---|---|
| **SirenCraft** | **98.3%** | **97.9%** | 1 ms |
| SirenCraft, 한 단계 더 탐색 | 98.3% | 97.7% | 12 ms |
| icexiv 최고 설정, 개발자 공개 수치 | 98.0% | 95.8% | |
| icexiv 최고 설정, 원본 프로젝트 재측정 | 97.8% | 95.4% | 43 ms |

![패치별 결과](results/分区.png)

고난도에서는 주로 6.x 모웬 도구 제작법에서 차이가 나 icexiv보다 약 2%p 높았습니다. 전체 차이는 오차 범위 안이며 7.x 일반 제작법에서는 약간 낮았습니다.

기존에는 제작법마다 30~50회씩 진행했습니다. 200회씩 재측정한 결과 전체 98.1%, 고난도 97.7%였습니다. 한 단계 더 탐색하면 98.2%, 97.8%로 계산 시간이 약 10배가 되어 기본 깊이는 2단계입니다.

달성률은 최고 등급만 집계합니다. 다음 그림은 실제 게임 내 보상에 따른 점수입니다.

![보상 기준 점수](results/规则得分.png)

메모리 사용량은 91MB이며 Rust로 작성된 icexiv는 10여 MB입니다. 아래는 실행 비용 비교입니다.

![실행 비용](results/开销.png)

장비가 부족하면 달성 가능성을 계산해 목표 등급을 낮춥니다. 장비가 10레벨 또는 20레벨 낮을 때 icexiv보다 만점 비율은 낮지만 제작 실패도 크게 줄어듭니다.

![장비가 부족할 때의 결과](results/低装.png)

제작법별 원점수, 단계 수, 소요 시간은 `results/`에서 확인하세요.

## 계산 원리

제작은 기술 성공 여부와 다음 상태의 확률을 아는 1인 의사 결정 문제입니다. 학습한 가치 함수와 깊이를 제한한 기대값 탐색(expectimax)으로 각 결과에 정확한 확률을 적용합니다. 같은 상황이면 같은 기술을 제안합니다.

**가치 함수**는 기술 결과가 반영되고 다음 상태가 드러나기 전의 상황을 평가합니다. 347차원 희소 입력과 256 → 32 → 32 은닉층, 약 9만 8천 개의 매개변수를 가진 MLP가 시간 할인을 적용한 달성 확률과 남은 시간을 예측합니다. 고정 특성은 NNUE처럼 시작할 때 한 번만 누적합니다. 직접 구현한 256비트 SIMD 순전파는 약 1마이크로초 걸립니다.

**입력 특성**은 남은 작업량과 품질을 각각 기본 증가량으로 나눠 구간별 선형으로 인코딩합니다. 상태 확률, 최대 내구도, 습득한 기술도 입력합니다. 제작법 ID에 의존하지 않아 장비, 제작법, 레벨이 달라도 같은 모델을 사용합니다.

**탐색**은 기본 2단계입니다. 사용 가능한 기술 중 상위 6개를 펼치고 현재 최고 평가값의 80% 미만인 가지는 제외합니다. 성공 여부와 상태별로 분기한 뒤 다음 단계에서 모든 후보를 평가하고 최댓값을 반환합니다. 가치에서 소요 시간과 시간 단가의 곱을 빼서 확률이 비슷하면 빠른 경로를 선택합니다.

**단계별 목표**는 소장품과 HQ 제작에 적용합니다. 최고 등급 확률이 80% 미만이면 루트에서 등급별 보상의 가중합을 평가합니다. 필수 품질이 있는 제작법은 달성 확률만 최적화합니다.

**학습**은 자가 대전과 근사 가치 반복을 결합합니다. ε-탐욕 정책으로 기술을 선택하고 모든 기술과 상태에 대해 한 단계 벨만 갱신을 한 뒤 TD(λ)로 결과를 전파합니다. 경험 재생 버퍼는 300만 건이며 Adam으로 달성 확률은 교차 엔트로피, 시간은 제곱 오차를 최소화합니다. 제작법 1만 3천여 개를 772개 그룹으로 묶고 레벨, 능력치, 전문장인 여부, 교묘한 손놀림 습득 여부를 무작위로 선택합니다. 난이도, 내구도, 상태 확률도 바꾸고 때로는 제작 중간부터 시작합니다. 학습에는 CPU만 사용합니다.

계산 엔진은 외부 라이브러리나 네트워크 연결 없이 순수 C#으로 동작합니다.

## 플러그인

데이터를 갱신한 후 플러그인만 빌드할 수 있습니다.

```powershell
dotnet build plugin/SirenCraft.Plugin -c Release
```

Dalamud 개발 플러그인 경로에 `plugin/SirenCraft.Plugin/bin/Release/SirenCraft.dll`을 추가하세요.

제작 창 옆에 다음 기술, 달성 확률, 남은 시간이 표시되고 단축바의 기술이 강조됩니다. 후보 기술, 이후 순서, 확률 추이를 보여 주는 패널은 설정에서 끌 수 있습니다.

- `/sirencraft` 설정 열기
- `/sirencraft demo` 게임 내 조작 없이 제작 시뮬레이션 실행
- `/sirencraft review` 직전 제작 복기

‘자동으로 기술 사용’은 **기본적으로 꺼져 있습니다.** 기본 대기 시간은 500ms입니다. 이 기능은 게임 이용 약관을 위반하며 계정이 정지될 수 있습니다.

제작 기록은 로컬에만 저장되며 캐릭터 이름과 서버 이름은 포함하지 않습니다. 기록을 끌 수도 있습니다.

### 다른 플러그인과 연동

Dalamud IPC로 기본 형식과 JSON을 전달합니다. DLL 참조는 필요하지 않습니다.

```csharp
var solve = pi.GetIpcSubscriber<string, string>("SirenCraft.Solve");
var reply = solve.InvokeFunc("""{ "recipe": 38253, "craftsmanship": 5700, "control": 5600, "cp": 650, "level": 100 }""");
// { "ok": true, "name": "闲静", "actionId": 100394, "chance": 0.8, "seconds": 170.4, ... }
```

제작 중 `SirenCraft.GetNextAction`는 다음 기술 ID를 반환하고 `SirenCraft.AdviceChanged`는 추천이 바뀔 때 알립니다. [호출 예시](plugin/示例/调用示例.cs)를 참고하세요. 다른 플러그인은 자동 기술 사용을 켤 수 없습니다.

## 현재 제한 사항

- 90레벨 이상 일반 제작법의 고품질 상태 확률은 12%와 25%라는 추정치가 있습니다. 데이터가 더 쌓일 때까지 18%로 계산합니다.
- 제작 시설 효과가 필수인 제작법은 지원하지 않습니다.
- 게임 업데이트 후 로컬 데이터를 다시 추출하고 제작 화면과 기술 규칙을 확인하세요.

## 오프라인 시뮬레이터

```powershell
dotnet build src/SirenCraft.Cli -c Release
dotnet src/SirenCraft.Cli/bin/Release/net10.0/sirencraft.dll selftest
dotnet src/SirenCraft.Cli/bin/Release/net10.0/sirencraft.dll play 38253 --preset high --specialist
```

인수 없이 실행하면 전체 명령어를 볼 수 있습니다.

## 벤치마크 재현

craft-solver-bench를 다운로드하고 `runner`에 `tools/bench/runner-windows.patch`를 적용한 뒤 Cargo로 빌드하세요. Linux 전용 실행기의 프로세스 시작과 메모리 측정만 변경하며 시뮬레이터와 난수는 그대로 유지합니다. 이어서 다음 명령을 실행하세요.

```powershell
dotnet build tools/bench -c Release
python -X utf8 -I tools/bench/run.py --bench <benchmark-dir> --runner <bench-runner.exe> --cmd "dotnet tools/bench/bin/Release/net10.0/sirencraft-bench.dll" --out results/bench/sirencraft.json
python -X utf8 -I tools/chart/charts.py --bench <benchmark-dir>
```

`tools/train`은 CPU만 사용해 모델을 학습합니다. 게임 업데이트 후 `tools/update_gl.py`를 실행하면 로컬 데이터를 추출하고 필요에 따라 추가 학습합니다. 새 모델과 기존 모델을 비교해 성능이 떨어지지 않을 때만 교체합니다.

## 감사의 말

비교 대상인 [icexiv-craft](https://github.com/icexiv/icexiv-craft)의 개발자가 벤치마크도 제작했습니다. 제작 규칙 검증에는 [Artisan](https://github.com/PunishXIV/Artisan), [Craftimizer](https://github.com/WorkingRobot/Craftimizer), [raphael-rs](https://github.com/KonaeAkira/raphael-rs), [Teamcraft](https://github.com/ffxiv-teamcraft/simulator) 자료를 참고했습니다. 중국어 명칭은 [ffxiv-datamining-cn](https://github.com/thewakingsands/ffxiv-datamining-cn)에서 가져왔습니다. 자세한 내용은 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)를 확인하세요.

코드는 MIT 라이선스를 따릅니다. 게임 데이터 및 명칭의 권리는 SQUARE ENIX에 있으며 이 프로젝트는 해당 회사와 관련이 없습니다.
