using UnityEngine;

namespace ProjectN
{
    // v044 설정 (Esc 메뉴 '설정' 탭, 이 PC의 PlayerPrefs에 저장) — 멀미 방지 접근성 + 화면
    //  - 시점 전환: 즉시(바이저 컷: 0.08초 어두워짐 → 순간 이동 → 0.08초 걷힘, 기본) / 부드러운 이동(0.3초, 가장 어두운 가운데에서 시야각을 한 번에 바꿈)
    //  - 1인칭 시야각: 세로 55~80° (기본 65°, 16:9 가로 약 97°) · 전술 뷰는 55° 고정 (두 시점 차이를 줄임)
    //  - 사격 시점 반동: 화면이 들리고 확대되는 몫만 줄임 (끄기 0% · 약함 30% 기본 · 강함 100% = v043까지). 총 모델 반동·몸 밀림은 그대로
    //  - 1인칭 바이저 테두리: 끄기 / 옅게 / 진하게(기본) — 움직이지 않는 틀(시각 기준점) 역할 · 인공 수평선 켜기(기본)/끄기
    //  - 전환 비네팅: 부드러운 이동 동안 화면 가장자리를 어둡게 (기본 켜기)
    //  - v045 툰 셰이딩 (정거장 모듈 · 1인칭 무기·팔, 기본 켜기, ToonShading)
    //  - v052 소리: 전체 · 효과음 · 음악 (끔 · 25 · 50 · 75 · 100%)
    //  - 픽셀화(레트로 도트 / 선명: 원본 해상도) · 외곽선 부드럽게(MSAA 끄기·2x·4x 기본) · 배경 해상도(도트 기본 v089 · 고운 도트 · 원본) · 프레임(수직 동기화 기본·60·120·제한 없음)
    //  - v089 PS1 색감 (색 32단계 + 디더, 기본 켜기)
    public static class GameSettings
    {
        public static bool SmoothSwitch;
        public static int FpFov = 65;
        public static int CamRecoil = 1;      // 0 끄기 · 1 약함 · 2 강함
        public static int Visor = 2;          // 0 끄기 · 1 옅게 · 2 진하게
        public static bool Ladder = true;
        public static bool Vignette = true;
        public static bool Pixel = true;
        public static int Msaa = 4;           // 1 · 2 · 4
        public static int Backdrop;           // PixelRender.BackdropMode (0 도트 · 1 고운 도트 · 2 원본) · v089 기본 도트 (아트 통일)
        public static int BackDim = 2;        // v127 전투 중 배경 밝기 0 원래대로 · 1 조금 · 2 어둡게(기본) · 3 많이
        public static float BackDimMul => BackDim <= 0 ? 1f : BackDim == 1 ? 0.8f : BackDim == 2 ? 0.62f : 0.45f;
        public static bool BigUi;             // v141 화면 글씨·버튼을 한 단계 크게 (멀리서 보는 화면 · 기본 = PC 크기)
        public static bool Retro = true;      // v089 PS1 색감: 화면 색을 채널 32단계로 + 4×4 디더 (PixelRender 합성)
        public static int Frame;              // 0 수직 동기화 · 1 60 · 2 120 · 3 제한 없음
        public static bool Toon = true;       // v045
        public static int Master = 3, Effects = 4, Bgm = 2;   // v052 소리 크기 단계 0 끔 · 1 25% · 2 50% · 3 75% · 4 100%

        public const float TacticalFov = 55f;
        public static readonly int[] FovSteps = { 55, 60, 65, 70, 75, 80 };

        public static float RecoilMul => CamRecoil <= 0 ? 0f : CamRecoil == 1 ? 0.3f : 1f;
        public static float VisorAlpha => Visor <= 0 ? 0f : Visor == 1 ? 0.5f : 1f;
        public static float MasterVol => Master * 0.25f;
        public static float SfxVol => Effects * 0.25f;
        public static float MusicVol => Bgm * 0.25f;

        // 세로 시야각 → 화면비 가로 시야각
        public static float HorizontalFov(float vfov, float aspect) => 2f * Mathf.Atan(Mathf.Tan(vfov * 0.5f * Mathf.Deg2Rad) * aspect) * Mathf.Rad2Deg;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Init()
        {
            Load();
            ApplyFrame();
        }

