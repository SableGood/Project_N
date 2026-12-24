using UnityEngine;

namespace ProjectN
{
    // v044 Esc 메뉴 '설정' 탭 + 시점 전환 가림막·비네팅 (멀미 방지 접근성, GameSettings에 저장)
    public partial class GrayboxHUD
    {
        private static Texture2D vignetteTex;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSettingsStatics() { vignetteTex = null; }

        private static readonly string[] OnOff = { "켜기", "끄기" };

        private void DrawSettings(Rect area, float k)
        {
            float u = uL, bh = u * 1.6f, gap = 6f * k, nh = uS * 1.3f;
            // v052 두 단: 왼쪽 멀미 방지·화면 / 오른쪽 소리 (줄이 늘어 한 단에 안 들어감)
            float cw = (area.width - 40f * k) * 0.62f;
            float labW = Mathf.Min(cw * 0.3f, u * 12f);
            float x = area.x, y = area.y;
            bool changed = false;
            float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);

            int Row(string name, string[] opts, int cur, string note)
            {
                Text(new Rect(x, y, labW, bh), name, label, MenuText, TextAnchor.MiddleLeft);
                float bw = Mathf.Min(u * 6.5f, (cw - labW) / opts.Length - gap);
                int pick = cur;
                for (int i = 0; i < opts.Length; i++)
                    if (Btn(new Rect(x + labW + i * (bw + gap), y, bw, bh), opts[i], true, out _, TextAnchor.MiddleCenter, i == cur)) pick = i;
                y += bh + 4f * k;
                if (!string.IsNullOrEmpty(note)) { Text(new Rect(x + labW, y, cw - labW, nh), note, small, Dim, TextAnchor.MiddleLeft); y += nh; }
                y += 8f * k;
                if (pick != cur) changed = true;
                return pick;
            }

            Text(new Rect(x, y, area.width, uS * 1.5f), "멀미 방지 · 화면 (이 PC에 저장)", small, Accent, TextAnchor.MiddleLeft);
            y += uS * 1.5f + 6f * k;

            GameSettings.SmoothSwitch = Row("시점 전환 (V)", new[] { "즉시 (바이저 컷)", "부드러운 이동" }, GameSettings.SmoothSwitch ? 1 : 0,
                "즉시: 0.08초 어두워진 사이 자리를 옮김 (공간을 날아가는 모습을 안 보여 줌)") == 1;

            string[] fovs = new string[GameSettings.FovSteps.Length];
            int fi = 0;
            for (int i = 0; i < fovs.Length; i++) { fovs[i] = GameSettings.FovSteps[i] + "°"; if (GameSettings.FovSteps[i] == GameSettings.FpFov) fi = i; }
            GameSettings.FpFov = GameSettings.FovSteps[Row("1인칭 시야각", fovs, fi,
                $"세로 {GameSettings.FpFov}° = 지금 화면 가로 {GameSettings.HorizontalFov(GameSettings.FpFov, aspect):0}° · 기본 65° · 전술 뷰는 55°")];

