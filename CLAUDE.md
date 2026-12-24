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
- 탑승 콘솔 명령 = `GrayboxHUD.Console BuildCommands` · 칸 배치 = `ConsoleLayout`. 설정 = `GameSettings`(Load·Save·DrawSettings 세 곳).
- 강화: 슈트(모함, 판 밖) · OR-15N 갈래(판 안) · 무기고 상점 = `Upgrades` 속성으로 읽기.
- 시험 소환 = `DebrisSpawner.TestEnemy/TestDebris` (F1) — 새 적은 switch에도. 스테이지 대본 = `DebrisSpawner.Waves` · 보스 앞 공백은 예약과 Update 두 곳.
- **전선 (v125)**: 표준 스테이지 = 적 모함(`EnemyBattlecruiser.Park`)이 `FrontDir` 쪽에 정박(무적) → 습격은 `Sortie1`로 모함에서 발진(`Enemy.Launch` 날아오는 동안 Think·거리 삭제 건너뜀) · Part.Dir = 갈래(0 가운데·1 왼쪽·2 오른쪽) · `Ev.Move` = 모함 이동 · 보스 = `Engage`(그때 시간 배율로 체력). 정박 중엔 `Debris.All`에서 빠짐 → 표적·HUD·보스 막대·음악이 안 봄 (HUD는 `spawner.Carrier`로 따로 그림).
- v128: 모함(배틀크루저) = 1.5배(`EnemyBattlecruiser.Scale` · Build 끝에서 localScale) — 크기를 바꾸는 효과(WarpIn 등)는 **원래 localScale을 곱할 것** (Vector3.one으로 되돌리면 1.5배가 풀림). 표준 스테이지 = 6분 보스.
- 메인 메뉴·모함 = GameFlow(씬 다시 읽기) + GrayboxHUD.Menu · 메뉴 중엔 `GrayboxHUD.Paused` 참.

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
- **PS1 3D 통일 (v089~)**: 3D 전부 PixelRender 낮은 해상도(기본 360p) + `PS1Composite`(32단계 + 4×4 디더) · 정거장·적·기체·포탑·우주복 = ToonLit 3단계(`ToonShading.Toonify`) · 모함 = Lit · 해왕성·트리톤 같은 큰 천체는 그림을 깎지 말 것(툰·색 줄임 금지).
- 사용자 .blend는 ArtSource/Blend/tools(블렌더 없이 직접 읽음 · 열린 블렌더 장면은 건드리지 않음): 함선 `build_ships.py`·`export_low.py` · 포탑 `export_turret.py`(+`retex_turret.py`) · 플레이어 `export_player.py` · 모함 `export_vessel.py` · 함재기 `export_fighters.py`(×6.3, 폭 16m 이하). 좌표 블렌더(x,y,z) → Unity(-x,z,-y).
- v114 포탑·함재기 그림 말투 = 정거장 텍스처 조각(`station_kit.py` · 내보내기 끝에서 자동). 밀도만 맞추고 새로 그린 깨끗한 판(v058)은 정거장과 따로 놀았음 — 그림 말투(틀·장치·때 밀도)까지 맞춰야 함. 결정 전엔 오프라인 미리보기(툰 3단 · 360p · PS1 디더)로 지금/시안을 나란히 보여 줌.
- 사용자가 모델을 다시 주면 부품 이름이 바뀌었을 수 있음 → 코드가 찾는 이름(포탑·약점·총구·유도등)과 비교. .blend에 묶인 그림이 까맣거나 임시 폴더일 수 있음 → 평균값 확인 후 빼 오거나 뷰포트 색.
- 텍스처 밀도 1px ≈ 5cm (큰 배는 판재 아틀라스를 반복 텍스처로) · 새 텍스처 .meta는 같은 종류 meta 복사 + guid만 새로 (점 필터 · 밉맵 · 압축 1~2 · 읽을 그림은 isReadable) · 함선 JSON 크기는 `scale_ship_json.py` + EnemyDefs.Size 같이.
- 1인칭 무기 = Resources/Weapons json+png, `ViewModels` 표 · 자세 `OrbitCamera.HoldPos/HoldRot` · 이펙트는 총구 `fpTip`을 따라감.
- 같은 뼈대 다른 외형(슈트)은 부위 메시·재질만 바꿔 끼움 (`PlayerModel.ApplySuit`).
- 대형 모듈(세운 모양)은 `PlaceUpright`·`UprightPillar`·`UprightAttachZ`가 붙는 높이를 정함 (v121 몸체 위 끝 근처 = 붐 아래로 매달림). 몸체 밖 장식을 정거장 쪽 면(로컬 +Y)에 둘 땐 기둥 자리(로컬 z = UprightAttachZ)를 비킬 것 · 전술 뷰 윤곽(`StationWire`)은 `UprightDrop`만큼 내림.
- v118 1인칭 조종석은 **실제 모델의 캐노피에서 만들 것** (`build_cockpits.py` → `Cockpit_A·B·C.json`: 캐노피 메시 = 안쪽 껍데기 · 유리 가장자리 = 창틀 · 눈 = 캐노피 안). 모델 유리는 양면(같은 삼각형 두 번)이라 하나만 남기고 안쪽을 보게 감아야 함 · 사각형 대각선은 창틀 아님. 시야각 50°(사수 1인칭)에서 계기판 화면이 보이게 = 눈 → 앞 유리 아래 끝 시선 바로 밑에 가리개. 포탑 모델 배율(1.95)이나 캐노피가 바뀌면 다시 돌릴 것.

