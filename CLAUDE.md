# Project_N — 작업 규칙 (Claude)

해왕성 저궤도 채굴 정거장을 지키는 디펜스 슈팅 (Project_D에서 방향 전환). 1인 개발, 취미 + 포트폴리오.
Unity 6000.3.24f1 · URP · Linear · Input System 전용. GitHub SableGood/project_n (데스크탑·노트북 번갈아).

## 규칙
- 답은 한국어로 짧게. 같은 실수 반복 금지 · 사용량은 최소로.
- 컴파일·플레이 확인은 사용자가 직접 함 → Claude는 Unity를 열거나 조작하지 않음. 대신 코드를 꼼꼼히 다시 읽을 것.
- 버전마다: CHANGELOG.md 맨 위(날짜 "## YYYY-MM-DD" 아래, CRLF · BOM 없음) · `BuildInfo.Version` 올리기 · 바꾼 원본 백업 · 배운 점은 아래 교훈에 (주제 칸에 한 줄, 겹치면 합치기).
  - 백업: 데스크탑 `C:\Users\sabre\Desktop\Project_D\_backup_N\before_vNNN\<상대 경로>` · 노트북 `C:\Users\rdcp8\OneDrive\바탕 화면\2026 Project_D\_backup_N\before_vNNN\…`
- 배포: 기기 원본을 가져와 지난 배포본과 같은지 확인 → 출력 폴더에 복사 → 백업 반영 → 몇 초 뒤 패치 반영 (같은 차례에 복사·반영하면 옛 내용이 써짐).
- 히트스톱·시간 정지 연출 금지 (멀티 대비). 멀티 대비: 판정은 한곳(나중에 호스트), 전역 static 상태는 최소로.
- 개발 순서: 싱글 게임플레이 완성 → 캠페인 → 멀티플레이 (스토리는 캠페인 때).
- 모듈 역할: 요격 = 공격 / 방어 = 데브리·적 투사체만 막음 / 로봇팔 = 수리 / 디버프·지원은 따로. Project_D 익살 포탑은 안 가져옴.

## 교훈

### 작업·코드 편집
- 파일 인코딩: .cs = UTF-8 BOM + CRLF · .md = CRLF BOM 없음 · 셰이더 CRLF. 파이썬으로 바꿀 땐 바꿀 문자열이 정확히 한 번 있는지 확인 (`ed.rep`).
- 파이썬으로 C# 메서드 끝을 찾을 때 '    }\n'(4칸)은 8칸 안에도 있음 → 줄 머리까지 포함 · 같은 이름이 다른 클래스에 있으니 클래스 범위 안에서만 찾고, 고친 뒤 괄호 수 확인 (v047·v050).
- GrayboxHUD·HangarModule은 partial 여러 파일 → 새 멤버 이름이 다른 partial과 겹치는지 먼저 확인 (CS0102). 같은 클래스 안 메서드 이름이 형 이름과 같으면 typeof(형)이 깨짐.
- `tools/ed.py`는 읽을 때 CRLF → LF로 바꿈 → old·new 문자열은 `\n`으로 (`\r\n`이면 0번 찾음).
- 줄 끝에 `// 주석`을 붙이는 치환은 **줄 전체**를 old로 잡을 것 — 여러 인자가 한 줄인데 중간까지만 잡으면 나머지 인자가 주석에 먹힘 (v123 CS1026).
- 메서드 맨 바깥 `if (… out Vector2 ts)`의 out 변수는 메서드 전체 범위 → 그보다 앞의 안쪽 블록에서 같은 이름을 쓰면 CS0136 (v116 GrayboxHUD.Hero `ts`). 새 지역 변수는 그 메서드 전체에서 이름을 grep.
- if와 else 사이에 줄을 끼우지 말 것 (v103 CS8641). 코드를 지울 땐 그 코드만 쓰던 필드도 지움 (CS0414). `const bool`로 일찍 return 하지 말 것 (CS0162).
- Station 안에서 `Upgrades`는 정수 속성 → 강화 클래스는 `ProjectN.Upgrades`로.
- 파이썬 삼중따옴표 안 `\"`는 그냥 `"` → ed.rep의 old에 넣으면 다른 곳(짧은 문자열)이 바뀜. 바꾼 뒤 diff로 확인 (v109).
- 대화가 끊겼다 이어지면(같은 요청 다시) 앞에서 한 편집이 이미 들어가 있을 수 있음 → 넣기 전에 grep으로 있는지 확인 (v111 중복 CabinRot).
- 배포 전 Unity 없이 형 검사(v132): 작업 공간의 dotnet csc + 기기에서 읽어 온 `Editor\Data\Managed\UnityEngine`·`Library\ScriptAssemblies` DLL로 Scripts 전체를 컴파일 → 오류 0일 때만 배포. HUD는 UnityEngine DLL을 가로채 실제 그리기 코드를 돌려 그림으로 뽑아 겹침·넘침을 확인 (작업 공간이 비워지면 다시 만들어야 함).
- 플레이 중 배포하면 다시 컴파일돼 참조가 null → Editor/PlayModeRecompile이 '플레이 끝난 뒤'로 둠. 배포 뒤 NRE가 쏟아지면 이걸 먼저 의심.

### 입력·시점·카메라
- 입력은 새 Input System만 (`UnityEngine.Input` 쓰면 매 프레임 예외) → `GB.LMB` · `GB.MouseDelta` · `GB.Held/Pressed(Key)` · `Mouse.current`. 메뉴 마우스 끌기도 IMGUI 이벤트 말고 `Mouse.current` (`MenuTurn.Tick`).
- Esc는 GrayboxHUD 한 곳. 탑승 콘솔 단축키는 Q W E / A S D / Z X + F, 탑승 카메라는 화살표 (WASD를 다른 탑승 기능에 쓰지 말 것).
- 시점은 `OrbitCamera.Mode` (Board · Fp · Tp · Gun · Pilot) 하나. '전투 중이냐'는 Eva · Boarded · Gunner로 묻기. 전환은 RequestMode → 가림막 → SetMode → `TetherPlayer.OnViewChanged`. 시점을 더하면 TetherPlayer.Update · OnViewChanged · HUD(갈래·Esc·위협·레이더) · Sfx 귀 자리를 같이 볼 것.
- 멀미 방지: 관성 없는 이동 · 카메라 Roll 금지 (←→ 기울이기만 예외 · v124부터 Q/E = 선회) · 시점·화각 변화는 가림막 뒤에서 · 반동은 총 모델 쪽에 · 전술 뷰는 정거장 중심.
- 전술 뷰 WASD = 구면 위 돌기 / 1인칭 = 자유 이동. 구면 궤도 카메라는 이전 위 방향을 새 법선 평면에 투영해 이어 받음.
- 픽셀화 RT 화면에선 ViewportPointToRay. 3인칭 사격 레이는 `OrbitCamera.AimOrigin`. 카메라가 따라가는 물체는 Update에서 움직이고 카메라는 LateUpdate.
- 이 화면에서만 숨기기 = `Renderer.forceRenderingOff` (시점을 떠날 때 꼭 되돌림).
- 지휘 링크(v109) = Mode는 Board인 채 `Linked`·`LinkFrom` → 몸이 밖인지는 `TetherPlayer.Eva`(링크 중도 참), 조작 중인지는 `cam.Eva`. 시점을 떠나는 새 길을 만들면 링크도 풀어야 함.
- 1인칭 조종석(v111) = `Cockpit.Place`를 그 시점 카메라 코드에서 매 프레임 (안 부르면 저절로 숨음) · 카메라 가까운 면 0.05m.

