using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectN
{
    // 픽셀화: 메인 카메라를 낮은 해상도 렌더 텍스처에 그리고(점 필터), 화면 전체로 늘려 보여 줌 (그리기는 GrayboxHUD.OnGUI 맨 앞)
    //  - P: 켜기/끄기, [ ]: 세로 해상도 180~540 (시점이 바뀌거나 전술 뷰 거리가 바뀌면 OrbitCamera가 자동으로 다시 맞춤)
    //  - 배경(해왕성·트리톤·별, Backdrop 레이어)은 따로 그림. N으로 바꿈:
    //      도트 = 정거장과 같은 해상도 / 고운 도트(기본) = 정거장의 2배 해상도 / 원본 = 화면 해상도
    //    메인 카메라는 배경을 빼고 투명 바탕으로 그려서 배경 위에 겹침
    //  - 화면에 직접 그리는 카메라가 없으면 에디터가 'No cameras rendering'을 띄우므로, 아무것도 안 그리는 검은 카메라를 하나 둠
    [DefaultExecutionOrder(100)]   // OrbitCamera가 자리를 잡은 뒤 배경 카메라를 맞춤
    [RequireComponent(typeof(Camera))]
    public class PixelRender : MonoBehaviour
    {
        public enum BackdropMode { Pixel, Fine, Native }

        public static readonly int[] Heights = { 180, 240, 270, 360, 480, 540 };
        public int heightIndex = 3;
        public bool On = true;
        public BackdropMode backdrop = BackdropMode.Fine;
        public int fineScale = 2;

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

        void Awake()
        {
            cam = GetComponent<Camera>();
            cam.allowHDR = false;    // 알파(투명 바탕)를 지키려고 HDR·MSAA 끔
            cam.allowMSAA = false;
            space = cam.backgroundColor;

            var clear = new GameObject("ScreenClearCam").AddComponent<Camera>();
            clear.cullingMask = 0;
            clear.clearFlags = CameraClearFlags.SolidColor;
            clear.backgroundColor = Color.black;
            clear.depth = -100f;

            bdCam = new GameObject("BackdropCam").AddComponent<Camera>();
            bdCam.cullingMask = 1 << GB.BackdropLayer;
            bdCam.clearFlags = CameraClearFlags.SolidColor;
            bdCam.backgroundColor = space;
            bdCam.depth = -50f;
            bdCam.allowHDR = false;
            bdCam.allowMSAA = false;
            bdCam.nearClipPlane = 1f;
            bdCam.farClipPlane = 9000f;
            bdCam.enabled = false;
        }

        // 원하는 세로 해상도로 (목록에 있는 값만)
        public void SetHeight(int h)
        {
            int i = System.Array.IndexOf(Heights, h);
            if (i >= 0) heightIndex = i;
        }

        void Update()
        {
            if (GB.Pressed(Key.P)) On = !On;
            if (GB.Pressed(Key.LeftBracket)) heightIndex = Mathf.Max(0, heightIndex - 1);
            if (GB.Pressed(Key.RightBracket)) heightIndex = Mathf.Min(Heights.Length - 1, heightIndex + 1);
            if (GB.Pressed(Key.N)) backdrop = (BackdropMode)(((int)backdrop + 1) % 3);
            Apply();
        }

        void LateUpdate()
        {
            if (!bdCam.enabled) return;
            bdCam.transform.SetPositionAndRotation(transform.position, transform.rotation);
            bdCam.fieldOfView = cam.fieldOfView;
        }

        private void Apply()
        {
            bool hybrid = Hybrid;
            int hidden = (1 << GB.WireLayer) | (1 << GB.IconLayer);   // 실루엣 복제·테크 트리 아이콘 무대는 안 그림
            cam.cullingMask = hybrid ? ~((1 << GB.BackdropLayer) | hidden) : ~hidden;
            cam.backgroundColor = hybrid ? new Color(space.r, space.g, space.b, 0f) : space;
            bdCam.enabled = hybrid;

            if (!On)
            {
                if (cam.targetTexture != null) cam.targetTexture = null;
                return;
            }
            int h = Height;
            int w = Mathf.Max(1, Mathf.RoundToInt(h * (float)Screen.width / Mathf.Max(1, Screen.height)));
            if (rt == null || rt.width != w || rt.height != h)
            {
                cam.targetTexture = null;
                Free(ref rt);
                rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { name = "PixelRT", filterMode = FilterMode.Point, antiAliasing = 1, wrapMode = TextureWrapMode.Clamp };
                rt.Create();
            }
            if (cam.targetTexture != rt) cam.targetTexture = rt;

            if (!hybrid) return;
            int bh = backdrop == BackdropMode.Native ? Screen.height : h * fineScale;
            int bw = Mathf.Max(1, Mathf.RoundToInt(bh * (float)Screen.width / Mathf.Max(1, Screen.height)));
            if (bdRt == null || bdRt.width != bw || bdRt.height != bh)
            {
                bdCam.targetTexture = null;
                Free(ref bdRt);
                bdRt = new RenderTexture(bw, bh, 24, RenderTextureFormat.ARGB32) { name = "BackdropRT", filterMode = backdrop == BackdropMode.Native ? FilterMode.Bilinear : FilterMode.Point, antiAliasing = 1, wrapMode = TextureWrapMode.Clamp };
                bdRt.Create();
            }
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
            Free(ref rt);
            Free(ref bdRt);
        }
    }
}
