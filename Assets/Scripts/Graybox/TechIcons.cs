using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // 테크 트리 아이콘 (v019): 요격·방어 노드마다 실제 장치(Project_D 포탑 모델·강화 부품 / 방어 장치)를 따로 만들어
    // 작은 RenderTexture에 한 번 찍어 둠. 게임 시작 뒤 한 프레임에 하나씩 (일시정지 중에도 돎), 다 찍으면 카메라를 끔
    //  - 전용 레이어(GB.IconLayer 30), 멀리 떨어진 자리에서 직교 카메라로 앞·오른쪽 위 3/4 시점. 바탕은 투명
    //  - 받침 패널은 노드 단계 텍스처(주황·노랑·파랑)로
    public class TechIcons : MonoBehaviour
    {
        public const int Size = 48;   // 도트 느낌: 상자엔 거의 1배, 설명 칸엔 2배로
        private static readonly Vector3 StagePos = new Vector3(4000f, -3000f, 4000f);

        private static TechIcons instance;
        private static readonly Dictionary<string, RenderTexture> icons = new Dictionary<string, RenderTexture>();
        private static readonly HashSet<string> done = new HashSet<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { instance = null; icons.Clear(); done.Clear(); tried.Clear(); }

        private Camera cam;
        private readonly List<TechNode> queue = new List<TechNode>();
        private int index;
        private GameObject current;
        private string currentCode;

        public static void Ensure()
        {
            if (instance != null) return;
            instance = new GameObject("TechIcons").AddComponent<TechIcons>();
        }

        // 찍힌 아이콘 (아직이면 null)
        public static Texture Get(string code) => code != null && done.Contains(code) && icons.TryGetValue(code, out RenderTexture t) && t != null ? t : null;
        // v058 슈트·OR-10N 강화 버튼 그림 ("SUIT" · "ORION")
        private static readonly string[] Specials = { "SUIT", "ORION" };
        private int specialIndex;
        // v058 ESC 정보 분석: 주요 모듈(지금 정거장에 있는 것을 찍음) · 적(모델 JSON, 없으면 지금 떠 있는 그 적을 찍음). 96px
        public const int CodexSize = 96;
        private readonly List<string> liveQueue = new List<string>();
        private static readonly Dictionary<string, float> tried = new Dictionary<string, float>();

        public static Texture ForModule(ModuleType t)
        {
            Texture tx = ForType(t);
            if (tx != null) return tx;
            return Request("MOD_" + t);
        }

        public static Texture ForEnemy(string code) => code == null ? null : Request("EN_" + code);
        // v140 지금 정거장 전체 (작전 창 설명 그림) · 함재기 (격납고 명령 · 작전 창)
        public static Texture ForStation() => Request("STATION");
        public static Texture ForShip(string model) => model == null ? null : Request("SHIP_" + model);
        // v142 무기 옆모습 (총구 왼쪽) — 무기 칸 · 모함 화기 · 무기고 · 작은 무기도 폭 0.6m 기준 (권총이 소총만 하게 보이지 않게)
        public const int WeaponSize = 80;
        public static Texture ForWeapon(string code) => code == null ? null : Request("WPN_" + code);
        // v141 모함 옆모습 (메뉴 왼쪽 목록 아래 '지금 어디' 그림) · 배 안 자리 → 그림 속 자리 (0~1 · 위가 0)
        public const int VesselSize = 136;
        public static Texture ForVessel() => Request("VESSEL");
        private static Vector3 vesselMid = new Vector3(0f, -4f, -4f);
        private static float vesselHalf = 150f;
        public static Vector2 VesselPoint(Vector3 local)
        {
            Vector3 d = local - vesselMid;
            return new Vector2(0.5f + Vector3.Dot(d, VesselView * Vector3.right) / (2f * vesselHalf), 0.5f - Vector3.Dot(d, VesselView * Vector3.up) / (2f * vesselHalf));
        }
        private static readonly Quaternion VesselView = Quaternion.Euler(9f, 270f, 0f);   // 오른쪽 옆에서 (뱃머리가 그림 오른쪽)
        // v059 유인 포탑 보조 모듈 그림 (3단계 파랑)
        public static Texture ForAux(AuxType t) => t == AuxType.None ? null : Request(TurretModel.AuxCode((int)t));

        // v187 우주복 부품 (부품을 끼운 그 부위만) — 모함 우주복 탭 · 작전 창 보상 · 결과 화면
        public const int PartSize = 64;
        public static Texture ForPart(PartSlot s, int i) => Request("PART_" + "HPG"[(int)s] + i);
        public static Texture ForPart(SuitPart p) => p == null ? null : Request("PART_" + p.Code);

        private static Texture Request(string key)
        {
            Texture tx = Get(key);
            if (tx != null || instance == null) return tx;
            if (tried.TryGetValue(key, out float at) && Time.unscaledTime - at < 3f) return null;   // 못 찍었으면 3초 뒤 다시
            tried[key] = Time.unscaledTime;
            if (!instance.liveQueue.Contains(key)) instance.liveQueue.Add(key);
            instance.enabled = true;
            return null;
        }
        // v056 모듈 종류 그림 (탑승 콘솔 명령판의 건설 버튼): 로봇팔 · 유인 포탑 3종
        public static Texture ForType(ModuleType t) => Get("TYPE_" + t);
        private static readonly ModuleType[] TypeIcons = { ModuleType.RobotArm, ModuleType.MannedMissile, ModuleType.MannedGatling, ModuleType.MannedRail, ModuleType.AuxPower };   // v066 보조 발전
        private int typeIndex;

        void Awake()
        {
            done.Clear();   // 다시 시작(장면 다시 읽기)하면 새로 찍음
            icons.Clear();
            foreach (TechNode n in TechTree.All)
                if (n.Type == ModuleType.Interceptor || n.Type == ModuleType.Defense) queue.Add(n);
            cam = new GameObject("TechIconCam").AddComponent<Camera>();
            cam.transform.SetParent(transform, false);
            cam.cullingMask = 1 << GB.IconLayer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.orthographic = true;
            cam.allowHDR = false;
            cam.allowMSAA = false;
            cam.depth = -60f;
            cam.enabled = false;
        }

        void Update()
        {
            // 앞 프레임에 찍은 것 정리
            if (current != null) { Destroy(current); current = null; done.Add(currentCode); }
            string key;
            if (index < queue.Count)
            {
                TechNode n = queue[index++];
                key = n.Code;
                current = new GameObject("IconStage_" + n.Code);
                current.transform.position = StagePos;
                TurretModule.BuildPreview(n, current.transform);
                Hull.Retier(current.transform, Hull.TierOf(Progress(n)));
            }
            else if (typeIndex < TypeIcons.Length)
            {
                ModuleType mt = TypeIcons[typeIndex++];
                key = "TYPE_" + mt;
                current = new GameObject("IconStage_" + key);
                current.transform.position = StagePos;
                if (!ModuleFactory.BuildIconModel(mt, current.transform)) { Destroy(current); current = null; return; }
                foreach (Collider c in current.GetComponentsInChildren<Collider>()) c.enabled = false;   // 찍는 동안 물리에 안 걸리게
            }
            else if (specialIndex < Specials.Length)
            {
                key = Specials[specialIndex++];
                current = new GameObject("IconStage_" + key);
                current.transform.position = StagePos;
                PlayerModel.Rig pr = PlayerModel.Build(current.transform, Vector3.zero, false);
                if (pr == null) { Destroy(current); current = null; return; }
                current.transform.rotation = Quaternion.Euler(0f, key == "ORION" ? -25f : 0f, 0f);   // 앞(+Z)·오른쪽 위에서 (OR-10N은 렌즈가 더 보이게)
                if (key == "ORION")   // OR-10N 머리·앞팔만
                {
                    Transform keep = pr.Arm2 != null ? pr.Arm2 : pr.Head;
                    foreach (Renderer r in current.GetComponentsInChildren<Renderer>(true)) r.enabled = keep != null && r.transform.IsChildOf(keep);
                }
            }
            else if (liveQueue.Count > 0)
            {
                key = liveQueue[0];
                liveQueue.RemoveAt(0);
                current = new GameObject("IconStage_" + key);
                current.transform.position = StagePos;
                if (!BuildLive(key, current.transform)) { Destroy(current); current = null; return; }
            }
            else
            {
                cam.enabled = false;
                enabled = false;
                return;
            }
            int size = key.StartsWith("WPN_") ? WeaponSize : key == "VESSEL" ? VesselSize : key.StartsWith("PART_") ? PartSize : key.StartsWith("MOD_") || key.StartsWith("EN_") || key == "STATION" ? CodexSize : Size;
            var rt = new RenderTexture(size, size, 16, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Point, name = "TechIcon_" + key };
            rt.Create();
            if (icons.TryGetValue(key, out RenderTexture old) && old != null) old.Release();
            icons[key] = rt;
            GB.SetLayer(current, GB.IconLayer);
            currentCode = key;

            // 맞춰 찍기: 장치 전체가 들어오게 (외접 구)
            Bounds b = new Bounds(StagePos + Vector3.up, Vector3.one);
            bool any = false;
            foreach (Renderer r in current.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue;
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            float rad = Mathf.Max(0.5f, b.extents.magnitude);
            Quaternion q = key.StartsWith("WPN_") ? Quaternion.Euler(8f, 75f, 0f) : key == "VESSEL" ? VesselView : Quaternion.Euler(22f, 215f, 0f);   // 앞(+Z)·오른쪽 위에서
            Vector3 mid = b.center;
            float half = rad * 0.92f;
            // v140 버튼 그림은 꽉 차게: 화면에 비친 부품들의 가로·세로에 맞춤 (외접 구로 맞추면 둘레가 40% 비어 작아 보였음 · 적 그림은 예전 그대로)
            if (any && !key.StartsWith("EN_"))
            {
                Vector3 rt0 = q * Vector3.right, up0 = q * Vector3.up;
                float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
                foreach (Renderer r in current.GetComponentsInChildren<Renderer>())
                {
                    if (!r.enabled) continue;
                    Vector3 o = r.bounds.center - b.center, e = r.bounds.extents;
                    float ox = Vector3.Dot(o, rt0), oy = Vector3.Dot(o, up0);
                    float ex = Mathf.Abs(rt0.x) * e.x + Mathf.Abs(rt0.y) * e.y + Mathf.Abs(rt0.z) * e.z, ey = Mathf.Abs(up0.x) * e.x + Mathf.Abs(up0.y) * e.y + Mathf.Abs(up0.z) * e.z;
                    x0 = Mathf.Min(x0, ox - ex); x1 = Mathf.Max(x1, ox + ex); y0 = Mathf.Min(y0, oy - ey); y1 = Mathf.Max(y1, oy + ey);
                }
                mid = b.center + rt0 * ((x0 + x1) * 0.5f) + up0 * ((y0 + y1) * 0.5f);
                half = Mathf.Max(0.3f, Mathf.Max(x1 - x0, y1 - y0) * 0.5f * 1.03f);
            }
            if (key == "VESSEL") { vesselMid = mid - StagePos; vesselHalf = half; }
            cam.transform.SetPositionAndRotation(mid - q * Vector3.forward * (rad + 5f), q);
            cam.orthographicSize = half;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = rad * 2f + 10f;
            cam.targetTexture = rt;
            cam.enabled = true;
        }

        // v058 지금 있는 모듈·적의 보이는 메시를 무대에 복사 (메시·재질은 같이 씀). 모듈은 ModulePreview처럼 몸에서 40m 넘는 부품(채집관 끝)은 뺌
        private static bool BuildLive(string key, Transform stage)
        {
            if (key.StartsWith("PART_")) return BuildPart(key.Substring(5), stage);
            if (key.StartsWith("AUX_")) return TurretModel.Build(key, stage, Vector3.zero, 1f, false, 3) != null;
            if (key.StartsWith("WPN_")) { VmInfo vi = ViewModels.Build(key.Substring(4), stage); return vi != null && vi.Root != null; }
            if (key.StartsWith("SHIP_")) { List<GameObject> sp = ShipModel.Build(key.Substring(5), stage); return sp != null && sp.Count > 0; }
            if (key == "VESSEL")
            {
                ArtModel.NoToon = true;   // 모함과 같은 재질을 같이 씀
                try { List<GameObject> vp = ShipModel.Build(Mothership.Code, stage); return vp != null && vp.Count > 0; }
                finally { ArtModel.NoToon = false; }
            }
            if (key == "STATION")   // v140 정거장 전체 (멀리 뻗은 채집관은 뺌)
            {
                Station s0 = FindAnyObjectByType<Station>();
                return s0 != null && Copy(s0.transform, null, stage, 46f);
            }
            if (key.StartsWith("EN_"))
            {
                string code = key.Substring(3);
                if (code == StageEnemyDefs.Battery.Code || code == StageEnemyDefs.Iceberg.Code || code == StageEnemyDefs.Siege.Code) return CopyStageEnemy(code, stage);
                List<GameObject> ps = ShipModel.Build(code, stage);
                if (ps != null && ps.Count > 0) return true;
                foreach (Debris d in Debris.All)
                    if (d is Enemy en && en.Def != null && en.Def.Code == code && en.Alive) return Copy(en.transform, null, stage, 150f);
                return false;
            }
            if (!System.Enum.TryParse(key.Substring(4), out ModuleType t)) return false;
            Station st = FindAnyObjectByType<Station>();
            if (st == null) return false;
            foreach (StationSection s in st.Sections)
                if (s != null && s.Type == t && s.State != SectionState.Lost) return Copy(s.transform, s, stage, 40f);
            // v087 정거장에 없는 모듈(아직 안 지은 대형 모듈 등): 먼 진열대에 잠깐 지어 찍고 지움 · 큰 모듈은 연결 부위가 아래로 눕힘
            StationSection tmp = ModuleShowroom.BuildTemp(st, t, StagePos + new Vector3(0f, -600f, 0f), out GameObject root);
            if (tmp == null) return false;
            bool ok = Copy(tmp.transform, tmp, stage, 40f);
            stage.rotation = ModuleShowroom.LieDown(tmp);
            Object.Destroy(root);
            return ok;
        }

        private static bool BuildPart(string code, Transform stage)
        {
            int sl = "HPG".IndexOf(code[0]), i = code[1] - '0';
            PlayerModel.Rig rig = PlayerModel.Build(stage, Vector3.zero, false);
            if (rig == null || sl < 0) return false;
            PlayerModel.ApplyGear(rig, i << 4 * sl);
            string tag = PlayerModel.GearTag + code + "_";
            Transform keep = sl == 0 ? rig.Helmet : sl == 2 ? rig.ForeR : null;
            foreach (Renderer r in stage.GetComponentsInChildren<Renderer>(true))
                r.enabled = r.name.StartsWith(tag) && (sl != 2 || r.transform.IsChildOf(keep)) || (keep != null ? r.transform == keep : r.transform == rig.Body);
            stage.rotation = Quaternion.Euler(0f, sl == 1 ? 185f : sl == 2 ? -55f : 5f, 0f);   // 헬멧 = 앞 · 배낭 = 뒤 · 장갑 = 바깥 옆
            return true;
        }

        // v140 코드로 조립한 적(궤도 포대 · 얼음 조각): 아주 먼 곳에 잠깐 만들어 베끼고 바로 지움 → 작전 창에도 진짜 모습
        private static bool CopyStageEnemy(string code, Transform stage)
        {
            Station st = FindAnyObjectByType<Station>();
            if (st == null) return false;
            Vector3 at = StagePos + new Vector3(0f, -600f, 0f);
            Enemy e;
            using (NetWorld.Make()) e = code == StageEnemyDefs.Siege.Code ? Enemy.Spawn<EnemySiege>(StageEnemyDefs.Siege, st, at, Quaternion.identity, 1f, 1f, false) : code == StageEnemyDefs.Battery.Code ? Enemy.Spawn<EnemyBattery>(StageEnemyDefs.Battery, st, at, Quaternion.identity, 1f, 1f, false) : (Enemy)Enemy.Spawn<EnemyIceberg>(StageEnemyDefs.Iceberg, st, at, Quaternion.identity, 1f, 1f, false);   // v182 멀티에서도 진짜로 만듦 (보내지 않음)
            bool ok = Copy(e.transform, null, stage, 150f);
            e.gameObject.SetActive(false);   // 적 목록에서 바로 빠짐
            Destroy(e.gameObject);
            return ok;
        }

        private static bool Copy(Transform root, StationSection m, Transform stage, float reach)
        {
            Vector3 home = m != null && m.Slot != null ? m.transform.TransformPoint(m.Slot.Center) : root.position;
            Matrix4x4 inv = root.worldToLocalMatrix;
            int n = 0;
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (m != null && r.GetComponentInParent<StationSection>() != m) continue;
                if (r.bounds.size.magnitude > reach || (r.bounds.center - home).magnitude > reach) continue;
                if (m == null && r.sharedMaterial != null && r.sharedMaterial.renderQueue >= 3000) continue;
                MeshFilter f = r.GetComponent<MeshFilter>();
                if (f == null || f.sharedMesh == null) continue;
                Matrix4x4 rel = inv * r.localToWorldMatrix;
                var go = new GameObject("Copy");
                go.transform.SetParent(stage, false);
                go.transform.localPosition = rel.GetColumn(3);
                go.transform.localRotation = rel.rotation;
                go.transform.localScale = rel.lossyScale;
                go.AddComponent<MeshFilter>().sharedMesh = f.sharedMesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = r.sharedMaterials;
                n++;
            }
            return n > 0;
        }

        private static float Progress(TechNode n)
        {
            int mx = 1;
            foreach (TechNode o in TechTree.All) if (o.Type == n.Type) mx = Mathf.Max(mx, o.Tier);
            return mx > 1 ? Mathf.Clamp01((n.Tier - 1f) / (mx - 1f)) : 1f;
        }

        void OnDestroy()
        {
            foreach (RenderTexture t in icons.Values) if (t != null) t.Release();
        }
    }
}
