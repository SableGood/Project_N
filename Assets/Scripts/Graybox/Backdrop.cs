using UnityEngine;

namespace ProjectN
{
    // 배경 별: 화면 픽셀 기준으로 크기를 맞춤 (어느 해상도에서도 1~2픽셀 → 데브리와 헷갈리지 않게)
    //  - 색: 흰파랑 · 옅은 노랑 · 옅은 주황 + 절반 가까이는 거의 비치는 듯한 흐린 별
    //  - v077 bandFrac만큼은 은하수 띠 안에 몰림 (SkyDome.StarDir) · 눈에 띄는 밝은 별·해는 SkyDome이 따로
    //  - 배경 해상도(PixelRender.BackdropPixelHeight)나 화각이 바뀌면 다시 계산
    public class StarField : MonoBehaviour
    {
        private const float Dist = 4500f;
        private Vector3[] dirs;
        private float[] px;
        private Vector3[] verts;
        private Mesh mesh;
        private Camera cam;
        private PixelRender pixel;
        private float lastAngle = -1f;

        public static StarField Build(Transform parent, int count, float bandFrac = 0f)
        {
            var go = new GameObject("Stars");
            go.transform.SetParent(parent, false);
            var sf = go.AddComponent<StarField>();
            sf.Create(count, bandFrac);
            return sf;
        }

        public void Init(Camera c, PixelRender p) { cam = c; pixel = p; }

        private void Create(int n, float bandFrac)
        {
            dirs = new Vector3[n];
            px = new float[n];
            verts = new Vector3[n * 4];
            var cols = new Color[n * 4];
            var tri = new int[n * 6];
            for (int i = 0; i < n; i++)
            {
                dirs[i] = bandFrac > 0f ? SkyDome.StarDir(Random.value < bandFrac) : Random.onUnitSphere;   // 온 하늘 (해왕성 뒤는 행성이 가림)
                float r = Random.value;
                Color c;
                if (r < 0.58f) c = new Color(0.30f, 0.32f, 0.38f) * Random.Range(0.6f, 1.2f);            // 흐린 별 (거의 비침) · v077 별이 많아져 비율 45 → 58%
                else if (r < 0.70f) c = new Color(0.82f, 0.88f, 1f) * Random.Range(0.55f, 0.95f);       // 흰파랑
                else if (r < 0.88f) c = new Color(1f, 0.94f, 0.72f) * Random.Range(0.55f, 0.95f);       // 옅은 노랑
                else c = new Color(1f, 0.78f, 0.58f) * Random.Range(0.5f, 0.9f);                       // 옅은 주황
                c.a = 1f;
                px[i] = r >= 0.58f && Random.value < 0.15f ? 1.8f : 1.5f;   // 밝은 별 일부만 아주 조금 크게
                for (int k = 0; k < 4; k++) cols[i * 4 + k] = c;
                tri[i * 6 + 0] = i * 4; tri[i * 6 + 1] = i * 4 + 1; tri[i * 6 + 2] = i * 4 + 2;
                tri[i * 6 + 3] = i * 4; tri[i * 6 + 4] = i * 4 + 2; tri[i * 6 + 5] = i * 4 + 3;
            }
            mesh = new Mesh { name = "Stars" };
            Rebuild(0.003f);
            mesh.colors = cols;
            mesh.triangles = tri;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * Dist * 2.2f);
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = gameObject.AddComponent<MeshRenderer>();
            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");   // 꼭짓점 색을 곱해 주는 셰이더
            Material m = s != null ? new Material(s) : new Material(GB.Unlit(Color.white));
            m.SetFloat("_Cull", 0f);   // 양면
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        void LateUpdate()
        {
            if (cam == null) return;
            transform.position = PixelRender.BackOffset;   // v138
            float h = pixel != null ? pixel.BackdropPixelHeight : Screen.height;
            float ang = cam.fieldOfView * Mathf.Deg2Rad / Mathf.Max(1f, h);   // 화면 1픽셀이 보는 각도
            if (lastAngle > 0f && Mathf.Abs(ang - lastAngle) < lastAngle * 0.02f) return;
            lastAngle = ang;
            Rebuild(ang);
        }

