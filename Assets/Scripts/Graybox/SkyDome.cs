using UnityEngine;

namespace ProjectN
{
    // v075 배경 우주 사진 (사용자 4096×2048 등장방형 3장, Resources/Sky · JPG 95%로 줄여 넣음 · 게임에선 BC7 압축 ≈ 장당 11MB 메모리)
    //  - 카메라를 따라다니는 안쪽 구 (배경 레이어 · 반지름 5500 = 주 카메라 far 6000 안 · 해왕성 먼 쪽 ≈ 4500보다 바깥)
    //  - 사진의 해(태양 30AU 사진: 가로 1/4 · 지평선)가 실제 햇빛 방향에 오게 돌림 → 다른 두 장도 같은 방향
    //  - F7 = 다음 사진 (고른 것은 기억) · 사진이 있으면 예전 점 별(StarField)은 안 만듦
    [DefaultExecutionOrder(200)]   // 카메라(OrbitCamera·컷씬)가 자리 잡은 뒤 따라감
    public class SkyDome : MonoBehaviour
    {
        public static readonly string[] Images = { "neptune_skybox_sun_30au_4k", "neptune_skybox_milkyway_4k", "neptune_skybox_deep_void_4k" };
        public static readonly string[] Names = { "태양 (30AU)", "은하수", "깊은 우주" };
        public const float Radius = 5500f, Bright = 1f;
        private const string PrefKey = "SkyIndex";
        private Material mat;
        private int index;

        // 사진이 하나도 없으면 null (예전 점 별을 씀)
        public static SkyDome Build(Transform parent, Vector3 sunDir)
        {
            int idx = Mathf.Clamp(PlayerPrefs.GetInt(PrefKey, 0), 0, Images.Length - 1);
            Texture2D tex = Load(idx);
            for (int i = 0; tex == null && i < Images.Length; i++) { idx = i; tex = Load(i); }
            if (tex == null) return null;
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) return null;
            var go = new GameObject("SkyDome");
            go.transform.SetParent(parent, false);
            go.transform.rotation = Quaternion.LookRotation(sunDir.normalized, Vector3.up);   // 사진의 해(구의 +Z) → 햇빛 방향
            go.transform.localScale = Vector3.one * Radius * 2f;
            go.AddComponent<MeshFilter>().sharedMesh = GB.UvSphere(96);
            var mr = go.AddComponent<MeshRenderer>();
            var m = new Material(sh) { name = "SkyDome" };
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", new Color(Bright, Bright, Bright, 1f));
            m.SetFloat("_Cull", 1f);   // 앞면을 버리고 안쪽(뒷면)을 그림
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.layer = GB.BackdropLayer;
            var d = go.AddComponent<SkyDome>();
            d.mat = m;
            d.index = idx;
            return d;
        }

        private static Texture2D Load(int i) => Resources.Load<Texture2D>("Sky/" + Images[i]);

        void LateUpdate()
        {
            Camera c = Camera.main;
            if (c != null) transform.position = c.transform.position;   // 늘 카메라 한가운데 (시차 없음)
            if (GB.Pressed(UnityEngine.InputSystem.Key.F7)) Next();
        }

        private void Next()
        {
            for (int k = 1; k <= Images.Length; k++)
            {
                int i = (index + k) % Images.Length;
                Texture2D t = Load(i);
                if (t == null) continue;
                index = i;
                mat.SetTexture("_BaseMap", t);
                PlayerPrefs.SetInt(PrefKey, i);
                Alerts.Push("배경: " + Names[i], new Color(0.7f, 0.85f, 1f));
                return;
            }
        }
    }
}
