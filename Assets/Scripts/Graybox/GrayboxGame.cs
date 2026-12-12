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
            Upgrades.ResetAll();   // v057 슈트·OR-10N 강화는 한 판 동안만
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
            ToonShading.SetFill(shine);   // v045 툰 셰이더의 그늘 쪽 반사광

            StarField stars = BuildBackdrop(sun.transform.forward);
            Station station = Station.Build();
            station.gameObject.AddComponent<ToonSweep>();   // v045 정거장 모듈 툰 셰이딩 (새 재질도 0.5초마다)
            GameObject player = BuildPlayer();

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            // v052 듣는 자리(AudioListener)는 Sfx가 따로 둠 (전술 뷰에선 카메라 대신 플레이어 자리)
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.008f, 0.012f, 0.035f);
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 6000f;
            var orbit = camGo.AddComponent<OrbitCamera>();
            var tp = player.GetComponent<TetherPlayer>();
            tp.Init(orbit, station);
            orbit.Init(tp, station.transform);
            var pixel = camGo.AddComponent<PixelRender>();
            stars?.Init(cam, pixel);
            SkyDome.Inst?.Init(cam, pixel);

            var spawner = new GameObject("DebrisSpawner").AddComponent<DebrisSpawner>();
            spawner.station = station;

            var companion = player.GetComponent<Companion>();
            companion.Init(tp, orbit, station, spawner);
            Sfx.Create(orbit, tp, station, spawner);   // v052 소리·음악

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

            Transform t = p.transform;
            // v036 블렌더 로우폴리 우주복 (발밑 = 캡슐 아래끝). 모델 파일이 없으면 예전 그레이박스 상자
            if (PlayerModel.Build(t, new Vector3(0f, -0.9f, 0f)) == null)
            {
                Material suit = GB.Lit(new Color(0.90f, 0.90f, 0.88f));
                GB.Prim(PrimitiveType.Capsule, "Body", t, Vector3.zero, new Vector3(0.8f, 0.9f, 0.8f), suit, default, false);
                GB.Prim(PrimitiveType.Sphere, "Helmet", t, new Vector3(0f, 0.75f, 0f), Vector3.one * 0.6f, suit, default, false);
            }
            p.AddComponent<Companion>();   // 등의 척추 보조 AI (몸체 부품을 여기서 붙임 → 1인칭에서 몸과 같이 숨김)
            GB.SetLayer(p, GB.PlayerLayer);
            p.AddComponent<TetherPlayer>();
            p.AddComponent<PlayerAnim>();   // v041 3인칭 움직임 (TetherPlayer 다음에: 스스로 등록)
            return p;
        }

        // 배경 (Backdrop 레이어: 배경 카메라가 정거장보다 고운 해상도로 따로 그림, PixelRender 참고)
        //  - 해왕성: 정거장 바로 아래 (저궤도). 적도가 정거장 밑에 오게 자전축을 옆으로 눕힘 → 띠·폭풍이 천천히 흘러감
        //  - 메탄 구름층: 조금 큰 구에 더하기 섞기, 행성보다 조금 빨리 돎
        private static StarField BuildBackdrop(Vector3 sunFwd)
        {
            Transform root = new GameObject("Backdrop").transform;
            Vector3 np = new Vector3(0f, -2510f, 300f);
            Quaternion tilt = Quaternion.Euler(0f, 0f, 90f);   // 극이 옆(±X)으로

            Texture2D surf = GB.SeamlessX(Resources.Load<Texture2D>("Planet/Neptune"), 0.06f);   // 경도 이음매가 안 보이게
            Material nm = GB.Lit(surf != null ? Color.white : new Color(0.22f, 0.42f, 0.78f), 0.05f);
            if (surf != null) nm.SetTexture("_BaseMap", surf);
            GameObject neptune = GB.SphereHi("Neptune", root, np, 4000f, nm, tilt.eulerAngles);   // 촘촘한 구 (기본 구는 각져 보임)
            neptune.AddComponent<Spin>().degPerSec = 0.2f;

            Texture2D atm = GB.SeamlessX(Resources.Load<Texture2D>("Planet/Neptune_Atm"), 0.08f);
            if (atm != null)
            {
                GameObject clouds = GB.SphereHi("NeptuneClouds", root, np, 4024f, GB.Additive(atm, new Color(0.78f, 0.86f, 0.92f)), tilt.eulerAngles);
                clouds.AddComponent<Spin>().degPerSec = 0.32f;
            }

            // 트리톤: 햇빛이 가는 쪽 하늘(지평선 위)에 둬서 밝은 면이 보이게. 실제보다 크게 (게임에서 알아보게)
            Vector3 td = new Vector3(sunFwd.x, 0.3f, sunFwd.z).normalized;
            // 표면은 데브리 텍스처 (반구에 한 장). 구의 +z(첫 장 가운데)가 정거장 쪽을 보게 → 이음매(±x)는 보이는 면 가장자리
            GameObject triton = GB.SphereHi("Triton", root, td * 3500f, 220f, DebrisArt.Triton(), Quaternion.LookRotation(-td, Vector3.up).eulerAngles, 64);
            SpaceLight.Apply(triton.GetComponent<MeshRenderer>());   // v076 밤 쪽은 어둡게 (정거장용 주변광 안 씀)
            triton.AddComponent<TritonApproach>().Init(td);   // v027 시간이 갈수록 정거장 위로 다가옴 (20분에 코앞)

            // v077 사진 대신 만든 우주: 은하수 띠·해·밝은 별(SkyDome · F7 = 은하수 진하기) + 작은 점 별 1500개 (40%는 은하수 띠에)
            SkyDome.Build(root, -sunFwd);
            StarField stars = StarField.Build(root, 1500, 0.4f);
            GB.SetLayer(root.gameObject, GB.BackdropLayer);
            return stars;
        }
    }
}
