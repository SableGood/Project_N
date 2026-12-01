using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectN
{
    // 픽셀화: 메인 카메라를 낮은 해상도 렌더 텍스처에 그리고(점 필터), 화면 전체로 늘려 보여 줌 (그리기는 GrayboxHUD.OnGUI 맨 앞)
    //  - P: 켜기/끄기, [ ]: 세로 해상도 180~540
    //  - 화면에 직접 그리는 카메라가 없으면 에디터가 'No cameras rendering'을 띄우므로, 아무것도 안 그리는 검은 카메라를 하나 둠
    [RequireComponent(typeof(Camera))]
    public class PixelRender : MonoBehaviour
    {
        public static readonly int[] Heights = { 180, 240, 270, 360, 540 };
        public int heightIndex = 2;
        public bool On = true;

        public int Height => Heights[Mathf.Clamp(heightIndex, 0, Heights.Length - 1)];
        public Texture Output => On ? rt : null;

        private Camera cam;
        private RenderTexture rt;

        void Awake()
        {
            cam = GetComponent<Camera>();
            var clear = new GameObject("ScreenClearCam").AddComponent<Camera>();
            clear.cullingMask = 0;
            clear.clearFlags = CameraClearFlags.SolidColor;
            clear.backgroundColor = Color.black;
            clear.depth = -100f;
        }

        void Update()
        {
            if (GB.Pressed(Key.P)) On = !On;
            if (GB.Pressed(Key.LeftBracket)) heightIndex = Mathf.Max(0, heightIndex - 1);
            if (GB.Pressed(Key.RightBracket)) heightIndex = Mathf.Min(Heights.Length - 1, heightIndex + 1);
            Apply();
        }

        private void Apply()
        {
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
                if (rt != null) { rt.Release(); Destroy(rt); }
                rt = new RenderTexture(w, h, 24) { name = "PixelRT", filterMode = FilterMode.Point, antiAliasing = 1, wrapMode = TextureWrapMode.Clamp };
                rt.Create();
            }
            if (cam.targetTexture != rt) cam.targetTexture = rt;
        }

        void OnDestroy()
        {
            if (rt == null) return;
            if (cam != null) cam.targetTexture = null;
            rt.Release();
            Destroy(rt);
        }
    }
}
