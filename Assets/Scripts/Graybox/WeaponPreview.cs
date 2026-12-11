using UnityEngine;

namespace ProjectN
{
    // v069 무기고 상점 무기 미리보기: 1인칭 무기 모델(ViewModels)을 멀리 떨어진 자리(아이콘 레이어)에 띄워 천천히 돌리며 작은 렌더 텍스처로 찍음
    //  상점이 열려 있고 무기를 고른 동안만 카메라가 켜짐 · 닫으면 모델을 지우고 카메라를 끔
    public class WeaponPreview : MonoBehaviour
    {
        private static WeaponPreview inst;
        private static readonly Vector3 Stage = new Vector3(-4000f, -3000f, 4000f);
        private Camera cam;
        private RenderTexture rt;
        private Transform pivot;
        private GameObject model;
        private string code;
        private float lastAsk;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { inst = null; }

        // 무기 코드의 미리보기 그림 (모델이 없으면 null)
        public static Texture Show(string weaponCode)
        {
            if (string.IsNullOrEmpty(weaponCode) || !ViewModels.Has(weaponCode)) { Hide(); return null; }
            if (inst == null) inst = new GameObject("WeaponPreview").AddComponent<WeaponPreview>();
            inst.lastAsk = Time.unscaledTime;
            if (inst.code != weaponCode) inst.Load(weaponCode);
            inst.cam.enabled = inst.model != null;
            return inst.model != null ? inst.rt : null;
        }

        public static void Hide()
        {
            if (inst == null) return;
            if (inst.model != null) Destroy(inst.model);
            inst.model = null;
            inst.code = null;
            inst.cam.enabled = false;
        }

        void Awake()
        {
            transform.position = Stage;
            pivot = new GameObject("Pivot").transform;
            pivot.SetParent(transform, false);
            rt = new RenderTexture(384, 240, 16, RenderTextureFormat.ARGB32) { name = "WeaponPreview", antiAliasing = 2 };
            cam = new GameObject("WeaponPreviewCam").AddComponent<Camera>();
            cam.transform.SetParent(transform, false);
            cam.cullingMask = 1 << GB.IconLayer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.fieldOfView = 22f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 50f;
            cam.targetTexture = rt;
            cam.depth = -59f;
            cam.enabled = false;
        }

        private void Load(string weaponCode)
        {
            if (model != null) Destroy(model);
            model = null;
            code = weaponCode;
            pivot.localRotation = Quaternion.identity;
            var holder = new GameObject("Model");
            holder.transform.SetParent(pivot, false);
            VmInfo vi = ViewModels.Build(weaponCode, holder.transform);
            if (vi == null || vi.Root == null) { Destroy(holder); return; }
            model = holder;
            GB.SetLayer(holder, GB.IconLayer);
            foreach (Collider c in holder.GetComponentsInChildren<Collider>()) c.enabled = false;
            // 모델 가운데를 돌림 중심에 · 크기에 맞춰 카메라 거리
            Bounds b = default;
            bool any = false;
            foreach (Renderer r in holder.GetComponentsInChildren<Renderer>())
            {
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            if (!any) return;
            holder.transform.position -= b.center - pivot.position;
            float size = Mathf.Max(0.2f, b.extents.magnitude);
            float dist = size / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.75f;
            cam.transform.position = pivot.position + new Vector3(0.35f, 0.25f, -1f).normalized * dist;
            cam.transform.LookAt(pivot.position);
        }

        void LateUpdate()
        {
            if (model == null) return;
            if (Time.unscaledTime - lastAsk > 0.5f) { Hide(); return; }   // 창이 그리지 않으면 정리
            pivot.localRotation = Quaternion.Euler(-8f, Time.unscaledTime * 35f, 0f);
        }

        void OnDestroy() { if (rt != null) rt.Release(); }
    }
}
