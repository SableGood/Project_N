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
            OrionDuty.Reset();   // v163
            Upgrades.ResetAll();   // v057 OR-10N·무기고 강화는 한 판 동안만 (v088 슈트는 모함에서 고른 그대로)
            Physics.gravity = Vector3.zero;

            RenderSettings.skybox = null;
            // 주변광: 아래(해왕성)에서 푸른 반사광이 조금 더 올라옴
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.08f, 0.10f, 0.18f);
            RenderSettings.ambientEquatorColor = new Color(0.10f, 0.13f, 0.22f);
            RenderSettings.ambientGroundColor = Stages.Now.Look.Ground;   // v139 행성마다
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
            shine.color = Stages.Now.Look.Shine;
            shine.shadows = LightShadows.None;
            Vector3 sunFwd = sun.transform.forward;
            Vector3 away = new Vector3(-sunFwd.x, 0f, -sunFwd.z).normalized;
            shine.transform.rotation = Quaternion.LookRotation((Vector3.up + away * 0.6f).normalized);
            ToonShading.SetFill(shine);   // v045 툰 셰이더의 그늘 쪽 반사광

            StarField stars = BuildBackdrop(sun.transform.forward);
            Station station = Station.Build();
            station.gameObject.AddComponent<ToonSweep>();   // v045 정거장 모듈 툰 셰이딩 (새 재질도 0.5초마다)
            station.gameObject.AddComponent<StationBeacons>();   // v092 충돌방지등 (깜빡이는 빨강·초록·흰 점)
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
            Support.Create(station, spawner);   // v147 모함 지원 (H)

            var companion = player.GetComponent<Companion>();
            companion.Init(tp, orbit, station, spawner);
            AvatarSeats.St = station;   // v168
            Sfx.Create(orbit, tp, station, spawner);   // v052 소리·음악

            gameObject.AddComponent<GrayboxHUD>().Init(cam, pixel, orbit, tp, station, spawner, companion);
            if (GameFlow.TestCraft != null) TestFlight.Begin(station, spawner);   // v102 우주선 탭 테스트 비행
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
            if (PlayerModel.Build(t, new Vector3(0f, -0.9f, 0f)) != null)
            {
                SuitDef sd = Upgrades.CurrentSuit;   // v088 모함 우주복 관리에서 고른 슈트
                if (sd != null) PlayerModel.ApplySuit(sd.Model);
                PlayerModel.ApplyGear(PlayerModel.Last, SuitParts.Gear);   // v188 부품
                PlayerModel.ApplyPaint(PlayerModel.Last, Paints.Worn);     // v195 도장
            }
            else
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
        //  - 해왕성: 정거장 바로 아래 (저궤도) · v086 2배 크기 · 표면 잔무늬 · 구름 · 대기 띠 · 고리 (NeptuneBody, Neptune.cs)
        // v139 위성: 트리톤 재질을 베껴 그림만 바꿈 (이오 · 엔셀라두스 · 미란다)
        private static Material MoonMat(PlanetLook look)
        {
            Material m = DebrisArt.Triton();
            Texture2D t = look.Moon != null ? Resources.Load<Texture2D>(look.Moon) : null;
            if (t == null) return m;
            m = new Material(m) { name = "Moon" };
            m.SetTexture("_BaseMap", t);
            m.SetColor("_BaseColor", new Color(0.62f, 0.62f, 0.62f));
            if (m.HasProperty("_BumpMap")) { m.SetTexture("_BumpMap", null); m.DisableKeyword("_NORMALMAP"); }
            return m;
        }

        private static StarField BuildBackdrop(Vector3 sunFwd)
        {
            Transform root = new GameObject("Backdrop").transform;
            NeptuneBody.Build(root);

            // 트리톤: 햇빛이 가는 쪽 하늘(지평선 위)에 둬서 밝은 면이 보이게. 실제보다 크게 (게임에서 알아보게)
            Vector3 td = new Vector3(sunFwd.x, 0.3f, sunFwd.z).normalized;
            // 표면은 데브리 텍스처 (반구에 한 장). 구의 +z(첫 장 가운데)가 정거장 쪽을 보게 → 이음매(±x)는 보이는 면 가장자리
            PlanetLook look = Stages.Now.Look;
            GameObject triton = GB.SphereHi("Triton", root, td * 3500f, 220f * look.MoonSize, MoonMat(look), Quaternion.LookRotation(-td, Vector3.up).eulerAngles, 64);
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