            GameSettings.CamRecoil = Row("사격 시점 반동", new[] { "끄기", "약함 30%", "강함 100%" }, GameSettings.CamRecoil,
                "화면이 들리고 확대되는 몫만 줄임 (총 모델 반동·몸 밀림은 그대로)");
            GameSettings.Visor = Row("1인칭 바이저 테두리", new[] { "끄기", "옅게", "진하게" }, GameSettings.Visor,
                "움직이지 않는 헬멧 테두리 = 눈의 기준점");
            GameSettings.Ladder = Row("1인칭 인공 수평선", OnOff, GameSettings.Ladder ? 0 : 1,
                "조준점 둘레 바깥 수평 눈금 (위쪽 하늘을 볼 때도 아래 · 해왕성 쪽을 알 수 있게)") == 0;
            GameSettings.Vignette = Row("전환 비네팅", OnOff, GameSettings.Vignette ? 0 : 1, "부드러운 이동 동안 화면 가장자리를 어둡게") == 0;
            bool toon = Row("툰 셰이딩", OnOff, GameSettings.Toon ? 0 : 1, "정거장 모듈 · 1인칭 무기·팔: 빛을 그늘·중간·밝음 세 단계로 (v045)") == 0;
            if (toon != GameSettings.Toon)
            {
                GameSettings.Toon = toon;
                ToonShading.SetEnabled(toon);
                if (toon && cam != null) ToonShading.Apply(cam.transform);   // 1인칭 무기·팔 (카메라 아래)
            }
            GameSettings.Pixel = Row("픽셀화 (P)", new[] { "레트로 도트", "선명 (원본 해상도)" }, GameSettings.Pixel ? 0 : 1, null) == 0;
            int mi = GameSettings.Msaa >= 4 ? 2 : GameSettings.Msaa == 2 ? 1 : 0;
            mi = Row("도트 외곽 부드럽게 (MSAA)", new[] { "끄기", "2x", "4x" }, mi, "낮은 해상도 화면 안에서만: 얇은 트러스·포신이 돌 때 깜빡임을 줄임 (도트 격자는 그대로)");
            GameSettings.Msaa = mi == 2 ? 4 : mi == 1 ? 2 : 1;
            GameSettings.Backdrop = Row("배경 해상도 (N)", new[] { "도트", "고운 도트", "원본" }, GameSettings.Backdrop, "도트: 정거장과 같은 격자 (기본 · 아트 통일) · 원본: 별·해왕성이 돌 때 덜 지글거림");
            GameSettings.BackDim = Row("전투 중 배경 밝기", new[] { "원래대로", "조금 어둡게", "어둡게", "많이 어둡게" }, GameSettings.BackDim, "우주·해왕성·트리톤을 눌러 정거장·적·데브리가 잘 보이게 (메뉴·연출 장면은 그대로)");
            GameSettings.Retro = Row("PS1 색감", OnOff, GameSettings.Retro ? 0 : 1, "화면 색을 채널마다 32단계로 줄이고 격자 무늬 점(디더)으로 메움 (PlayStation 1 느낌 · 도트 화면에서만)") == 0;
            GameSettings.Frame = Row("프레임", new[] { "수직 동기화", "60", "120", "제한 없음" }, GameSettings.Frame, null);

            // v052 소리 (오른쪽 단)
            x = area.x + cw + 40f * k;
            cw = area.width - cw - 40f * k;
            labW = Mathf.Min(cw * 0.3f, u * 6f);
            y = area.y;
            Text(new Rect(x, y, cw, uS * 1.5f), "소리 (Project_D 효과음·음악)", small, Accent, TextAnchor.MiddleLeft);
            y += uS * 1.5f + 6f * k;
            string[] vols = { "끔", "25", "50", "75", "100" };
            GameSettings.Master = Row("전체", vols, GameSettings.Master, null);
            GameSettings.Effects = Row("효과음", vols, GameSettings.Effects, null);
            GameSettings.Bgm = Row("음악", vols, GameSettings.Bgm, "처음엔 잔잔한 곡 → 적이 오기 시작하면 전투 곡");

            if (!changed) return;
            GameSettings.Save();
            GameSettings.ApplyFrame();
            if (pixel != null) pixel.FromSettings();
        }

        // 시점 전환 가림막 (즉시 전환): 검게 + 옅은 주사선 (OR-10N 바이저 링크 전환)
        private void DrawSwitchCover(float k)
        {
            if (orbit == null || Event.current.type != EventType.Repaint) return;
            float a = orbit.SwitchCover;
            if (a <= 0f) return;
            Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0.01f, 0.02f, 0.03f, a * 0.96f));
            float step = Mathf.Max(3f, Mathf.Round(4f * k));
            Color line = new Color(Accent.r, Accent.g, Accent.b, 0.07f * a);
            for (float y = 0f; y < Screen.height; y += step) Fill(new Rect(0f, y, Screen.width, 1f), line);
        }

        // 부드러운 전환 비네팅: 가장자리부터 어둡게 (가운데는 그대로)
        private void DrawSwitchVignette()
        {
            if (orbit == null || Event.current.type != EventType.Repaint) return;
            float a = orbit.SwitchVignette;
            if (a <= 0f) return;
            if (vignetteTex == null)
            {
                const int W = 160, H = 90;
                var px = new Color32[W * H];
                for (int j = 0; j < H; j++)
                    for (int i = 0; i < W; i++)
                    {
                        float dx = (i + 0.5f) / W * 2f - 1f, dy = (j + 0.5f) / H * 2f - 1f;
                        float r = Mathf.Sqrt(dx * dx * 0.8f + dy * dy * 1.2f);
                        float v = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1.05f, r));
                        px[j * W + i] = new Color32(0, 0, 0, (byte)(v * 255f));
                    }
                vignetteTex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "SwitchVignette" };
                vignetteTex.SetPixels32(px);
                vignetteTex.Apply(false, true);
            }
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, a * 0.9f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), vignetteTex, ScaleMode.StretchToFill, true);
            GUI.color = old;
        }
    }
}