### Unity · URP 함정
- **빌드(v175)**: 메뉴 Project_N → 빌드 (`Scripts/Editor/ProjectBuild.cs`). 셰이더 기능(keyword)을 코드에서 새로 켜면 `BuildCheck.Combos`에 더함(플레이하면 `ProjectSettings/ShaderCombos.txt`에 저절로 적힘) · 새 셰이더는 `Resources/Shaders`에 · OnGUI 입력 때문에 빌드 동안만 activeInputHandler = Both(빌드 뒤 1로 되돌림, 코드에서 `UnityEngine.Input`은 계속 금지) · 에디터 스크립트 형 검사 = `check_editor.sh`
- **PC 아이콘(v186)**: `Assets/Icon/icon_크기.png` 일곱 장 (해왕성 앞 정거장). 128~1024는 64도트 그림을 그대로 늘린 것 · 48·32·16은 저마다 따로 찍은 도트 → 줄여 만들지 말 것. 팔 달린 둥근 몸은 작게 보면 사람·동물 얼굴로 보이니 큰 화면과 실제 크기를 둘 다 확인.
- **화면 합성은 미리 곱한 알파 (v119)**: 정거장 RT(바탕 검정 투명) + 배경 RT × (1 − 알파). 더하기 이펙트는 알파 0을 쓰므로 `색 × 알파`로 겹치면 우주 위에서 사라짐 (정거장과 겹친 곳에서만 보임). 정거장 RT 바탕색을 0이 아닌 색으로 바꾸지 말 것 (8비트 리니어라 어두운 색이 정확히 안 담겨 빼도 남음). "어떤 배경에서만 안 보임" = 합성·알파 먼저 의심.
- 셰이더 이름 "Universal Render Pipeline/Lit"·"/Unlit", 색은 `_BaseColor`. 툰은 ProjectN/ToonLit (속성 이름을 Lit과 같게, 추가 광원 키워드는 URP 버전 확인).
- IMGUI는 감마 값을 그대로 씀 → `Graphics.DrawTexture` + 직접 셰이더는 늘 `LinearToGammaSpace`로 내보내고, 색은 `SetVector`로 (v090).
- 셰이더 `pow(x, 2)`는 음수면 NaN → `x*x`. 값으로 읽는 그림은 알파 채널에 (RGB는 sRGB 변환). 코드 메시에 법선 맵이면 `RecalculateTangents()`.
- HDR 꺼짐: 발광 세기는 1~2 (더 세면 하얗게 날아감) · 아틀라스 불빛을 켜고 끌 땐 재질 통째로 교체.
- 메뉴·모함·시네마틱은 `timeScale 0` → 움직일 것은 `unscaledDeltaTime`, 셰이더엔 스크립트가 실제 시간을 넣음 · PixelFx는 `Unscaled` 켜기.
- static은 SubsystemRegistration에서 비움. 정적 bool은 씬을 다시 읽어도 남음 → 씬 전환·OnDestroy에서 직접 끔. `LoadScene`은 다음 프레임 → 먼저 검정으로 덮음 (`GameFlow.Cover`).
- Destroy는 프레임 끝까지 남음 → 콜라이더 없는 도형은 처음부터 MeshFilter+MeshRenderer · 죽은 적 판정은 `x != null && x.Alive`가 거짓인지로. `Debris.All`을 돌며 부술 땐 뒤에서부터 인덱스로 또는 복사본으로.
- 막 만든 콜라이더 bounds는 `Physics.SyncTransforms()` 뒤에. 한 오브젝트엔 렌더러 하나 (LineRenderer는 자식에). MonoBehaviour에 Start·Update 같은 이름의 매개변수 메서드 금지.
- 조종 기체 ↔ 정거장 충돌은 기체 모양 상자 (`Craft.HullHalf/HullCenter` · BoxCast + `ComputePenetration`, v121). 공 하나로 하면 납작한 기체가 위아래로 떠 내려앉지 못함.
- 매 프레임 누적하는 쿼터니언은 정규화 (`HangarModule.Unit`) — `Quaternion.Inverse`는 켤레라 길이가 거듭 커져 NaN (v105).
- 같은 평면 두 면 = 깜빡임 (발광 부품 0.03 띄우기 · 겹치는 막대 두께를 다르게).
- 시간 감속(v109 전술 감속) = `SingleAssist`가 timeScale + fixedDeltaTime 같이 · 일시정지·컷씬(0)은 건드리지 않음 · 카메라·조작 움직임은 실제 시간(unscaled).

