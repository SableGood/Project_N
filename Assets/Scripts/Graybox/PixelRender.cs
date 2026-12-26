using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectN
{
    // 픽셀화: 메인 카메라를 낮은 해상도 렌더 텍스처에 그리고(점 필터), 화면 전체로 늘려 보여 줌 (그리기는 GrayboxHUD.OnGUI 맨 앞)
    //  - P: 켜기/끄기, [ ]: 세로 해상도 180~600 (시점이 바뀌거나 전술 뷰 거리가 바뀌면 OrbitCamera가 자동으로 다시 맞춤)
    //  - 배경(해왕성·트리톤·별, Backdrop 레이어)은 따로 그림. N으로 바꿈:
    //      도트 = 정거장과 같은 해상도 / 고운 도트 = 정거장의 2배 해상도 / 원본 = 화면 해상도 (v044 기본)
    //    메인 카메라는 배경을 빼고 투명 바탕으로 그려서 배경 위에 겹침
    //  - 화면에 직접 그리는 카메라가 없으면 에디터가 'No cameras rendering'을 띄우므로, 아무것도 안 그리는 검은 카메라를 하나 둠
    //  - v044 정거장 RT: 쓰는 해상도(1인칭 360 · 전술 뷰 480/540/600)를 처음에 미리 만들어 두고 카메라 목표만 바꿈 (줌 때 RT 생성 끊김 없음)
    //    창 크기·MSAA가 바뀌면 0.15초 뒤 다시 만듦. MSAA(2x·4x, 설정)는 RT 안에서만 → 얇은 트러스·포신 외곽 깜빡임을 줄이고 화면엔 점 필터 그대로
    //    (URP 에셋 MSAA가 켜져 있어야 함: PC_RPAsset m_MSAA 4. 화면에 직접 그리는 카메라는 allowMSAA를 끔)
    //  - v044 배경 기본 = 원본 해상도 (별·해왕성이 돌 때 지글거림 없음), 설정은 GameSettings
    //  - v089 아트 통일: 배경 기본 = 도트 (정거장과 같은 격자 · 배경 카메라는 늘 따로 그림 = 먼 해왕성이 메인 카메라 먼 거리에서 잘리지 않음)
    //    합성은 PS1 마감 셰이더 하나로 (ProjectN/PS1Composite: 겹치기 + 채널 32단계 + 4×4 디더, 설정 'PS1 색감') → Draw(GrayboxHUD.OnGUI)
    [DefaultExecutionOrder(100)]   // OrbitCamera가 자리를 잡은 뒤 배경 카메라를 맞춤
    [RequireComponent(typeof(Camera))]
    public class PixelRender : MonoBehaviour
    {
        public enum BackdropMode { Pixel, Fine, Native }

        public static readonly int[] Heights = { 180, 240, 270, 360, 480, 540, 600 };   // v044 600 추가 (전술 뷰 멀리)
        private static readonly int[] Warm = { 360, 480, 540, 600 };                      // 미리 만들어 둘 해상도
        public int heightIndex = 3;
        public bool On = true;
        public BackdropMode backdrop = BackdropMode.Native;
        public int fineScale = 2;
        public int msaa = 4;

        public int Height => Heights[Mathf.Clamp(heightIndex, 0, Heights.Length - 1)];
        public Texture Output => On ? rt : null;
        public Texture BackdropOutput => Hybrid ? bdRt : null;
        public bool Hybrid => On;   // v089 도트 배경도 따로 그림 (같은 격자)
        // 별 크기 맞춤용: 배경이 실제로 그려지는 세로 픽셀 수
        public int BackdropPixelHeight => !On ? Screen.height : backdrop == BackdropMode.Pixel ? Height : backdrop == BackdropMode.Native ? Screen.height : Height * fineScale;
        public string BackdropName => backdrop == BackdropMode.Pixel ? "도트" : backdrop == BackdropMode.Native ? "원본" : $"고운 도트 ×{fineScale}";

        private Camera cam, bdCam;
        private RenderTexture rt, bdRt;
        private static Material ps1Mat, ps1Ui;
        private static bool ps1Tried;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { ps1Mat = ps1Ui = null; ps1Tried = false; BackOffset = Vector3.zero; BackFar = 0f; }

        // v138 배경 카메라만 옮기는 양 (메인 메뉴: 정거장 화면은 그대로 두고 해왕성을 멀리서 본 둥근 모습으로) · 하늘·별은 같이 따라감
        public static Vector3 BackOffset;
        public static float BackFar;   // v209 배경 카메라의 먼 끝 (0 = 기본) · 게임 모드 선택 화면은 해왕성을 아주 멀리 둠
        private const float BackFar0 = 26000f;   // v086 해왕성 2배 · 고리(반지름 ~10.6km)까지
        private Color space;
        private readonly System.Collections.Generic.Dictionary<int, RenderTexture> pool = new System.Collections.Generic.Dictionary<int, RenderTexture>();
        private int poolW, poolH, poolMsaa, lastW, lastH;
        private float rebuildIn = -1f;

        void Awake()
        {
            cam = GetComponent<Camera>();
            cam.allowHDR = false;    // 알파(투명 바탕)를 지키려고 HDR 끔 · v044 MSAA는 RT 안에서만 (설정)
            space = cam.backgroundColor;
            On = GameSettings.Pixel;
            backdrop = (BackdropMode)GameSettings.Backdrop;
            msaa = GameSettings.Msaa;

            var clear = new GameObject("ScreenClearCam").AddComponent<Camera>();
            clear.cullingMask = 0;
            clear.clearFlags = CameraClearFlags.SolidColor;
            clear.backgroundColor = Color.black;
            clear.depth = -100f;
            clear.allowMSAA = false;
            clear.allowHDR = false;

            bdCam = new GameObject("BackdropCam").AddComponent<Camera>();
            bdCam.cullingMask = 1 << GB.BackdropLayer;
            bdCam.clearFlags = CameraClearFlags.SolidColor;
            bdCam.backgroundColor = space;
            bdCam.depth = -50f;
            bdCam.allowHDR = false;
            bdCam.allowMSAA = false;
            bdCam.nearClipPlane = 1f;
            bdCam.farClipPlane = BackFar0;
            bdCam.enabled = false;
            lastW = Screen.width;
            lastH = Screen.height;
            RebuildPool();
        }

        // 원하는 세로 해상도로 (목록에 있는 값만)
        public void SetHeight(int h)
        {
            int i = System.Array.IndexOf(Heights, h);
            if (i >= 0) heightIndex = i;
        }

        // v044 설정 메뉴에서 바꿈
        public void FromSettings()
        {
            On = GameSettings.Pixel;
            backdrop = (BackdropMode)GameSettings.Backdrop;
            if (msaa != GameSettings.Msaa) { msaa = GameSettings.Msaa; rebuildIn = 0f; }
        }

        void Update()
        {
            if (GB.Pressed(Key.P)) { On = !On; GameSettings.Pixel = On; GameSettings.Save(); }
            if (GB.Pressed(Key.LeftBracket)) heightIndex = Mathf.Max(0, heightIndex - 1);
            if (GB.Pressed(Key.RightBracket)) heightIndex = Mathf.Min(Heights.Length - 1, heightIndex + 1);
            if (GB.Pressed(Key.N)) { backdrop = (BackdropMode)(((int)backdrop + 1) % 3); GameSettings.Backdrop = (int)backdrop; GameSettings.Save(); }
            // 창 크기가 바뀌면 끌기를 멈추고 0.15초 뒤 한 번만 다시 만듦
            if (Screen.width != lastW || Screen.height != lastH) { lastW = Screen.width; lastH = Screen.height; rebuildIn = 0.15f; }
            if (rebuildIn >= 0f)
            {
                rebuildIn -= Time.unscaledDeltaTime;
                if (rebuildIn < 0f) RebuildPool();
            }
            Apply();
        }

        void LateUpdate()
        {
            if (!bdCam.enabled) return;
            bdCam.transform.SetPositionAndRotation(transform.position + BackOffset, transform.rotation);
            bdCam.fieldOfView = cam.fieldOfView;
            float far = BackFar > 0f ? BackFar : BackFar0;
            if (bdCam.farClipPlane != far) { bdCam.farClipPlane = far; bdCam.nearClipPlane = BackFar > 0f ? 100f : 1f; }   // 멀리 볼 땐 가까운 끝도 밀어 깊이가 겹치지 않게 (구름층 14m)
        }

        // 정거장 RT 묶음: 화면비 · MSAA가 같으면 그대로
        private void RebuildPool()
        {
            int sw = Mathf.Max(1, Screen.width), sh = Mathf.Max(1, Screen.height);
            if (pool.Count > 0 && poolW == sw && poolH == sh && poolMsaa == msaa) return;
            cam.targetTexture = null;
            rt = null;
            foreach (RenderTexture t in pool.Values) { if (t == null) continue; t.Release(); Destroy(t); }
            pool.Clear();
            poolW = sw; poolH = sh; poolMsaa = msaa;
            foreach (int h in Warm) Get(h);
        }

        private RenderTexture Get(int h)
        {
            if (pool.TryGetValue(h, out RenderTexture t) && t != null) return t;
            int w = Mathf.Max(2, Mathf.RoundToInt(h * (float)poolW / Mathf.Max(1, poolH)));
            var desc = new RenderTextureDescriptor(w, h, RenderTextureFormat.ARGB32, 24) { msaaSamples = Mathf.Max(1, msaa), useMipMap = false, autoGenerateMips = false };
            desc.msaaSamples = Mathf.Max(1, SystemInfo.GetRenderTextureSupportedMSAASampleCount(desc));
            t = new RenderTexture(desc) { name = $"PixelRT_{w}x{h}_MSAA{desc.msaaSamples}", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            t.Create();   // 지금 바로 할당 (처음 쓸 때 끊기지 않게)
            pool[h] = t;
            return t;
        }

        private void Apply()
        {
            bool hybrid = Hybrid;
            int hidden = (1 << GB.WireLayer) | (1 << GB.IconLayer);   // 실루엣 복제·테크 트리 아이콘 무대는 안 그림
            cam.cullingMask = hybrid ? ~((1 << GB.BackdropLayer) | hidden) : ~hidden;
            // MSAA면 외곽 픽셀이 바탕색과 섞이므로 검정 투명으로 (어두운 우주 위에서 가장 자연스러움)
            //  v119 MSAA가 없어도 검정 투명 — 합성이 '미리 곱한 알파'(정거장 화면 + 배경 × (1 - 알파))라 바탕 색이 남으면 우주에 얹힘
            //   (8비트 리니어 RT라 어두운 우주색은 정확히 못 담겨 빼도 남음 → 아예 0으로)
            cam.backgroundColor = hybrid ? new Color(0f, 0f, 0f, 0f) : space;
            bdCam.enabled = hybrid;

            if (!On)
            {
                cam.allowMSAA = true;   // 원본 해상도로 화면에 바로: URP 에셋 MSAA
                if (cam.targetTexture != null) cam.targetTexture = null;
                return;
            }
            cam.allowMSAA = msaa > 1;
            rt = Get(Height);
            if (cam.targetTexture != rt) cam.targetTexture = rt;

            if (!hybrid) return;
            int bh = backdrop == BackdropMode.Native ? Screen.height : backdrop == BackdropMode.Fine ? Height * fineScale : rt.height;
            int bw = Mathf.Max(1, Mathf.RoundToInt(bh * (float)Screen.width / Mathf.Max(1, Screen.height)));
            FilterMode bf = backdrop == BackdropMode.Native ? FilterMode.Bilinear : FilterMode.Point;
            if (bdRt == null || bdRt.width != bw || bdRt.height != bh)
            {
                bdCam.targetTexture = null;
                Free(ref bdRt);
                bdRt = new RenderTexture(bw, bh, 24, RenderTextureFormat.ARGB32) { name = "BackdropRT", filterMode = bf, antiAliasing = 1, wrapMode = TextureWrapMode.Clamp };
                bdRt.Create();
            }
            bdRt.filterMode = bf;
            if (bdCam.targetTexture != bdRt) bdCam.targetTexture = bdRt;
        }

        // v089 PS1 마감 셰이더 (없으면 null → 예전처럼 그냥 그림)
        private static void EnsurePs1()
        {
            if (ps1Tried) return;
            ps1Tried = true;
            Shader s = Shader.Find("ProjectN/PS1Composite");
            if (s == null || !s.isSupported) { Debug.LogWarning("[PixelRender] ProjectN/PS1Composite 셰이더 없음 → PS1 색감 없이 그림"); return; }
            ps1Mat = new Material(s) { name = "PS1Composite" };
            ps1Mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
            ps1Mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
            ps1Ui = new Material(s) { name = "PS1Ui" };
            ps1Ui.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            ps1Ui.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            ps1Ui.SetFloat("_KeepAlpha", 1f);
            ps1Ui.SetFloat("_HasBack", 0f);
        }

        // v091 리니어 프로젝트면 늘 감마로 바꿔 냄: 카메라 RT는 리니어 포맷이어도 안에 든 값이 리니어 빛 · sRGB 그림도 읽으면 리니어로 풀림 → IMGUI는 감마로 씀
        //  (v090은 isDataSRGB일 때만 바꿨는데 정거장 RT(RenderTextureDescriptor)가 리니어 포맷이라 그대로 나가 v089처럼 어둡고 진했음)
        private static bool ToGamma(Texture t) => QualitySettings.activeColorSpace == ColorSpace.Linear;

        // v089 화면 전체 (OnGUI Repaint): 배경 + 정거장 화면 + PS1 색감을 한 번에
        // v127 배경 누르기 (x 밝기 · y 채도) — GrayboxHUD가 판 중에만 넣음 (메뉴·시네마틱은 1, 1)
        public static Vector2 BackDim = Vector2.one;

        public void Draw(Rect full)
        {
            Texture bd = BackdropOutput;
            EnsurePs1();
            if (ps1Mat != null && rt != null)
            {
                ps1Mat.SetTexture("_BackTex", bd != null ? bd : Texture2D.blackTexture);
                ps1Mat.SetFloat("_HasBack", bd != null ? 1f : 0f);
                ps1Mat.SetFloat("_Retro", GameSettings.Retro ? 1f : 0f);
                ps1Mat.SetVector("_Grid", new Vector4(rt.width, rt.height, 0f, 0f));
                ps1Mat.SetFloat("_ToGamma", ToGamma(rt) ? 1f : 0f);   // v089b IMGUI는 감마로 씀
                // v119 정거장 RT를 지운 색 (지금은 늘 검정 투명 = 0 · 혹시 바뀌어도 셰이더가 빼고 '미리 곱한 알파'로 겹침 → 더하기 이펙트가 우주 배경 위에서도 보임)
                Color bg = cam.backgroundColor;
                ps1Mat.SetVector("_Clear", ToGamma(rt) ? (Vector4)bg.linear : (Vector4)bg);
                ps1Mat.SetVector("_BackDim", new Vector4(BackDim.x, BackDim.y, 0f, 0f));   // v127
                Graphics.DrawTexture(full, rt, ps1Mat);
                return;
            }
            if (bd != null) GUI.DrawTexture(full, bd, ScaleMode.StretchToFill, false);
            GUI.DrawTexture(full, Output, ScaleMode.StretchToFill, bd != null);
        }

        // v089 UI 그림(모듈 그림 · 적 그림 · 초상화 · 3D 미리보기)도 같은 PS1 색감으로: 그림 도트 격자에 디더 · 알파 그대로 · 화면 맞춤(비율 유지)
        public static void DrawImage(Rect r, Texture t, ScaleMode mode = ScaleMode.ScaleToFit)
        {
            if (t == null) return;
            EnsurePs1();
            if (ps1Ui == null || !GameSettings.Retro || !GameSettings.Pixel || Event.current.type != EventType.Repaint) { GUI.DrawTexture(r, t, mode, true); return; }
            if (mode == ScaleMode.ScaleToFit)
            {
                float ta = t.width / (float)Mathf.Max(1, t.height), ra = r.width / Mathf.Max(1f, r.height);
                if (ta > ra) { float h = r.width / ta; r = new Rect(r.x, r.y + (r.height - h) * 0.5f, r.width, h); }
                else { float w = r.height * ta; r = new Rect(r.x + (r.width - w) * 0.5f, r.y, w, r.height); }
            }
            Color gc = GUI.color;
            ps1Ui.SetVector("_Tint", new Vector4(gc.r, gc.g, gc.b, gc.a));   // 잠금 회색 · 꺼진 칸 흐리게 (GUI.color = 감마 값 그대로 · SetColor는 리니어로 바꿔 버림)
            ps1Ui.SetFloat("_ToGamma", ToGamma(t) ? 1f : 0f);
            ps1Ui.SetFloat("_Retro", 1f);
            ps1Ui.SetVector("_Grid", new Vector4(t.width, t.height, 0f, 0f));
            Graphics.DrawTexture(r, t, ps1Ui);
        }

        private static void Free(ref RenderTexture t)
        {
            if (t == null) return;
            t.Release();
            Destroy(t);
            t = null;
        }

        void OnDestroy()
        {
            if (cam != null) cam.targetTexture = null;
            if (bdCam != null) bdCam.targetTexture = null;
            foreach (RenderTexture t in pool.Values) { if (t == null) continue; t.Release(); Destroy(t); }
            pool.Clear();
            rt = null;
            Free(ref bdRt);
        }
    }
}
