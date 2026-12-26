using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v055 탑승 콘솔 모듈 미리보기 (스타크래프트 초상화 자리): 고른 모듈의 메시를 멀리 떨어진 무대에 그려 작은 RenderTexture로 천천히 돌려 보여 줌
    //  - 복제 오브젝트를 만들지 않고 Graphics.DrawMesh로 이 카메라에만 그림 (정거장 실루엣·선택 테두리 복제에 안 섞임)
    //  - 그 모듈 몸에 붙은 메시만 (자식 자리의 다른 모듈·멀리 뻗은 40m 넘는 채집관은 뺌) · 다친 색(MPB)은 안 옮김 (본래 색)
    //  - 0.5초마다 다시 모음 (업그레이드로 부품이 바뀌면 따라감)
    //  - v057 몸에서 40m 넘게 떨어진 부품도 뺌 (궤도 테더: 480m 아래 흡입구까지 담겨 테더가 점처럼 작아져 안 보이던 문제)
    //  - v059 회전 제거: 고정 각도(210°) 정지 초상화
    //  - v057 적·데브리도 (전술 뷰에서 눌러 고름): ShowObject — 반투명·발광 효과(경고선·부채꼴 등)는 뺌
    public class ModulePreview : MonoBehaviour
    {
        private static int Res => GameFlow.InMenu ? 160 : 58;   // v138 판 중엔 게임 화면과 같은 도트 격자 (1080p에서 3배) · 메뉴 도감은 크게
        private static readonly Vector3 Stage = new Vector3(-4000f, -3000f, -4000f);

        private struct Part { public Mesh mesh; public Matrix4x4 rel; public Material[] mats; }
        private readonly List<Part> parts = new List<Part>();
        private Camera cam;
        private RenderTexture rt;
        private StationSection shown;
        private Transform shownObj;   // v057 적·데브리
        private float nextScan, yaw = 210f, radius = 3f;
        private Vector3 center;
        private Quaternion tilt = Quaternion.identity;   // v087 큰 모듈 눕힘 (ModuleShowroom.LieDown)
        public float SpinDeg;                            // v087 메뉴 모듈 도감: 천천히 돎 (도/초 · 0 = 정지 초상화)

        public RenderTexture Texture => rt;
        public bool Ready => parts.Count > 0 && cam != null && cam.enabled;

        void Awake()
        {
            rt = new RenderTexture(Res, Res, 16, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Point, name = "ModulePreviewRT" };
            rt.Create();
            cam = new GameObject("ModulePreviewCam").AddComponent<Camera>();
            cam.transform.SetParent(transform, false);
            cam.targetTexture = rt;
            cam.cullingMask = 1 << GB.IconLayer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.fieldOfView = 26f;
            cam.allowHDR = false;
            cam.allowMSAA = false;
            cam.depth = -55f;
            cam.enabled = false;
        }

        void OnDestroy()
        {
            if (rt != null) rt.Release();
        }

        // 보여 줄 모듈 (null = 끔)
        public void Show(StationSection m) => Show(m, Quaternion.identity);
        public void Show(StationSection m, Quaternion tiltRot)
        {
            tilt = tiltRot;
            if (m == null || m.State == SectionState.Lost)
            {
                shown = null;
                shownObj = null;
                parts.Clear();
                if (cam != null) cam.enabled = false;
                return;
            }
            if (m != shown || shownObj != null || Time.unscaledTime >= nextScan)
            {
                if (m != shown) yaw = 210f;
                shown = m;
                shownObj = null;
                nextScan = Time.unscaledTime + 0.5f;
                Collect(m.transform, m, 40f);
            }
            cam.enabled = parts.Count > 0;
        }

        // v057 적·데브리 초상화
        public void ShowObject(Transform t)
        {
            if (t == null) { Show(null); return; }
            if (t != shownObj || shown != null || Time.unscaledTime >= nextScan)
            {
                if (t != shownObj) yaw = 210f;
                shownObj = t;
                shown = null;
                nextScan = Time.unscaledTime + 0.5f;
                Collect(t, null, 150f);
            }
            cam.enabled = parts.Count > 0;
        }

        private void Collect(Transform root, StationSection m, float reach)
        {
            parts.Clear();
            Matrix4x4 inv = root.worldToLocalMatrix;
            Bounds b = default;
            bool any = false;
            Vector3 home = m != null && m.Slot != null ? m.transform.TransformPoint(m.Slot.Center) : root.position;   // 모듈은 자리 가운데 기준
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (m != null && r.GetComponentInParent<StationSection>() != m) continue;   // 자식 자리의 다른 모듈
                if (r.bounds.size.magnitude > reach) continue;                              // 멀리 뻗은 채집관·흡입구
                if ((r.bounds.center - home).magnitude > reach) continue;                   // v057 멀리 떨어진 부품 (테더 끝 흡입구)
                if (m == null && r.sharedMaterial != null && r.sharedMaterial.renderQueue >= 3000) continue;   // v057 적의 반투명·발광 효과
                MeshFilter f = r.GetComponent<MeshFilter>();
                if (f == null || f.sharedMesh == null) continue;
                Matrix4x4 rel = inv * r.localToWorldMatrix;
                parts.Add(new Part { mesh = f.sharedMesh, rel = rel, mats = r.sharedMaterials });
                Bounds lb = Local(rel, f.sharedMesh.bounds);
                if (!any) { b = lb; any = true; }
                else b.Encapsulate(lb);
            }
            center = b.center;
            radius = Mathf.Max(0.8f, b.extents.magnitude);
        }

        private static Bounds Local(Matrix4x4 m, Bounds b)
        {
            Vector3 c = m.MultiplyPoint3x4(b.center), e = b.extents;
            Vector3 ax = m.MultiplyVector(new Vector3(e.x, 0f, 0f)), ay = m.MultiplyVector(new Vector3(0f, e.y, 0f)), az = m.MultiplyVector(new Vector3(0f, 0f, e.z));
            Vector3 ext = new Vector3(Mathf.Abs(ax.x) + Mathf.Abs(ay.x) + Mathf.Abs(az.x), Mathf.Abs(ax.y) + Mathf.Abs(ay.y) + Mathf.Abs(az.y), Mathf.Abs(ax.z) + Mathf.Abs(ay.z) + Mathf.Abs(az.z));
            return new Bounds(c, ext * 2f);
        }

        void LateUpdate()
        {
            if (cam == null || !cam.enabled || parts.Count == 0) return;
            if (shown == null && shownObj == null) { Show(null); return; }
            // v059 돌리지 않음 (슈트 강화·포탑 버튼처럼 정지 초상화) · v087 메뉴 도감은 SpinDeg로 돎
            if (SpinDeg != 0f) yaw += SpinDeg * Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            Matrix4x4 stage = Matrix4x4.TRS(Stage, Quaternion.Euler(0f, yaw, 0f) * tilt, Vector3.one) * Matrix4x4.Translate(-center);
            foreach (Part p in parts)
            {
                int n = Mathf.Min(p.mesh.subMeshCount, p.mats.Length);
                for (int i = 0; i < n; i++)
                    if (p.mats[i] != null) Graphics.DrawMesh(p.mesh, stage * p.rel, p.mats[i], GB.IconLayer, cam, i, null, false, false);
            }
            // 앞·조금 위에서, 모듈 전체가 들어오게
            Quaternion q = Quaternion.Euler(20f, 0f, 0f);
            float dist = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.02f;
            cam.transform.SetPositionAndRotation(Stage - q * Vector3.forward * dist, q);
            cam.nearClipPlane = Mathf.Max(0.05f, dist - radius * 1.6f);
            cam.farClipPlane = dist + radius * 2f;
        }
    }
}