### 데이터·구조 (한 곳 원칙)
- 수치: 모듈 `ModuleDefs` · 요격/방어 노드 `TechTree` · 적 `EnemyDefs` · 개인 화기 `WeaponDefs` · 함재기 `Fighters`/`HangarModule.Specs` · 조절값 `Tuning` → **v108부터 `Resources/Data/csv_*.csv`가 덮어씀 (`BalanceData`)**. 새 수치 필드를 만들면 CSV 열·시트 csv_ 탭도 같이.
- **`Tuning` 기본값을 바꾸면 `csv_tuning.csv`도 다시 만들 것** (`gen_csv.py` tuning 부분) — CSV가 코드 값을 덮어써서, 코드만 바꾸면 게임에선 그대로 (v120 CraftBoostMul).
- 동력·He-3·궤도 = Station (He-3 수입은 `EarnHe3` 채굴량에 셈 / `AddHe3` 환급·시험). 판 끝 정산은 `GrayboxHUD.DepositHaul` 한 번.
- 적·적 탄은 Debris를 이어받음 (Kind Debris·Enemy·Projectile · `Threat`). 피해 입구: Hit · HitFrom(포탑: 정면 장갑·상성) · HitFp(1인칭: 약점·부위). 폭발은 `TurretModule.Blast` (적까지 맞히려면 hitEnemies).
- 소리 = `Sfx` 표 (연사음은 Steal + 높은 priority, AudioListener는 붙이지 말 것) · 알림 = `Alerts.Push`(짧은 전투 기록) / 경고 = `Comms.Say` · `Companion.Warn`.
- 탑승 화면 명령 = `GrayboxHUD.Console BuildCommands` (act가 없는 명령은 화면에 안 나옴 · 상태 글은 `ShortState`에) · 자리 = `ConsoleLayout`. 설정 = `GameSettings`(Load·Save·DrawSettings 세 곳).
- 개인 화기(v142·143) = 두 칸 `Loadout`(pick = 모함에서 고름·저장 / now = 이번 판) · 25종 `WeaponDefs.All` — 배열 번호를 키로 쓰지 말고 `Loadout`/`IndexOf` · 새 무기 = WeaponDef + 설명(D) + `ViewModels.files` + `Resources/Weapons/코드.json` + `Sfx` + `csv_weapons.csv`.
- 우클릭 조준(v144·145) = `WeaponDef.Zoom`(시야 배율) · `AimSpread`, 자세는 `OrbitCamera.AnimateWeapon` — `VmInfo.Sight`(조준기 창 가운데)가 화면 가운데에 옴. 조준기 찾는 순서 (`ViewModels`): JSON `sight`+`eye`+`scope`(속이 빈 조준경) → 모델의 얇은 `lens` 판(떼어 냄) → 공용 `SIGHT_*.json`을 `mounts` 자리에 얹음 (없으면 손잡이 앞 7cm). 우클릭 기능이 따로 있는 총은 Zoom 0.
- 개인 화기 `Range` = **유효 사거리** (v145): 넘어도 닿고 피해 절반 → 피해는 `DistMul(거리)` 하나로, 사거리로 판정을 끊지 말 것 (`MaxRange`).
- 강화: 슈트(모함, 판 밖) · OR-10N 갈래(판 안) · 무기고 상점 = `Upgrades` 속성으로 읽기.
- **작전 지역 (v139)**: 트리톤 말고는 `Stages.Now`(= `GameFlow.Planet`)의 규칙으로 돎 — 새 지역 = `StageDef` 하나 + `DebrisSpawner.Nodes`의 진행 + `GrayboxHUD.Menu` 노드(Title·Steps·Foes) + `GrayboxHUD.Mission.NodeArt`. 메뉴 안에선 늘 트리톤(해왕성 배경). 행성 이름·위성 이름을 글에 박지 말고 `Stages.Now.Planet/ChunkName`. 트리톤 전용(모함 전선·로슈 한계·무한 모드)은 `HasInfinite`로 가름.
- **작은 작전 (v178~v181)**: 새 노드 = `StageNodes.cs`의 `StageDef` 하나 + `DebrisSpawner.Sub.cs`의 습격 표(SubWaves · SubShowers) — 작전 창 그림 · 별 · 해금은 저절로. 원칙 = 행성은 환경 규칙, 노드는 정거장 형태(`StationForm`) + 제약(`Ban`·배율) 하나 + 덤 하나 + 목표(`NodeGoal`) 하나.
- 정거장의 처음 배치는 `Station.Form.cs`의 LayOut 한 곳 (새 형태를 넣을 땐 동력 공급 ≥ 쓰는 동력, 추진력 ≥ 감소인지 표로 계산). 자리 이름과 순서가 모든 PC에서 같아야 멀티 명령이 맞음 → 형태에 무작위를 넣지 말 것.
- 별은 `NodeStars` (목표를 이룬 순간 = Mark, 끝난 뒤 = Finish). 시험용 '모두 열기'는 에디터·시험 빌드에서만. 무기·기체는 잠그지 않음 (사용자: 전부 열고 먼저 맞추기).
- 시험 소환 = `DebrisSpawner.TestEnemy/TestDebris` (F1) — 새 적은 switch에도. 스테이지 대본 = `DebrisSpawner.Waves` · 보스 앞 공백은 예약과 Update 두 곳.
- **전선 (v125)**: 표준 스테이지 = 적 모함(`EnemyBattlecruiser.Park`)이 `FrontDir` 쪽에 정박(무적) → 습격은 `Sortie1`로 모함에서 발진(`Enemy.Launch` 날아오는 동안 Think·거리 삭제 건너뜀) · Part.Dir = 갈래(0 가운데·1 왼쪽·2 오른쪽) · `Ev.Move` = 모함 이동 · 보스 = `Engage`(그때 시간 배율로 체력). 정박 중엔 `Debris.All`에서 빠짐 → 표적·HUD·보스 막대·음악이 안 봄 (HUD는 `spawner.Carrier`로 따로 그림).
- v128: 모함(배틀크루저) = 1.5배(`EnemyBattlecruiser.Scale` · Build 끝에서 localScale) — 크기를 바꾸는 효과(WarpIn 등)는 **원래 localScale을 곱할 것** (Vector3.one으로 되돌리면 1.5배가 풀림). 표준 스테이지 = 6분 보스.
- v152: 보스를 멀리 세우면(정박 500m) `KeepRange`(정거장에서 이보다 멀면 지움)도 같이 봐야 함 — 교전이 시작되는 순간 지워져 '격파'로 셌음. **없어짐 ≠ 격파**: 스테이지 클리어는 `Downed`(OnDie)로 판정.
- **자원 한도 (v132)**: 동력·궤도 하중은 보급처럼 막음 = `Station.CapBlock(dPower, dDrag)` (공사 예약 `Job.PowerAdd/DragAdd` 포함) → 새 건설·강화 길은 꼭 BuildBlock·LevelBlock·NodeBlock을 거칠 것. 궤도 숫자는 ×`OrbitUnit`(100)으로 보여 줌.
- **안내 (v134)**: OR-10N이 권하는 일은 `Advisor.Pick` 한 곳에서 하나만 고름 (우선순위 순) — 새 안내는 여기에, `Companion`은 사건 대사만.
- **HUD 파일 (v133)**: 자원·위기 띠·기록 = `GrayboxHUD.Stage` (화면 위 진행 띠·습격 칸은 v137에 되돌림 — 다시 넣지 말 것) / 아래 가운데 정보·수치 비교(`StatsOf`) = `ModuleInfo` / OR 강화 창 = `OrionPage` / 메뉴·성도·미션 = `Mission`. 화면 글은 "지금 필요한 것 하나"만: 설명은 한 줄, 수치는 지금 → 다음.
- **화면 모양 (v138 · 사용자가 고른 시안 B + PS1 느낌)**: 새 화면은 `GrayboxHUD.Px` 도구로 — 도트 단위(640×360)로 자리 잡고 `T`(글) · `Num`(큰 숫자) · `Line01`(가는 줄) · `BoxU` · `RU`. 글꼴은 p7·p9·p11·p14 원래 크기 × P만 (1·2·3배 섞지 말 것). 색 = Ivory · Soft(이름표) · Act(누를 수 있는 것·고른 것) · Threat(적·위험)만, **연두·상자 테두리는 쓰지 않음**. 바탕은 `ScrimBottom/Top/Left` 디더. **누르는 것은 그림 있는 버튼으로** (오른쪽 아래 명령 = 3×3 패널 `CmdButton` · 글 줄 목록은 사용자가 싫어함 v140), 알려 주는 것만 상자 없는 글로. RT 그림은 그릴 도트 수와 같은 해상도로 (실루엣 104 · 초상화 36 · 모듈 58).
- `PixelRender.BackOffset` = 배경 카메라만 옮김 (메인메뉴의 둥근 해왕성 · 모드 선택의 해치 너머 해왕성은 아주 멀어 `BackFar`로 먼 끝도 늘림) — 배경에 붙는 것(하늘·별·트리톤)은 이 값을 더해야 함 · 메뉴를 나가면 0.
- 화면에 쓰는 모형 그림은 도형으로 그리지 말고 `TechIcons`로 실제 모델을 찍을 것 (`ForStation` · `ForShip` · `ForEnemy` · `ForModule`).
- **화면 비율 (v141 · 사용자: 모바일용처럼 큼)**: 도트 하나 `P` = 1080p에서 2px (자리 960×540) — 3px로 되돌리지 말 것. 자리 크기는 `WireU·CardU·BW…`(PxStyles)로. 모함 메뉴는 왼쪽 세로 목록 (위 가로 탭 = 거절됨).
- **선외·사수석·조종 화면 (v142)** = `GrayboxHUD.Field`: 정거장 화면과 같은 도구·색(상아·회청·주황·빨강)만. 옛 하늘색·주황·청록 HUD 색을 다시 만들지 말 것. 오른쪽 아래 두 칸 = `FieldPanel`/`GunCard`.
- **적 이름표 (v142)** = `Tag()` '이름 48m'만 · `AddLabel`로 넣고 `FlushLabels`가 겹침을 정리 — 상태·코드·무적 같은 말을 붙이지 말 것 (사용자: 너무 길고 상황마다 다름).
- **체력 막대 (v145)** = `HpBar`/`SeeHp`/`HpTarget` (GrayboxHUD.Field): 겨눈 것 하나만 큰 막대 · 검은 테두리·바탕을 넣지 말 것 (사용자: 다른 표시와 안 어울림) — 빈 몫 = 같은 색 30%. 색은 `HpColOf` (표시 색과 같게).
- 글이 넘치는지는 1080p만 보지 말고 1440p·720p도 (글꼴 배수가 달라져 거기서만 넘침 · v142).
- 글씨 크기(v133): 12의 배수(Galmuri11)와 15의 배수(Galmuri14)만 또렷함 → `UIFont.Px`/`UIFont.Fit`. 기본 15 · 자리가 모자라면 `FitLeft`(12로 줄임) · 제목 `head`.
- 메인 메뉴·모함 = GameFlow(씬 다시 읽기) + GrayboxHUD.Menu · 메뉴 중엔 `GrayboxHUD.Paused` 참.
- **모함 지원 (v147)** = `Support`(H): 수치 `Tuning.Sup*` · 강화 `ShipUps` CANNON·DROPPOD · 숫자 키를 쓰는 새 창은 `TetherPlayer.UpdateWeapon` 조건에 넣고, 고른 그 프레임까지 막을 것(`Support.Grab`) — 안 그러면 무기가 같이 바뀜 · 모함이 정거장 곁에 있으면 `Support.Host`.
- **저장소 = 유저 (v146 → v190·191)** = `Save.*`: 진행은 `PlayerPrefs` 대신 `Save.GetInt/SetInt…` 뒤에 `Save.Flush()` (파일에는 0.4초 안의 것을 모아 씀). 저장소를 고르기 전에는 Get = 기본값 · Set = 무시. 값을 캐시하는 곳은 `ReloadSave()`를 만들고 `Save.Reload`에 넣을 것 (안 그러면 유저를 바꿔도 앞 값이 남음) · 범위가 있는 값은 `Save.Sane`에도. 설정(감도·소리)은 그대로 `PlayerPrefs`. 화면 = `GrayboxHUD.Slots`. 메뉴 화면은 `GameFlow.Show`로만 바꿈 (`ScreenCover.Swap`이 녹여 줌) · 모함 강화 = `ShipUps.Val(코드)`.
- **저장 파일 (v190)** = `SaveVault`(잠금·서명·백업·자물쇠) + `SaveKey`. 파일 모양을 바꾸면 `Format`을 올리고 옛 모양도 읽게. 열쇠(`SaveKey.Local.cs`)를 바꾸거나 잃으면 모든 저장을 못 읽음 · GitHub에 올리지 말 것. 회사 이름(DefaultCompany)이나 제품 이름을 바꾸면 저장 폴더가 바뀜 → 그때 옮기는 코드를 같이.
- **멀티에서 손님 값 확인 (v192)** = `NetGuard`: 손님이 방장에게 보내는 새 값(피해·수리·부탁)을 만들면 반드시 여기를 거치게. 지금 한도보다 센 무기를 넣으면 한도도 올릴 것.
- **위협 단계 (v193)** = `ThreatLevel.Hp/Dmg/Warn/More/Cost` 배수만 곱함 (단계 숫자를 직접 보지 않기) · 습격 수는 `ThreatLevel.Count`. HUD 색 `Threat`와 이름이 겹쳐 클래스 이름이 ThreatLevel.
- **업적·도장 (v194·195)** = `Feats.cs` 한 파일. 업적은 저장된 숫자에서 계산(`Have`) + 받은 표시만 저장. 도장은 번호로 저장하고 보내므로 `Paints.All`의 순서를 바꾸지 말고 끝에 더할 것 · 색은 재질 이름(fabric·shell·band·plate·silicone·orange·gold)마다 곱함 → 새 부품 모델도 이 재질 이름을 쓰면 저절로 칠해짐.
- **멀티 인원 (v198·199)** = 적의 수와 체력은 `Crew` 배수만 (`Crew.Count` · 큰 적과 보스는 `using (Crew.With(배수))` 안에서 만들기 — `HpMul`에 이미 곱해짐). 새 습격·보스를 넣을 때 빠뜨리지 말 것. 사람 색 = `NetPlayer.Color`(자리 `Seat`). 누가 누구인지는 우주복에 칠하지 않고(사용자 12-26) **몸 둘레의 선** = `MateOutline`(v207 · `RemoteAvatar`가 매 프레임 그림 · 스텐실 181~ · 큐 2900~, 선택 테두리 `SelectOutline`은 173). 탄 기체와 대형 포탑도(v208 · `AvatarSeats.RideOf` — 새 탈것은 여기에). 빛 재질(FxGlow · LineTex · 더하기)은 저절로 선에서 빠짐.

