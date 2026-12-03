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
        public Color Color;
    }

    public static class EnemyDefs
    {
        public static readonly EnemyDef Drone = new EnemyDef { Id = 1, Code = "EN01", Name = "교란 드론", WeakName = "렌즈", Hp = 45f, Speed = 11f, Reward = 4f, UnlockAt = 60f, WeakMul = 1.5f, Size = 0.9f, Color = new Color(0.95f, 0.8f, 0.3f) };
        public static readonly EnemyDef Boarder = new EnemyDef { Id = 2, Code = "EN02", Name = "외벽 침투병", WeakName = "추진팩", Hp = 140f, Speed = 8f, Reward = 10f, UnlockAt = 100f, WeakMul = 2.2f, Size = 1.3f, Color = new Color(0.95f, 0.45f, 0.3f) };
        public static readonly EnemyDef Cryo = new EnemyDef { Id = 3, Code = "EN03", Name = "냉각 제압정", WeakName = "질소 탱크", Hp = 320f, Speed = 6f, Reward = 18f, UnlockAt = 140f, WeakMul = 2.2f, FrontReduce = 0.6f, Size = 2.6f, Color = new Color(0.55f, 0.85f, 1f) };
        public static readonly EnemyDef Carrier = new EnemyDef { Id = 4, Code = "EN04", Name = "강습 수송선", WeakName = "엔진", Hp = 480f, Speed = 6.5f, Reward = 25f, UnlockAt = 180f, WeakMul = 2f, FrontReduce = 0.2f, Size = 3.2f, Color = new Color(0.78f, 0.78f, 0.82f) };
        public static readonly EnemyDef Gunship = new EnemyDef { Id = 5, Code = "EN05", Name = "궤도 포격함", WeakName = "부위", Hp = 1100f, Speed = 3.5f, Reward = 60f, UnlockAt = 240f, PartHp = 240f, Elite = true, Size = 10f, Color = new Color(1f, 0.38f, 0.35f) };
        public static readonly EnemyDef[] All = { Drone, Boarder, Cryo, Carrier, Gunship };

        // 행동 수치
        public const float DroneDps = 10f, DronePower = 15f;                         // 부착 1기당 피해·동력 수요
        public const float CutDps = 22f, WallSpeed = 4f, EngageRange = 20f, BurstRange = 18f, BurstEvery = 2f;
        public const float BoltDamage = 8f, BoltSpeed = 55f;                         // PR01
        public const float PackBlastR = 4f, PackBlastDmg = 60f;                      // 침투병 약점 처치 폭발
        public const float CryoDps = 15f, CryoCut = 0.5f, CryoTime = 3f, CryoStand = 28f, CryoRing = 50f;
        public const float DropHeight = 6f;
        public const float OrbitR = 85f, PatternA = 10f, PatternB = 18f, AimTime = 3.5f, RailDamage = 140f, PartBonus = 200f, ThrusterBrokenMul = 1.4f;
        public const float RocketHp = 20f, RocketSpeed = 28f, RocketDamage = 35f, RocketRadius = 3f;   // PR02
        // 포탑 상성: 대물 저격 줄기(TR032…) ×1.35 vs EN03~05, 유탄·박격포 줄기(TR022…·TR031…) ×1.3 vs EN01. 레일건 계열(Fire=Rail)은 정면 장갑 무시
        public const float SniperVsHeavy = 1.35f, SplashVsDrone = 1.3f;

        // 경과 시간 배율 (T: 분, 1분까지는 1)
        public static float HpMul(float sec) => 1f + 0.10f * Mathf.Max(0f, sec / 60f - 1f);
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

        private static readonly Dictionary<Color, Material> mats = new Dictionary<Color, Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetEnemyStatics() { LastKillText = ""; LastKillTime = -99f; mats.Clear(); skinMeshes.Clear(); skinMats.Clear(); nozzleMats.Clear(); }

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

        private static Material SkinMat(Hull.Skin skin, Color tint)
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

        private static Mesh SkinBox(Vector3 size, Hull.Skin skin, string name)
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
            Weakpoint wp = col != null ? col.GetComponent<Weakpoint>() : null;
            if (wp != null && wp.Owner == this)
            {
                if (wp.Part >= 0) return HitPart(wp.Part, dmg);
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
            if (station != null && !station.Dead) station.AddHe3(Def.Reward);
            LastKillText = $"{Def.Name} 격추 +{Def.Reward:0} He-3";
            LastKillTime = Time.time;
            OnDie();
            GrayboxFx.Burst(transform.position, Size * 0.8f, Def.Color);
            PixelFx.Play(PixelFx.Explosion, transform.position, Vector3.zero, Mathf.Max(0.04f, Size * 0.02f) * WeaponFx.Scale, null, 1f, 1f, Color.white);
            ShardFx.Shatter(transform, Velocity, Size);   // v025: 상자 조각으로 흩어짐
            Destroy(gameObject);
        }

        protected virtual void OnDie() { }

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
                Spawn<EnemyBoarder>(EnemyDefs.Boarder, station, p + transform.right * (i == 0 ? -1.2f : 1.2f) + Vector3.down * 1f, rb.rotation, hpMul, DmgMul);
            GrayboxFx.Burst(p + Vector3.down, 1.2f, new Color(0.8f, 0.8f, 0.85f));
        }
    }

    // EN05 궤도 포격함 (엘리트): 85m 선회. A(10초) 유도 미사일 PR02 4발 / B(18초) 3.5초 붉은 조준선 → PR03 140 즉발
    //  부위 3곳(각 240, 1인칭 전용): 미사일 포드 → A 봉인 + 본체 200 / 레일건 포신 → B 봉인 + 본체 200 / 측면 추진기 → 선회 정지 + 받는 피해 +40%
    public class EnemyGunship : Enemy
    {
        public static readonly string[] PartNames = { "미사일 포드", "레일건 포신", "측면 추진기" };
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
            partMax = Def.PartHp * hpMul;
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

        public static string LastPartText { get; private set; } = "";
        public static float LastPartTime { get; private set; } = -99f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPartStatics() { LastPartText = ""; LastPartTime = -99f; }
    }

    // 적 투사체: PR01 소총탄(1 HP, 55 m/s, 8) · PR02 유도 미사일(20 HP, 28 m/s, 반경 3m 35)
    //  - 방어 모듈 몫: CIWS·레이저·미사일이 PR02를 가장 먼저 노림, 감속장에 느려짐, 전기장에 터짐, 탄막 소거장이 지움
    public class EnemyShot : Debris
    {
        public override TargetKind Kind => TargetKind.Projectile;
        public override Vector3 Velocity => vel;
        public override bool Threat => hp > 0f;
        public override string Label => rocket ? "적 미사일" : "적 탄";
        public bool Rocket => rocket;

        private bool rocket;
        private Vector3 vel, baseVel, aim;
        private float dmg, life;
        private StationSection target;
        private static Material boltMat, rocketMat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetShotStatics() { boltMat = rocketMat = null; }

        public static EnemyShot Bolt(Station st, Vector3 from, Vector3 dir, float damage)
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
            s.life = 1.5f;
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
    public static class ShardFx
    {

        public static void Shatter(Transform root, Vector3 baseVel, float size)
        {
            Vector3 c = root.position;
            MeshRenderer[] rs = root.GetComponentsInChildren<MeshRenderer>(false);
            int n = 0;
            float push = Mathf.Clamp(size * 0.5f, 1f, 3f);
            foreach (MeshRenderer r in rs)
            {
                if (r == null || n >= 100) continue;
                Transform t = r.transform;
                foreach (Collider col in t.GetComponents<Collider>()) Object.Destroy(col);
                foreach (Weakpoint wp in t.GetComponents<Weakpoint>()) Object.Destroy(wp);
                t.SetParent(null, true);
                var f = t.gameObject.AddComponent<WreckBurn>();   // v028 큰 조각은 물리 잔해(1분 → 해왕성으로 떨어지며 불탐), 작은 부스러기는 10초 안에 사라짐
                Vector3 o = t.position - c;
                o = o.sqrMagnitude > 1e-4f ? o.normalized : Random.onUnitSphere;
                Vector3 ls = r.bounds.size;   // 상자 크기 (질감 상자는 크기가 메시에 들어 있어 배율이 1)
                float big = Mathf.Max(1f, Mathf.Pow(Mathf.Abs(ls.x * ls.y * ls.z), 1f / 3f));
                f.velocity = baseVel * 0.8f + (o + Random.insideUnitSphere * 0.5f).normalized * (Random.Range(2f, 6f) * push / big);
                f.spin = Random.insideUnitSphere * (Random.Range(60f, 320f) / big);
                f.drag = 0.08f;
                n++;
            }
        }

    }
}
