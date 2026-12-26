using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v057 OR-10N 교신 초상화: 플레이어 배낭의 OR-10N 스캐너 팔(팔 마디 + 머리 + 렌즈)을 멀리 떨어진 무대에 그려 작은 RenderTexture로 (ModulePreview와 같은 방식)
    //  - 렌즈가 카메라를 보게 돌려 세움 (3/4 각도) · 천천히 둘러보고, 말할 땐 끄덕이며 렌즈가 깜빡임 · 경고(Alert)면 빨강으로 떨림
    //  - 렌즈 색 = 교신 종류 (알림 초록 · 주의 노랑 · 경고 빨강)
    //  - 픽셀 해상도 Res(36) → 화면엔 3배 (v138 게임 화면과 같은 도트 격자)
    //  - 모델이 없으면 Ready = false (HUD가 도트 눈 그림으로 대신 그림)
    public class CommsPortrait : MonoBehaviour
    {
        public const int Res = 36;
        private static readonly Vector3 Stage = new Vector3(4000f, -3000f, 4000f);

        private struct Part { public Mesh mesh; public Matrix4x4 rel; public Material[] mats; public bool lens; }
        private readonly List<Part> parts = new List<Part>();
        private Camera cam;
        private RenderTexture rt;
        private bool collected;
        private int kitVer = -1;   // v065 OR-10N 갈래 부품이 바뀌면 다시 모음
        private Vector3 headCenter, facing = Vector3.forward;
        private float radius = 0.3f;
        private Material[] lensMats;
        private Material lensOff;

        public bool Active { get; set; }
        public CommsKind Kind { get; set; }
        public bool Talking { get; set; }
        public RenderTexture Texture => rt;
        public bool Ready => parts.Count > 0 && cam != null && cam.enabled;

        void Awake()
        {
            rt = new RenderTexture(Res, Res, 16, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Point, name = "CommsPortraitRT" };
            rt.Create();
            cam = new GameObject("CommsPortraitCam").AddComponent<Camera>();
            cam.transform.SetParent(transform, false);
            cam.targetTexture = rt;
            cam.cullingMask = 1 << GB.IconLayer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.fieldOfView = 24f;
            cam.allowHDR = false;
            cam.allowMSAA = false;
            cam.depth = -56f;
            cam.enabled = false;
            lensMats = new[]
            {
                GB.Glow(new Color(0.3f, 1f, 0.45f), 2.5f),
                GB.Glow(new Color(1f, 0.8f, 0.2f), 2.5f),
                GB.Glow(new Color(1f, 0.25f, 0.2f), 3f),
            };
            lensOff = GB.Lit(new Color(0.12f, 0.12f, 0.13f));
        }

        void OnDestroy()
        {
            if (rt != null) rt.Release();
        }

        // 플레이어 모델의 OR-10N 팔에서 메시를 모음 (머리 기준 상대 위치, 한 번만)
        private void Collect()
        {
            collected = true;
            parts.Clear();
            PlayerModel.Rig rig = PlayerModel.Last;
            if (rig == null || rig.Head == null) return;
            Transform root = rig.Arm2 != null ? rig.Arm2 : rig.Head;
            Quaternion keep = rig.Head.localRotation;   // v167 움직이는 중이어도 초상화는 늘 같은 모양
            rig.Head.localRotation = Quaternion.identity;
            Matrix4x4 inv = rig.Head.worldToLocalMatrix;
            Bounds hb = default;
            bool any = false;
            Vector3 lensAt = Vector3.zero;
            bool hasLens = false;
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                MeshFilter f = r.GetComponent<MeshFilter>();
                if (f == null || f.sharedMesh == null || r.GetComponent<NoTint>() != null) continue;
                Matrix4x4 rel = inv * r.localToWorldMatrix;
                bool lens = r == rig.LensRenderer || (rig.Lens != null && r.transform.IsChildOf(rig.Lens));
                parts.Add(new Part { mesh = f.sharedMesh, rel = rel, mats = r.sharedMaterials, lens = lens });
                Vector3 c = rel.MultiplyPoint3x4(f.sharedMesh.bounds.center);
                if (lens) { lensAt = c; hasLens = true; }
                if (!r.transform.IsChildOf(rig.Head)) continue;   // 머리 범위 = 머리·렌즈만
                Bounds lb = new Bounds(c, rel.MultiplyVector(f.sharedMesh.bounds.size));
                lb.extents = new Vector3(Mathf.Abs(lb.extents.x), Mathf.Abs(lb.extents.y), Mathf.Abs(lb.extents.z));
                if (!any) { hb = lb; any = true; } else hb.Encapsulate(lb);
            }
            rig.Head.localRotation = keep;
            if (!any) { parts.Clear(); return; }
            headCenter = hb.center;
            radius = Mathf.Max(0.08f, hb.extents.magnitude);
            Vector3 d = hasLens ? lensAt - headCenter : Vector3.forward;
            facing = d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.forward;
        }

        void LateUpdate()
        {
            if (cam == null) return;
            if (!Active) { cam.enabled = false; return; }
            if (!collected || kitVer != Companion.KitVersion) { kitVer = Companion.KitVersion; Collect(); }
            if (parts.Count == 0) { cam.enabled = false; return; }
            cam.enabled = true;
            float t = Time.unscaledTime;
            // 렌즈가 카메라(-Z 쪽)를 보게: facing → +Z 로 돌린 뒤 180° · 3/4 각도 25°
            Vector3 up = Mathf.Abs(Vector3.Dot(facing, Vector3.up)) > 0.95f ? Vector3.forward : Vector3.up;
            Quaternion baseRot = Quaternion.Euler(0f, 180f + 25f, 0f) * Quaternion.Inverse(Quaternion.LookRotation(facing, up));
            float yaw = Mathf.Sin(t * 0.55f) * 12f + (Talking ? Mathf.Sin(t * 6.1f) * 4f : 0f);
            float pitch = Mathf.Sin(t * 0.43f) * 5f + (Talking ? Mathf.Abs(Mathf.Sin(t * 8.7f)) * 5f - 2f : 0f);
            float roll = Kind == CommsKind.Alert ? Mathf.Sin(t * 27f) * 2f : Mathf.Sin(t * 0.31f) * 3f;
            Quaternion anim = Quaternion.Euler(pitch, yaw, roll);
            Matrix4x4 stage = Matrix4x4.TRS(Stage, anim * baseRot, Vector3.one) * Matrix4x4.Translate(-headCenter);
            bool blink = Talking && Mathf.Repeat(t, 0.22f) < 0.07f;
            Material lm = blink ? lensOff : lensMats[Mathf.Clamp((int)Kind, 0, lensMats.Length - 1)];
            foreach (Part p in parts)
            {
                int n = Mathf.Min(p.mesh.subMeshCount, p.mats.Length);
                for (int i = 0; i < n; i++)
                {
                    Material m = p.lens ? lm : p.mats[i];
                    if (m != null) Graphics.DrawMesh(p.mesh, stage * p.rel, m, GB.IconLayer, cam, i, null, false, false);
                }
            }
            // 머리가 화면 가운데·조금 위에서 (팔 마디는 아래로 빠져 보임)
            float dist = radius * 1.25f / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            Vector3 eye = Stage + new Vector3(0f, radius * 0.35f, -dist);
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(Stage + Vector3.down * radius * 0.15f - eye, Vector3.up));
            cam.nearClipPlane = Mathf.Max(0.01f, dist - radius * 4f);
            cam.farClipPlane = dist + radius * 8f;
        }
    }
}