### 정거장 · 모듈
- 세로 줄: 사령부(원점) → 건설 모듈(예전 코어, y -9.6) → 테더(-17.6). `Station.Core` = 사령부(패배·동력) · `Station.Builder` = 건설 모듈. 정거장 가운데 = station.transform.position.
- 확장 = ModuleSlot 부모·자식 (`Station.Expand` 한 곳, 겹침은 `Station.Blocked`) · 지을 수 있는 종류 = `ModuleSlot.BuildOptions` · 크기 따라 바뀌는 거리 = `Station.Extent` (26m·70m 직접 금지).
- 대형 모듈(특수 자리)은 `ModuleDefs.IsLarge`로 묶음 · 세워 붙임 (`ModuleFactory.PlaceUpright`) · 건설·강화는 Construction 작업(시간), 막힌 이유는 BuildBlock/UpgradeBlock.
- 모듈 몸체 = Hull 각기둥 (1텍셀 5cm) · 꾸밈은 자리 모양을 바꾸지 말고 겉에만 · 기능 장치는 윗면.
- 색 상태(다침·잔해)는 MPB `_BaseColor` 덧칠 → 색이 정해진 표시물·불빛은 `NoTint` · 한 렌더러에 기본색 다른 재질 섞지 말 것 · 단계 텍스처는 `Hull.Mat(skin, tier)` / `Retier` · 단계 포인트 색은 `Hull.Skin.Accent`.
- 정거장을 흔드는 연출은 자리(ModuleSlot) transform. 궤도 저하 연출은 `Station.Reentry` 하나.
- 적이 플레이어를 노리는 코드는 `pl.Eva` 확인 (탑승 중 몸은 사령부 안). 함재기는 `HangarModule.Targetable`(은신 제외) / `Hittable`.
- 위상 방벽 판정 = `PhaseBarrier.Cross` (새 원거리 공격도 통과시킬 것) · 돔 실드도 여기.

