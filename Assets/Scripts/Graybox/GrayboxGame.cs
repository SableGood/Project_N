using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectN
{
    // 그레이박스 씬 조립 (씬에는 이 컴포넌트 하나만 있으면 됨 → 나머지는 실행할 때 코드로 만듦)
    //  해왕성 저궤도의 채굴 정거장 · 무중력 · 사방에서 날아오는 데브리
    public class GrayboxGame : MonoBehaviour
    {
        void Awake()
        {
            Physics.gravity = Vector3.zero;

            RenderSettings.skybox = null;
            // 주변광: 아래(해왕성)에서 푸른 반사광이 조금 더 올라옴
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.08f, 0.10f, 0.18f);
            RenderSettings.ambientEquatorColor = new Color(0.10f, 0.13f, 0.22f);
            RenderSettings.ambientGroundColor = new Color(0.13f, 0.22f, 0.40f);
            RenderSettings.fog = false;

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.3f;
            sun.color = new Color(1f, 0.97f, 0.92f);
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(28f, -55f, 0f);
            RenderSettings.sun = sun;

            // 해왕성 반사광: 아래에서 위로, 햇빛 반대쪽으로 살짝 기울여 그늘진 면을 약하게 비춤 (그림자 없음)
            var shine = new GameObject("Planetshine").AddComponent<Light>();
            shine.type = LightType.Directional;
            shine.intensity = 0.35f;
            shine.color = new Color(0.45f, 0.62f, 1f);
            shine.shadows = LightShadows.None;
            Vector3 sunFwd = sun.transform.forward;
            Vector3 away = new Vector3(-sunFwd.x, 0f, -sunFwd.z).normalized;
            shine.transform.rotation = Quaternion.LookRotation((Vector3.up + away * 0.6f).normalized);

            BuildBackdrop();
            Station station = Station.Build();
            GameObject player = BuildPlayer();

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.008f, 0.012f, 0.035f);
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 6000f;
            var orbit = camGo.AddComponent<OrbitCamera>();
            var tp = player.GetComponent<TetherPlayer>();
            tp.Init(orbit, station);
            orbit.Init(tp, station.transform);
            var pixel = camGo.AddComponent<PixelRender>();

            var spawner = new GameObject("DebrisSpawner").AddComponent<DebrisSpawner>();
            spawner.station = station;

            var companion = player.GetComponent<Companion>();
            companion.Init(tp, orbit, station, spawner);

            gameObject.AddComponent<GrayboxHUD>().Init(cam, pixel, orbit, tp, station, spawner, companion);
        }

        private static GameObject BuildPlayer()
        {
            var p = new GameObject("Player");
            p.transform.position = new Vector3(1f, 0.3f, -1f);   // 에어록 쪽 방향 → 궤도 반지름 위로 옮겨짐
            var col = p.AddComponent<CapsuleCollider>();
            col.height = 1.8f;
            col.radius = 0.4f;
            var rb = p.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.isKinematic = true;   // v003 구면 궤도 위를 코드로 움직임 (데브리는 밀려남)
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            Material suit = GB.Lit(new Color(0.90f, 0.90f, 0.88f));
            Material visor = GB.Lit(new Color(0.15f, 0.35f, 0.55f), 0.9f);
            Material pack = GB.Lit(new Color(0.95f, 0.55f, 0.15f));
            Material dark = GB.Lit(new Color(0.25f, 0.27f, 0.30f));
            Transform t = p.transform;
            GB.Prim(PrimitiveType.Capsule, "Body", t, Vector3.zero, new Vector3(0.8f, 0.9f, 0.8f), suit, default, false);
            GB.Prim(PrimitiveType.Sphere, "Helmet", t, new Vector3(0f, 0.75f, 0f), Vector3.one * 0.6f, suit, default, false);
            GB.Prim(PrimitiveType.Cube, "Visor", t, new Vector3(0f, 0.78f, 0.2f), new Vector3(0.42f, 0.25f, 0.25f), visor, default, false);
            GB.Prim(PrimitiveType.Cube, "Pack", t, new Vector3(0f, 0.15f, -0.38f), new Vector3(0.6f, 0.8f, 0.3f), pack, default, false);
            GB.Prim(PrimitiveType.Cube, "Gun", t, new Vector3(0.38f, 0.1f, 0.35f), new Vector3(0.1f, 0.12f, 0.55f), dark, default, false);
            p.AddComponent<Companion>();   // 등의 척추 보조 AI (몸체 부품을 여기서 붙임 → 1인칭에서 몸과 같이 숨김)
            GB.SetLayer(p, GB.PlayerLayer);
            p.AddComponent<TetherPlayer>();
            return p;
        }

        private static void BuildBackdrop()
        {
            Transform root = new GameObject("Backdrop").transform;
            // 해왕성: 정거장 바로 아래 (저궤도). 채집관 끝이 구름 꼭대기 근처
            GameObject neptune = GB.Prim(PrimitiveType.Sphere, "Neptune", root, new Vector3(0f, -2510f, 300f), Vector3.one * 4000f, GB.Lit(new Color(0.22f, 0.42f, 0.78f), 0.05f), default, false);
            // 트리톤: 멀리 작게
            GameObject triton = GB.Prim(PrimitiveType.Sphere, "Triton", root, new Vector3(1600f, 500f, 2400f), Vector3.one * 90f, GB.Lit(new Color(0.80f, 0.70f, 0.70f)), default, false);
            neptune.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            triton.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            BuildStars(root);
        }

        private static void BuildStars(Transform root)
        {
            const int n = 500;
            var v = new Vector3[n * 4];
            var tri = new int[n * 6];
            for (int i = 0; i < n; i++)
            {
                Vector3 dir = Random.onUnitSphere;
                if (dir.y < -0.3f) dir.y = -dir.y;   // 해왕성 뒤쪽은 어차피 가려짐
                Vector3 c = dir * 4500f;
                Vector3 right = Vector3.Cross(dir, Mathf.Abs(dir.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                Vector3 up = Vector3.Cross(right, dir);
                float s = Random.Range(10f, 22f);
                v[i * 4 + 0] = c + (-right - up) * s;
                v[i * 4 + 1] = c + (right - up) * s;
                v[i * 4 + 2] = c + (right + up) * s;
                v[i * 4 + 3] = c + (-right + up) * s;
                tri[i * 6 + 0] = i * 4; tri[i * 6 + 1] = i * 4 + 1; tri[i * 6 + 2] = i * 4 + 2;
                tri[i * 6 + 3] = i * 4; tri[i * 6 + 4] = i * 4 + 2; tri[i * 6 + 5] = i * 4 + 3;
            }
            var mesh = new Mesh { name = "Stars", vertices = v, triangles = tri };
            mesh.RecalculateBounds();
            var go = new GameObject("Stars");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            Material m = new Material(GB.Unlit(new Color(0.85f, 0.9f, 1f)));
            m.SetFloat("_Cull", 0f);   // 양면
            mr.sharedMaterial = m;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }
    }
}
