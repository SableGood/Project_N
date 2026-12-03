using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // 테크 트리 아이콘 (v019): 요격·방어 노드마다 실제 장치(Project_D 포탑 모델·강화 부품 / 방어 장치)를 따로 만들어
    // 작은 RenderTexture에 한 번 찍어 둠. 게임 시작 뒤 한 프레임에 하나씩 (일시정지 중에도 돎), 다 찍으면 카메라를 끔
    //  - 전용 레이어(GB.IconLayer 30), 멀리 떨어진 자리에서 직교 카메라로 앞·오른쪽 위 3/4 시점. 바탕은 투명
    //  - 받침 패널은 노드 단계 텍스처(주황·노랑·파랑)로
    public class TechIcons : MonoBehaviour
    {
        public const int Size = 48;   // 도트 느낌: 상자엔 거의 1배, 설명 칸엔 2배로
        private static readonly Vector3 StagePos = new Vector3(4000f, -3000f, 4000f);

        private static TechIcons instance;
        private static readonly Dictionary<string, RenderTexture> icons = new Dictionary<string, RenderTexture>();
        private static readonly HashSet<string> done = new HashSet<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { instance = null; icons.Clear(); done.Clear(); }

        private Camera cam;
        private readonly List<TechNode> queue = new List<TechNode>();
        private int index;
        private GameObject current;
        private string currentCode;

        public static void Ensure()
        {
            if (instance != null) return;
            instance = new GameObject("TechIcons").AddComponent<TechIcons>();
        }

        // 찍힌 아이콘 (아직이면 null)
        public static Texture Get(string code) => code != null && done.Contains(code) && icons.TryGetValue(code, out RenderTexture t) && t != null ? t : null;

        void Awake()
        {
            done.Clear();   // 다시 시작(장면 다시 읽기)하면 새로 찍음
            icons.Clear();
            foreach (TechNode n in TechTree.All)
                if (n.Type == ModuleType.Interceptor || n.Type == ModuleType.Defense) queue.Add(n);
            cam = new GameObject("TechIconCam").AddComponent<Camera>();
            cam.transform.SetParent(transform, false);
            cam.cullingMask = 1 << GB.IconLayer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.orthographic = true;
            cam.allowHDR = false;
            cam.allowMSAA = false;
            cam.depth = -60f;
            cam.enabled = false;
        }

        void Update()
        {
            // 앞 프레임에 찍은 것 정리
            if (current != null) { Destroy(current); current = null; done.Add(currentCode); }
            if (index >= queue.Count)
            {
                cam.enabled = false;
                enabled = false;
                return;
            }
            TechNode n = queue[index++];
            var rt = new RenderTexture(Size, Size, 16, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Point, name = "TechIcon_" + n.Code };
            rt.Create();
            if (icons.TryGetValue(n.Code, out RenderTexture old) && old != null) old.Release();
            icons[n.Code] = rt;

            current = new GameObject("IconStage_" + n.Code);
            current.transform.position = StagePos;
            TurretModule.BuildPreview(n, current.transform);
            Hull.Retier(current.transform, Hull.TierOf(Progress(n)));
            GB.SetLayer(current, GB.IconLayer);
            currentCode = n.Code;

            // 맞춰 찍기: 장치 전체가 들어오게 (외접 구)
            Bounds b = new Bounds(StagePos + Vector3.up, Vector3.one);
            bool any = false;
            foreach (Renderer r in current.GetComponentsInChildren<Renderer>())
            {
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            float rad = Mathf.Max(0.5f, b.extents.magnitude);
            Quaternion q = Quaternion.Euler(22f, 215f, 0f);   // 앞(+Z)·오른쪽 위에서
            cam.transform.SetPositionAndRotation(b.center - q * Vector3.forward * (rad + 5f), q);
            cam.orthographicSize = rad * 0.92f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = rad * 2f + 10f;
            cam.targetTexture = rt;
            cam.enabled = true;
        }

        private static float Progress(TechNode n)
        {
            int mx = 1;
            foreach (TechNode o in TechTree.All) if (o.Type == n.Type) mx = Mathf.Max(mx, o.Tier);
            return mx > 1 ? Mathf.Clamp01((n.Tier - 1f) / (mx - 1f)) : 1f;
        }

        void OnDestroy()
        {
            foreach (RenderTexture t in icons.Values) if (t != null) t.Release();
        }
    }
}
