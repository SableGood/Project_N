# Project_N — 작업 규칙 (Claude)

해왕성 저궤도 채굴 정거장을 지키는 디펜스 슈팅 (Project_D에서 방향 전환). 1인 개발, 취미 + 포트폴리오.
Unity 6000.3.24f1 · URP · Input System 전용.

## 규칙
- 답은 한국어로 짧게.
- 버전마다: CHANGELOG.md 맨 위에 추가(CRLF, BOM 없음, "## YYYY-MM-DD" 아래) · BuildInfo.Version 올리기 · 바꾼 원본은 `C:\Users\sabre\Desktop\Project_D\_backup_N\before_vNNN\<상대 경로>`에 백업 · 배운 점은 아래 '교훈'에 한 줄.
- 플레이 검수는 사용자가 직접 함 → Claude는 Unity를 열어 플레이로 확인하지 않음 (시간·사용량 절약). 대신 코드를 꼼꼼히 다시 읽을 것.
- 같은 실수 반복 금지. 사용량은 최소로.
- 히트스톱·시간 정지 연출 금지 (멀티 대비).
- 멀티(Co-op) 대비: 판정은 한곳(나중에 호스트)에서, 전역 static 상태는 최소로.
- 배포: 새 출력 폴더에 복사 → 커밋 → 다시 가져와 cmp 까지.

## 교훈
- 입력은 Input System만 (UnityEngine.Input 쓰면 예외). Keyboard.current / Mouse.current.
- URP 셰이더: "Universal Render Pipeline/Lit"·"/Unlit", 색은 _BaseColor. Shader.Find는 빌드에서 빠질 수 있으니 정식 에셋은 재질 파일로.
- static 목록은 SubsystemRegistration에서 비움 (도메인 리로드 꺼져 있어도 안전).
- 그레이박스 레이어 임시 배정: Default=정거장, TransparentFX=데브리, Ignore Raycast=플레이어. 정식 레이어를 만들면 GB 상수만 바꿀 것.
- (Project_D) 선택 외곽선처럼 재질을 임시 복사본으로 바꾸는 효과가 켜진 상태에서 재질을 따 가지 말 것.
- (Project_D) 에디터에서 씬을 바로 재생하면 게임 화면 클릭이 첫 입력으로 들어감 → 시작 연출 건너뛰기엔 짧은 무시 시간을 둘 것.
- 픽셀화로 카메라가 렌더 텍스처에 그릴 땐 ScreenPointToRay 대신 ViewportPointToRay(마우스/Screen 크기)로 레이를 만들 것.
- 멀미 방지: 관성 없는 이동, 전술 뷰는 정거장 중심 고정, 시점 전환은 짧게 블렌드.
- 보조 AI는 OR-10N (게임 시스템 보조만, 스토리에 관여시키지 않음). 이름은 Companion.DisplayName 한 곳.
- 구면 궤도 카메라: 매 스텝 이전 위 방향을 새 법선 평면에 투영해 이어 받을 것 (월드 up 고정이면 극점에서 뒤집힘).
- 콜라이더 없는 도형은 처음부터 MeshFilter+MeshRenderer로 만듦 (Destroy는 프레임 끝까지 남아 GetComponentsInChildren에 잡히고, DestroyImmediate는 충돌 콜백 안에서 금지).
- UI 글꼴은 Galmuri11 (Resources/Fonts, UIFont). 크기는 UIFont.Px로 12의 배수만, IMGUI 스타일은 clipping Overflow.
- 데브리는 위쪽 반구에서만 (아래 = 해왕성 쪽 안전 지대). 새 스폰 코드도 DebrisSpawner.SkyDir를 거칠 것.

## 나중에 (아이디어)
- 구획이 분리될 때 모듈이 여러 조각으로 부서져 흩어지며 떨어져 나가게 (지금은 통째로 흘러감).