        public static void Load()
        {
            SmoothSwitch = PlayerPrefs.GetInt("pn.smoothSwitch", 0) == 1;
            FpFov = Mathf.Clamp(PlayerPrefs.GetInt("pn.fpFov", 65), 55, 80);
            CamRecoil = Mathf.Clamp(PlayerPrefs.GetInt("pn.camRecoil", 1), 0, 2);
            Visor = Mathf.Clamp(PlayerPrefs.GetInt("pn.visor", 2), 0, 2);
            Ladder = PlayerPrefs.GetInt("pn.ladder", 1) == 1;
            Vignette = PlayerPrefs.GetInt("pn.vignette", 1) == 1;
            Pixel = PlayerPrefs.GetInt("pn.pixel", 1) == 1;
            Msaa = PlayerPrefs.GetInt("pn.msaa", 4);
            if (Msaa != 1 && Msaa != 2) Msaa = 4;
            Backdrop = Mathf.Clamp(PlayerPrefs.GetInt("pn.backdrop", 0), 0, 2);
            Retro = PlayerPrefs.GetInt("pn.retro", 1) == 1;
            BigUi = PlayerPrefs.GetInt("pn.bigui", 0) == 1;
            BackDim = Mathf.Clamp(PlayerPrefs.GetInt("pn.backDim", 2), 0, 3);
            if (PlayerPrefs.GetInt("pn.artv", 0) < 1)   // v089 아트 통일: 예전 저장값(원본 해상도 배경)을 한 번 도트로
            {
                Backdrop = 0;
                PlayerPrefs.SetInt("pn.artv", 1);
                PlayerPrefs.SetInt("pn.backdrop", 0);
                PlayerPrefs.Save();
            }
            Frame = Mathf.Clamp(PlayerPrefs.GetInt("pn.frame", 0), 0, 3);
            Toon = PlayerPrefs.GetInt("pn.toon", 1) == 1;
            Master = Mathf.Clamp(PlayerPrefs.GetInt("pn.master", 3), 0, 4);
            Effects = Mathf.Clamp(PlayerPrefs.GetInt("pn.sfx", 4), 0, 4);
            Bgm = Mathf.Clamp(PlayerPrefs.GetInt("pn.bgm", 2), 0, 4);
        }

        public static void Save()
        {
            PlayerPrefs.SetInt("pn.smoothSwitch", SmoothSwitch ? 1 : 0);
            PlayerPrefs.SetInt("pn.fpFov", FpFov);
            PlayerPrefs.SetInt("pn.camRecoil", CamRecoil);
            PlayerPrefs.SetInt("pn.visor", Visor);
            PlayerPrefs.SetInt("pn.ladder", Ladder ? 1 : 0);
            PlayerPrefs.SetInt("pn.vignette", Vignette ? 1 : 0);
            PlayerPrefs.SetInt("pn.pixel", Pixel ? 1 : 0);
            PlayerPrefs.SetInt("pn.msaa", Msaa);
            PlayerPrefs.SetInt("pn.backdrop", Backdrop);
            PlayerPrefs.SetInt("pn.retro", Retro ? 1 : 0);
            PlayerPrefs.SetInt("pn.bigui", BigUi ? 1 : 0);
            PlayerPrefs.SetInt("pn.backDim", BackDim);
            PlayerPrefs.SetInt("pn.frame", Frame);
            PlayerPrefs.SetInt("pn.toon", Toon ? 1 : 0);
            PlayerPrefs.SetInt("pn.master", Master);
            PlayerPrefs.SetInt("pn.sfx", Effects);
            PlayerPrefs.SetInt("pn.bgm", Bgm);
            PlayerPrefs.Save();
        }

        // 프레임: 수직 동기화(모니터 주사율) 또는 고정 상한
        public static void ApplyFrame()
        {
            QualitySettings.vSyncCount = Frame == 0 ? 1 : 0;
            Application.targetFrameRate = Frame == 1 ? 60 : Frame == 2 ? 120 : -1;
        }
    }
}