        private void Rebuild(float pixelAngle)
        {
            for (int i = 0; i < dirs.Length; i++)
            {
                Vector3 dir = dirs[i];
                Vector3 c = dir * Dist;
                Vector3 right = Vector3.Cross(dir, Mathf.Abs(dir.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                Vector3 up = Vector3.Cross(right, dir);
                float s = px[i] * pixelAngle * Dist * 0.5f;
                verts[i * 4 + 0] = c + (-right - up) * s;
                verts[i * 4 + 1] = c + (right - up) * s;
                verts[i * 4 + 2] = c + (right + up) * s;
                verts[i * 4 + 3] = c + (-right + up) * s;
            }
            mesh.vertices = verts;
        }
    }

    // 천천히 도는 행성·구름층 (로컬 위 축 기준)
    // v027 트리톤 접근: 버틴 시간(DebrisSpawner.Elapsed)만큼 정거장 쪽으로 다가오며 머리 위로 올라옴. 20분에 코앞(중심 480m, 지름 220m → 시야 ~26°)
    //  보이는 크기가 시간에 고르게 커지도록 거리의 역수를 직선으로 보간. 방향은 처음 자리(햇빛 가는 쪽 하늘) → 거의 머리 위 (밝은 면이 조금 보이게 햇빛 쪽으로 기움)
    public class TritonApproach : MonoBehaviour
    {
        public const float FullTime = 1200f, FarDist = 3500f, NearDist = 480f;
        private Vector3 dir0, dir1;
        private DebrisSpawner spawner;
        public static Vector3 WorldDir { get; private set; } = Vector3.up;   // v066 정거장에서 본 트리톤 쪽 (무한 모드 출현 방향)
        public static TritonApproach Inst { get; private set; }
        public static bool Hold;   // v070 로슈 한계 시네마틱이 직접 옮기는 동안
        // v076 자세의 위쪽 (구의 극 방향). 로슈 컷씬이 극을 보이는 자리 밖으로 돌려 놓고 그대로 씀 (깎인 면·판이 함께 돌지 않게)
        public Vector3 Up = Vector3.up;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Inst = null; Hold = false; }

        void Awake() { Inst = this; }

        // 접근 정도 t(0~1)의 자리 (배경 루트 기준 = 세상, 루트가 원점)
        public Vector3 PosAt(float t)
        {
            float d = 1f / Mathf.Lerp(1f / FarDist, 1f / NearDist, t);
            Vector3 dir = Vector3.Slerp(dir0, dir1, Mathf.SmoothStep(0f, 1f, t)).normalized;
            return transform.parent != null ? transform.parent.TransformPoint(dir * d) : dir * d;
        }

        public void Init(Vector3 startDir)
        {
            dir0 = startDir.normalized;
            Vector3 flat = new Vector3(dir0.x, 0f, dir0.z);
            dir1 = (flat.normalized * 0.45f + Vector3.up).normalized;
        }

        void Update()
        {
            if (Hold) return;
            if (spawner == null) { spawner = FindFirstObjectByType<DebrisSpawner>(); if (spawner == null) return; }
            float t = spawner.TritonT;   // v066 스테이지 = 버틴 시간 · 무한 모드 = 로슈 한계 연출로 코앞까지
            float d = 1f / Mathf.Lerp(1f / FarDist, 1f / NearDist, t);
            Vector3 dir = Vector3.Slerp(dir0, dir1, Mathf.SmoothStep(0f, 1f, t)).normalized;
            transform.localPosition = dir * d;
            transform.localRotation = Quaternion.LookRotation(-dir, Up);
            Vector3 wd = transform.parent != null ? transform.parent.TransformDirection(dir) : dir;
            wd.y = Mathf.Abs(wd.y);
            WorldDir = wd.sqrMagnitude > 1e-6f ? wd.normalized : Vector3.up;
        }
    }

    public class Spin : MonoBehaviour
    {
        public float degPerSec = 0.2f;

        void Update() { transform.Rotate(Vector3.up, degPerSec * Time.deltaTime, Space.Self); }
    }
}
