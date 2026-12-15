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
        public bool Hybrid => On && backdrop != BackdropMode.Pixel;
        // 별 크기 맞춤용: 배경이 실제로 그려지는 세로 픽셀 수
        public int BackdropPixelHeight => !On ? Screen.height : backdrop == BackdropMode.Pixel ? Height : backdrop == BackdropMode.Native ? Screen.height : Height * fineScale;
        public string BackdropName => backdrop == BackdropMode.Pixel ? "도트" : backdrop == BackdropMode.Native ? "원본" : $"고운 도트 ×{fineScale}";

        private Camera cam, bdCam;
        private RenderTexture rt, bdRt;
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
            bdCam.farClipPlane = 26000f;   // v086 해왕성 2배 · 고리(반지름 ~10.6km)까지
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
            bdCam.transform.SetPositionAndRotation(transform.position, transform.rotation);
            bdCam.fieldOfView = cam.fieldOfView;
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
            cam.backgroundColor = hybrid ? (msaa > 1 ? new Color(0f, 0f, 0f, 0f) : new Color(space.r, space.g, space.b, 0f)) : space;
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
            int bh = backdrop == BackdropMode.Native ? Screen.height : Height * fineScale;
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