### 이펙트 · 연출
- 자주 생기는 이펙트는 풀링 (GrayboxFx · FpTracer · BulletFx · CasingFx · PixelFx) · Puff/Burst 색은 고정 몇 개만(색마다 재질).
- 선은 `BeamTex`(Soft·Beam·Rope·Dash) + 꼭짓점 색 · 여러 선은 MeshTopology.Lines 하나 · 멀리서 보는 선은 점선·1px 금지.
- 도트 화면엔 저해상도 도트 이펙트 · 작은 이펙트는 여럿 + 섬광으로 묶어서 · 추진기 불꽃은 하늘색, 잔해 불은 파랑 계열.
- 잔해 = `WreckBurn` 하나 · 큰 처치 조각은 `ShardFx.Plates`(판재) · 큰 함선이 화면을 가리면 `ShipFade`.
- 적 등장 = WarpIn(도약) / 데브리 = GrowIn · 모함에서 나오는 건 warp:false · 큰 함선·전투기 비행은 '기수 방향 + 회전·가속 한계'.
- 유인 포탑 연출(v110)은 3D `TurretFx`(FxPiece·FxLight·TracerFx·BeamLine 풀링, 셰이더 ProjectN/FxGlow) — 사용자: Project_D 2D 도트 폭발·섬광은 톤에 안 맞음. 360p라 멀수록 키움(`FxKit.Far`) · 한 번에 많이 뿜는 건(미사일 연기) 거리마다.
- 연사 소리는 한 발씩 말고 반복 AudioSource (개틀링 gat_loop) · 합성 소리 = `ArtSource/Sound/gen_mt_sounds.py` (numpy·scipy) → Resources/Sound/MT.
- v112 사용자: 이펙트는 '3D 도트'여야 함 (부드러운 반투명·둥근 섬광 = 톤 안 맞음) → FxGlow가 알파를 4×4 바이어 점 디더 + 색 단계 + 각진 면 명암 · 모양은 정이십면체(`FxKit.Ico`)·3D 별(`FxKit.Star`) · 크기는 `FxKit.S(p, m, 최소 점 수)` (멀면 키우는 `Far` 대신 렌더 점 기준). 아주 옅은 막(조종석 유리)은 `_Raw`=1.
- 이펙트 자리 어긋남(v112): 날아가는 동안 적이 움직이면 쏠 때 자리에서 터짐 → 맞은 적의 로컬 자리를 따라감(`TracerFx.Spec.Target` · `FxPiece.Follow`). 큰 적은 중심·빛줄기 축 자리가 선체 속 → 표면(Raycast/RaycastAll) 자리에서. 미사일 칸(`rig.missiles`)은 미사일 가운데(발사관 속)라 발사 연출은 TransformPoint로 앞뒤 끝. 모델 JSON의 `muzzles`·부품 범위로 확인.
- 기체 분사 연출(v117)은 `Craft.NozzleMounts`(실제 분사구 부품 · 가변 추진기와 함께 돎)와 `Craft.EngineCol`(모델 발광색)에서 — 기체 뒤 가운데·고정 색으로 두면 기체마다 어긋남.
- 이펙트 조각 한도(v115): 미사일 일제 사격(연기 꼬리·폭발)이 `FxPiece.MaxAlive`를 채우면 다른 이펙트가 통째로 안 나옴 ("안 보임" 신고의 첫 용의자) → 덜 중요한 조각은 `FxPiece.Crowded`면 줄임. 점 디더에서 짧은 섬광은 `Hold`로 처음엔 꽉 찬 색.
- 타격감(v112): 맞은 적 하얗게 번쩍 = `HitFlash.Ping` (ToonLit `_HitFlash` · 속성 블록 Get→Set으로 손상 값 보존 · 툰 셰이딩을 끄면 안 보임) · 명중 표시·소리는 예광탄이 닿는 순간 · 철판 맞음/처치 소리 · 레일건은 피해 숫자(HUD).
- 색 규칙(v127): 적 = `EnemyCol`(붉은 분홍) + 몸 테두리 `EnemyTint`(ToonLit `_RimColor` 속성 블록 · Enemy.Spawn에서) · 적 탄 = `ShotCol`(노랑 X) · 데브리 = 회청 옅게 · 덩어리 = 주황 · 빨강 = 정거장 위험 · 노랑 = 동력. 판 중 배경은 `PixelRender.BackDim`(설정 '전투 중 배경 밝기')으로 누름.
- 위기 띠(v126) = `GrayboxHUD.Crises` 우선순위 목록 (사령부 > 대기권·추락 임박 > 적 예고 > 추력 부족 > 동력 > 드론) — 새 위기·경고는 여기에 넣고 위 가운데에 따로 띄우지 말 것. 궤도 미리보기 = `Station.DragOf` (궤도 계산과 같은 규칙) · `Station.CrashEta`.
- 배경은 Backdrop 레이어(배경 카메라) · 배경이 정거장을 가려야 하면 깊이만 그리는 가림 메시 · 천체는 `SpaceLight.Apply` · 우주 배경은 코드(SkyDome).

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
- 멀티(호스트 권한 협동) 대비: 입력을 명령 구조체로 · 플레이어 목록(TetherPlayer.Main 가정 제거) · 피해·경제는 호스트만 · Esc가 시간을 멈추지 않게 · 연출은 로컬.

## 나중에 (아이디어)
- 위·아래 확장 · 정거장 크기/모듈 수 한계 재검토 · 구획 분리 때 모듈이 조각나며 떨어짐.
- 업그레이드 표시 방법 · 로봇팔 보급 · 무장 로드맵 나머지 · 모듈 이름 재정리.