### 아트 · 모델 파이프라인
- **모함을 지키는 작전 (v148)** = `EscortShip`(정거장 곁의 모함 · 선체 · 도약 준비) · 적을 모함으로 보내려면 `Enemy.Raid(EscortShip.Now)` (Think 대신 RaidThink) · 웨이브 표에서는 What에 `Rd`(100)를 더함 · 목표를 잃고 끝내기 = `Station.FailStage(까닭)` · 큰 적을 조립할 땐 확대하지 말고 `SkinBoxTiled`로 실제 크기 (도트 5cm 유지).
- **모함 안 걷기 (v149)** = `ShipWalk`(자리·움직임·F) + `GrayboxHUD.Walk`(표시) + `MenuFocus.Walk`(카메라) · 메뉴는 timeScale 0이라 물리 대신 구운 지도 `Ships/MS01_walk.bytes` → **MS01.json을 바꾸면 꼭 다시**: export_vessel.py → `ArtSource/Blend/tools/walk/` msrail.py → msdeck.py → walkmap.py · 새 시설 = `Spots`(보는 곳)·`TabPlace`(서는 자리, ShipTabs 순서) · 방 조명은 한 번에 한 방 (점광원 넷 한도 · `LightsTo`)
- **도트 크기 (v147 점검)**: 정거장·기체·적·포탑 = 1도트 5cm (우주복 0.8cm · 화기 0.3cm는 가까이 보는 것이라 예외) · 새 모델은 미터 단위 상자 투영 + 정거장 판재(`craftPanel`·Hull.Skin), 색 견본 아틀라스를 그대로 쓰면 부위마다 크기가 달라짐 · 투영에 |x| 같은 대칭을 쓰면 가운데를 지나는 면이 한 줄로 늘어남. · 함재기를 색 견본 아틀라스로 다시 내보냈으면 `craft_unify.py`를 돌릴 것 (v150)
- **PS1 3D 통일 (v089~)**: 3D 전부 PixelRender 낮은 해상도(기본 360p) + `PS1Composite`(32단계 + 4×4 디더) · 정거장·적·기체·포탑·우주복 = ToonLit 3단계(`ToonShading.Toonify`) · 모함 = Lit · 해왕성·트리톤 같은 큰 천체는 그림을 깎지 말 것(툰·색 줄임 금지).
- 사용자 .blend는 ArtSource/Blend/tools(블렌더 없이 직접 읽음 · 열린 블렌더 장면은 건드리지 않음): 함선 `build_ships.py`·`export_low.py` · 포탑 `export_turret.py`(+`retex_turret.py`) · 플레이어 `export_player.py` · 모함 `export_vessel.py` · 함재기 `export_fighters.py`(×6.3, 폭 16m 이하). 좌표 블렌더(x,y,z) → Unity(-x,z,-y).
- v114 포탑·함재기 그림 말투 = 정거장 텍스처 조각(`station_kit.py` · 내보내기 끝에서 자동). 밀도만 맞추고 새로 그린 깨끗한 판(v058)은 정거장과 따로 놀았음 — 그림 말투(틀·장치·때 밀도)까지 맞춰야 함. 결정 전엔 오프라인 미리보기(툰 3단 · 360p · PS1 디더)로 지금/시안을 나란히 보여 줌.
- 사용자가 모델을 다시 주면 부품 이름이 바뀌었을 수 있음 → 코드가 찾는 이름(포탑·약점·총구·유도등)과 비교. .blend에 묶인 그림이 까맣거나 임시 폴더일 수 있음 → 평균값 확인 후 빼 오거나 뷰포트 색.
- 텍스처 밀도 1px ≈ 5cm (큰 배는 판재 아틀라스를 반복 텍스처로) · 새 텍스처 .meta는 같은 종류 meta 복사 + guid만 새로 (점 필터 · 밉맵 · 압축 1~2 · 읽을 그림은 isReadable) · 함선 JSON 크기는 `scale_ship_json.py` + EnemyDefs.Size 같이.
- 1인칭 무기 = Resources/Weapons json+png, `ViewModels` 표 · 자세 `OrbitCamera.HoldPos/HoldRot` · 이펙트는 총구 `fpTip`을 따라감.
- **새 총 아홉(v212~214)** = WP17~25, `WeaponDefs.AddNew`에서 바탕 총을 베껴 수치를 바꿈 (서로 상관없음 · 밸런스 표도 따로). 기존 총의 모델 파일은 지우지 않음. WP01~06은 v216에서 사용자 도면대로 새로 만듦(`w01_`~`w06_` · 옛 파일 이름으로 되돌릴 수 있음), WP07~16은 도면을 받으면 같은 방식으로. v223에서 셋 더: WP26 브레이커(유도 로켓 · WP08 자리) · WP27 랜서(대물 저격 · WP09 자리) · WP28 호넷(에너지 PDW · WP14 자리) — 도면 제목은 브레이커와 랜서가 서로 바뀌어 있었음(사용자). **앞으로 만드는 총은 큰 고리 안에 작은 방아쇠울을 넣지 않음**(우주 장갑 · 사용자). 무기 목록의 '새 화기' = 계열 있는 총 + `WeaponDef.Remade`(WP01~06). 패트롤은 만들지 않음(사용자).
- 총의 계열 = `WeaponDef.Family`(민수 · 군용 · 경쟁 기업 · None = 예전 총): 조준점 · 이름판 · 호 · 목록 묶음은 `GrayboxHUD.Guns.cs`, 색과 이름은 `GunFamilies`(GunLook.cs). 조준기도 계열을 따름 — 오픈 도트 / 홀로그래픽 / 팝업(JSON 부품 역할 `pop` + 축 `pop` → `VmInfo.Pop`, 조준할 때 OrbitCamera가 세움).
- 새 총 만들기 = `ArtSource/Weapons/tools/v212` (`kit2.py`) · 더 나은 것은 v223(`kit3.py` + 도면 고치기 `edits.py` + 계열 색 `recol.py`: 색 · 조준경 · 방아쇠울을 도면 그림 단계에서 바꿈): 사용자의 4면도 옆 윤곽을 따서 부품 다각형(도면 px)마다 반폭을 주고 도면 그림을 입힘. 가려진 곳은 광선으로 확인해 둘레 색으로 채움 → `cmp.py`로 도면과 겹쳐 확인. 도면에 없는 것(조준기)은 예전 `kit0.py`(v210 도구)로. 그림에 발광 맵이 있다가 없어지면 옛 `_emi` 파일이 남아 엉뚱한 곳이 빛나므로 같이 덮어쓸 것.
- v216 도구 = `tools/v216` (`kit3.py`): 회색 바탕 3면도용. 총구가 오른쪽인 그림은 뒤집어 통일(`refs.py`) · 반대쪽 옆면은 `alts.py`로 큰 그림 자리에 펴서 좌우 따로 입힘(`two`) · 비스듬한 그림과 비율이 다르면 `g.kx`(두께 배율) · 부품 가장자리에 걸린 검은 선은 안쪽 색으로 저절로 지움. 회전·팝업 부품의 꼭짓점은 **총 좌표 그대로** 저장(게임이 축을 뺌 — 도구에서 또 빼면 엉뚱한 자리에 그려짐).
- 재질 kind "atlas" = `Ships/Tex/<이름>_atlas`(+`_emi`), 압축 끈 .meta를 같이 보냄. 조준기는 가운데 얇은 `lens` 판이 있으면 저절로 창.
- 화면을 넓게 덮는 막(방벽 등)은 점 디더로 깔지 말 것 → 눈이 아픔(v211). 가는 선이나 `FxGlow`의 `_Raw`(디더 없는 옅은 막)로.
- 모드 선택 배경(v215) = `Mothership.SetGateSet`(통로 설비, 이 화면에서만 켬) + `MenuCamera.ShowCrew`. 만드는 도구 = `tools/v212/gate_kit.py`.
- 같은 뼈대 다른 외형(슈트)은 부위 메시·재질만 바꿔 끼움 (`PlayerModel.ApplySuit`).
- 대형 모듈(세운 모양)은 `PlaceUpright`·`UprightPillar`·`UprightAttachZ`가 붙는 높이를 정함 (v121 몸체 위 끝 근처 = 붐 아래로 매달림). 몸체 밖 장식을 정거장 쪽 면(로컬 +Y)에 둘 땐 기둥 자리(로컬 z = UprightAttachZ)를 비킬 것 · 전술 뷰 윤곽(`StationWire`)은 `UprightDrop`만큼 내림.
- v118 1인칭 조종석은 **실제 모델의 캐노피에서 만들 것** (`build_cockpits.py` → `Cockpit_A·B·C.json`: 캐노피 메시 = 안쪽 껍데기 · 유리 가장자리 = 창틀 · 눈 = 캐노피 안). 모델 유리는 양면(같은 삼각형 두 번)이라 하나만 남기고 안쪽을 보게 감아야 함 · 사각형 대각선은 창틀 아님. 시야각 50°(사수 1인칭)에서 계기판 화면이 보이게 = 눈 → 앞 유리 아래 끝 시선 바로 밑에 가리개. 포탑 모델 배율(1.95)이나 캐노피가 바뀌면 다시 돌릴 것.

