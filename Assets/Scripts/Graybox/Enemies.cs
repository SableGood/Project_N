using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // 적대 세력 (v015 그레이박스 · 기획 조정서 EN01~EN05, PR01~PR03)
    //  - 모두 Debris를 이어받음 → 요격 포탑·HUD·레이더가 같은 목록(Debris.All)을 씀. 방어 모듈은 적 본체를 안 건드림
    //  - 포탑은 본체만 맞힘(약점 ×1.0). 약점·부위 콜라이더(Weakpoint)는 1인칭 사격에만 반응
    //  - 체력·피해는 생성 때 경과 시간 배율(MHP·MDMG)을 곱함. 처치하면 He-3 보상
    //  - 움직임은 키네마틱(직접 이동): 감속장·제압 감속, 넉백(부착·절단 중이면 떨어짐)을 따름
    public class EnemyDef
    {
        public int Id;
        public string Code, Name, WeakName;
        public float Hp, Speed, Reward, UnlockAt, WeakMul = 1f, FrontReduce, FrontAngle = 120f, Size = 1f, PartHp;
        public bool Elite;
        public bool Light;   // v042 경장갑 (K-44 ×1.2)
        public Color Color;
    }

    public static class EnemyDefs
    {
        // v042 체력 보정 (v040 개편안 2장): EN01 45→50 · EN02 140→160 · EN03 320→360 · EN04 480→640, 6.5→7.5 m/s, 정면 -20→-30% · EN05 1100→1350, 부위 240→280, 보상 60→80
        public static readonly EnemyDef Drone = new EnemyDef { Id = 1, Code = "EN01", Name = "교란 드론", WeakName = "렌즈", Hp = 50f, Speed = 11f, Reward = 4f, UnlockAt = 60f, WeakMul = 1.5f, Size = 0.9f, Light = true, Color = new Color(0.95f, 0.8f, 0.3f) };
        public static readonly EnemyDef Boarder = new EnemyDef { Id = 2, Code = "EN02", Name = "외벽 침투병", WeakName = "추진팩", Hp = 160f, Speed = 8f, Reward = 10f, UnlockAt = 100f, WeakMul = 2.2f, Size = 1.3f, Color = new Color(0.95f, 0.45f, 0.3f) };
        public static readonly EnemyDef Cryo = new EnemyDef { Id = 3, Code = "EN03", Name = "냉각 제압정", WeakName = "질소 탱크", Hp = 360f, Speed = 6f, Reward = 18f, UnlockAt = 140f, WeakMul = 2.2f, FrontReduce = 0.6f, Size = 5.2f, Color = new Color(0.55f, 0.85f, 1f) };   // v046 크기 두 배 (모델 ~12m)
        public static readonly EnemyDef Carrier = new EnemyDef { Id = 4, Code = "EN04", Name = "강습 수송선", WeakName = "엔진", Hp = 640f, Speed = 7.5f, Reward = 25f, UnlockAt = 180f, WeakMul = 2f, FrontReduce = 0.3f, Size = 6.4f, Color = new Color(0.78f, 0.78f, 0.82f) };   // v046 크기 두 배 (모델 ~11.8m)
        public static readonly EnemyDef Gunship = new EnemyDef { Id = 5, Code = "EN05", Name = "궤도 포격함", WeakName = "부위", Hp = 1350f, Speed = 3.5f, Reward = 80f, UnlockAt = 240f, PartHp = 280f, Elite = true, Size = 20f, Color = new Color(1f, 0.38f, 0.35f) };   // v046 크기 두 배 (모델 ~32m)
        // v042 EN06 배틀크루저 (중간 보스) · EN06-A 함재 요격기 (v043 배틀크루저 캐터펄트에서만 나옴, 보상 없음)
        public static readonly EnemyDef Battlecruiser = new EnemyDef { Id = 6, Code = "EN06", Name = "배틀크루저", WeakName = "반응로", Hp = 2800f, Speed = 1.6f, Reward = 200f, UnlockAt = 390f, WeakMul = 2.5f, Elite = true, Size = 48f, Color = new Color(0.95f, 0.62f, 0.64f) };   // v043 크기 두 배
        public static readonly EnemyDef Fighter = new EnemyDef { Id = 7, Code = "EN06A", Name = "함재 요격기", WeakName = "", Hp = 55f, Speed = 15f, Reward = 0f, UnlockAt = 9999f, Size = 2.2f, Light = true, Color = new Color(0.95f, 0.62f, 0.64f) };
        public static readonly EnemyDef[] All = { Drone, Boarder, Cryo, Carrier, Gunship, Battlecruiser };

        // 행동 수치
        public const float DroneDps = 10f, DronePower = 15f;                         // 부착 1기당 피해·동력 수요
        public const float CutDps = 22f, WallSpeed = 4f, EngageRange = 20f, BurstRange = 18f, BurstEvery = 2f;
        public const float BoltDamage = 8f, BoltSpeed = 55f;                         // PR01
        public const float PackBlastR = 4f, PackBlastDmg = 60f;                      // 침투병 약점 처치 폭발
        public const float CryoDps = 15f, CryoCut = 0.5f, CryoTime = 3f, CryoStand = 28f, CryoRing = 50f;
        public const float DropHeight = 9f;   // v046 수송선이 두 배라 6 → 9m (선체가 모듈에 묻히지 않게)
        public const float OrbitR = 85f, PatternA = 10f, PatternB = 18f, AimTime = 3.5f, RailDamage = 140f, PartBonus = 200f, ThrusterBrokenMul = 1.4f;
        public const float RocketHp = 20f, RocketSpeed = 28f, RocketDamage = 35f, RocketRadius = 3f;   // PR02
        // 포탑 상성: 대물 저격 줄기(TR032…) ×1.35 vs EN03~05, 유탄·박격포 줄기(TR022…·TR031…) ×1.3 vs EN01. 레일건 계열(Fire=Rail)은 정면 장갑 무시
        public const float SniperVsHeavy = 1.35f, SplashVsDrone = 1.3f;

        // v042 EN06 배틀크루저 (v040 개편안 2장 ②) · v043 부위 13곳 · 캐터펄트
        public const float BossFirst = 390f, BossEveryMin = 270f, BossEveryMax = 300f;            // 첫 출현 6분 30초, 그 뒤 4분 30초~5분마다
        public const float BossOrbitR = 85f, BossAlt = 32f, BossApproach = 8f, BossDebrisInterval = 1.8f;   // v046 정거장보다 32m 위, 수평 반경 85m를 갑판을 위로 선회 · 다가올 때 8 m/s · 있는 동안 소형 데브리 1.8초 간격
        public const float BossSpawnDist = 230f;                                                  // v046 수평 230m 밖에서 날아 들어옴 (전술 뷰 화면 끝에서 보이게)
        public const float BossArmor = 0.35f;                                                     // 무장 부위(포탑 8 · 포드 2)가 남은 비율 × 35% 만큼 본체 피해 감소
        public const float BossHullHp = 900f, BossEngineHp = 700f, BigTurretHp = 320f, SecTurretHp = 160f, CiwsHp = 110f, PodHp = 220f;
        public const float HullBonus = 400f, EngineBonus = 300f, TurretBonus = 220f, SecBonus = 90f, CiwsBonus = 60f, PodBonus = 150f;   // 부위 파괴 때 본체 피해
        public const float BossSpill = 0.3f;                                                      // 정거장 포탑 피해 중 가장 가까운 부위에 더 가는 몫
        public const float BossEngineOutMul = 0.5f;                                               // 엔진 파괴 → 선회 속도
        public const int WaveSize = 6, LaunchCap = 7, HullPlates = 10, DeathPlates = 18;          // 캐터펄트 편대 6기 (동시 7기까지) · 판재 잔해 장수
        public const float FirstWave = 6f, WaveGap = 2f, WaveEvery = 30f, CatapultTime = 1.4f;    // 첫 편대 (궤도 도착 후) · 2초 간격 · 다음 편대 · 통로를 달리는 시간
        public const float BossWreckAge = 30f;                                                    // 함체 중간 조각은 30초 안팎에 불붙어 사라짐
        public const float SweepEvery = 16f, SweepWarn = 4f, SweepTime = 1.2f, SweepDamage = 150f, SweepPlayerHit = 30f;
        public const float SecEvery = 9f, SecDamage = 8f;                                         // 부포: 9초마다 PR01 2발
        public const int SecShots = 2, CiwsBurst = 6;
        public const float CiwsRange = 85f, CiwsEvery = 4f, CiwsDamage = 4f;                      // CIWS: 85m 안 1인칭 플레이어에 4초마다 6연사
        public const float PodEvery = 11f;
        public const int PodRockets = 3;
        public const float ReactorWeak = 2.5f;
        // EN06-A: 순항 15 m/s → 35m 안에서 10 m/s, PR04 플라즈마 5연발 (각 9, 45 m/s)
        public const float FighterAttack = 10f, FighterEngage = 35f, PlasmaDamage = 9f, PlasmaSpeed = 45f;
        public const int PlasmaBurst = 5;

        // 경과 시간 배율 (T: 분, 1분까지는 1)
        public static float HpMul(float sec) => 1f + 0.10f * Mathf.Max(0f, sec / 60f - 1f);
        // v042 함선 부위(EN05·06)는 시간 배율을 70%만 (저격으로 끊을 수 있게)
        public static float PartMul(float hpMul) => 1f + (hpMul - 1f) * 0.7f;
        public static float DmgMul(float sec) => 1f + 0.06f * Mathf.Max(0f, sec / 60f - 1f);
    }

    // 약점(-1)·포격함 부위(0~2) 콜라이더. 1인칭 사격만 이걸 봄 (포탑은 레이를 안 씀 → 본체 ×1.0)
    public class Weakpoint : MonoBehaviour
    {
        public Enemy Owner;
        public int Part = -1;
        public float Mul = 1f;
    }

    public abstract class Enemy : Debris
    {
        public EnemyDef Def { get; private set; }
        public float DmgMul { get; private set; } = 1f;
        public override TargetKind Kind => TargetKind.Enemy;
        public override Vector3 Velocity => vel;
        public override bool Threat => hp > 0f;
        public override string Label => Def.Name;
        public override bool Elite => Def.Elite;
        public virtual string Status => "";

        public static string LastKillText { get; private set; } = "";
        public static float LastKillTime { get; private set; } = -99f;
        // 함선 부위 파괴 알림 (EN05·06 공통, v042 EnemyGunship에서 옮김)
        public static string LastPartText { get; protected set; } = "";
        public static float LastPartTime { get; protected set; } = -99f;

        private static readonly Dictionary<Color, Material> mats = new Dictionary<Color, Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetEnemyStatics() { LastKillText = ""; LastKillTime = -99f; LastPartText = ""; LastPartTime = -99f; mats.Clear(); skinMeshes.Clear(); skinMats.Clear(); nozzleMats.Clear(); }

        private static readonly Dictionary<string, Mesh> skinMeshes = new Dictionary<string, Mesh>();
        private static readonly Dictionary<string, Material> skinMats = new Dictionary<string, Material>();

        protected static readonly Color Dark = new Color(0.22f, 0.23f, 0.26f);
        protected static readonly Color Steel = new Color(0.45f, 0.47f, 0.52f);
        protected Vector3 vel, knock;
        protected float hpMul = 1f;
        protected bool weakKill;   // 약점으로 처치됨 (침투병 추진팩 폭발)

        public static T Spawn<T>(EnemyDef def, Station st, Vector3 pos, Quaternion rot, float hpMul, float dmgMul) where T : Enemy
        {
            var go = new GameObject(def.Code + " " + def.Name);
            go.transform.SetPositionAndRotation(pos, rot);
            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            T e = go.AddComponent<T>();
            e.rb = body;
            e.Def = def;
            e.station = st;
            e.hpMul = hpMul;
            e.DmgMul = dmgMul;
            e.hp = e.maxHp = def.Hp * hpMul;
            e.Size = def.Size;
            e.burstColor = def.Color;
            e.Build();
            GB.SetLayer(go, GB.DebrisLayer);
            return e;
        }

        protected abstract void Build();
        protected abstract Vector3 Think(float dt);   // 원하는 속도 (감속·넉백 전)
        protected Vector3 Pos => rb.position;

        protected static Material Mat(Color c)
        {
            if (mats.TryGetValue(c, out Material m) && m != null) return m;
            m = GB.Lit(c);
            mats[c] = m;
            return m;
        }

        protected GameObject Box(PrimitiveType t, string name, Vector3 pos, Vector3 scale, Color c, bool collider = true, Vector3 euler = default)
            => GB.Prim(t, name, transform, pos, scale, Mat(c), euler, collider);

        // v025 함선 모델: 상자만, 텍스처 없이 색만. 장식은 콜라이더 없이 (맞는 판정은 몸통·약점 묶음 콜라이더)
        protected static readonly Color ShipHull = new Color(0.66f, 0.74f, 0.79f), ShipMid = new Color(0.48f, 0.54f, 0.6f),
            ShipDark = new Color(0.25f, 0.27f, 0.31f), ShipStripe = new Color(0.92f, 0.48f, 0.42f),
            GlowCyan = new Color(0.4f, 1f, 1f), GlowOrange = new Color(1f, 0.6f, 0.2f);
        // 질감 상자에 곱하는 색 (텍스처 바탕이 0.9 정도로 밝아 조금 밝게 잡음)
        protected static readonly Color SkinHull = new Color(0.74f, 0.82f, 0.88f), SkinMid = new Color(0.56f, 0.62f, 0.69f),
            SkinDark = new Color(0.42f, 0.45f, 0.5f), SkinTank = new Color(0.72f, 0.98f, 0.98f),
            SkinStripe = new Color(1f, 0.53f, 0.46f);   // v034 붉은 띠도 질감 상자 (볼트판 텍스처에 붉은색을 곱함)

        protected GameObject Blk(string name, Vector3 pos, Vector3 size, Color c, Transform parent = null, bool collider = false)
            => GB.Prim(PrimitiveType.Cube, name, parent != null ? parent : transform, pos, size, Mat(c), default, collider);

        // v026 질감 상자: 정거장 텍스처(Hull)를 정거장과 같은 밀도(1px = 5cm)로 붙이고 색을 곱함 (흰 바탕 텍스처라 색이 그대로 입혀짐).
        //  면마다 텍스처의 일부를 잘라 씀 (반복 없음 → 텍스처 설정은 그대로). 면이 텍스처보다 크면 그만큼만 늘어남
        protected GameObject SBlk(string name, Vector3 pos, Vector3 size, Hull.Skin skin, Color tint, Transform parent = null, bool collider = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent != null ? parent : transform, false);
            go.transform.localPosition = pos;
            go.AddComponent<MeshFilter>().sharedMesh = SkinBox(size, skin, name);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = SkinMat(skin, tint);
            if (collider) go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        public static Material SkinMat(Hull.Skin skin, Color tint)   // v042 로봇팔도 씀
        {
            string key = skin + "_" + ColorUtility.ToHtmlStringRGB(tint);
            if (skinMats.TryGetValue(key, out Material m) && m != null) return m;
            m = GB.Lit(tint, 0.1f);
            Texture2D tex = Hull.Tex(skin);
            if (tex != null) m.SetTexture("_BaseMap", tex);
            skinMats[key] = m;
            return m;
        }

        // 상자 메시: 면마다 (법선, 가로 u, 세로 v). 옆면은 가로가 앞뒤(긴 띠 텍스처가 몸통을 따라), 위·아래도 가로가 앞뒤. 밖에서 볼 때 안 뒤집힘
        private static readonly Vector3[] FaceN = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        private static readonly Vector3[] FaceU = { Vector3.forward, Vector3.back, Vector3.forward, Vector3.forward, Vector3.left, Vector3.right };
        private static readonly Vector3[] FaceV = { Vector3.up, Vector3.up, Vector3.left, Vector3.right, Vector3.up, Vector3.up };

        public static Mesh SkinBox(Vector3 size, Hull.Skin skin, string name)   // v042 로봇팔도 씀
        {
            string key = $"{skin}_{size.x:0.00}_{size.y:0.00}_{size.z:0.00}_{name}";
            if (skinMeshes.TryGetValue(key, out Mesh mesh) && mesh != null) return mesh;
            Texture2D tex = Hull.Tex(skin);
            float tw = tex != null ? tex.width * Hull.Px : 6.4f, th = tex != null ? tex.height * Hull.Px : 1.6f;
            int pw = tex != null ? tex.width : 128, ph = tex != null ? tex.height : 32;
            var rng = new System.Random(key.GetHashCode());
            var v = new Vector3[24];
            var n = new Vector3[24];
            var uv = new Vector2[24];
            var t = new int[36];
            Vector3 h = size * 0.5f;
            for (int f = 0; f < 6; f++)
            {
                Vector3 fn = FaceN[f], fu = FaceU[f], fv = FaceV[f];
                float w = Mathf.Abs(Vector3.Dot(size, fu)), hh = Mathf.Abs(Vector3.Dot(size, fv)), d = Mathf.Abs(Vector3.Dot(h, fn));
                float uw = Mathf.Min(1f, w / tw), vh = Mathf.Min(1f, hh / th);
                float u0 = Mathf.Round((float)rng.NextDouble() * (1f - uw) * pw) / pw, v0 = Mathf.Round((float)rng.NextDouble() * (1f - vh) * ph) / ph;
                for (int k = 0; k < 4; k++)
                {
                    float s = k == 1 || k == 2 ? 1f : 0f, q = k >= 2 ? 1f : 0f;
                    v[f * 4 + k] = fn * d + fu * ((s - 0.5f) * w) + fv * ((q - 0.5f) * hh);
                    n[f * 4 + k] = fn;
                    uv[f * 4 + k] = new Vector2(u0 + s * uw, v0 + q * vh);
                }
                int b = f * 4;
                t[f * 6] = b; t[f * 6 + 1] = b + 2; t[f * 6 + 2] = b + 1;
                t[f * 6 + 3] = b; t[f * 6 + 4] = b + 3; t[f * 6 + 5] = b + 2;
            }
            mesh = new Mesh { name = "Skin_" + key, vertices = v, normals = n, uv = uv, triangles = t };
            mesh.RecalculateBounds();
            skinMeshes[key] = mesh;
            return mesh;
        }

        // 스스로 빛나는 면 (분사구·방출구): 조명 영향 없는 색
        // v034 분사구·방출구: 정거장 추진기 분사구 텍스처(육각 노즐) + 발광 맵(주황/파랑)을 면 하나에 통째로 (기본 상자 메시는 면마다 UV 0~1)
        private static readonly Dictionary<Hull.Skin, Material> nozzleMats = new Dictionary<Hull.Skin, Material>();
        protected GameObject NozzleGlow(string name, Vector3 pos, Vector3 size, Hull.Skin glow, Transform parent = null)
        {
            if (!nozzleMats.TryGetValue(glow, out Material m) || m == null)
            {
                m = GB.Lit(Color.white, 0.2f);
                Texture2D bt = Hull.Tex(Hull.Skin.HexNozzle);
                if (bt != null) m.SetTexture("_BaseMap", bt);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                Texture2D et = Hull.Tex(glow);
                if (et != null) m.SetTexture("_EmissionMap", et);
                m.SetColor("_EmissionColor", Color.white * 2f);
                nozzleMats[glow] = m;
            }
            return GB.Prim(PrimitiveType.Cube, name, parent != null ? parent : transform, pos, size, m, default, false);
        }

        protected GameObject Glow(string name, Vector3 pos, Vector3 size, Color c, Transform parent = null)
            => GB.Prim(PrimitiveType.Cube, name, parent != null ? parent : transform, pos, size, GB.Unlit(c), default, false);

        // 묶음 (약점·부위): 빈 오브젝트 + 상자 콜라이더. 장식은 이 아래에 (자리는 묶음 기준)
        protected GameObject Group(string name, Vector3 pos, Vector3 colSize)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            go.AddComponent<BoxCollider>().size = colSize;
            return go;
        }

        protected Weakpoint MakeWeak(GameObject go, int part = -1)
        {
            var w = go.AddComponent<Weakpoint>();
            w.Owner = this;
            w.Part = part;
            w.Mul = Def.WeakMul;
            return w;
        }

        // v037 사용자 블렌더 함선 모델 (Resources/Ships/{코드}.json, ShipModel). 없으면 null → 예전 상자 모델
        //  부품마다 자기 크기 상자 콜라이더 (아주 작은 장식·불빛은 빼고). 맞는 모양이 모델 그대로
        protected List<GameObject> ModelParts()
        {
            List<GameObject> ps = ShipModel.Build(Def.Code, transform);
            if (ps == null) return null;
            foreach (GameObject p in ps)
            {
                Bounds b = p.GetComponent<MeshFilter>().sharedMesh.bounds;
                if (b.size.magnitude < 0.35f || p.name.Contains("Glow")) continue;
                PartCollider(p, b);
            }
            return ps;
        }

        private static void PartCollider(GameObject p, Bounds b)
        {
            BoxCollider bc = p.GetComponent<BoxCollider>();
            if (bc == null) bc = p.AddComponent<BoxCollider>();
            bc.center = b.center;
            bc.size = Vector3.Max(b.size, Vector3.one * 0.12f);
        }

        // 부품 몇 개의 모양 범위 (적 기준 좌표. 부품은 회전 없음)
        protected static Bounds PartBounds(List<GameObject> ps, System.Predicate<GameObject> pick)
        {
            bool any = false;
            var bb = new Bounds();
            foreach (GameObject p in ps)
            {
                if (!pick(p)) continue;
                Bounds b = p.GetComponent<MeshFilter>().sharedMesh.bounds;
                b.center += p.transform.localPosition;
                if (!any) { bb = b; any = true; } else bb.Encapsulate(b);
            }
            return bb;
        }

        // 부품 묶음 (약점·부위): 고른 부품을 빈 오브젝트(가운데 자리) 아래로 옮김. weak면 부품마다 콜라이더 + 약점
        protected GameObject ModelGroup(string name, List<GameObject> ps, System.Predicate<GameObject> pick, bool weak, int part = -1)
        {
            var g = new GameObject(name);
            g.transform.SetParent(transform, false);
            g.transform.localPosition = PartBounds(ps, pick).center;
            foreach (GameObject p in ps)
            {
                if (!pick(p)) continue;
                p.transform.SetParent(g.transform, true);
                if (!weak) continue;
                PartCollider(p, p.GetComponent<MeshFilter>().sharedMesh.bounds);
                MakeWeak(p, part);
            }
            return g;
        }

        protected LineRenderer NewLine(string name, Color c, float w)
        {
            var lr = new GameObject(name).AddComponent<LineRenderer>();
            lr.transform.SetParent(transform, false);
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.startWidth = lr.endWidth = w;
            lr.sharedMaterial = GB.Unlit(c);
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;
            return lr;
        }

        protected void Face(Vector3 dir, float degPerSec)
        {
            if (dir.sqrMagnitude < 1e-4f) return;
            Vector3 up = Mathf.Abs(dir.normalized.y) > 0.97f ? transform.forward : Vector3.up;
            rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, Quaternion.LookRotation(dir, up), degPerSec * Time.fixedDeltaTime));
        }

        protected override void FixedUpdate()
        {
            if (station == null || hp <= 0f) return;
            if (station.Dead) { vel = Vector3.zero; return; }
            float dt = Time.fixedDeltaTime;
            Vector3 want = Think(dt);
            if (this == null || hp <= 0f) return;
            knock = Vector3.MoveTowards(knock, Vector3.zero, 8f * dt);
            vel = want * (1f - SlowNow) + knock;
            rb.MovePosition(rb.position + vel * dt);
            if ((rb.position - station.transform.position).sqrMagnitude > 260f * 260f) Destroy(gameObject);
        }

        protected override void OnCollisionEnter(Collision c) { }

        // 넉백: 세게 맞으면(산탄 포탑·트렌치건) 붙어 있던 외벽에서 떨어짐
        public override void Knock(Vector3 dv)
        {
            knock += dv;
            if (knock.magnitude >= 4f) Dislodge();
        }

        protected virtual void Dislodge() { }

        // ── 피해 ──
        protected virtual float BodyMul => 1f;
        public override bool Hit(float dmg) => TakeDamage(dmg * BodyMul);

        protected bool Front(Vector3 from) => Def.FrontReduce > 0f && Vector3.Angle(transform.forward, from - transform.position) < Def.FrontAngle * 0.5f;

        public override bool HitFrom(float dmg, Vector3 from, TechNode n)
        {
            float m = 1f;
            if (n != null && n.Code != null)
            {
                if (n.Code.StartsWith("TR032") && Def.Id >= 3) m *= EnemyDefs.SniperVsHeavy;
                if ((n.Code.StartsWith("TR022") || n.Code.StartsWith("TR031")) && Def.Id == 1) m *= EnemyDefs.SplashVsDrone;
            }
            if (Front(from) && (n == null || n.Fire != FireStyle.Rail)) m *= 1f - Def.FrontReduce;
            return Hit(dmg * m);
        }

        // 1인칭: 약점은 장갑 무시 × 약점 배율, 부위는 부위 내구도, 본체 정면은 장갑 (레일건은 60% 관통)
        public override bool HitFp(float dmg, Collider col, Vector3 from, WeaponDef w)
        {
            if (Def.Light) dmg *= w.LightMul;   // v042 경장갑: K-44 ×1.2
            Weakpoint wp = col != null ? col.GetComponent<Weakpoint>() : null;
            if (wp != null && wp.Owner == this)
            {
                if (wp.Part >= 0) return HitPart(wp.Part, dmg * w.PartMul);   // v042 레일건: 함선 부위 ×1.45
                weakKill = true;
                bool k = Hit(dmg * w.WeakMul(wp.Mul));
                weakKill = false;
                return k;
            }
            float m = Front(from) ? 1f - Def.FrontReduce * (1f - w.ArmorPierce) : 1f;
            return Hit(dmg * m);
        }

        protected virtual bool HitPart(int part, float dmg) => false;

        protected override void Die()
        {
            if (station != null && !station.Dead && Def.Reward > 0f) station.AddHe3(Def.Reward);
            LastKillText = Def.Reward > 0f ? $"{Def.Name} 격추 +{Def.Reward:0} He-3" : $"{Def.Name} 격추";
            LastKillTime = Time.time;
            OnDie();
            GrayboxFx.Burst(transform.position, Size * 0.8f, Def.Color);
            PixelFx.Play(PixelFx.Explosion, transform.position, Vector3.zero, Mathf.Max(0.04f, Size * 0.02f) * WeaponFx.Scale, null, 1f, 1f, Color.white);
            Shatter();
            Destroy(gameObject);
        }

        protected virtual void OnDie() { }
        // v025: 상자 조각으로 흩어짐 · v043 큰 조각은 판재 잔해
        protected virtual void Shatter() => ShardFx.Shatter(transform, Velocity, Size);

        // ── 정거장 표적 ──
        // order 순서로 가장 가까운 멀쩡한(잃지 않은) 모듈. 없으면 코어
        protected StationSection Pick(ModuleType a, ModuleType b = ModuleType.Core, ModuleType c = ModuleType.Core)
        {
            ModuleType[] order = { a, b, c };
            Vector3 p = Pos;
            foreach (ModuleType t in order)
            {
                StationSection best = null;
                float bd = float.MaxValue;
                foreach (StationSection s in station.Sections)
                {
                    if (s == null || s.Type != t || s.State == SectionState.Lost) continue;
                    float d = (s.Center - p).sqrMagnitude;
                    if (d < bd) { bd = d; best = s; }
                }
                if (best != null) return best;
            }
            return station.Core;
        }

        // 모듈 겉면 한 점 (dir 쪽 바깥에서 안으로 쏴서 그 모듈에 맞은 곳). 못 찾으면 가운데에서 dir 쪽 2m
        protected static bool Surface(StationSection s, Vector3 dir, out Vector3 p, out Vector3 n)
        {
            Vector3 c = s.Center;
            for (int i = 0; i < 6; i++)
            {
                Vector3 d = (i == 0 ? dir : dir + Random.insideUnitSphere * 0.6f).normalized;
                if (Physics.Raycast(c + d * 20f, -d, out RaycastHit h, 20f, GB.StationMask, QueryTriggerInteraction.Ignore)
                    && h.collider.GetComponentInParent<StationSection>() == s)
                {
                    p = h.point;
                    n = h.normal;
                    return true;
                }
            }
            p = c + dir.normalized * 2f;
            n = dir.normalized;
            return false;
        }

        protected static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward;
        }
    }

    // EN01 교란 드론: 지그재그 접근 → 모듈 외벽에 부착. 1기당 10/s + 정거장 동력 수요 +15. 렌즈 약점 ×1.5
    public class EnemyDrone : Enemy
    {
        public bool Latched => state == 1;
        public StationSection Target => target;
        public override string Status => Latched ? "부착" : "접근";

        private int state;   // 0 접근 1 부착
        private StationSection target;
        private Vector3 spot, normal;
        private float phase, nextTick;

        protected override void Build()
        {
            Box(PrimitiveType.Cube, "Body", Vector3.zero, new Vector3(0.9f, 0.32f, 0.9f), Steel);
            for (int i = 0; i < 4; i++)
            {
                Vector3 o = new Vector3(i % 2 == 0 ? -0.62f : 0.62f, 0.08f, i < 2 ? -0.62f : 0.62f);
                Box(PrimitiveType.Cylinder, "Rotor", o, new Vector3(0.5f, 0.02f, 0.5f), Dark, false);
            }
            MakeWeak(Box(PrimitiveType.Sphere, "Lens", new Vector3(0f, -0.02f, 0.5f), Vector3.one * 0.34f, Def.Color));
            phase = Random.value * 10f;
        }

        protected override Vector3 Think(float dt)
        {
            if (state == 1)
            {
                if (target == null || target.State == SectionState.Lost) { state = 0; target = null; return Vector3.zero; }
                if (Time.time >= nextTick)
                {
                    nextTick = Time.time + 0.25f;
                    target.Damage(EnemyDefs.DroneDps * 0.25f * DmgMul, spot, spot - Pos, 0.6f);
                    if (Random.value < 0.4f) GrayboxFx.Zap(Pos, spot + Random.insideUnitSphere * 0.4f, Def.Color, 0.04f, 0.1f);
                }
                return Vector3.zero;
            }
            if (target == null || target.State == SectionState.Lost) Choose();
            Vector3 to = spot + normal * 0.4f - Pos;
            float dist = to.magnitude;
            if (dist < 0.5f)
            {
                state = 1;
                nextTick = Time.time + 0.25f;
                rb.MoveRotation(Quaternion.LookRotation(-normal, Mathf.Abs(normal.y) > 0.9f ? Vector3.forward : Vector3.up));
                return Vector3.zero;
            }
            Vector3 dir = to / dist;
            Vector3 side = Vector3.Cross(dir, Vector3.up);
            side = side.sqrMagnitude > 0.01f ? side.normalized : Vector3.right;
            float zig = dist > 8f ? Mathf.Sin(Time.time * 2.6f + phase) * 0.8f : 0f;
            Face(dir, 360f);
            return (dir + side * zig).normalized * Mathf.Min(Def.Speed, dist * 2.5f + 0.5f);
        }

        // 요격 → 방어 → 로봇팔 순서로 가장 가까운 모듈, 드론 쪽 겉면
        private void Choose()
        {
            target = Pick(ModuleType.Interceptor, ModuleType.Defense, ModuleType.RobotArm);
            Vector3 d = Pos - target.Center + Random.insideUnitSphere * 3f;
            Surface(target, d, out spot, out normal);
        }

        protected override void Dislodge() { if (state == 1) state = 0; }
    }

    // EN02 외벽 침투병: 진입 → 추진기 아래 착지 → 절단 22/s. 플레이어가 20m 안이면 PR01 3점사(2초마다, 18m). 추진팩 약점 ×2.2 → 약점 처치 시 반경 4m 60 폭발
    public class EnemyBoarder : Enemy
    {
        public override string Status => state == 2 ? "절단" : state == 3 ? "교전" : "진입";

        private int state;   // 0 비행 진입 1 외벽 이동(4 m/s) 2 절단 3 플레이어 교전
        private StationSection target;
        private Vector3 spot, normal;
        private float nextTick, nextBurst, nextRound, nextLos;
        private int roundsLeft;
        private bool blocked;
        private Transform muzzle;

        protected override void Build()
        {
            Box(PrimitiveType.Cube, "Body", new Vector3(0f, 0f, 0f), new Vector3(0.7f, 1.1f, 0.5f), new Color(0.42f, 0.46f, 0.4f));
            Box(PrimitiveType.Cube, "Helmet", new Vector3(0f, 0.75f, 0.05f), new Vector3(0.45f, 0.4f, 0.45f), Steel, false);
            Box(PrimitiveType.Cube, "Visor", new Vector3(0f, 0.77f, 0.28f), new Vector3(0.34f, 0.14f, 0.04f), new Color(1f, 0.55f, 0.25f), false);
            GameObject gun = Box(PrimitiveType.Cube, "Rifle", new Vector3(0.38f, 0.1f, 0.4f), new Vector3(0.12f, 0.14f, 0.8f), Dark, false);
            muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(gun.transform, false);
            muzzle.localPosition = new Vector3(0f, 0f, 0.55f);
            MakeWeak(Box(PrimitiveType.Cube, "JetPack", new Vector3(0f, 0.15f, -0.42f), new Vector3(0.6f, 0.7f, 0.36f), Def.Color));
        }

        protected override Vector3 Think(float dt)
        {
            if (target == null || target.State == SectionState.Lost)
            {
                bool onWall = state >= 1;
                Choose();
                state = onWall ? 1 : 0;   // 붙어 있었으면 외벽을 따라 다음 자리로 (느리게)
            }
            if (state >= 2)
            {
                TetherPlayer pl = TetherPlayer.Main;
                float r = state == 3 ? EnemyDefs.EngageRange + 3f : EnemyDefs.EngageRange;
                bool near = pl != null && (pl.transform.position - Pos).sqrMagnitude < r * r;
                if (near && state == 2) { nextBurst = Mathf.Max(nextBurst, Time.time + 0.4f); roundsLeft = 0; }
                state = near ? 3 : 2;
                if (state == 2)
                {
                    Face(-normal, 180f);
                    if (Time.time >= nextTick)
                    {
                        nextTick = Time.time + 0.25f;
                        target.Damage(EnemyDefs.CutDps * 0.25f * DmgMul, spot, -normal, 0.6f);
                        GrayboxFx.Line(spot, spot + (normal + Random.insideUnitSphere * 0.9f) * 0.7f, new Color(1f, 0.75f, 0.3f), 0.05f, 0.08f);
                    }
                }
                else Engage(pl);
                return Vector3.zero;
            }
            // 비행 진입: 외벽 6m 앞까지 (정거장에 가리면 같은 높이로 바깥을 돌아서) → 외벽 이동(4 m/s)으로 붙음
            Vector3 c = station.transform.position;
            Vector3 goal = state == 0 ? spot + normal * 6f : spot + normal * 0.7f;
            if (state == 0 && Time.time >= nextLos)
            {
                nextLos = Time.time + 0.4f;
                blocked = Physics.Linecast(Pos, goal, GB.StationMask, QueryTriggerInteraction.Ignore);
            }
            if (state == 0 && blocked) goal = c + Flat(goal - c) * 30f + Vector3.up * (Pos.y - c.y);
            Vector3 to = goal - Pos;
            float dist = to.magnitude;
            if (state == 1 && dist < 0.5f) { state = 2; nextTick = Time.time + 0.25f; return Vector3.zero; }
            if (state == 0 && !blocked && dist < 1f) state = 1;
            Face(state == 1 ? -normal : to, 300f);
            float spd = state == 1 ? EnemyDefs.WallSpeed : Def.Speed;
            return to / dist * Mathf.Min(spd, dist * 3f + 0.5f);
        }

        // 3점사: 2초마다, 18m 안일 때만
        private void Engage(TetherPlayer pl)
        {
            Vector3 to = pl.transform.position - Pos;
            Face(to, 360f);
            if (roundsLeft == 0 && Time.time >= nextBurst && to.sqrMagnitude <= EnemyDefs.BurstRange * EnemyDefs.BurstRange)
            {
                roundsLeft = 3;
                nextRound = Time.time;
                nextBurst = Time.time + EnemyDefs.BurstEvery;
            }
            if (roundsLeft > 0 && Time.time >= nextRound)
            {
                roundsLeft--;
                nextRound = Time.time + 0.12f;
                Vector3 aim = pl.transform.position + Random.insideUnitSphere * 0.5f - muzzle.position;
                EnemyShot.Bolt(station, muzzle.position, aim, EnemyDefs.BoltDamage * DmgMul);
                PixelFx.Play(PixelFx.MuzzleFlash, muzzle.position, Vector3.zero, 0.02f, null, 1f, 1f, new Color(1f, 0.6f, 0.4f));
            }
        }

        // 추진기 → (없으면) 가장 가까운 모듈. 추진기 바깥 아래쪽 겉면
        private void Choose()
        {
            target = Pick(ModuleType.Thruster, ModuleType.Tether, ModuleType.Core);
            Vector3 d = target.Type == ModuleType.Thruster ? Flat(target.Center - station.transform.position) + Vector3.down * 0.5f : Pos - target.Center;
            Surface(target, d, out spot, out normal);
        }

        protected override void Dislodge() { if (state >= 1) state = 0; }

        protected override void OnDie()
        {
            if (!weakKill) return;
            // 추진팩 연쇄 폭발: 주변 적·데브리
            Vector3 at = transform.position;
            GrayboxFx.Burst(at, EnemyDefs.PackBlastR * 0.6f, new Color(1f, 0.6f, 0.2f));
            PixelFx.Play(PixelFx.Explosion, at, Vector3.zero, 0.06f * WeaponFx.Scale, null, 1f, 1f, new Color(1f, 0.75f, 0.45f));
            var list = new List<Debris>(All);
            foreach (Debris o in list)
                if (o != null && o != this && o.Kind != TargetKind.Projectile && (o.transform.position - at).sqrMagnitude <= EnemyDefs.PackBlastR * EnemyDefs.PackBlastR)
                    o.Hit(EnemyDefs.PackBlastDmg * DmgMul);
        }
    }

    // EN03 냉각 제압정: 외곽(50m)을 돌아 아래쪽 추진기 28m 앞에 멈춤 → 극저온 빔 15/s + 추력 -50%(3초). 정면 120° 피해 -60%, 양옆 탱크 약점 ×2.2(장갑 무시)
    public class EnemyCryo : Enemy
    {
        public override string Status => state == 3 ? "냉각 빔" : state == 2 ? "접근" : "선회";

        private int state;   // 0·1 외곽 선회 2 접근 3 제압
        private StationSection target;
        private Vector3 stand, aimPt;
        private float nextTick;
        private LineRenderer beam;
        private Transform emitter;

        // v025 냉각 제압정 (EN03 Cryo-Suppressor Skiff): 긴 몸통 · 붉은 띠 쐐기 머리 · 앞 아래 하늘색 방출구 · 뒤 양옆 질소 탱크 4개(약점, 붉은 띠)
        // v037 사용자 블렌더 모델: 질소 탱크 부품(Cryo_Tank_*)이 약점, 방출구 불빛(Cryo_Emitter_Glow)에서 빔
        private bool BuildModel()
        {
            List<GameObject> ps = ModelParts();
            if (ps == null) return false;
            ModelGroup("Tanks", ps, p => p.name.StartsWith("Cryo_Tank"), true);
            GameObject em = ps.Find(p => p.name == "Cryo_Emitter_Glow");
            if (em == null)
            {
                em = new GameObject("Emitter");
                em.transform.SetParent(transform, false);
                em.transform.localPosition = new Vector3(0f, -0.3f, 3f);
            }
            emitter = em.transform;
            beam = NewLine("CryoBeam", new Color(0.6f, 0.92f, 1f), 0.2f);
            return true;
        }

        protected override void Build()
        {
            if (BuildModel()) return;
            SBlk("Hull", new Vector3(0f, 0f, 0.2f), new Vector3(1.5f, 1f, 4.6f), Hull.Skin.ExtArmor, SkinMid, null, true);
            SBlk("Deck", new Vector3(0f, 0.55f, -0.2f), new Vector3(1.1f, 0.25f, 3.4f), Hull.Skin.Bolted, SkinHull);
            SBlk("DeckFront", new Vector3(0f, 0.45f, 1.7f), new Vector3(1.2f, 0.2f, 1.2f), Hull.Skin.PanelHatch, SkinHull);
            for (int s = -1; s <= 1; s += 2)
            {
                SBlk("Stripe", new Vector3(s * 0.5f, 0.69f, -0.2f), new Vector3(0.1f, 0.04f, 3.2f), Hull.Skin.Bolted, SkinStripe);
                Blk("Rail", new Vector3(s * 0.8f, -0.15f, 0.7f), new Vector3(0.12f, 0.3f, 3.0f), ShipDark);
                SBlk("SidePanel", new Vector3(s * 0.77f, 0.2f, 1.2f), new Vector3(0.06f, 0.35f, 1.4f), Hull.Skin.Locker, SkinHull);
            }
            Blk("Hatch", new Vector3(0f, 0.69f, -1.0f), new Vector3(0.5f, 0.05f, 0.5f), ShipDark);
            Blk("Hatch2", new Vector3(0f, 0.57f, 1.4f), new Vector3(0.4f, 0.05f, 0.4f), ShipDark);
            // 머리: 붉은 띠 + 쐐기 + 아래턱
            SBlk("Nose", new Vector3(0f, -0.05f, 2.85f), new Vector3(1.3f, 0.8f, 0.9f), Hull.Skin.ExtArmor, SkinHull);
            SBlk("NoseBand", new Vector3(0f, 0.08f, 2.5f), new Vector3(1.42f, 0.86f, 0.42f), Hull.Skin.Bolted, SkinStripe);
            SBlk("NoseTip", new Vector3(0f, -0.2f, 3.4f), new Vector3(1.0f, 0.5f, 0.35f), Hull.Skin.ExtArmor, SkinMid);
            SBlk("NoseTop", new Vector3(0f, 0.38f, 3.05f), new Vector3(1.0f, 0.12f, 0.6f), Hull.Skin.Bolted, SkinStripe);
            SBlk("Chin", new Vector3(0f, -0.55f, 3.0f), new Vector3(0.9f, 0.3f, 1.1f), Hull.Skin.Manifold, SkinDark);
            Blk("EmitterHousing", new Vector3(0f, -0.25f, 3.62f), new Vector3(0.55f, 0.45f, 0.25f), ShipDark);
            GameObject em = NozzleGlow("Emitter", new Vector3(0f, -0.25f, 3.78f), new Vector3(0.3f, 0.3f, 0.1f), Hull.Skin.NozzleGlowBlue);
            emitter = em.transform;
            // 질소 탱크 4개 (약점): 몸통 + 둥근 끝(작은 상자) + 붉은 띠 2줄 + 뒤 밸브, 몸통과 잇는 관
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    GameObject t = Group("Tank", new Vector3(sx * 1.45f, sy * 0.47f, -1.25f), new Vector3(0.9f, 0.9f, 2.4f));
                    Transform tt = t.transform;
                    Color tc = new Color(0.68f, 0.9f, 0.9f);
                    SBlk("Body", Vector3.zero, new Vector3(0.86f, 0.86f, 1.9f), Hull.Skin.IntBulkhead, SkinTank, tt);
                    Blk("CapF", new Vector3(0f, 0f, 1.05f), new Vector3(0.6f, 0.6f, 0.25f), tc * 0.92f, tt);
                    Blk("CapB", new Vector3(0f, 0f, -1.05f), new Vector3(0.6f, 0.6f, 0.25f), tc * 0.92f, tt);
                    Blk("Valve", new Vector3(0f, 0f, -1.25f), new Vector3(0.32f, 0.32f, 0.18f), ShipDark, tt);
                    SBlk("Strap", new Vector3(0f, 0f, 0.45f), new Vector3(0.92f, 0.92f, 0.18f), Hull.Skin.Bolted, SkinStripe, tt);
                    SBlk("Strap", new Vector3(0f, 0f, -0.45f), new Vector3(0.92f, 0.92f, 0.18f), Hull.Skin.Bolted, SkinStripe, tt);
                    Blk("Pipe", new Vector3(-sx * 0.5f, 0f, 0.2f), new Vector3(0.25f, 0.12f, 0.12f), ShipDark, tt);
                    MakeWeak(t);
                }
            SBlk("Rear", new Vector3(0f, 0f, -2.2f), new Vector3(1.3f, 0.9f, 0.3f), Hull.Skin.Manifold, SkinDark);
            NozzleGlow("RearGlow", new Vector3(0f, 0f, -2.37f), new Vector3(0.55f, 0.55f, 0.05f), Hull.Skin.NozzleGlowOrange);
            beam = NewLine("CryoBeam", new Color(0.6f, 0.92f, 1f), 0.2f);
        }

        protected override Vector3 Think(float dt)
        {
            if (target == null || target.State == SectionState.Lost) { Choose(); if (state == 3) state = 2; }
            Vector3 c = station.transform.position, p = Pos;
            if (state <= 1)
            {
                Vector3 fp = p - c;
                float h = fp.y;
                fp.y = 0f;
                float r = Mathf.Max(0.01f, fp.magnitude);
                Vector3 fs = stand - c;
                float hs = fs.y;
                fs.y = 0f;
                float dAng = Vector3.SignedAngle(fp, fs, Vector3.up);
                if (Mathf.Abs(dAng) < 12f && r < EnemyDefs.CryoRing + 15f) state = 2;
                Vector3 radial = r > 0.5f ? fp / r : Vector3.forward;
                Vector3 tang = Vector3.Cross(Vector3.up, radial) * Mathf.Sign(dAng);
                Vector3 v = tang * (r < EnemyDefs.CryoRing + 15f ? 1f : 0.3f) + radial * Mathf.Clamp((EnemyDefs.CryoRing - r) / 10f, -1f, 1f) + Vector3.up * Mathf.Clamp((hs - h) / 15f, -1f, 1f) * 0.6f;
                Face(v, 120f);
                return v.normalized * Def.Speed;
            }
            if (state == 2)
            {
                Vector3 to = stand - p;
                float dist = to.magnitude;
                if (dist < 1f) { state = 3; nextTick = Time.time + 0.25f; return Vector3.zero; }
                Face(aimPt - p, 120f);
                return to / dist * Mathf.Min(Def.Speed, dist * 2f + 0.3f);
            }
            Face(aimPt - p, 90f);
            if (Time.time >= nextTick)
            {
                nextTick = Time.time + 0.25f;
                target.Damage(EnemyDefs.CryoDps * 0.25f * DmgMul, aimPt, aimPt - p, 0.6f);
                if (target.Type == ModuleType.Thruster) target.Chill(EnemyDefs.CryoCut, EnemyDefs.CryoTime);
            }
            return Vector3.zero;
        }

        protected override void Update()
        {
            base.Update();
            if (beam == null) return;
            beam.enabled = state == 3 && hp > 0f && station != null && !station.Dead;
            if (!beam.enabled) return;
            beam.SetPosition(0, emitter.position);
            beam.SetPosition(1, aimPt + Random.insideUnitSphere * 0.15f);
            beam.startWidth = beam.endWidth = 0.16f + Mathf.PingPong(Time.time * 0.8f, 0.08f);
        }

        // 추진기 → 테더. 추진기 바깥·아래 28m 지점
        private void Choose()
        {
            target = Pick(ModuleType.Thruster, ModuleType.Tether, ModuleType.Core);
            Vector3 dirOut = (Flat(target.Center - station.transform.position) + Vector3.down * 0.55f).normalized;
            stand = target.Center + dirOut * EnemyDefs.CryoStand;
            Surface(target, dirOut, out aimPt, out _);
        }
    }

    // EN04 강습 수송선: 코어 옆 자리 6m 앞까지 직선 강하 → 침투병 2기 투하 → 위로 이탈. 엔진 약점 ×2.0, 정면 피해 -20%
    public class EnemyCarrier : Enemy
    {
        public override string Status => state == 0 ? "강하" : "이탈";

        private int state;   // 0 강하 1 이탈
        private Vector3 drop, leaveDir;
        private bool chosen;

        // v037 사용자 블렌더 모델: 뒤 분사구 부품(Thruster_*)이 약점
        private bool BuildModel()
        {
            List<GameObject> ps = ModelParts();
            if (ps == null) return false;
            ModelGroup("Engine", ps, p => p.name.StartsWith("Thruster_"), true);
            return true;
        }

        protected override void Build()
        {
            if (BuildModel()) return;
            // v025 강습 수송선 (EN04 Breach Shuttle): 팔각 단면 몸통 · 붉은 띠 고리 · 앞 도킹 해치(손잡이) · 뒤 분사구 4개(약점, 주황 불빛)
            SBlk("Hull", Vector3.zero, new Vector3(2.4f, 1.7f, 5.0f), Hull.Skin.ExtArmor, SkinHull, null, true);
            SBlk("Top", new Vector3(0f, 0.95f, 0.1f), new Vector3(1.7f, 0.2f, 4.6f), Hull.Skin.Bolted, SkinHull);
            SBlk("Bottom", new Vector3(0f, -0.95f, 0.1f), new Vector3(1.7f, 0.2f, 4.6f), Hull.Skin.ExtTruss, SkinMid);
            for (int s = -1; s <= 1; s += 2)
            {
                SBlk("Bevel", new Vector3(s * 1.25f, 0f, 0.1f), new Vector3(0.12f, 1.2f, 4.6f), Hull.Skin.ExtRadiator, SkinMid);
                SBlk("SidePanel", new Vector3(s * 1.33f, 0.15f, -0.2f), new Vector3(0.08f, 0.55f, 1.0f), Hull.Skin.Locker, SkinHull);
                Blk("SideHatch", new Vector3(s * 1.32f, 0.05f, -1.45f), new Vector3(0.06f, 0.6f, 0.75f), new Color(0.4f, 0.43f, 0.47f));
                Blk("SideLine", new Vector3(s * 1.32f, -0.2f, 1.2f), new Vector3(0.06f, 0.5f, 0.12f), ShipMid);
            }
            SBlk("BandFront", new Vector3(0f, 0f, 2.1f), new Vector3(2.5f, 1.8f, 0.35f), Hull.Skin.Bolted, SkinStripe);
            SBlk("BandRear", new Vector3(0f, 0f, -1.95f), new Vector3(2.5f, 1.8f, 0.22f), Hull.Skin.Bolted, SkinStripe);
            SBlk("TopStripe", new Vector3(0f, 1.06f, 0.55f), new Vector3(1.75f, 0.05f, 0.7f), Hull.Skin.Bolted, SkinStripe);
            SBlk("TopPanel", new Vector3(0f, 1.1f, -0.6f), new Vector3(1.0f, 0.12f, 1.2f), Hull.Skin.PanelXbrace, SkinHull);
            SBlk("TopPanel2", new Vector3(0f, 1.1f, 1.0f), new Vector3(0.9f, 0.12f, 0.8f), Hull.Skin.PanelLouver, SkinHull);
            SBlk("Keel", new Vector3(0f, -1.12f, -0.3f), new Vector3(1.0f, 0.2f, 2.0f), Hull.Skin.Manifold, SkinMid);
            // 앞 도킹 해치
            SBlk("HatchFrame", new Vector3(0f, 0f, 2.6f), new Vector3(1.9f, 1.5f, 0.2f), Hull.Skin.Hazard, SkinMid);
            Blk("HatchDoor", new Vector3(0f, 0f, 2.68f), new Vector3(1.3f, 1.0f, 0.1f), ShipDark);
            SBlk("HatchInner", new Vector3(0f, 0f, 2.7f), new Vector3(0.8f, 0.6f, 0.08f), Hull.Skin.PanelHatch, SkinMid);
            for (int s = -1; s <= 1; s += 2)
            {
                Blk("Handle", new Vector3(s * 1.1f, 0f, 2.8f), new Vector3(0.1f, 0.75f, 0.1f), ShipHull);
                Blk("HandleArm", new Vector3(s * 1.02f, 0.36f, 2.74f), new Vector3(0.22f, 0.08f, 0.08f), ShipHull);
                Blk("HandleArm", new Vector3(s * 1.02f, -0.36f, 2.74f), new Vector3(0.22f, 0.08f, 0.08f), ShipHull);
                Blk("Clamp", new Vector3(s * 0.45f, 0.8f, 2.74f), new Vector3(0.16f, 0.16f, 0.16f), ShipHull);
                Blk("Clamp", new Vector3(s * 0.45f, -0.8f, 2.74f), new Vector3(0.16f, 0.16f, 0.16f), ShipHull);
            }
            // 뒤 분사구 4개 (약점 묶음)
            GameObject eng = Group("Engine", new Vector3(0f, 0f, -2.95f), new Vector3(2.0f, 1.7f, 1.2f));
            Transform et = eng.transform;
            SBlk("Plate", new Vector3(0f, 0f, 0.35f), new Vector3(2.2f, 1.6f, 0.3f), Hull.Skin.Manifold, SkinMid, et);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    Vector3 c = new Vector3(sx * 0.52f, sy * 0.4f, 0f);
                    Blk("Nozzle", c, new Vector3(0.72f, 0.72f, 0.5f), ShipDark, et);
                    Blk("NozzleTip", c + new Vector3(0f, 0f, -0.38f), new Vector3(0.52f, 0.52f, 0.28f), new Color(0.32f, 0.34f, 0.38f), et);
                    NozzleGlow("Fire", c + new Vector3(0f, 0f, -0.54f), new Vector3(0.4f, 0.4f, 0.04f), Hull.Skin.NozzleGlowOrange, et);
                }
            MakeWeak(eng);
        }

        protected override Vector3 Think(float dt)
        {
            if (!chosen) Choose();
            Vector3 p = Pos;
            if (state == 0)
            {
                Vector3 to = drop - p;
                float dist = to.magnitude;
                if (dist < 0.8f) { DropUnits(); return Vector3.zero; }
                Face(to, 90f);
                return to / dist * Mathf.Min(Def.Speed, dist * 1.5f + 0.5f);
            }
            Face(leaveDir, 60f);
            if ((p - station.transform.position).sqrMagnitude > 190f * 190f) Destroy(gameObject);
            return leaveDir * Def.Speed * 1.3f;
        }

        // 코어 사방·위 기능 모듈 자리(빈 자리 포함) 하나의 바깥 끝 위 6m
        private void Choose()
        {
            chosen = true;
            var slots = new List<ModuleSlot>();
            foreach (ModuleSlot s in station.Slots) if (s != null && !s.Fixed && (s.Module != null || s.Attached)) slots.Add(s);
            if (slots.Count == 0) { drop = station.transform.position + Vector3.up * 14f; return; }
            ModuleSlot pick = slots[0];
            float best = float.MaxValue;
            foreach (ModuleSlot s in slots)
            {
                float d = (station.transform.TransformPoint(s.OuterEnd) - Pos).sqrMagnitude + Random.Range(0f, 900f);
                if (d < best) { best = d; pick = s; }
            }
            Vector3 end = station.transform.TransformPoint(pick.OuterEnd);
            drop = end + (pick.Vertical ? Vector3.up : (Vector3.up + pick.Axis).normalized) * EnemyDefs.DropHeight;
        }

        private void DropUnits()
        {
            state = 1;
            Vector3 p = Pos;
            leaveDir = (Vector3.up + Flat(p - station.transform.position) * 0.5f).normalized;
            for (int i = 0; i < 2; i++)
                Spawn<EnemyBoarder>(EnemyDefs.Boarder, station, p + transform.right * (i == 0 ? -2.4f : 2.4f) + Vector3.down * 2.6f, rb.rotation, hpMul, DmgMul);   // v046 두 배 선체 아래
            GrayboxFx.Burst(p + Vector3.down * 2.4f, 2f, new Color(0.8f, 0.8f, 0.85f));
        }
    }

    // EN05 궤도 포격함 (엘리트): 85m 선회. A(10초) 유도 미사일 PR02 4발 / B(18초) 3.5초 붉은 조준선 → PR03 140 즉발
    //  부위 3곳(각 240, 1인칭 전용): 미사일 포드 → A 봉인 + 본체 200 / 레일건 포신 → B 봉인 + 본체 200 / 측면 추진기 → 선회 정지 + 받는 피해 +40%
    public class EnemyGunship : Enemy, IBoss
    {
        public static readonly string[] PartNames = { "미사일 포드", "레일건 포신", "측면 추진기" };
        public int PartCount => 3;
        public int[] PartRows => GunshipRows;
        private static readonly int[] GunshipRows = { 3 };
        public string PartName(int i) => PartNames[i];
        public string Warning => "";   // 레일건 조준 경고는 HUD가 모듈 이름과 같이 따로 그림
        public float PartHp01(int i) => partMax > 0f ? Mathf.Clamp01(partHp[i] / partMax) : 0f;
        public float AimLeft => aimEnd > 0f ? Mathf.Max(0f, aimEnd - Time.time) : -1f;
        public StationSection AimTarget => aimTarget;
        public override string Status => AimLeft >= 0f ? "레일건 충전" : partHp[2] <= 0f ? "정지" : "선회";
        protected override float BodyMul => partHp[2] <= 0f ? EnemyDefs.ThrusterBrokenMul : 1f;

        private readonly float[] partHp = new float[3];
        private readonly GameObject[] parts = new GameObject[3];
        private float partMax, orbitDir = 1f, orbitH;
        private float nextA, nextB, aimEnd = -1f, nextRocket;
        private int rocketsLeft;
        private StationSection aimTarget;
        private Vector3 aimPoint;
        private LineRenderer aimLine;
        private Transform railTip;

        // v037 사용자 블렌더 모델: 부위 = 미사일 포드(Missile*) · 레일건(Rail_*·Cannon_*) · 오른쪽 추진기 포드(Pod_*, +x)
        private bool BuildModel(ref Vector3 tip)
        {
            List<GameObject> ps = ModelParts();
            if (ps == null) return false;
            Bounds mz = PartBounds(ps, p => p.name.StartsWith("Rail_Muzzle"));
            if (mz.size.sqrMagnitude > 0f) tip = new Vector3(0f, mz.center.y, mz.max.z);
            parts[0] = ModelGroup("MissilePod", ps, p => p.name.StartsWith("Missile"), true, 0);
            parts[1] = ModelGroup("RailBarrel", ps, p => p.name.StartsWith("Rail_") || p.name.StartsWith("Cannon_"), true, 1);
            parts[2] = ModelGroup("SideThruster", ps, p => p.name.StartsWith("Pod_") && p.transform.localPosition.x > 0f, true, 2);
            return true;
        }

        protected override void Build()
        {
            Vector3 tip = new Vector3(0f, -0.9f, 11.2f);
            if (!BuildModel(ref tip)) BuildBoxes();
            partMax = Def.PartHp * EnemyDefs.PartMul(hpMul);   // v042 부위는 시간 배율 70%만
            for (int i = 0; i < 3; i++) partHp[i] = partMax;
            railTip = new GameObject("RailTip").transform;
            railTip.SetParent(transform, false);
            railTip.localPosition = tip;
            aimLine = NewLine("RailAim", new Color(1f, 0.15f, 0.12f), 0.12f);
            orbitDir = Random.value < 0.5f ? -1f : 1f;
            orbitH = Random.Range(18f, 30f);
            nextA = Time.time + 8f;
            nextB = Time.time + 12f;
        }

        private void BuildBoxes()
        {
            // v025 궤도 포격함 (EN05 Siege Frigate): 크게(길이 ~16m), 멀리서 보므로 굵은 덩어리 위주. v027 강습정·수송선처럼 질감 상자(SBlk), 붉은 띠·창·포신은 색 그대로
            //  몸통(붉은 띠) · 넓은 뒤쪽 · 양옆 기둥 끝 추진기 포드(앞 주황 불빛) · 위 미사일 포드(구멍 8개) · 앞 아래 쌍열 레일건 포신
            SBlk("Hull", new Vector3(0f, 0f, 0.5f), new Vector3(3.4f, 2.2f, 10f), Hull.Skin.ExtArmor, SkinHull, null, true);
            SBlk("Bow", new Vector3(0f, -0.1f, 6.4f), new Vector3(2.8f, 1.8f, 2.0f), Hull.Skin.ExtArmor, SkinHull, null, true);
            SBlk("BowTop", new Vector3(0f, 0.75f, 5.8f), new Vector3(2.0f, 0.4f, 1.8f), Hull.Skin.PanelHatch, SkinHull);
            Blk("BowWindow", new Vector3(0f, 0.1f, 7.42f), new Vector3(1.6f, 0.8f, 0.1f), ShipDark);
            SBlk("BowChin", new Vector3(0f, -0.95f, 6.6f), new Vector3(1.4f, 0.4f, 1.4f), Hull.Skin.Manifold, SkinMid);
            SBlk("Band", new Vector3(0f, 0f, 4.6f), new Vector3(3.5f, 2.3f, 0.7f), Hull.Skin.Bolted, SkinStripe);
            SBlk("Deck", new Vector3(0f, 1.25f, 0.5f), new Vector3(2.4f, 0.3f, 7f), Hull.Skin.Bolted, SkinHull);
            SBlk("DeckPanel", new Vector3(0f, 1.42f, 3.0f), new Vector3(1.4f, 0.06f, 1.6f), Hull.Skin.PanelXbrace, SkinMid);
            SBlk("DeckPanel2", new Vector3(0f, 1.42f, -3.0f), new Vector3(1.6f, 0.06f, 1.8f), Hull.Skin.PanelLouver, SkinMid);
            for (int s = -1; s <= 1; s += 2)
            {
                SBlk("DeckStripe", new Vector3(s * 0.9f, 1.42f, -0.5f), new Vector3(0.12f, 0.05f, 5f), Hull.Skin.Bolted, SkinStripe);
                SBlk("SideRail", new Vector3(s * 1.75f, -0.4f, 1.5f), new Vector3(0.15f, 0.5f, 6f), Hull.Skin.ExtTruss, SkinMid);
                SBlk("SideVent", new Vector3(s * 1.73f, 0.4f, -0.5f), new Vector3(0.1f, 0.4f, 1.6f), Hull.Skin.ExtRadiator, SkinDark);
                SBlk("Pylon", new Vector3(s * 2.9f, 0f, -2.6f), new Vector3(2.4f, 0.4f, 1.0f), Hull.Skin.Bolted, SkinMid);
                SBlk("SternNozzle", new Vector3(s * 1.1f, 0f, -6.1f), new Vector3(1.2f, 1.2f, 0.8f), Hull.Skin.HexSide, SkinDark);
            }
            SBlk("Stern", new Vector3(0f, 0f, -4.6f), new Vector3(4.4f, 2.4f, 2.4f), Hull.Skin.ExtThrusters, SkinHull, null, true);
            SBlk("SternBand", new Vector3(0f, 0f, -5.65f), new Vector3(4.5f, 2.5f, 0.3f), Hull.Skin.Bolted, SkinStripe);
            SBlk("SternTop", new Vector3(0f, 1.3f, -4.6f), new Vector3(2.6f, 0.25f, 1.6f), Hull.Skin.Locker, SkinMid);
            // 추진기 포드: 왼쪽은 장식, 오른쪽이 부위 '측면 추진기'
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 pc = new Vector3(s * 4.3f, 0f, -2.2f);
                Transform pt = s > 0 ? (parts[2] = Group("SideThruster", pc, new Vector3(1.7f, 1.7f, 4.4f))).transform : Group("Pod", pc, new Vector3(1.7f, 1.7f, 4.4f)).transform;
                SBlk("Body", Vector3.zero, new Vector3(1.6f, 1.6f, 4.0f), Hull.Skin.ExtArmor, SkinHull, pt);
                SBlk("Band", new Vector3(0f, 0f, 1.0f), new Vector3(1.7f, 1.7f, 0.3f), Hull.Skin.Bolted, SkinStripe, pt);
                Blk("Intake", new Vector3(0f, 0f, 2.05f), new Vector3(1.25f, 1.25f, 0.12f), ShipDark, pt);
                NozzleGlow("Light", new Vector3(0f, 0f, 2.12f), new Vector3(1.2f, 1.2f, 0.04f), Hull.Skin.NozzleGlowOrange, pt);
                SBlk("Nozzle", new Vector3(0f, 0f, -2.3f), new Vector3(1.2f, 1.2f, 0.6f), Hull.Skin.HexSide, SkinDark, pt);
                Blk("Fin", new Vector3(0f, 0.85f, 0.2f), new Vector3(0.5f, 0.12f, 1.4f), new Color(0.85f, 0.65f, 0.4f), pt);
            }
            // 미사일 포드 (위)
            parts[0] = Group("MissilePod", new Vector3(0f, 2.0f, -0.8f), new Vector3(2.6f, 1.0f, 2.4f));
            Transform mp = parts[0].transform;
            SBlk("Box", Vector3.zero, new Vector3(2.6f, 1.0f, 2.4f), Hull.Skin.Cargo, SkinHull, mp);
            SBlk("Stripe", new Vector3(0f, 0.52f, -0.5f), new Vector3(2.65f, 0.05f, 0.4f), Hull.Skin.Bolted, SkinStripe, mp);
            SBlk("Base", new Vector3(0f, -0.6f, 0f), new Vector3(1.6f, 0.3f, 1.6f), Hull.Skin.Manifold, SkinMid, mp);
            for (int cx = 0; cx < 4; cx++)
                for (int cy = 0; cy < 2; cy++)
                    Blk("Cell", new Vector3(-0.9f + cx * 0.6f, -0.2f + cy * 0.4f, 1.22f), new Vector3(0.42f, 0.3f, 0.08f), ShipDark, mp);
            // 쌍열 레일건 포신 (앞 아래)
            parts[1] = Group("RailBarrel", new Vector3(0f, -0.9f, 8.6f), new Vector3(1.2f, 0.6f, 4.6f));
            Transform rb2 = parts[1].transform;
            SBlk("Housing", new Vector3(0f, 0f, -1.9f), new Vector3(1.3f, 0.65f, 0.9f), Hull.Skin.Manifold, SkinDark, rb2);
            for (int s = -1; s <= 1; s += 2)
            {
                Blk("Barrel", new Vector3(s * 0.3f, 0f, 0.3f), new Vector3(0.28f, 0.28f, 4.4f), new Color(0.38f, 0.41f, 0.45f), rb2);
                Blk("Muzzle", new Vector3(s * 0.3f, 0f, 2.45f), new Vector3(0.38f, 0.38f, 0.25f), ShipDark, rb2);
            }
            for (int i = 0; i < 3; i++) MakeWeak(parts[i], i);
        }

        protected override Vector3 Think(float dt)
        {
            Vector3 c = station.transform.position, p = Pos;
            Vector3 fp = p - c;
            fp.y = 0f;
            float r = Mathf.Max(0.01f, fp.magnitude);
            Vector3 radial = r > 0.5f ? fp / r : Vector3.forward;
            float hErr = c.y + orbitH - p.y;
            Vector3 v;
            if (r > EnemyDefs.OrbitR + 12f) v = (c + radial * EnemyDefs.OrbitR + Vector3.up * orbitH - p).normalized;   // 선회 반경까지 접근
            else
            {
                v = partHp[2] > 0f ? Vector3.Cross(Vector3.up, radial) * orbitDir : Vector3.zero;   // 측면 추진기 부서지면 선회 정지
                v += radial * Mathf.Clamp((EnemyDefs.OrbitR - r) / 10f, -1f, 1f) + Vector3.up * Mathf.Clamp(hErr / 10f, -1f, 1f) * 0.5f;
                Patterns(r);
            }
            Face(AimLeft >= 0f ? aimPoint - p : c - p, 30f);
            return (v.sqrMagnitude > 1f ? v.normalized : v) * Def.Speed;
        }

        private void Patterns(float r)
        {
            float now = Time.time;
            // A: 유도 미사일 4발 (요격 → 방어 → 코어)
            if (partHp[0] > 0f && rocketsLeft == 0 && now >= nextA) { rocketsLeft = 4; nextRocket = now; nextA = now + EnemyDefs.PatternA; }
            if (partHp[0] > 0f && rocketsLeft > 0 && now >= nextRocket)
            {
                rocketsLeft--;
                nextRocket = now + 0.3f;
                StationSection t = Pick(ModuleType.Interceptor, ModuleType.Defense, ModuleType.Core);
                Vector3 from = parts[0].transform.position + transform.up * 0.6f + transform.right * Random.Range(-0.8f, 0.8f);
                EnemyShot.LaunchRocket(station, from, t, EnemyDefs.RocketDamage * DmgMul, transform.up);
            }
            // B: 레일건 조준 3.5초 → 즉발 140 (막을 수 없음, 방어막·탄막 소거장 감쇄만)
            if (partHp[1] > 0f && aimEnd < 0f && now >= nextB)
            {
                aimTarget = Pick(ModuleType.Interceptor, ModuleType.Defense, ModuleType.Core);
                Surface(aimTarget, Pos - aimTarget.Center, out aimPoint, out _);
                aimEnd = now + EnemyDefs.AimTime;
            }
            if (aimEnd > 0f && now >= aimEnd)
            {
                aimEnd = -1f;
                nextB = now + EnemyDefs.PatternB;
                if (aimTarget != null && aimTarget.State != SectionState.Lost)
                {
                    aimTarget.Damage(EnemyDefs.RailDamage * DmgMul, aimPoint, aimPoint - railTip.position, 2f);
                    WeaponFx.Beam(railTip.position, aimPoint, 0.5f, new Color(1f, 0.3f, 0.25f), 0.35f);
                    GrayboxFx.Burst(aimPoint, 2f, new Color(1f, 0.45f, 0.35f));
                }
            }
        }

        protected override void Update()
        {
            base.Update();
            if (aimLine == null) return;
            aimLine.enabled = aimEnd > 0f && hp > 0f && station != null && !station.Dead;
            if (!aimLine.enabled) return;
            aimLine.SetPosition(0, railTip.position);
            aimLine.SetPosition(1, aimPoint);
            float k = 1f - Mathf.Clamp01((aimEnd - Time.time) / EnemyDefs.AimTime);
            aimLine.startWidth = aimLine.endWidth = Mathf.Lerp(0.06f, 0.22f, k) * (Mathf.Repeat(Time.time, 0.25f) < 0.15f || k < 0.6f ? 1f : 0.4f);
        }

        // 부위 파괴 (1인칭 전용). 부서지면 본체에 200
        protected override bool HitPart(int i, float dmg)
        {
            if (i < 0 || i > 2 || partHp[i] <= 0f || hp <= 0f) return false;
            partHp[i] -= dmg;
            if (partHp[i] > 0f) return false;
            partHp[i] = 0f;
            GrayboxFx.Burst(parts[i].transform.position, 2.5f, new Color(1f, 0.6f, 0.3f));
            PixelFx.Play(PixelFx.Explosion, parts[i].transform.position, Vector3.zero, 0.08f * WeaponFx.Scale, null, 1f, 1f, Color.white);
            parts[i].SetActive(false);
            if (i == 0) rocketsLeft = 0;
            if (i == 1) aimEnd = -1f;
            LastPartText = $"{PartNames[i]} 파괴";
            LastPartTime = Time.time;
            return TakeDamage(EnemyDefs.PartBonus);
        }

    }

    // v042 보스 HUD (위 가운데 체력 + 부위 줄): EN05 · EN06
    public interface IBoss
    {
        int PartCount { get; }
        string PartName(int i);
        float PartHp01(int i);
        string Warning { get; }
        int[] PartRows { get; }   // v043 HUD 부위 칸 줄 나눔 (줄마다 몇 칸)
    }

    // v043 EN06 배틀크루저 (중간 보스): 두 배 크기(길이 ~94m) · 부위 13곳 자체 내구도 · 중앙 캐터펄트 사출. 첫 출현 390초, 그 뒤 4분 30초~5분마다 (DebrisSpawner)
    //  - v046 수평 230m 밖에서 정거장 쪽으로 날아 들어와(함수 = 가는 쪽), 정거장보다 32m 위 · 수평 반경 85m를 갑판을 위로 하고 1.6 m/s로 선회 (엔진 파괴 → 절반)
    //    → 전술 뷰(위에서)에선 정거장 윗면과 배틀크루저 갑판·캐터펄트 사출이 함께 보이고, 1인칭(아래)에선 배 밑에 매달린 주포·부포가 보임
    //  - v046 주포 2 · 부포 4는 선체 아래로 (선체 위아래 가운데 면에 거울로 옮겨 거꾸로 매달림, 아래쪽을 겨눔). CIWS · 미사일 포드는 갑판 위 그대로
    //  - 모델: 사용자 블렌더 스크립트 → Resources/Ships/EN06.json (×3.6, 큰 판재 텍스처, ArtSource/Blend/tools/build_ships.py)
    //  - 부위 (시간 배율 70%만): 우현·좌현 선체 900 · 엔진 700 · 주포 ×2 320 · 부포 ×4 160 · CIWS ×2 110 · 미사일 포드 ×2 220
    //    1인칭(레일건 ×1.45)은 맞은 부위에, 정거장 포탑은 본체 + 쏜 쪽에서 가장 가까운 부위에 30% 더 (BossSpill)
    //    무장 부위(포탑 8 · 포드 2)가 남은 비율만큼 본체 피해 감소 (모두 있으면 -35%, 다 부수면 0)
    //  - 주포: 16초마다 살아 있는 주포가 번갈아 4초 예고선 → 정거장을 훑는 빔 1.2초 (총 150, 방어막·탄막 소거장 감쇄)
    //  - 부포 4문: 9초마다 PR01 2발 (요격·방어 모듈, 1인칭 플레이어가 110m 안이면 30%는 플레이어) · CIWS 2문: 85m 안 1인칭 플레이어에 4초마다 6연사
    //  - 미사일 포드: 11초마다 포드당 PR02 3발
    //  - 캐터펄트: 동체 중앙 발사 통로 바닥을 따라 EN06-A가 가속해 함수로 튀어 나감. 2초 간격 6기 (바닥 유도등이 기체를 따라 켜짐)
    //    편대가 1기 이하로 줄면 30초 뒤 다음 편대 (동시 7기까지)
    //  - 부위 파괴 연출: 체력 50% 아래 연기 · 25% 아래 불티 → 파괴 때 연쇄 폭발.
    //    포탑·포드는 떨어져 나가 돌며 타 없어지고 받침은 그을려 불탐 · 선체는 넓은 판재 잔해로 갈라져 흩어짐 (그쪽 무장도 함께) · 엔진은 분사구가 꺼지고 불탐
    //  - 2페이즈: 양 선체 파괴 또는 본체 50% 이하 → 발사 통로 뒤 방폭문이 열리고 중앙 반응로가 밀려 나옴 (1인칭 약점 ×2.5, 장갑 무시)
    //  - 처치: He-3 +200, 남은 요격기 자폭, 함체는 판재 잔해(쏘면 부서짐)로
    public class EnemyBattlecruiser : Enemy, IBoss
    {
        public const int HullR = 0, HullL = 1, Engine = 2, MainR = 3, MainL = 4, SecFR = 5, SecFL = 6, SecAR = 7, SecAL = 8, CiwsR = 9, CiwsL = 10, PodR = 11, PodL = 12, NParts = 13;
        public static readonly string[] Names = { "우현 선체", "좌현 선체", "엔진", "우현 주포", "좌현 주포", "우전 부포", "좌전 부포", "우후 부포", "좌후 부포", "우 CIWS", "좌 CIWS", "우 포드", "좌 포드" };
        private static readonly string[] TurretPre = { "MainTurret_R_", "MainTurret_L_", "SecTurret_Fwd_R_", "SecTurret_Fwd_L_", "SecTurret_Aft_R_", "SecTurret_Aft_L_", "CIWS_Turret_R_", "CIWS_Turret_L_" };
        private static readonly int[] Rows = { 3, 5, 5 };
        public int PartCount => NParts;
        public int[] PartRows => Rows;
        public string PartName(int i) => Names[i];
        public float PartHp01(int i) => partMax[i] > 0f ? Mathf.Clamp01(partHp[i] / partMax[i]) : 0f;
        public string Warning => sweepState == 1 ? $"{Names[sweepGun]} 스윕 빔 예고 · {Mathf.Max(0f, sweepAt - Time.time):0.0}초"
                               : sweepState == 2 ? "스윕 빔 발사 중" : launching ? $"캐터펄트 발진 {launched}/{EnemyDefs.WaveSize}" : "";
        public override string Status => reactorOpen ? "2페이즈 · 반응로 노출" : approaching ? "접근" : partHp[Engine] <= 0f ? "선회 · 엔진 파괴" : "선회";
        public bool ReactorOpen => reactorOpen;
        // 무장 부위(포탑 8 · 포드 2)가 남은 만큼 장갑
        protected override float BodyMul => 1f - EnemyDefs.BossArmor * ArmedFrac;

        private class Rig { public Transform yaw, pitch, barbette; public bool down; public readonly List<Transform> muzzles = new List<Transform>(); }   // down: v046 선체 아래 매달림

        private readonly float[] partHp = new float[NParts], partMax = new float[NParts];
        private readonly GameObject[] parts = new GameObject[NParts];   // 부위 묶음 (포탑은 받침 축 yaw)
        private readonly Renderer[][] partRends = new Renderer[NParts][];
        private readonly Rig[] rigs = new Rig[8];                        // 포탑 8 = 부위 MainR..CiwsL
        private readonly Vector3[] podFront = new Vector3[2];
        private readonly float[] podUp = new float[2];
        private readonly int[] podLeft = new int[2];
        private readonly float[] nextPod = new float[2], podNext = new float[2];
        private readonly float[] nextSec = new float[4], secShot = new float[4];
        private readonly int[] secLeft = new int[4];
        private readonly Vector3[] secAim = new Vector3[4];
        private readonly float[] nextCiws = new float[2], ciwsShot = new float[2];
        private readonly int[] ciwsLeft = new int[2];
        private readonly float[] nextSmoke = new float[NParts];
        private readonly List<EnemyInterceptor> fighters = new List<EnemyInterceptor>();
        private readonly List<Vector3> fires = new List<Vector3>();      // 함선 기준: 부서진 자리 (불·연기가 계속)
        private readonly List<Renderer> nozzleGlows = new List<Renderer>();
        private float nextFire;
        private Bounds model = new Bounds(Vector3.zero, new Vector3(56f, 28f, 94f));
        // 캐터펄트
        private Vector3 catA, catB;
        private Renderer[] catLights;
        private Material catDim, catHot;
        private bool launching, inRange;
        private int launched;
        private float nextLaunch, nextLaunchShot, rideStart = -99f;
        // 반응로
        private Transform reactor, shutter;
        private Vector3 reactorFrom, reactorTo, shutterFrom, shutterScale;
        private float reactorT = -1f;
        private bool reactorOpen, approaching = true;
        // 주포 스윕
        private float orbitDir = 1f, nextSweep, sweepAt, sweepT, nextSweepFx;
        private int sweepState, sweepGun = MainR, lastSweepGun = MainL;   // sweepState: 0 쉼 · 1 예고 · 2 발사
        private bool sweepHitPlayer;
        private Vector3 sweepA, sweepB;
        private LineRenderer warnA, warnB, warnLine, beam, beamCore;

        private float ArmedFrac
        {
            get { int n = 0; for (int i = MainR; i < NParts; i++) if (partHp[i] > 0f) n++; return n / (float)(NParts - MainR); }
        }

        // 부위가 붙은 쪽: 0 우현 · 1 좌현 · -1 엔진(양쪽)
        private static int SideOfPart(int i)
        {
            if (i == Engine) return -1;
            if (i == HullR || i == MainR || i == SecFR || i == SecAR || i == CiwsR || i == PodR) return 0;
            return 1;
        }

        private static float BaseHp(int i) => i <= HullL ? EnemyDefs.BossHullHp : i == Engine ? EnemyDefs.BossEngineHp : i <= MainL ? EnemyDefs.BigTurretHp
                                           : i <= SecAL ? EnemyDefs.SecTurretHp : i <= CiwsL ? EnemyDefs.CiwsHp : EnemyDefs.PodHp;
        private static float Bonus(int i) => i <= HullL ? EnemyDefs.HullBonus : i == Engine ? EnemyDefs.EngineBonus : i <= MainL ? EnemyDefs.TurretBonus
                                           : i <= SecAL ? EnemyDefs.SecBonus : i <= CiwsL ? EnemyDefs.CiwsBonus : EnemyDefs.PodBonus;

        protected override void Build()
        {
            for (int i = 0; i < NParts; i++) partMax[i] = partHp[i] = BaseHp(i) * EnemyDefs.PartMul(hpMul);
            List<GameObject> ps = ModelParts();
            if (ps != null) BuildModel(ps); else BuildBoxes();
            for (int i = 0; i < NParts; i++) partRends[i] = parts[i] != null ? parts[i].GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            BuildCatapultLights();
            Color red = new Color(1f, 0.25f, 0.3f);
            warnA = NewLine("SweepWarnA", red, 0.25f);
            warnB = NewLine("SweepWarnB", red, 0.25f);
            warnLine = NewLine("SweepWarnLine", red, 0.4f);
            beam = NewLine("SweepBeam", new Color(1f, 0.45f, 0.55f), 1.8f);
            beamCore = NewLine("SweepBeamCore", new Color(1f, 0.9f, 0.92f), 0.6f);
            orbitDir = Random.value < 0.5f ? -1f : 1f;
            float now = Time.time;
            nextLaunch = now + EnemyDefs.FirstWave;
            nextSweep = now + 12f;
            nextPod[0] = now + 9f;
            nextPod[1] = now + 10.5f;
            for (int k = 0; k < 4; k++) nextSec[k] = now + 5f + k * 1.9f;
            nextCiws[0] = now + 2f;
            nextCiws[1] = now + 4f;
        }

        private static GameObject FindPart(List<GameObject> ps, string name) => ps.Find(p => p != null && p.name == name);
        private static int Side(string n) => n.Contains("_R_") ? 0 : n.Contains("_L_") ? 1 : n.EndsWith("_R") ? 0 : n.EndsWith("_L") ? 1 : -1;
        private static bool IsHull(string n) => n.StartsWith("Bow_") || n.StartsWith("FwdMid_") || n.StartsWith("AftMid_") || n.StartsWith("Hull_") || n.StartsWith("Bulkhead_") || n.StartsWith("Hangar_");
        private static bool IsEngine(string n) => n.StartsWith("Stern_") || n.StartsWith("Center_Rear_VentBay") || n.StartsWith("Center_Rear_Bulkhead");

        private void BuildModel(List<GameObject> ps)
        {
            model = PartBounds(ps, p => true);
            // 미사일 포드 앞면·높이, 발사 통로(캐터펄트)·반응로·방폭문 자리를 먼저 읽어 둠 (묶으면 부모가 바뀜)
            for (int k = 0; k < 2; k++)
            {
                string pre = k == 0 ? "MissilePod_R_" : "MissilePod_L_";
                GameObject f = FindPart(ps, pre + "FrontFace");
                podFront[k] = f != null ? f.transform.localPosition : new Vector3(k == 0 ? 14f : -14f, 0f, 12f);
                Bounds pb = PartBounds(ps, p => p.name.StartsWith(pre));
                podUp[k] = pb.extents.y + 0.8f;
            }
            Bounds floor = PartBounds(ps, p => p.name == "LaunchTrench_Floor");
            GameObject doorFrame = FindPart(ps, "LaunchTrench_RearDoorFrame");
            if (floor.size.z > 4f)
            {
                float doorZ = doorFrame != null ? doorFrame.transform.localPosition.z : floor.min.z;
                catA = new Vector3(0f, floor.max.y + 1.1f, Mathf.Max(doorZ + 8f, floor.min.z + 2f));
                catB = new Vector3(0f, floor.max.y + 1.1f, floor.max.z + 1f);
            }
            else { catA = new Vector3(0f, -10f, 2f); catB = new Vector3(0f, -10f, 37f); }
            foreach (GameObject p in ps)
                if (p.name.StartsWith("Stern_NozzleGlow") || p.name.StartsWith("Stern_SideGlow")) nozzleGlows.Add(p.GetComponent<Renderer>());
            // 포탑 8 (받침은 선체에 남음 → 아래 선체 묶음으로). v046 주포·부포(0~5)는 선체 아래로: 선체 위아래 가운데 면에 거울로 옮기고 거꾸로
            Bounds pod = PartBounds(ps, p => p.name.StartsWith("Bow_Hull_") || p.name.StartsWith("FwdMid_Hull_") || p.name.StartsWith("AftMid_Hull_"));
            float mirror = pod.size.y > 1f ? pod.min.y + pod.max.y : -16f;
            for (int t = 0; t < 8; t++)
            {
                Rig r = RigTurret(ps, TurretPre[t]);
                rigs[t] = r;
                if (r == null) continue;
                if (t < 6) Hang(r, mirror);
                parts[MainR + t] = r.yaw.gameObject;
                foreach (Collider c in r.yaw.GetComponentsInChildren<Collider>(true)) MakeWeak(c.gameObject, MainR + t);
            }
            parts[PodR] = ModelGroup("PodR", ps, p => p.name.StartsWith("MissilePod_R_"), true, PodR);
            parts[PodL] = ModelGroup("PodL", ps, p => p.name.StartsWith("MissilePod_L_"), true, PodL);
            parts[HullR] = ModelGroup("HullR", ps, p => IsHull(p.name) && Side(p.name) == 0, true, HullR);
            parts[HullL] = ModelGroup("HullL", ps, p => IsHull(p.name) && Side(p.name) == 1, true, HullL);
            parts[Engine] = ModelGroup("Engine", ps, p => IsEngine(p.name), true, Engine);
            for (int t = 0; t < 8; t++)
            {
                Rig r = rigs[t];
                if (r == null || r.barbette == null) continue;
                int hull = SideOfPart(MainR + t) == 0 ? HullR : HullL;
                r.barbette.SetParent(parts[hull].transform, true);
                if (r.barbette.GetComponent<Collider>() != null) MakeWeak(r.barbette.gameObject, hull);
            }
            // 반응로: 방폭문 뒤 선체 안 → 열리면 함수 쪽(+z)으로 지름 1.5배만큼 밀려 나옴. 방폭문 안쪽 판은 위로 접힘
            GameObject core = FindPart(ps, "Reactor_Core");
            if (core != null)
            {
                float d = core.GetComponent<MeshFilter>().sharedMesh.bounds.size.z;
                reactor = ModelGroup("Reactor", ps, p => p.name.StartsWith("Reactor_"), false).transform;
                reactorFrom = reactor.localPosition;
                reactorTo = reactorFrom + Vector3.forward * d * 1.5f;
            }
            GameObject door = FindPart(ps, "LaunchTrench_RearDoorInner");
            if (door != null) { shutter = door.transform; shutterFrom = shutter.localPosition; shutterScale = shutter.localScale; }
        }

        // v046 포탑을 선체 아래로: 받침·회전대를 위아래 가운데 면(y = mirror/2)에 거울로 옮기고 앞뒤 축으로 180° (포신이 아래를 봄)
        private static void Hang(Rig r, float mirror)
        {
            r.down = true;
            Vector3 y = r.yaw.localPosition;
            r.yaw.localPosition = new Vector3(y.x, mirror - y.y, y.z);
            r.yaw.localRotation = Quaternion.Euler(0f, 0f, 180f);
            if (r.barbette != null)
            {
                Vector3 b = r.barbette.localPosition;
                r.barbette.localPosition = new Vector3(b.x, mirror - b.y, b.z);
                r.barbette.localRotation = Quaternion.Euler(0f, 0f, 180f);
            }
        }

        // 포탑 하나: 받침(Barbette) 자리를 축으로 좌우(yaw), 포신 뿌리(Breech) 자리를 축으로 위아래(pitch). 받침 자체는 선체에 남김
        private Rig RigTurret(List<GameObject> ps, string pre)
        {
            GameObject bb = FindPart(ps, pre + "Barbette");
            if (bb == null) return null;
            var r = new Rig { barbette = bb.transform };
            r.yaw = new GameObject(pre + "Yaw").transform;
            r.yaw.SetParent(transform, false);
            r.yaw.localPosition = bb.transform.localPosition;
            Vector3 breech = Vector3.zero;
            int nb = 0;
            foreach (GameObject p in ps) if (p.name.StartsWith(pre + "Breech")) { breech += p.transform.localPosition; nb++; }
            r.pitch = new GameObject(pre + "Pitch").transform;
            r.pitch.SetParent(r.yaw, false);
            r.pitch.position = transform.TransformPoint(nb > 0 ? breech / nb : bb.transform.localPosition);
            foreach (GameObject p in ps)
            {
                if (!p.name.StartsWith(pre) || p == bb) continue;
                bool barrel = p.name.StartsWith(pre + "Breech") || p.name.StartsWith(pre + "Barrel") || p.name.StartsWith(pre + "Muzzle");
                p.transform.SetParent(barrel ? r.pitch : r.yaw, true);
                if (p.name.StartsWith(pre + "Muzzle")) r.muzzles.Add(p.transform);
            }
            return r;
        }

        private void BuildBoxes()
        {
            // 모델 파일이 없을 때만: 큰 상자 몸통 + 부위 묶음 (자리만 맞춤)
            SBlk("Hull", Vector3.zero, new Vector3(14f, 14f, 60f), Hull.Skin.ExtArmor, SkinHull, null, true);
            for (int k = 0; k < 2; k++)
            {
                float s = k == 0 ? 1f : -1f;
                parts[k] = Group(k == 0 ? "HullR" : "HullL", new Vector3(s * 14f, -8f, 0f), new Vector3(14f, 12f, 80f));
                SBlk("Side", Vector3.zero, new Vector3(14f, 12f, 80f), Hull.Skin.ExtArmor, SkinHull, parts[k].transform);
                parts[PodR + k] = Group(k == 0 ? "PodR" : "PodL", new Vector3(s * 14f, 0.4f, 9f), new Vector3(6f, 3.2f, 7.4f));
                SBlk("Pod", Vector3.zero, new Vector3(5.6f, 3f, 7.2f), Hull.Skin.Cargo, SkinHull, parts[PodR + k].transform);
                podFront[k] = new Vector3(s * 14f, 0.4f, 12.6f);
                podUp[k] = 2.4f;
            }
            parts[Engine] = Group("Engine", new Vector3(0f, -8f, -44f), new Vector3(30f, 10f, 6f));
            SBlk("Stern", Vector3.zero, new Vector3(30f, 10f, 6f), Hull.Skin.Manifold, SkinDark, parts[Engine].transform);
            for (int t = 0; t < 8; t++)
            {
                float s = SideOfPart(MainR + t) == 0 ? 1f : -1f;
                float z = t < 2 ? 22f : t < 4 ? -5f : t < 6 ? -16f : -28f;
                parts[MainR + t] = Group("Turret" + t, new Vector3(s * 14f, 0.6f, z), new Vector3(4f, 2.4f, 5f));
                SBlk("Housing", Vector3.zero, new Vector3(4f, 2.4f, 5f), Hull.Skin.Bolted, SkinMid, parts[MainR + t].transform);
            }
            catA = new Vector3(0f, -10f, 2f);
            catB = new Vector3(0f, -10f, 37f);
            for (int i = 0; i < NParts; i++) MakeWeak(parts[i], i);
        }

        // 캐터펄트 바닥 유도등: 통로 가운데 줄 16칸 (평소 어둑, 사출 때 기체를 따라 밝은 칸이 앞으로 달림)
        private void BuildCatapultLights()
        {
            const int n = 16;
            catDim = GB.Unlit(new Color(0.42f, 0.2f, 0.08f));
            catHot = GB.Unlit(new Color(1f, 0.8f, 0.4f));
            catLights = new Renderer[n];
            float len = Vector3.Distance(catA, catB);
            for (int i = 0; i < n; i++)
            {
                Vector3 p = Vector3.Lerp(catA, catB, (i + 0.5f) / n) + Vector3.down * 1.05f;
                GameObject g = GB.Prim(PrimitiveType.Cube, "CatapultLight", transform, p, new Vector3(0.8f, 0.1f, len / n * 0.5f), catDim, default, false);
                catLights[i] = g.GetComponent<Renderer>();
            }
        }

        protected override Vector3 Think(float dt)
        {
            // v046 수평 원 궤도 (정거장보다 BossAlt 위, 반경 BossOrbitR): 멀리서는 궤도로 곧장 날아오다 가까워지면 접선 쪽으로 휘어 들어감
            Vector3 c = station.transform.position, p = Pos;
            Vector3 off = p - c;
            Vector3 flat = new Vector3(off.x, 0f, off.z);
            flat = flat.sqrMagnitude > 0.01f ? flat.normalized : Vector3.forward;
            Vector3 goal = c + flat * EnemyDefs.BossOrbitR + Vector3.up * EnemyDefs.BossAlt;
            Vector3 err = goal - p;
            approaching = err.magnitude > 10f;
            Vector3 tangent = Vector3.Cross(Vector3.up, flat) * orbitDir;
            float spd = Def.Speed * (partHp[Engine] > 0f ? 1f : EnemyDefs.BossEngineOutMul);
            Vector3 v = tangent * spd + Vector3.ClampMagnitude(err * 0.25f, EnemyDefs.BossApproach);
            // 갑판 = 위, 함수 = 가는 쪽(수평) → 다가올 땐 정거장 쪽, 궤도에선 도는 방향으로 천천히 돌아섬
            Vector3 fwd = new Vector3(v.x, 0f, v.z);
            if (fwd.sqrMagnitude < 1e-4f) fwd = tangent;
            rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, Quaternion.LookRotation(fwd.normalized, Vector3.up), 10f * dt));
            inRange = err.magnitude < 30f;
            if (inRange) Patterns();
            return v;
        }

        private void Patterns()
        {
            float now = Time.time;
            // 캐터펄트 편대: 2초 간격 6기. 편대가 1기 이하로 줄면 WaveEvery 뒤 다음 편대
            fighters.RemoveAll(f => f == null || !f.Alive);
            if (!launching && now >= nextLaunch && fighters.Count <= 1) { launching = true; launched = 0; nextLaunchShot = now; }
            if (launching && now >= nextLaunchShot)
            {
                if (launched >= EnemyDefs.WaveSize || fighters.Count >= EnemyDefs.LaunchCap) { launching = false; nextLaunch = now + EnemyDefs.WaveEvery; }
                else LaunchFighter();
            }
            // 주포: 예고 → 스윕 (발사는 Update에서 매 프레임). 살아 있는 주포가 번갈아
            if (sweepState == 0 && now >= nextSweep)
            {
                int g = PickSweepGun();
                if (g < 0) nextSweep = now + 2f;
                else
                {
                    sweepGun = lastSweepGun = g;
                    Vector3 c = station.transform.position;
                    Vector3 toShip = (Pos - c).normalized;
                    Vector3 side = Vector3.Cross(toShip, Random.onUnitSphere);
                    if (side.sqrMagnitude < 1e-3f) side = Vector3.Cross(toShip, Vector3.right);
                    side.Normalize();
                    float half = station.Extent + 3f;
                    sweepA = c - side * half;
                    sweepB = c + side * half;
                    sweepState = 1;
                    sweepAt = now + EnemyDefs.SweepWarn;
                }
            }
            if (sweepState == 1 && now >= sweepAt) { sweepState = 2; sweepT = 0f; sweepHitPlayer = false; }
            // 부포 4문: 조준 → 2발
            for (int k = 0; k < 4; k++)
            {
                if (partHp[SecFR + k] <= 0f || secLeft[k] > 0 || now < nextSec[k]) continue;
                nextSec[k] = now + EnemyDefs.SecEvery * Random.Range(0.85f, 1.15f);
                TetherPlayer pl = TetherPlayer.Main;
                if (pl != null && pl.FirstPerson && (pl.transform.position - Pos).sqrMagnitude < 110f * 110f && Random.value < 0.3f) secAim[k] = pl.transform.position;
                else
                {
                    StationSection t = Pick(ModuleType.Defense, ModuleType.Interceptor, ModuleType.Core);
                    secAim[k] = t != null ? t.Center : station.transform.position;
                }
                secLeft[k] = EnemyDefs.SecShots;
                secShot[k] = now + 0.8f;   // 먼저 돌려 겨눔
            }
            // 미사일 포드: 포드당 3발
            for (int k = 0; k < 2; k++)
            {
                if (partHp[PodR + k] <= 0f) continue;
                if (podLeft[k] == 0 && now >= nextPod[k]) { podLeft[k] = EnemyDefs.PodRockets; podNext[k] = now; nextPod[k] = now + EnemyDefs.PodEvery; }
                if (podLeft[k] > 0 && now >= podNext[k])
                {
                    podLeft[k]--;
                    podNext[k] = now + 0.25f;
                    StationSection t = Pick(ModuleType.Interceptor, ModuleType.Defense, ModuleType.Core);
                    Vector3 from = transform.TransformPoint(podFront[k]) + transform.up * podUp[k] + transform.right * Random.Range(-1.6f, 1.6f);
                    EnemyShot.LaunchRocket(station, from, t, EnemyDefs.RocketDamage * DmgMul, transform.up);
                }
            }
        }

        private int PickSweepGun()
        {
            bool r = partHp[MainR] > 0f && parts[MainR] != null, l = partHp[MainL] > 0f && parts[MainL] != null;
            if (r && l) return lastSweepGun == MainR ? MainL : MainR;
            return r ? MainR : l ? MainL : -1;
        }

        // 캐터펄트 한 기: 통로 뒤쪽 끝에서 함수 쪽 끝까지 가속 (기체가 직접 따라 탐)
        private void LaunchFighter()
        {
            launched++;
            nextLaunchShot = Time.time + EnemyDefs.WaveGap;
            rideStart = Time.time;
            Vector3 at = transform.TransformPoint(catA);
            var f = Spawn<EnemyInterceptor>(EnemyDefs.Fighter, station, at, transform.rotation, hpMul, DmgMul);
            f.Catapult(this, catA, catB, EnemyDefs.CatapultTime);
            fighters.Add(f);
            PixelFx.Play(PixelFx.Puff, at - transform.forward * 2f, Vector3.zero, 0.09f, null, 1.1f, 0.55f, new Color(0.85f, 0.88f, 0.92f), -transform.forward * 4f + transform.up * 2f);
        }

        protected override void Update()
        {
            base.Update();
            if (station == null || hp <= 0f) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            float now = Time.time;
            Vector3 c = station.transform.position;
            bool live = !station.Dead;
            TetherPlayer pl = TetherPlayer.Main;
            bool plNear = live && inRange && pl != null && pl.FirstPerson && (pl.transform.position - Pos).sqrMagnitude < EnemyDefs.CiwsRange * EnemyDefs.CiwsRange;

            // 포탑 조준: 스윕 주포 · 부포(겨눈 곳) · CIWS(가까운 1인칭 플레이어) · 나머지는 정거장 쪽으로 천천히
            Vector3 sweepP = sweepState == 2 ? Vector3.Lerp(sweepA, sweepB, Mathf.Clamp01(sweepT)) : sweepState == 1 ? sweepA : c;
            for (int t = 0; t < 8; t++)
            {
                int i = MainR + t;
                Rig r = rigs[t];
                if (r == null || partHp[i] <= 0f) continue;
                if (i == sweepGun && sweepState != 0) Aim(r, sweepP, sweepState == 2 ? 120f : 40f, dt);
                else if (i >= SecFR && i <= SecAL && secLeft[i - SecFR] > 0) Aim(r, secAim[i - SecFR], 60f, dt);
                else if (i >= CiwsR && plNear) Aim(r, pl.transform.position, 140f, dt);
                else Aim(r, c, 25f, dt);
            }
            Sweep(dt, live, c);
            // 부포 발사
            for (int k = 0; k < 4; k++)
            {
                if (secLeft[k] <= 0) continue;
                if (partHp[SecFR + k] <= 0f || !live) { secLeft[k] = 0; continue; }
                if (now < secShot[k]) continue;
                secLeft[k]--;
                secShot[k] = now + 0.35f;
                Vector3 mz = Muzzle(SecFR + k);
                EnemyShot.Bolt(station, mz, (secAim[k] + Random.insideUnitSphere * 1.5f) - mz, EnemyDefs.SecDamage * DmgMul, 2.4f);
                PixelFx.Play(PixelFx.MuzzleFlash, mz, secAim[k] - mz, 0.05f, null, 1.4f, 1f, new Color(1f, 0.7f, 0.5f));
            }
            // CIWS: 가까운 1인칭 플레이어에 6연사
            for (int k = 0; k < 2; k++)
            {
                if (partHp[CiwsR + k] <= 0f || !plNear) { ciwsLeft[k] = 0; continue; }
                if (ciwsLeft[k] == 0 && now >= nextCiws[k]) { ciwsLeft[k] = EnemyDefs.CiwsBurst; ciwsShot[k] = now + 0.3f; nextCiws[k] = now + EnemyDefs.CiwsEvery; }
                if (ciwsLeft[k] > 0 && now >= ciwsShot[k])
                {
                    ciwsLeft[k]--;
                    ciwsShot[k] = now + 0.11f;
                    Vector3 mz = Muzzle(CiwsR + k);
                    Vector3 lead = pl.transform.position + pl.Velocity * (Vector3.Distance(mz, pl.transform.position) / EnemyDefs.BoltSpeed);
                    EnemyShot.Bolt(station, mz, (lead + Random.insideUnitSphere * 1.4f) - mz, EnemyDefs.CiwsDamage * DmgMul, 2f);
                }
            }
            CatapultLights(now);
            Damaged(now);
            // 2페이즈: 본체 50% 이하
            if (!reactorOpen && hp <= maxHp * 0.5f) OpenReactor();
            if (reactorT >= 0f && reactorT < 1f)
            {
                reactorT = Mathf.Min(1f, reactorT + dt / 2.5f);
                float e = Mathf.SmoothStep(0f, 1f, reactorT);
                if (shutter != null)
                {
                    float s = Mathf.Lerp(1f, 0.06f, Mathf.Clamp01(reactorT * 2f));
                    shutter.localScale = new Vector3(shutterScale.x, shutterScale.y * s, shutterScale.z);
                    Bounds bb = shutter.GetComponent<MeshFilter>().sharedMesh.bounds;
                    shutter.localPosition = shutterFrom + Vector3.up * (bb.extents.y * (1f - s));
                }
                if (reactor != null) reactor.localPosition = Vector3.Lerp(reactorFrom, reactorTo, Mathf.Clamp01((e - 0.3f) / 0.7f));
            }
        }

        // 스윕 빔: 예고선(깜빡임) → 1.2초 동안 A → B를 훑음, 닿는 모듈에 초당 150/1.2 (방어막·탄막 소거장은 모듈 피해에서 감쇄)
        private void Sweep(float dt, bool live, Vector3 c)
        {
            bool gunUp = partHp[sweepGun] > 0f;
            Vector3 sweepP = sweepState == 2 ? Vector3.Lerp(sweepA, sweepB, Mathf.Clamp01(sweepT)) : sweepState == 1 ? sweepA : c;
            Vector3 mz = Muzzle(sweepGun);
            bool warn = live && sweepState == 1 && gunUp;
            warnA.enabled = warnB.enabled = warnLine.enabled = warn && Mathf.Repeat(Time.time, 0.3f) < 0.2f;
            if (warn)
            {
                warnA.SetPosition(0, mz); warnA.SetPosition(1, sweepA);
                warnB.SetPosition(0, mz); warnB.SetPosition(1, sweepB);
                warnLine.SetPosition(0, sweepA); warnLine.SetPosition(1, sweepB);
            }
            bool firing = live && sweepState == 2 && gunUp;
            beam.enabled = beamCore.enabled = firing;
            if (!firing) return;
            sweepT += dt / EnemyDefs.SweepTime;
            Vector3 dir = (sweepP - mz).normalized;
            Vector3 end = sweepP + dir * 25f;
            if (Physics.Raycast(mz, dir, out RaycastHit h, Vector3.Distance(mz, end), GB.StationMask, QueryTriggerInteraction.Ignore))
            {
                end = h.point;
                StationSection s = h.collider.GetComponentInParent<StationSection>();
                if (s != null && s.State != SectionState.Lost) s.Damage(EnemyDefs.SweepDamage / EnemyDefs.SweepTime * dt * DmgMul, h.point, dir, 1.2f);
                if (Time.time >= nextSweepFx)
                {
                    nextSweepFx = Time.time + 0.05f;
                    PixelFx.Play(PixelFx.Hit, h.point, -dir + Random.insideUnitSphere * 0.5f, 0.05f, null, 1.2f, 1f, new Color(1f, 0.7f, 0.75f));
                    if (Random.value < 0.3f) GrayboxFx.Burst(h.point, 0.8f, new Color(1f, 0.55f, 0.6f));
                }
            }
            TetherPlayer pl = TetherPlayer.Main;
            if (!sweepHitPlayer && pl != null && SegDist(mz, end, pl.transform.position) < 1.6f) { sweepHitPlayer = true; pl.TakeHit(EnemyDefs.SweepPlayerHit * DmgMul, end); }
            float wob = 1f + Mathf.Sin(Time.time * 60f) * 0.15f;
            beam.startWidth = beam.endWidth = 1.8f * wob;
            beam.SetPosition(0, mz); beam.SetPosition(1, end);
            beamCore.SetPosition(0, mz); beamCore.SetPosition(1, end);
            if (sweepT >= 1f) StopSweep();
        }

        private void StopSweep()
        {
            sweepState = 0;
            nextSweep = Time.time + EnemyDefs.SweepEvery;
            beam.enabled = beamCore.enabled = warnA.enabled = warnB.enabled = warnLine.enabled = false;
        }

        // 유도등: 사출 중이면 기체 자리(가속 = 시간²)를 따라 밝은 칸 4개가 앞으로, 편대 대기 중이면 전체가 깜빡임
        private void CatapultLights(float now)
        {
            if (catLights == null) return;
            float s = (now - rideStart) / EnemyDefs.CatapultTime;
            bool ride = s >= 0f && s <= 1.1f;
            float head = s * s;
            bool ready = launching && !ride && Mathf.Repeat(now, 0.5f) < 0.25f;
            for (int i = 0; i < catLights.Length; i++)
            {
                Renderer r = catLights[i];
                if (r == null) continue;
                float u = (i + 0.5f) / catLights.Length;
                bool hot = ride ? u <= head + 0.04f && u > head - 0.22f : ready;
                Material want = hot ? catHot : catDim;
                if (r.sharedMaterial != want) r.sharedMaterial = want;
            }
        }

        // 다친 부위: 50% 아래 연기, 25% 아래 불티 · 부서진 자리(fires)는 계속 불·연기
        private void Damaged(float now)
        {
            for (int i = 0; i < NParts; i++)
            {
                float h = PartHp01(i);
                if (h <= 0f || h >= 0.5f || now < nextSmoke[i]) continue;
                nextSmoke[i] = now + (h < 0.25f ? 0.25f : 0.5f) * Random.Range(0.7f, 1.3f);
                if (!PartPoint(i, out Vector3 p)) continue;
                Vector3 up = transform.up;
                float sz = (i <= Engine ? 3.2f : 1.8f) * Random.Range(0.8f, 1.3f);
                PixelFx.Play(PixelFx.Puff, p, Vector3.zero, sz / 36f, null, Random.Range(0.45f, 0.65f), 0.8f, Smoke * Random.Range(0.85f, 1.1f), up * Random.Range(1.5f, 3f) + Random.insideUnitSphere * 0.6f + vel);
                if (h < 0.25f)
                {
                    GrayboxFx.Line(p, p + (up + Random.insideUnitSphere * 0.8f) * 1.6f, new Color(1f, 0.75f, 0.3f), 0.08f, 0.08f);
                    if (Random.value < 0.4f) PixelFx.Play(PixelFx.Hit, p, up + Random.insideUnitSphere * 0.6f, 0.03f, null, 1.3f, 1f, new Color(1f, 0.7f, 0.4f));
                }
            }
            if (fires.Count == 0 || now < nextFire) return;
            nextFire = now + Random.Range(0.08f, 0.16f);
            Vector3 f = transform.TransformPoint(fires[Random.Range(0, fires.Count)] + Random.insideUnitSphere * 1.2f);
            Vector3 n = transform.up;
            if (Random.value < 0.65f)
                PixelFx.Play(PixelFx.Flame, f, n, Random.Range(1.2f, 2.2f) / 26f, null, Random.Range(0.85f, 1.25f), 1f, Random.value < 0.5f ? Color.white : new Color(1f, 0.85f, 0.7f), n * Random.Range(0.4f, 1f) + vel, 0f, 90f);
            else
                PixelFx.Play(PixelFx.Puff, f, Vector3.zero, Random.Range(2.5f, 4f) / 36f, null, Random.Range(0.45f, 0.6f), 0.85f, Smoke, n * Random.Range(1.5f, 3f) + vel);
        }

        private static readonly Color Smoke = new Color(0.4f, 0.38f, 0.38f);

        // 부위 위 한 점 (렌더러 하나를 골라 그 범위 안)
        private bool PartPoint(int i, out Vector3 p)
        {
            p = transform.position;
            Renderer[] rs = partRends[i];
            if (rs == null || rs.Length == 0) return false;
            for (int k = 0; k < 4; k++)
            {
                Renderer r = rs[Random.Range(0, rs.Length)];
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                Bounds b = r.bounds;
                p = b.center + Vector3.Scale(b.extents, new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(-0.8f, 0.8f), Random.Range(-0.8f, 0.8f)));
                return true;
            }
            return false;
        }

        private Vector3 PartCenter(int i)
        {
            Renderer[] rs = partRends[i];
            bool any = false;
            var b = new Bounds();
            if (rs != null)
                foreach (Renderer r in rs)
                {
                    if (r == null || !r.enabled) continue;
                    if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                }
            return any ? b.center : parts[i] != null ? parts[i].transform.position : transform.position;
        }

        private Vector3 Muzzle(int part)
        {
            Rig r = part >= MainR && part <= CiwsL ? rigs[part - MainR] : null;
            if (r == null || r.muzzles.Count == 0) return parts[part] != null ? parts[part].transform.position + transform.up * 2f : transform.position;
            Vector3 m = Vector3.zero;
            foreach (Transform t in r.muzzles) m += t.position;
            return m / r.muzzles.Count + r.pitch.forward * 1.2f;
        }

        // 포탑을 target 쪽으로: 받침은 붙은 면 위에서 좌우만, 포신은 그 면에서 0~85° (v046 아래 매달린 포탑은 면 = 선체 밑, 위 = 아래)
        private void Aim(Rig r, Vector3 target, float degPerSec, float dt)
        {
            if (r.yaw == null || !r.yaw.gameObject.activeInHierarchy) return;
            Vector3 up = r.down ? -transform.up : transform.up;
            Vector3 to = target - r.yaw.position;
            Vector3 flat = Vector3.ProjectOnPlane(to, up);
            if (flat.sqrMagnitude > 0.01f) r.yaw.rotation = Quaternion.RotateTowards(r.yaw.rotation, Quaternion.LookRotation(flat, up), degPerSec * dt);
            float elev = Mathf.Clamp(Mathf.Atan2(Vector3.Dot(to, up), flat.magnitude) * Mathf.Rad2Deg, 0f, 85f);
            r.pitch.localRotation = Quaternion.RotateTowards(r.pitch.localRotation, Quaternion.Euler(-elev, 0f, 0f), degPerSec * dt);
        }

        private void OpenReactor()
        {
            if (reactorOpen) return;
            reactorOpen = true;
            reactorT = 0f;
            LastPartText = "2페이즈 · 중앙 반응로 노출 (약점 ×2.5)";
            LastPartTime = Time.time;
            if (reactor != null)
                foreach (Collider c in reactor.GetComponentsInChildren<Collider>(true)) { Weakpoint w = MakeWeak(c.gameObject, -1); w.Mul = EnemyDefs.ReactorWeak; }
            Vector3 at = reactor != null ? reactor.position : transform.position;
            PixelFx.Play(PixelFx.Starburst, at, Vector3.zero, 0.2f, null, 1f, 1f, new Color(1f, 0.55f, 0.65f));
        }

        // 반응로(약점): 장갑 무시 × 약점 배율 2.5 (무기 약점 배율과 곱)
        public override bool HitFp(float dmg, Collider col, Vector3 from, WeaponDef w)
        {
            Weakpoint wp = col != null ? col.GetComponent<Weakpoint>() : null;
            if (wp != null && wp.Owner == this && wp.Part < 0 && reactorOpen) return TakeDamage(dmg * w.WeakMul(EnemyDefs.ReactorWeak));
            return base.HitFp(dmg, col, from, w);
        }

        // 정거장 포탑: 본체 + 쏜 쪽에서 가장 가까운 살아 있는 부위에 30% 더
        public override bool HitFrom(float dmg, Vector3 from, TechNode n)
        {
            if (base.HitFrom(dmg, from, n)) return true;
            int best = -1;
            float bd = float.MaxValue;
            for (int i = 0; i < NParts; i++)
            {
                if (partHp[i] <= 0f || parts[i] == null) continue;
                float d = (PartCenter(i) - from).sqrMagnitude;
                if (d < bd) { bd = d; best = i; }
            }
            return best >= 0 && HitPart(best, dmg * EnemyDefs.BossSpill);
        }

        protected override bool HitPart(int i, float dmg)
        {
            if (i < 0 || i >= NParts || partHp[i] <= 0f || hp <= 0f) return false;
            partHp[i] -= dmg;
            if (partHp[i] > 0f) return false;
            return KillPart(i, true);
        }

        // 부위 파괴: 연쇄 폭발 + 부위별 연출. bonus = 본체 피해 (선체와 함께 날아간 무장은 없음)
        private bool KillPart(int i, bool bonus)
        {
            partHp[i] = 0f;
            Vector3 at = PartCenter(i);
            float big = i <= Engine ? 2.2f : 1f;
            GrayboxFx.Burst(at, 3.5f * big, new Color(1f, 0.6f, 0.4f));
            PixelFx.Play(PixelFx.Explosion, at, Vector3.zero, 0.12f * big * WeaponFx.Scale, null, 1f, 1f, Color.white);
            PixelFx.Play(PixelFx.Blast, at + Random.insideUnitSphere * 2f * big, Vector3.zero, 0.09f * big, null, 1f);
            if (i == sweepGun && sweepState != 0) StopSweep();
            if (i >= SecFR && i <= SecAL) secLeft[i - SecFR] = 0;
            if (i == PodR || i == PodL) podLeft[i - PodR] = 0;
            if (i >= MainR && i <= CiwsL) BlowTurret(i);
            else if (i == PodR || i == PodL) { BlowOff(parts[i], 6f); parts[i] = null; }
            else if (i == HullR || i == HullL) BreakHull(i);
            else if (i == Engine) KillEngine();
            if (bonus) { LastPartText = $"{Names[i]} 파괴"; LastPartTime = Time.time; }
            if (!bonus) return false;
            bool kill = TakeDamage(Bonus(i));
            if (!kill && partHp[HullR] <= 0f && partHp[HullL] <= 0f) OpenReactor();
            return kill;
        }

        // 포탑: 받침은 그을려 남아 불타고, 포탑은 날아감
        private void BlowTurret(int i)
        {
            Rig r = rigs[i - MainR];
            if (r != null && r.barbette != null)
            {
                Scorch(r.barbette);
                fires.Add(transform.InverseTransformPoint(r.barbette.position));
            }
            BlowOff(parts[i], i <= MainL ? 5f : 7f);
            parts[i] = null;
        }

        // 부위를 떼어 돌며 날려 보냄 (조금 뒤 불붙어 타 없어짐 → 큰 덩어리가 오래 떠다니지 않게)
        private void BlowOff(GameObject g, float speed)
        {
            if (g == null) return;
            Transform t = g.transform;
            foreach (Collider c in t.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (Weakpoint w in t.GetComponentsInChildren<Weakpoint>(true)) Destroy(w);
            t.SetParent(null, true);
            var wb = g.AddComponent<WreckBurn>();
            wb.velocity = vel + transform.up * speed + Random.insideUnitSphere * speed * 0.4f;
            wb.spin = Random.insideUnitSphere * 140f;
            wb.drag = 0.1f;
            wb.maxAge = Random.Range(6f, 10f);
        }

        // 선체: 그쪽 무장도 함께 터지고, 선체는 넓은 판재 잔해로 갈라져 흩어짐. 안쪽 끊긴 자리에 불
        private void BreakHull(int i)
        {
            int side = i == HullR ? 0 : 1;
            int f0 = fires.Count;
            for (int k = MainR; k < NParts; k++) if (SideOfPart(k) == side && partHp[k] > 0f) KillPart(k, false);
            if (fires.Count > f0) fires.RemoveRange(f0, fires.Count - f0);   // 받침도 선체와 같이 날아감
            GameObject g = parts[i];
            if (g == null) return;
            var b = new Bounds();
            bool any = false;
            foreach (Renderer r in partRends[i])
            {
                if (r == null) continue;
                Bounds lb = LocalBounds(r);
                if (!any) { b = lb; any = true; } else b.Encapsulate(lb);
            }
            if (any)
            {
                for (int k = 0; k < 6; k++)
                {
                    Vector3 p = new Vector3(Random.Range(b.min.x, b.max.x), Random.Range(b.min.y, b.max.y), Mathf.Lerp(b.min.z, b.max.z, (k + 0.5f) / 6f));
                    Vector3 w = transform.TransformPoint(p);
                    PixelFx.Play(k % 2 == 0 ? PixelFx.Blast : PixelFx.Explosion, w, Vector3.zero, Random.Range(0.1f, 0.18f), null, Random.Range(0.7f, 1.1f));
                }
                float inner = side == 0 ? b.min.x : b.max.x;   // 우현은 +x 쪽 → 안쪽 = min.x
                for (int k = 0; k < 4; k++) fires.Add(new Vector3(inner, Random.Range(b.min.y, b.max.y), Mathf.Lerp(b.min.z, b.max.z, (k + 0.5f) / 4f)));
            }
            ShardFx.Plates(g.transform, vel, transform.position, EnemyDefs.HullPlates, 3f, EnemyDefs.BossWreckAge);
            Destroy(g);
            parts[i] = null;
            partRends[i] = new Renderer[0];
        }

        private Bounds LocalBounds(Renderer r)
        {
            Bounds wb = r.bounds;
            Vector3 c = transform.InverseTransformPoint(wb.center);
            return new Bounds(c, wb.size * 0.7f);
        }

        // 엔진: 분사구 불빛이 꺼지고 그을림 · 꼬리에 불, 속도 절반
        private void KillEngine()
        {
            foreach (Renderer r in nozzleGlows) if (r != null) r.enabled = false;
            GameObject g = parts[Engine];
            if (g != null)
            {
                foreach (Transform t in g.GetComponentsInChildren<Transform>(true))
                    if (t.name.StartsWith("Stern_Nozzle") || t.name.StartsWith("Stern_EnginePlate")) Scorch(t);
                foreach (Weakpoint w in g.GetComponentsInChildren<Weakpoint>(true)) Destroy(w);   // 이제 본체로 맞음
                foreach (Transform t in g.GetComponentsInChildren<Transform>(true))
                    if (t.name.StartsWith("Stern_Nozzle_")) fires.Add(transform.InverseTransformPoint(t.position));
            }
            for (int k = 0; k < 4; k++)
            {
                Vector3 p = transform.TransformPoint(new Vector3(Random.Range(model.min.x, model.max.x) * 0.6f, Random.Range(model.min.y, model.center.y), model.min.z + Random.Range(2f, 8f)));
                PixelFx.Play(k % 2 == 0 ? PixelFx.Blast : PixelFx.Explosion, p, Vector3.zero, Random.Range(0.1f, 0.16f), null, Random.Range(0.7f, 1.1f));
            }
        }

        // 그을림: 렌더러 색을 검게 (재질은 그대로, 속성 블록)
        private static void Scorch(Transform t)
        {
            var mpb = new MaterialPropertyBlock();
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
            {
                if (r is LineRenderer || r is TrailRenderer) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetColor("_BaseColor", new Color(0.16f, 0.15f, 0.15f));
                r.SetPropertyBlock(mpb);
            }
        }

        protected override void OnDie()
        {
            foreach (EnemyInterceptor f in fighters) if (f != null && f.Alive) f.SelfDestruct();
            fighters.Clear();
            // 함체 곳곳이 연쇄로 터짐
            for (int i = 0; i < 12; i++)
            {
                Vector3 p = transform.TransformPoint(new Vector3(Random.Range(model.min.x, model.max.x), Random.Range(model.min.y, model.max.y), Random.Range(model.min.z, model.max.z)) * 0.8f);
                PixelFx.Play(i % 2 == 0 ? PixelFx.Blast : PixelFx.Explosion, p, Vector3.zero, Random.Range(0.12f, 0.22f), null, Random.Range(0.7f, 1.1f));
            }
        }

        // 처치: 큰 조각은 넓은 판재 잔해로 (쏘면 부서짐)
        protected override void Shatter() => ShardFx.Plates(transform, Velocity, transform.position, EnemyDefs.DeathPlates, 3f, EnemyDefs.BossWreckAge);

        private static float SegDist(Vector3 a, Vector3 b, Vector3 p)
        {
            Vector3 ab = b - a;
            float t = ab.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector3.Distance(a + ab * t, p);
        }
    }

    // v042 EN06-A 함재 요격기: 순항 15 m/s → 표적 35m 안에서 10 m/s로 늦추며 PR04 플라즈마 5연발 (각 9, 45 m/s)
    //  → 옆·바깥으로 빠져 선회 → 다시 접근. 표적: 1인칭 플레이어가 가까우면 가끔 플레이어, 아니면 요격·방어 모듈(없으면 코어)
    //  모함이 격침되면 자폭. 보상 없음 · 경장갑(K-44 ×1.2). 탄막(PR04)은 방어 모듈이 막음
    //  v043 사출: 배틀크루저 중앙 발사 통로(캐터펄트)를 따라 1.4초 가속(모함 기준 자리) → 함수로 튀어 나와 순항 속도로 줄며 정거장 쪽으로 기수를 듦
    //  v043 분사 꼬리 길이 절반 (1.4 → 0.7m, 꼬리처럼 길어 보이지 않게)
    public class EnemyInterceptor : Enemy
    {
        public override string Status => state == 0 ? "발진" : state == 2 ? "소사" : state == 3 ? "이탈" : "접근";

        private static readonly Color Trail = new Color(1f, 0.62f, 0.25f);
        private EnemyBattlecruiser mother;
        private bool hadMother, hunting;
        private int state = 1, shotsLeft;   // 0 캐터펄트 · 1 접근 · 2 소사 · 3 이탈 · 4 사출 직후
        private float stateEnd, nextShot, nextTrail, rideT, rideTime = 1.4f;
        private Vector3 launchVel, breakDir, rideA, rideB;
        private StationSection target;
        private readonly List<Vector3> guns = new List<Vector3>();
        private Vector3 tail = new Vector3(0f, 0f, -2f);
        private int gunIdx;

        // v043 캐터펄트: 모함 기준 a → b를 time초 동안 가속(거리 ∝ 시간²)
        public void Catapult(EnemyBattlecruiser m, Vector3 a, Vector3 b, float time)
        {
            mother = m;
            hadMother = m != null;
            rideA = a;
            rideB = b;
            rideTime = Mathf.Max(0.3f, time);
            rideT = 0f;
            state = 0;
        }

        protected override void Build()
        {
            List<GameObject> ps = ModelParts();
            if (ps != null)
            {
                foreach (GameObject p in ps) if (p.name.StartsWith("Prong_CannonBarrel")) guns.Add(p.transform.localPosition + Vector3.forward * 0.25f);
                Bounds b = PartBounds(ps, p => true);
                tail = new Vector3(0f, b.center.y, b.min.z);
            }
            else
            {
                SBlk("Body", Vector3.zero, new Vector3(0.9f, 0.6f, 3.6f), Hull.Skin.ExtArmor, SkinHull, null, true);
                for (int s = -1; s <= 1; s += 2) SBlk("Prong", new Vector3(s * 0.9f, 0f, 0.6f), new Vector3(0.3f, 0.3f, 3f), Hull.Skin.Bolted, SkinStripe, null, true);
            }
            if (guns.Count == 0) guns.Add(new Vector3(0f, 0f, 2f));
        }

        public void SelfDestruct()
        {
            if (hp <= 0f) return;
            hp = 0f;
            GrayboxFx.Burst(transform.position, 1.2f, Def.Color);
            PixelFx.Play(PixelFx.Explosion, transform.position, Vector3.zero, 0.04f * WeaponFx.Scale, null, 1f, 1f, Color.white);
            Destroy(gameObject);
        }

        private Vector3 Aim()
        {
            TetherPlayer pl = TetherPlayer.Main;
            if (hunting && pl != null) return pl.transform.position;
            if (target == null || target.State == SectionState.Lost) target = Pick(ModuleType.Interceptor, ModuleType.Defense, ModuleType.Core);
            return target != null ? target.Center : station.transform.position;
        }

        private void NewRun()
        {
            TetherPlayer pl = TetherPlayer.Main;
            hunting = pl != null && pl.FirstPerson && (pl.transform.position - Pos).sqrMagnitude < 90f * 90f && Random.value < 0.35f;
            target = null;
            if (!hunting)
            {
                // 모듈 중 무작위 (요격·방어 먼저)
                var pool = new List<StationSection>();
                foreach (StationSection s in station.Sections)
                    if (s != null && s.State != SectionState.Lost && (s.Type == ModuleType.Interceptor || s.Type == ModuleType.Defense)) pool.Add(s);
                target = pool.Count > 0 ? pool[Random.Range(0, pool.Count)] : station.Core;
            }
            state = 1;
        }

        protected override Vector3 Think(float dt)
        {
            if (hadMother && (mother == null || !mother.Alive)) { SelfDestruct(); return Vector3.zero; }
            float now = Time.time;
            Vector3 p = Pos, c = station.transform.position;
            Vector3 v;
            switch (state)
            {
                case 0:   // 캐터펄트: 통로 바닥을 따라 가속 (모함과 같이 돎)
                {
                    if (mother == null) { state = 4; stateEnd = now + 1f; return launchVel; }
                    rideT += dt / rideTime;
                    float s = Mathf.Clamp01(rideT);
                    Transform mt = mother.transform;
                    Vector3 want = mt.TransformPoint(Vector3.Lerp(rideA, rideB, s * s));
                    rb.MoveRotation(mt.rotation);
                    if (rideT >= 1f)
                    {
                        state = 4;
                        stateEnd = now + 1.3f;
                        launchVel = mt.forward * (2f * Vector3.Distance(rideA, rideB) / rideTime) + mt.up * 3f + mother.Velocity;
                        PixelFx.Play(PixelFx.Puff, p, Vector3.zero, 0.06f, null, 1.3f, 0.5f, new Color(0.9f, 0.92f, 0.95f), -mt.forward * 3f);
                        PixelFx.Play(PixelFx.Hit, p, mt.forward, 0.05f, null, 1.2f, 1f, new Color(1f, 0.8f, 0.5f));
                    }
                    return (want - p) / Mathf.Max(1e-4f, dt);   // 정거장 밀어내기·기수 돌리기·꼬리 없음
                }
                case 4:   // 사출 직후: 빠르게 튀어 나와 순항 속도로 줄며 정거장 쪽으로
                    launchVel = Vector3.MoveTowards(launchVel, (launchVel.normalized + (c - p).normalized * 0.8f).normalized * Def.Speed, 30f * dt);
                    v = launchVel;
                    if (now >= stateEnd) NewRun();
                    break;
                case 2:   // 소사: 늦추며 5연발
                {
                    Vector3 aim = Aim();
                    Vector3 to = aim - p;
                    v = to.normalized * EnemyDefs.FighterAttack;
                    if (now >= nextShot && shotsLeft > 0)
                    {
                        shotsLeft--;
                        nextShot = now + 0.14f;
                        Vector3 from = transform.TransformPoint(guns[gunIdx++ % guns.Count]);
                        EnemyShot.Plasma(station, from, (aim - from) + Random.insideUnitSphere * 0.8f, EnemyDefs.PlasmaDamage * DmgMul);
                    }
                    if (shotsLeft <= 0 || to.magnitude < 12f)
                    {
                        state = 3;
                        Vector3 outward = (p - c).sqrMagnitude > 0.01f ? (p - c).normalized : Vector3.up;
                        breakDir = (Vector3.Cross(to.normalized, Random.onUnitSphere).normalized + outward * 1.2f).normalized;
                        stateEnd = now + Random.Range(2.5f, 3.5f);
                    }
                    break;
                }
                case 3:   // 이탈: 옆·바깥으로 빠짐
                    v = breakDir * Def.Speed;
                    if (now >= stateEnd) NewRun();
                    break;
                default:  // 접근
                {
                    Vector3 to = Aim() - p;
                    v = to.normalized * Def.Speed;
                    if (to.magnitude < EnemyDefs.FighterEngage) { state = 2; shotsLeft = EnemyDefs.PlasmaBurst; nextShot = now + 0.1f; }
                    break;
                }
            }
            // 정거장에 부딪히지 않게 (모듈 끝 + 6m 안이면 바깥으로 밀어냄)
            Vector3 off = p - c;
            float keep = station.Extent + 6f;
            if (off.sqrMagnitude < keep * keep && off.sqrMagnitude > 0.01f) v += off.normalized * Def.Speed * (1f - off.magnitude / keep) * 2f;
            Face(v, 220f);
            if (now >= nextTrail && v.sqrMagnitude > 1f)
            {
                nextTrail = now + 0.04f;
                Vector3 tp = transform.TransformPoint(tail);
                GrayboxFx.Line(tp, tp - v.normalized * 0.7f, Trail, 0.22f, 0.06f);
            }
            return v;
        }
    }

    // 적 투사체: PR01 소총탄(1 HP, 55 m/s, 8) · PR02 유도 미사일(20 HP, 28 m/s, 반경 3m 35) · v042 PR04 플라즈마(1 HP, 45 m/s, 9)
    //  - 방어 모듈 몫: CIWS·레이저·미사일이 PR02를 가장 먼저 노림, 감속장에 느려짐, 전기장에 터짐, 탄막 소거장이 지움
    public class EnemyShot : Debris
    {
        public override TargetKind Kind => TargetKind.Projectile;
        public override Vector3 Velocity => vel;
        public override bool Threat => hp > 0f;
        public override string Label => rocket ? "적 미사일" : plasma ? "적 플라즈마" : "적 탄";
        public bool Rocket => rocket;

        private bool rocket, plasma;
        private Vector3 vel, baseVel, aim;
        private float dmg, life;
        private StationSection target;
        private static Material boltMat, rocketMat, plasmaMat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetShotStatics() { boltMat = rocketMat = plasmaMat = null; }

        // v042 PR04 플라즈마 (EN06-A): 분홍빛 짧은 탄, 45 m/s
        public static EnemyShot Plasma(Station st, Vector3 from, Vector3 dir, float damage)
        {
            if (plasmaMat == null) plasmaMat = GB.Unlit(new Color(1f, 0.6f, 0.68f));
            dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.forward;
            GameObject go = GB.Prim(PrimitiveType.Cube, "PR04", null, from, new Vector3(0.22f, 0.22f, 1.1f), plasmaMat, Quaternion.LookRotation(dir).eulerAngles, false);
            go.layer = GB.DebrisLayer;
            var s = go.AddComponent<EnemyShot>();
            s.station = st;
            s.plasma = true;
            s.baseVel = s.vel = dir * EnemyDefs.PlasmaSpeed;
            s.dmg = damage;
            s.hp = s.maxHp = 1f;
            s.life = 2.5f;
            s.Size = 0.35f;
            s.burstColor = new Color(1f, 0.65f, 0.72f);
            return s;
        }

        public static EnemyShot Bolt(Station st, Vector3 from, Vector3 dir, float damage, float life = 1.5f)
        {
            if (boltMat == null) boltMat = GB.Unlit(new Color(1f, 0.45f, 0.3f));
            dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.forward;
            GameObject go = GB.Prim(PrimitiveType.Cube, "PR01", null, from, new Vector3(0.1f, 0.1f, 0.8f), boltMat, Quaternion.LookRotation(dir).eulerAngles, false);
            go.layer = GB.DebrisLayer;
            var s = go.AddComponent<EnemyShot>();
            s.station = st;
            s.baseVel = s.vel = dir * EnemyDefs.BoltSpeed;
            s.dmg = damage;
            s.hp = s.maxHp = 1f;
            s.life = life;
            s.Size = 0.3f;
            s.burstColor = new Color(1f, 0.6f, 0.4f);
            return s;
        }

        public static EnemyShot LaunchRocket(Station st, Vector3 from, StationSection target, float damage, Vector3 launchUp)
        {
            if (rocketMat == null) rocketMat = GB.Lit(new Color(0.85f, 0.3f, 0.25f));
            GameObject go = GB.Prim(PrimitiveType.Cube, "PR02", null, from, new Vector3(0.4f, 0.4f, 1.2f), rocketMat, default, true);
            go.layer = GB.DebrisLayer;
            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            var s = go.AddComponent<EnemyShot>();
            s.rb = body;
            s.rocket = true;
            s.station = st;
            s.target = target;
            s.aim = target != null ? target.Center : st.transform.position;
            s.baseVel = s.vel = (launchUp * 0.8f + (s.aim - from).normalized).normalized * EnemyDefs.RocketSpeed * 0.6f;
            s.dmg = damage;
            s.hp = s.maxHp = EnemyDefs.RocketHp;
            s.life = 9f;
            s.Size = 0.9f;
            s.burstColor = new Color(1f, 0.55f, 0.3f);
            return s;
        }

        protected override void FixedUpdate()
        {
            if (station == null || hp <= 0f) { if (hp <= 0f) return; Destroy(gameObject); return; }
            float dt = Time.fixedDeltaTime;
            life -= dt;
            Vector3 p = transform.position;
            if (life <= 0f) { if (rocket) Explode(p); else Destroy(gameObject); return; }
            if (rocket)
            {
                if (target != null && target.State != SectionState.Lost) aim = target.Center;
                baseVel = Vector3.RotateTowards(baseVel, (aim - p).normalized * EnemyDefs.RocketSpeed, 2.4f * dt, 30f * dt);
                if (Random.value < 0.5f) GrayboxFx.Puff(p, -vel * 0.05f, 0.4f, new Color(0.75f, 0.72f, 0.7f), 0.5f);
            }
            vel = baseVel * (1f - SlowNow);
            Vector3 step = vel * dt;
            float len = step.magnitude;
            if (len > 1e-5f && Physics.Raycast(p, step / len, out RaycastHit h, len + 0.3f, GB.StationMask, QueryTriggerInteraction.Ignore))
            {
                if (rocket) Explode(h.point);
                else { Section(h.collider)?.Damage(dmg, h.point, h.point - transform.position); GrayboxFx.Burst(h.point, 0.3f, burstColor); Destroy(gameObject); }
                return;
            }
            TetherPlayer pl = TetherPlayer.Main;
            if (pl != null && SegDist(p, p + step, pl.transform.position) < (rocket ? 1.2f : 0.7f))
            {
                if (rocket) Explode(p);
                else { pl.TakeHit(dmg, p); Destroy(gameObject); }
                return;
            }
            if (rocket && (aim - p).sqrMagnitude < 1f) { Explode(p); return; }
            if (rb != null) { rb.MovePosition(p + step); if (vel.sqrMagnitude > 0.01f) rb.MoveRotation(Quaternion.LookRotation(vel)); }
            else { transform.position = p + step; if (vel.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(vel); }
            if ((p - station.transform.position).sqrMagnitude > 220f * 220f) Destroy(gameObject);
        }

        protected override void OnCollisionEnter(Collision c) { }

        // 반경 3m 안 모듈마다 35 (방어막 감쇄는 모듈 Damage에서). 플레이어도 맞음
        private void Explode(Vector3 at)
        {
            hp = 0f;
            GrayboxFx.Burst(at, 1.6f, burstColor);
            PixelFx.Play(PixelFx.Explosion, at, Vector3.zero, 0.04f * WeaponFx.Scale, null, 1f, 1f, Color.white);
            var hitSecs = new HashSet<StationSection>();
            foreach (Collider col in Physics.OverlapSphere(at, EnemyDefs.RocketRadius, GB.StationMask, QueryTriggerInteraction.Ignore))
            {
                StationSection s = Section(col);
                if (s != null && hitSecs.Add(s)) { Vector3 cp = col is MeshCollider mc0 && !mc0.convex ? s.Center : col.ClosestPoint(at); s.Damage(dmg, cp, cp - at, 1.3f); }
            }
            TetherPlayer pl = TetherPlayer.Main;
            if (pl != null && (pl.transform.position - at).sqrMagnitude < EnemyDefs.RocketRadius * EnemyDefs.RocketRadius) pl.TakeHit(dmg, at);
            Destroy(gameObject);
        }

        private static StationSection Section(Collider c)
        {
            if (c == null) return null;
            StationSection s = c.GetComponentInParent<StationSection>();
            if (s != null) return s.State == SectionState.Lost ? null : s;
            ModuleSlot slot = c.GetComponentInParent<ModuleSlot>();
            if (slot == null) return null;
            return slot.Module != null ? slot.Module : slot.Station.Core;
        }

        private static float SegDist(Vector3 a, Vector3 b, Vector3 p)
        {
            Vector3 ab = b - a;
            float t = ab.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector3.Distance(a + ab * t, p);
        }
    }

    // v025 적 처치: 몸을 이루는 상자들이 떨어져 나가 돌며 흩어지고 작아지며 사라짐 (콜라이더·약점은 떼어 냄)
    // v043 큰 조각(가장 긴 변 3.5m · 둘째 변 2m 이상)은 큰 다면체 대신 넓은 판재 잔해(두께 0.28m, 쏘면 부서짐) + 부스러기로 → 떠다니며 시야를 덜 가림
    public static class ShardFx
    {
        public const float BigLong = 3.5f, BigMid = 2f, PlateThick = 0.28f, PlateMax = 9f;

        public static void Shatter(Transform root, Vector3 baseVel, float size) => Plates(root, baseVel, root.position, 8, Mathf.Clamp(size * 0.5f, 1f, 3f));

        // budget = 판재 최대 장수 (넘으면 큰 조각은 부스러기만). wreckAge > 0 = 중간 조각이 이 나이에 불붙어 사라짐 (보스 함체)
        public static void Plates(Transform root, Vector3 baseVel, Vector3 center, int budget, float push = 3f, float wreckAge = 0f)
        {
            MeshRenderer[] rs = root.GetComponentsInChildren<MeshRenderer>(false);
            int n = 0, plates = 0;
            foreach (MeshRenderer r in rs)
            {
                if (r == null || n >= 140) continue;
                Transform t = r.transform;
                MeshFilter mf = r.GetComponent<MeshFilter>();
                Mesh mesh = mf != null ? mf.sharedMesh : null;
                Vector3 sc = t.lossyScale;
                Vector3 ls = mesh != null ? Vector3.Scale(mesh.bounds.size, new Vector3(Mathf.Abs(sc.x), Mathf.Abs(sc.y), Mathf.Abs(sc.z))) : r.bounds.size;
                Vector3 wc = mesh != null ? t.TransformPoint(mesh.bounds.center) : r.bounds.center;
                Vector3 o = wc - center;
                o = o.sqrMagnitude > 1e-4f ? o.normalized : Random.onUnitSphere;
                float a = Mathf.Max(ls.x, Mathf.Max(ls.y, ls.z)), c = Mathf.Min(ls.x, Mathf.Min(ls.y, ls.z)), b = ls.x + ls.y + ls.z - a - c;
                n++;
                if (a >= BigLong && b >= BigMid)
                {
                    Material m = MainMat(r, mesh);
                    if (m != null && plates < budget)
                    {
                        int k = Mathf.Clamp(Mathf.RoundToInt(a * b / 45f), 1, 3);
                        for (int j = 0; j < k && plates < budget; j++, plates++) MakePlate(t, ls, m, wc, baseVel, o, push);
                    }
                    if (m != null) Chips(m, wc, ls, baseVel, o, 3);
                    r.enabled = false;
                    Object.Destroy(t.gameObject);
                    continue;
                }
                foreach (Collider col in t.GetComponents<Collider>()) Object.Destroy(col);
                foreach (Weakpoint wp in t.GetComponents<Weakpoint>()) Object.Destroy(wp);
                t.SetParent(null, true);
                var f = t.gameObject.AddComponent<WreckBurn>();   // v028 큰 조각은 물리 잔해(1분 → 해왕성으로 떨어지며 불탐), 작은 부스러기는 10초 안에 사라짐
                float big = Mathf.Max(1f, Mathf.Pow(Mathf.Abs(ls.x * ls.y * ls.z), 1f / 3f));
                f.velocity = baseVel * 0.8f + (o + Random.insideUnitSphere * 0.5f).normalized * (Random.Range(2f, 6f) * push / big);
                f.spin = Random.insideUnitSphere * (Random.Range(60f, 320f) / big);
                f.drag = 0.08f;
                if (wreckAge > 0f) f.maxAge = wreckAge * Random.Range(0.7f, 1.3f);
            }
        }

        // 하위 메시 중 삼각형이 가장 많은 재질 (판재 겉면)
        private static Material MainMat(Renderer r, Mesh mesh)
        {
            Material[] ms = r.sharedMaterials;
            if (ms == null || ms.Length == 0) return null;
            int best = 0;
            uint bn = 0;
            if (mesh != null)
                for (int s = 0; s < ms.Length && s < mesh.subMeshCount; s++)
                {
                    uint cnt = mesh.GetIndexCount(s);
                    if (cnt > bn && ms[s] != null) { bn = cnt; best = s; }
                }
            return ms[best];
        }

        // 판 한 장: 원래 조각의 넓은 두 변을 따라 (가장 짧은 변 = 두께), 크기 45~80% (9m까지), 조금 비틀어 돌며 바깥으로
        private static void MakePlate(Transform t, Vector3 ls, Material m, Vector3 wc, Vector3 baseVel, Vector3 o, float push)
        {
            int thin = ls.x <= ls.y && ls.x <= ls.z ? 0 : ls.y <= ls.z ? 1 : 2;
            Vector3 s = new Vector3(Part(ls.x), Part(ls.y), Part(ls.z));
            s[thin] = PlateThick;
            var go = new GameObject("HullPlate");
            go.layer = GB.DebrisLayer;
            Vector3 jitter = Vector3.Scale(ls * 0.25f, Random.insideUnitSphere);
            go.transform.SetPositionAndRotation(wc + t.rotation * jitter, t.rotation * Quaternion.Euler(Random.Range(-25f, 25f), Random.Range(-25f, 25f), Random.Range(-25f, 25f)));
            Mesh mesh = PlateMesh(s, ArtModel.TileOf(m));
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
            var wb = go.AddComponent<WreckBurn>();
            wb.velocity = baseVel * 0.8f + (o + Random.insideUnitSphere * 0.6f).normalized * Random.Range(1f, 2.6f) * push;
            wb.spin = Random.insideUnitSphere * Random.Range(10f, 40f);
            wb.drag = 0.06f;
            wb.ownMesh = mesh;
            float area = s.x * s.y * s.z / PlateThick;
            wb.plateHp = WreckBurn.PlateBaseHp + area * WreckBurn.PlateHpPerM2;
        }

        private static float Part(float v) => Mathf.Clamp(v * Random.Range(0.45f, 0.8f), 0.6f, PlateMax);

        // 부스러기: 작은 상자 (10초 안에 작아지며 사라짐)
        public static void Chips(Material m, Vector3 wc, Vector3 ls, Vector3 baseVel, Vector3 o, int k)
        {
            for (int i = 0; i < k; i++)
            {
                float c = Random.Range(0.25f, 0.55f);
                GameObject g = GB.Prim(PrimitiveType.Cube, "Chip", null, wc + Vector3.Scale(ls * 0.4f, Random.insideUnitSphere), Vector3.one * c, m, Random.insideUnitSphere * 180f, false);
                g.layer = GB.DebrisLayer;
                var wb = g.AddComponent<WreckBurn>();
                wb.velocity = baseVel * 0.8f + (o + Random.insideUnitSphere).normalized * Random.Range(3f, 7f);
                wb.spin = Random.insideUnitSphere * Random.Range(120f, 360f);
            }
        }

        // 얇은 상자 메시: 면마다 박스 UV (미터 ÷ 재질 텍스처 한 장 크기) + 무작위 시작점 → 판마다 다른 무늬
        private static readonly Vector3[] FaceN = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        public static Mesh PlateMesh(Vector3 size, Vector2 tile)
        {
            var v = new Vector3[24];
            var nm = new Vector3[24];
            var uv = new Vector2[24];
            var tr = new int[36];
            Vector3 h = size * 0.5f;
            Vector2 off = new Vector2(Random.value, Random.value);
            for (int f = 0; f < 6; f++)
            {
                Vector3 n = FaceN[f];
                Vector3 u = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.Cross(Vector3.up, n);
                Vector3 w = Vector3.Cross(n, u);
                for (int k = 0; k < 4; k++)
                {
                    float su = k == 1 || k == 2 ? 1f : -1f, sw = k >= 2 ? 1f : -1f;
                    Vector3 p = Vector3.Scale(n + u * su + w * sw, h);
                    v[f * 4 + k] = p;
                    nm[f * 4 + k] = n;
                    uv[f * 4 + k] = new Vector2(Vector3.Dot(p, u) / Mathf.Max(0.1f, tile.x), Vector3.Dot(p, w) / Mathf.Max(0.1f, tile.y)) + off;
                }
                // 앞면 = 밖: (0,1,2)의 외적이 n 쪽이 되게 순서를 맞춤
                int b0 = f * 4;
                bool cw = Vector3.Dot(Vector3.Cross(v[b0 + 1] - v[b0], v[b0 + 2] - v[b0]), n) > 0f;
                if (cw) { tr[f * 6] = b0; tr[f * 6 + 1] = b0 + 1; tr[f * 6 + 2] = b0 + 2; tr[f * 6 + 3] = b0; tr[f * 6 + 4] = b0 + 2; tr[f * 6 + 5] = b0 + 3; }
                else { tr[f * 6] = b0; tr[f * 6 + 1] = b0 + 2; tr[f * 6 + 2] = b0 + 1; tr[f * 6 + 3] = b0; tr[f * 6 + 4] = b0 + 3; tr[f * 6 + 5] = b0 + 2; }
            }
            var mesh = new Mesh { name = "HullPlate", vertices = v, normals = nm, uv = uv, triangles = tr };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