### 이펙트 · 연출
- **이펙트는 모두 `DotFx`로 (v156)** — 총구 `Muzzle` · 착탄 `Spark`/`Chip`(돌) · 폭발 `Boom` · 격추 `Kill` · 섬광 `Flash`/`Pop` · 연기 `Smoke` · 불 `Flame` · 돌 부서짐 `Rock` · 광선 `Beam` · 도약 `Warp` · 탄피 `Casing`. `GrayboxFx`·`PixelFx.Play`·`WeaponFx`는 이름만 남은 통로 (안은 DotFx). 새 이펙트에 네모(`GB.Prim`)·2D 그림·매끈한 반투명(`GB.Additive`) 쓰지 말 것.
- `DotFx`는 **색으로 성격을 정함** (`Of`·`Dusty`): 채도 22% 아래 = 먼지·돌, 붉은·주황 = 불(검은 연기까지), 나머지 = 에너지(연기 없음) → 김·가스를 회색 `Burst`로 부르면 돌 조각이 나옴 (`Smoke`를 부를 것). `Spark`의 방향 = 불티가 튀는 쪽 (탄이 온 방향의 반대).
- 늘 붙어 있는 불꽃 = `Afterburner.Cone` + `DotFx.Glow(색)` + `NoTint` (조각으로 흩어질 때 빼려고) · 막 = `DotFx.Film(무늬)` + `_Color` 알파(= 점 수) · 날아가는 빛 탄 = `DotShot.Attach` · 늘 켜 두는 선 = `MinLine`(멀어도 한 점).
- 늦게 터지는 묶음 = `FxPiece.BaseDelay` (쓰고 0으로) · 이펙트 시간은 `DotFx.Dt`.
- 선은 `BeamTex`(Soft·Beam·Rope·Dash) + 꼭짓점 색 · 여러 선은 MeshTopology.Lines 하나 · 멀리서 보는 선은 점선·1px 금지.
- 도트 화면엔 저해상도 도트 이펙트 · 작은 이펙트는 여럿 + 섬광으로 묶어서 · 추진기 불꽃은 하늘색, 잔해 불은 파랑 계열.
- 잔해 = `WreckBurn` 하나 · 큰 처치 조각은 `ShardFx.Plates`(판재) · 큰 함선이 화면을 가리면 `ShipFade`.
- 적 등장 = WarpIn(도약) / 데브리 = GrowIn · 모함에서 나오는 건 warp:false · 큰 함선·전투기 비행은 '기수 방향 + 회전·가속 한계'.
- 유인 포탑 연출(v110)은 3D `TurretFx`(FxPiece·FxLight·TracerFx·BeamLine 풀링, 셰이더 ProjectN/FxGlow) — 사용자: Project_D 2D 도트 폭발·섬광은 톤에 안 맞음. 360p라 멀수록 키움(`FxKit.Far`) · 한 번에 많이 뿜는 건(미사일 연기) 거리마다.
- 작은 포탑(요격 모듈 v154)은 새 이펙트를 만들지 말고 **`TurretFx.Begin(크기, 최소 점)` … `End()`** 사이에서 같은 함수를 부를 것 (사용자: 대형 포탑 이펙트가 게임 톤에 맞음). 날아간 뒤 터지는 예광탄은 `TracerFx.Spec.K/KP`로 넘김. 표적에 붙어 다니는 조각 = `FxPiece.Stick` (표적이 없어지면 같이 사라짐 · `Follow`는 남음).
- 요격 모듈 트리(v158): 줄기마다 5단계 · 비용 120·72·100·120·180 고정 — 노드를 더하면 ModuleDefs + csv_tech_tree.csv + 시트 '테크 트리' + `tur2.py`의 함수·LIST → `export.py`(아틀라스가 통째로 다시 짜여 T/*.json 전부 바뀜). 화면 화력 = `TechNode.Dps`(기믹 포함).
- 요격 모듈 톤(사용자 12-25): 진지하고 사실적인 근미래 — 과장된 하이퍼 SF(빛나는 고리·원판·밝은 주황)는 거절됨. 모델 = `ArtSource/Blend/tools/turrets` · 이름은 하는 일이 보이게.
- 연사 소리는 한 발씩 말고 반복 AudioSource (개틀링 gat_loop) · 합성 소리 = `ArtSource/Sound/gen_mt_sounds.py` (numpy·scipy) → Resources/Sound/MT.
- v112 사용자: 이펙트는 '3D 도트'여야 함 (부드러운 반투명·둥근 섬광 = 톤 안 맞음) → FxGlow가 알파를 4×4 바이어 점 디더 + 색 단계 + 각진 면 명암 · 모양은 정이십면체(`FxKit.Ico`)·3D 별(`FxKit.Star`) · 크기는 `FxKit.S(p, m, 최소 점 수)` (멀면 키우는 `Far` 대신 렌더 점 기준). 아주 옅은 막(조종석 유리)은 `_Raw`=1.
- v172 사용자: 도트는 좋지만 **화면을 넓게 덮는 것은 안 됨** (시야·어지러움). 큰 효과 = 큰 조각이 아니라 작은 조각 여럿 · 옅어지며 넓게 깔리지 말고 또렷한 채 줄어들기 · 화면 크기 상한은 `FxPiece.Fit`이 자동으로(가는 것 제외) · 큰 충격파는 `FxKit.RingThin` · 원뿔 조명·넓은 반투명 막 금지(경계 줄로 보여 줌). 색 단계는 밝기만 끊을 것 (채널별로 끊으면 보라·검붉은 판이 됨) · 표적 표시처럼 뜻을 알리는 것은 세계에 붙이지 말고 화면에(크기 상한 · 선 = 도트 한 줄) — v177 · 적 크기(`Size`)에 비례해 만드는 것은 배틀크루저(58)에서 꼭 확인
- 이펙트 자리 어긋남(v112): 날아가는 동안 적이 움직이면 쏠 때 자리에서 터짐 → 맞은 적의 로컬 자리를 따라감(`TracerFx.Spec.Target` · `FxPiece.Follow`). 큰 적은 중심·빛줄기 축 자리가 선체 속 → 표면(Raycast/RaycastAll) 자리에서. 미사일 칸(`rig.missiles`)은 미사일 가운데(발사관 속)라 발사 연출은 TransformPoint로 앞뒤 끝. 모델 JSON의 `muzzles`·부품 범위로 확인.
- 기체 분사 연출(v117)은 `Craft.NozzleMounts`(실제 분사구 부품 · 가변 추진기와 함께 돎)와 `Craft.EngineCol`(모델 발광색)에서 — 기체 뒤 가운데·고정 색으로 두면 기체마다 어긋남.
- 이펙트 조각 한도(v115): 미사일 일제 사격(연기 꼬리·폭발)이 `FxPiece.MaxAlive`를 채우면 다른 이펙트가 통째로 안 나옴 ("안 보임" 신고의 첫 용의자) → 덜 중요한 조각은 `FxPiece.Crowded`면 줄임. 점 디더에서 짧은 섬광은 `Hold`로 처음엔 꽉 찬 색.
- 타격감(v112): 맞은 적 하얗게 번쩍 = `HitFlash.Ping` (ToonLit `_HitFlash` · 속성 블록 Get→Set으로 손상 값 보존 · 툰 셰이딩을 끄면 안 보임) · 명중 표시·소리는 예광탄이 닿는 순간 · 철판 맞음/처치 소리 · 레일건은 피해 숫자(HUD).
- 색 규칙(v127): 적 = `EnemyCol`(붉은 분홍) + 몸 테두리 `EnemyTint`(ToonLit `_RimColor` 속성 블록 · Enemy.Spawn에서) · 적 탄 = `ShotCol`(노랑 X) · 데브리 = 회청 옅게 · 덩어리 = 주황 · 빨강 = 정거장 위험 · 노랑 = 동력. 판 중 배경은 `PixelRender.BackDim`(설정 '전투 중 배경 밝기')으로 누름.
- 위기 띠(v126) = `GrayboxHUD.Crises` 우선순위 목록 (사령부 > 대기권·추락 임박 > 적 예고 > 추력 부족 > 동력 > 드론) — 새 위기·경고는 여기에 넣고 위 가운데에 따로 띄우지 말 것. 궤도 미리보기 = `Station.DragOf` (궤도 계산과 같은 규칙) · `Station.CrashEta`.
- 배경은 Backdrop 레이어(배경 카메라) · 배경이 정거장을 가려야 하면 깊이만 그리는 가림 메시 · 천체는 `SpaceLight.Apply` · 우주 배경은 코드(SkyDome).
- **시네마틱 셋**(로슈 `RocheCinematic` · 출격 `DeployCinematic` · 끝 `EndCinematic` v153): 화면·입력을 잡는지는 `Cine.Active` / `Cine.CamOn` 하나로 물을 것 (셋을 따로 적으면 새 연출에서 빠짐). 끝나는 흐름 = `station.Dead` → `GrayboxHUD.EndUpdate`(연출) → `DrawResult` → `GameFlow.Leave(다시?)`(어두워진 뒤 씬 다시 읽기) — 작전을 끝낼 땐 `ReturnToShip`을 바로 부르지 말고 이 길로.
- 큰 적(v159): 거리·조준·충돌을 중심점으로 재지 말 것 → `Debris.Gap/AimFrom/SkinAt/LineHit` (배틀크루저는 모델 상자). 사거리 판단 = Gap. 밀어내기는 크기에 반비례 · 정예·보스 0.
- 적 톤(v160, 사용자): 단단한 소수보다 **약한 다수**. 군집은 `EnemySwarm`/`SwarmFlock`(전체 48기 한도) — 체력 막대·개별 표시 없음. 보스 교전은 `Crowd()`가 줄 때까지 미룸.
- 배틀크루저(v161~162): 페이즈 = `Battlecruiser.Phases.cs`(partial) · 큰 폭발은 `HugeFx.Blast`(느리게 · 고리는 큰 것에만 하나) · 격파 = `BossWreck`. 큰 적은 피격 때 하얗게 깜빡이지 않음(`HitFlash.Ping` 크기 제한).
- OR-10N 담당(v163) = `OrionDuty` (O 키 · 수리/화력) — 연사·AI 화력 배율은 여기서 곱함. 레이더 밑 한 줄은 `DrawDuty` 자리.
- 타격·피격 소리(v165, 사용자): 쇠판 울림(또렷한 배음)은 거슬림 → 짧고 둔한 충격. 새 소리는 `gen_hit_flight_sounds.py`에 더하고 크기는 `loud()`로 맞춤 · 계속 나는 소리(엔진·배낭)는 `FlightAudio`.
- 전투기 출격 연출(v197): 소리는 '우우웅'(`fly.departure`)과 스쳐 지나감(`fly.pass`) 둘뿐, 나머지는 음악 `BGM_Launch`(`Sfx.Theme`). 컷 길이(ShotB1 · BJump · BPassAt)가 음악의 마디(2.18초)에 맞춰져 있으므로 바꾸면 `gen_launch_music.py`의 HIT·BEAT도 같이.
- 플레이어 몸(v167~168): `PlayerAnim`·`OrionAnim`은 **`AvatarState`만 읽음** — 입력·카메라·`TetherPlayer`를 직접 보지 말 것 (다른 사람 몸도 같은 코드). 새 동작이 필요하면 상태에 값을 더하고 Write/Read도 같이. 팔·다리 관절 = `rig.ForeL/R · ShinL/R`, 손 자리 = `TwoBone.Solve`.
- 멀티(v169, 방장 권한 협동): 시간은 `GameClock.Set`만 · 입력을 막을 땐 `Paused`, 세계를 멈출 땐 `Frozen` · 적이 노리는 사람 = `PlayerTargets.Near(자리)` · 정거장을 바꾸는 새 명령은 맨 앞에 `Net.Ask` · 한 번뿐인 일은 횟수로 보냄. 통신은 `INetLink`로만(v171 Unity Relay = `Scripts/Net/RelayLink.cs`, 별도 조각 `ProjectN.Wire` · 패키지가 없으면 `PN_RELAY`가 꺼져 껍데기로 컴파일). 방은 `NetPump`가 돌림(다른 곳에서 `Tick` 부르지 말 것) · 출격은 `NetSession.Go` · 세계를 함께 쓰기 전에는 `Net.WorldSync = false` → 시간 멈춤은 `Net.Online`이 아니라 `Net.Shared`로 판단.
- 회수(v164): 모함 우물 안쪽 = 좌우 ±19 · 앞 28 · 뒤 30 · 아래 26m(자리 기준). 모듈을 옮길 땐 `ModuleSlot` 변환을 움직이면 모듈·연결관이 같이 감.
- 연출 중 정거장 부품을 떼어 낼 땐 껍데기(메시만 베낀 것)를 흩뜨릴 것 (`EndCinematic.Husk`) — 사령부 부품을 떼면 `StationSection`이 찾다가 오류.
- 결과·고르기 화면(v153) = `GrayboxHUD.Modal` (Paused에 들어감) · 메뉴 글 목록 한 줄 = `ListItem`.

### 함재기 · 조종 (v095~)
- 조종 기체는 `Craft`(HeroShip · FighterShip) 하나로 — HangarModule·OrbitCamera·HUD·진열대에서 HeroShip 형을 직접 쓰지 말 것 (v106 진열대가 HeroShip만 찾아 함재기가 남았음).
- 조준(v104): 마우스 → `aimRot`(화면 가운데) → 기수가 RotateTowards로 따라감 · 키 회전(v124: Q/E 선회 · ↑↓ 기수 · ←→ 기울이기)은 기체·조준 함께 · A/D = 횡이동(v116) · 사용자는 조준과 기체가 따로 노는 방식(v102)을 싫어함. 고정 무장은 조준선 6° 안이면 조준선으로 모임(`GunPoint`).
- 3인칭 조준은 **카메라 기준 줄**로 (v123): 무장이 모이는 점 = 카메라에서 기수 방향 줄이 처음 닿는 것 (`HangarModule.GunPoint`). 기체 앞 고정 거리로 모으면 카메라(뒤·위)와 시차가 나서 가까운 적은 십자 아래로 빗나감. 탄은 쏜 방향 속도만 물려받게 (옆 속도를 물려받으면 횡이동 중 휨).
- 즉발 무장 판정은 충돌체만 믿지 말 것: 적은 도약 진입 중 충돌체가 꺼져 있고(WarpIn) 부품 상자가 듬성함 → 구 판정 + 줄 가까이(`NearLine`) 보강 (v122). 탄은 CraftShot이 곁 지나감으로 이미 보강.
- 고유 스킬 = HangarModule.Skills.cs 배율(SkillTurnMul 등) · 피격 = HangarModule.Damage.cs · 수치는 `Tuning` (CSV tuning).
- 함재기 데이터 `Fighters.cs` (무장은 `CraftWeaponDef` — 개인 화기 `WeaponDef`와 이름 겹침 주의).

## 구조 정리 후보
- 큰 파일: GrayboxHUD(partial 합 약 5천 줄) · Enemies.cs(2.8천 줄) → 손댈 일이 생기면 나누기.
- CSV 연결(v108)을 넓히기: 스테이지 대본(Waves) · 보조 모듈(TurretAux) · 대형 모듈 상수 · 슈트·OR 강화.
- HUD 문자열 캐시 · 재질 캐시(GB·Hull·ArtModel·PlayerModel·Enemies) 하나로 · 함재기 탄(CraftShot) 풀링.
- 캠페인 대비: 임무 데이터(MissionDef)로 씬 조립 · 한 판 상태와 진행(저장 JSON) 분리.
- 멀티 명단이 바뀐 알림은 `NetSession.Watch` 한곳에서(앞 명단과 견줌) — 새 일이 생겨도 여기저기서 `Alerts.Push` 하지 말 것 · 사람은 번호(Id)로, 이름은 `Unique`로 겹치지 않음
- 멀티 세계(v182~185): 방장만 계산(`NetWorld.Host`), 손님은 그림(`NetWorld.Guest`). 새 적·미사일은 만들 때 `NetWorld.Track`(Enemy.Spawn·Debris.Spawn은 이미 부름) + 종류 번호 `KindOf/MakeEnemy` + 고유 값은 `NetWrite/NetRead`, 상태는 `NetState`(1바이트), 한 번뿐인 일은 `NetWorld.SendEvent → NetEvent`
- 우주복 부품(v187·188): 자료와 효과는 `SuitParts` 한 곳 (배수는 1 = 그대로 · 빠진 것은 0이 아니라 1) — `Upgrades`의 속성이 곱해서 돌려주므로 쓰는 쪽에서 또 곱하지 말 것. 부품을 더하면 `SuitParts.All` + `csv_suit_parts.csv` + `gen_gear.py`(→ `gear.json`) · 칸마다 5개까지(4비트로 보냄)
- 난파선(v189): `Salvage` 하나에 자리·화물·멀티·화면. 충돌체는 5번 층 트리거(광선에 안 걸림) → 플레이어만 `Salvage.Push`로 밀어냄. 언제 지나가는지는 `StageDef.WreckAt`(0 = 없음). 정거장 밖에 큰 물건을 더 둘 때도 같은 방식으로 (정거장 층에 두면 적의 길 찾기와 포탑 시야가 막힘)
- 손님 쪽 적(`Puppet`)은 스스로 없어지면 안 됨(`Leave()` 쓰기) · 자리를 정하지 않음 · 손님이 `Enemy.Spawn`을 부르면 껍데기가 나옴(진짜가 필요하면 `using (NetWorld.Make())`)
- 내가 준 피해·수리는 `using (NetWorld.Me())` 안에서만 방장에게 감 → 나중에 터지는 탄은 만들 때 `NetWorld.Mine`을 기억(Missile · CraftShot 참고). 남이 쏘는 그림은 `NetWorld.Mute()`
- 정거장을 바꾸는 새 기능: 맨 앞에서 `if (Net.Ask(NetCmd.…, slot, 값)) return …;` + `NetWorld.Do`에 갈래 추가. 자리는 `ModuleSlot.Key`(이름 해시 · 새 이름을 넣으면 겹치는지 확인)
- 습격 쪽(`DebrisSpawner.Step`) 교신·알림·2D 소리는 저절로 손님에게도 감(`Tell`). 그 밖의 것은 양쪽이 같은 상태를 보고 저마다 냄
- 빠른 길 묶음은 1200바이트까지 · 확실한 길은 한 번에 64개까지 떠 있음 → 잦은 것은 모아서(`FlushHits`)
- 정적 값을 저장에서 채울 때(`Loadout` · `Upgrades` · `ShipUps`): 지역 변수에 다 채운 뒤 한 번에 넣을 것 — `Save.Get`을 읽는 도중 저장이 바뀌면 `ReloadSave`가 그 값을 비움(v200 NullReference). `ResetStatics`에서는 저장을 읽지 말 것(부르는 순서가 정해져 있지 않음)
- 화면 흐름(v200·209): `FlowScreen.Start`(**메인메뉴** · 우주 배경 `MenuFocus.Title`) → `Slots` → `Title`(**게임 모드 선택 화면** · 발진 통로 배경 `MenuFocus.Gate`) → `Mothership`/`Multi` · 화면 글자도 이 이름으로 · Esc = 한 칸 앞. 저장소는 저절로 열리지 않음(`Save.Last` = 먼저 골라 둘 줄)
- 사람 색(`Net.Colors`)은 어두운 것이 있으므로 글자색으로 쓰지 말 것 → 글자는 상아색 + 색 조각(`AddLabel(…, chip)` · `Marker(…, mate: true)`)
- 왼손 뻗기(v201): `TetherPlayer.Touch(자리)`(잠깐) · `ReachPoint`+`reachUntil`(누르는 동안) → `AvatarState.Reaching`으로 1·3인칭과 멀티에 같이 보임
- 모함이 사라지고 나타나는 연출은 `JumpFx.Spool/Depart/Arrive` + `Mothership.Warp/ArriveWarp` (v202). 새 효과는 게임에 넣기 전에 점 디더까지 흉내 낸 미리보기로 확인하면 헛걸음이 적음
- 대형 포탑(v204): 전개(`deploy`)와 캐노피(`hatchK` = 사람이 탔는지)는 따로 · 사수 화면의 눈 = `EyePoint`, 앉은 몸 = `RiderPoint` · 포탑이 여럿이므로 타기 전에 `Take()`
- **배틀크루저는 가운데가 빈 배**(v217): 표적 자리에 `d.transform.position`을 쓰지 말고 `AimFrom(쏘는 자리)` · `AngleFrom(눈, 방향)` · `Gap` · `Brush`를 쓸 것 (보통 적은 예전 값 그대로). 부위가 사라지면 `solids`에서도 빼야 유령을 겨누지 않음
- 배틀크루저 선체 파괴(v218) = `Battlecruiser.Hull.cs`: 부품 이름으로 앞 토막/회랑/덧붙이/뒤쪽을 나눔(`HullFront` 등) · 찢긴 단면은 `en06_torn.py`가 만드는 `EN06T.json` · 잔해는 `Hurts`로 이어받음. 크기는 `EnemyBattlecruiser.Scale` 하나 — 바꾸면 궤도 · `EngageDist` · `RunFar/RunFrom` · 카메라(`EndCinematic` K)를 같이 볼 것
- 한 메시에 재질을 삼각형마다 나눠 칠하면 도트 화면에서 네모로 깨짐(v221) → 꼭짓점에 값을 싣고 셰이더가 점마다 섞을 것 (`TritonCrust`)
- 연출 소리(v222)는 컷마다 한 덩어리로 만들어 `RocheCinematic.Voice`로 · 시간이 멈춘 연출에서는 `PixelFx.Unscaled = true`로 두어야 이펙트가 굳지 않음
- 1인칭 총 동작(v225~230) = `GunMoves.cs`(셈만 · 자세와 박자표) → 자세·충격은 `OrbitCamera.MoveNow/CueFx`, 시간·소리는 `TetherPlayer.MoveSounds`. 새 총은 `GunMoves.ActOf(코드)`에 갈래만 넣으면 재장전과 살펴보기가 다 나옴. 고칠 때는 전환을 짧게(0.05~0.16초) 두고 멈춘 시간으로 길이를 맞출 것. **P-12(WP10)는 옛 동작 그대로 둘 것(사용자)**
- **재장전 동작의 기준(v233 · 사용자)**: 총 전체를 휘두르지 말 것 · 한 번 살짝 기울여 두고 손과 탄창이 움직임 · 조준점 둘레를 비워 둠 · 움직임은 `Glide`(천천히 떠나 천천히 닿음), 시간은 재장전 길이의 비율로. 넘쳤다 돌아오는 `Snap`은 살펴보기에만
- 재장전이 밋밋하면 움직임을 키우지 말고 **닿는 순간**을 살릴 것(v234): 예비 동작 → `Thump`(반동) → 작은 김과 불티 → 소리. 살보(`Pod`)와 P-12(`Old`)는 사용자가 만족한 동작이라 건드리지 말 것
- 랜서의 장전손잡이 = 모델 부품 `knob:Knob` + `GunMoves.KnobAt/Rack` (노리쇠와 같이 앞뒤로만). `Release` 박자 = 손을 놓는 때, `RackFwd`초 뒤에 박힘 · 쏘는 쪽 이펙트에 고리를 넣지 말 것 (사용자)
- 살보(WP24) · 스웜 포드(WP11)의 탄창 = 앞쪽 발사관 통째 (`GunAct.Pod`). 살보 모델은 `ArtSource/Weapons/tools/v233/g_salvo.py`
- 유니티 `Euler` 순서는 z → x → y. 총 옆면을 보이려면 E.y를 음수(총구 왼쪽)로 · 오른쪽 면(볼트)은 총을 왼쪽으로 옮기고 E.y를 양수로 (Roll만 주면 오른쪽 면은 카메라 반대쪽을 봄)
- 붉은색은 `DotFx.Of`에서 저절로 '불'(주황 · 그을음)이 됨 → 붉은 에너지는 `DotFx.RedEnergy`를 그대로 쓸 것 (v227)
- 글 넣기(v232) = `GrayboxHUD.Multi.cs`의 `TypeOn/Field` (2 방 코드 · 3 저장소 이름). 한글은 윈도우 입력기를 쓰지 않고 `Hangul.Build`로 직접 조합 — `onIMECompositionChange`는 끝났다는 신호를 빼먹으므로 기대지 말 것. 새 입력칸을 끝낼 때는 값을 읽기 전에 `Settle()`
- 총 조준기 창을 바꾸면 `ViewModels.TakeLens`의 크기 한도(`LensMax` 7cm)와 높이 조건에 드는지 볼 것 — 벗어나면 공용 조준기가 하나 더 얹혀 겹침 (v231)
- 관통(v225) = `TetherPlayer.FireLance`: 나온 자리는 뒤에서 되쏘아(`Collider.Raycast`) 찾음. 총구 이펙트는 확대 조준 중 화면을 덮으므로 `Aim01`로 줄일 것
- 작은 작전 습격(v205) = `DebrisSpawner.Sub`의 `SubWaves`. 고칠 때는 초당 적 체력을 트리톤(26)과 견줄 것 · 적 종류가 바뀌면 `StageNodes`의 Foes도
- 정거장 크기(v206) = `Crew.Arms/Guns/Jobs(인원)` · 인원은 `Station.Size`(출격 때 고정) — 적의 양에 쓰는 `Crew.N`(지금 인원)과 다름

## 나중에 (아이디어)
- 위·아래 확장 · 정거장 크기/모듈 수 한계 재검토 · 구획 분리 때 모듈이 조각나며 떨어짐.
- 업그레이드 표시 방법 · 로봇팔 보급 · 모듈 이름 재정리.
