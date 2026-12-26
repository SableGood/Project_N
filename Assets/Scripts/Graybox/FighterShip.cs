using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v100 함재기 (ForwardSwept · Delta · Drift · Lancer) — 우주선 탭에서 고른 기체가 정거장 격납고에 들어감 (HERO01 대신)
    //  모델 = Resources/Ships/<Model>.json (ShipModel) · 무장 자리 = 무장 칸의 부품(Part) 앞끝 · 터렛 = Drift 턱 포탑 (부품 가운데를 축으로 돎)
    //  분사구 = 이름에 Nozzle·Thruster·IonCore·Exhaust가 든 부품 → 점광원 (순항·부스트 밝기) · 조종석 = 캐노피 유리 가운데 조금 아래
    public class FighterShip : Craft
    {
        private static readonly Color CoreLight = new Color(1f, 0.6f, 0.25f);
        private readonly List<Transform> muzzles = new List<Transform>();
        private readonly Dictionary<int, Transform> slotMuzzle = new Dictionary<int, Transform>();   // v101 무장 칸 → 총구
        private readonly List<Light> lights = new List<Light>();
        private Vector3 eyeLocal = new Vector3(0f, 1f, 3f);
        private bool hasGlass;
        private Vector3 size = Vector3.one * 10f;
        private float thrust = -1f, turYaw, turEl, bay = -1f;
        private readonly List<Vector4> nozzles = new List<Vector4>();
        private readonly List<Transform> doors = new List<Transform>();      // v102 무장창 문 경첩 (닫힘 = 문을 안쪽으로 눕힘)
        private readonly List<Quaternion> doorShut = new List<Quaternion>();
        public override Vector4[] Nozzles => nozzles.ToArray();
        public override Vector3[] RcsPoints => new[] { new Vector3(-size.x * 0.35f, 0f, size.z * 0.35f), new Vector3(size.x * 0.35f, 0f, size.z * 0.35f), new Vector3(-size.x * 0.35f, 0f, -size.z * 0.35f), new Vector3(size.x * 0.35f, 0f, -size.z * 0.35f) };
        public override float SeatLift => size.y * 0.5f + 0.12f;
        // v103 고유 스킬용
        private readonly Dictionary<string, GameObject> parts = new Dictionary<string, GameObject>();
        private readonly List<Transform> nacelles = new List<Transform>();   // Drift 가변 추진기 (앵커 = 아래로 90°)
        private Material shieldMat;
        private Transform shield;                                            // Drift 앵커 정면 방어막
        private float nacelleT = -1f;
        public GameObject Part(string name) => parts.TryGetValue(name, out GameObject g) ? g : null;
        public bool HasNacelles => nacelles.Count > 0;
        private bool hidden;

        public override float Radius => Mathf.Clamp(Mathf.Max(size.x, size.z) * 0.32f, 3.5f, 6f);
        public override Vector3 Eye => transform.TransformPoint(eyeLocal);
        public override bool PilotVisible => hasGlass;
        public Vector3 Size => size;
        // v121 정거장 충돌 상자 = 모델 크기 (모델은 가운데 정렬) × 조금 안으로
        protected override void EnsureHull()
        {
            if (hullReady) return;
            hullReady = true;
            hullCenter = Vector3.zero;
            hullHalf = Vector3.Max(Vector3.Scale(size * 0.5f, HullTrim), Vector3.one * 0.8f);
        }
        public override Transform Muzzle(int i) => muzzles.Count > 0 ? muzzles[Mathf.Abs(i) % muzzles.Count] : transform;
        public Transform SlotMuzzle(int slot) => slotMuzzle.TryGetValue(slot, out Transform m) && m != null ? m : Muzzle(slot);

        public static FighterShip Spawn(FighterDef def, Vector3 pos, Quaternion rot)
        {
            if (def == null || def.Model == null) return null;
            var go = new GameObject("Fighter " + def.Name);
            go.transform.SetPositionAndRotation(pos, rot);
            var f = go.AddComponent<FighterShip>();
            f.Def = def;
            if (!f.Build()) { Destroy(go); return null; }
            return f;
        }

        private bool Build()
        {
            List<GameObject> ps = ShipModel.Build(Def.Model, transform);
            if (ps == null) return false;
            size = ShipModel.Size(Def.Model);
            foreach (GameObject p in ps) parts[p.name] = p;
            // 조종석: 캐노피 유리 가운데에서 0.25m 아래
            GameObject glass = ps.Find(p => p.name.Contains("CanopyGlass"));
            hasGlass = glass != null;
            if (glass != null) eyeLocal = LocalBounds(glass).center - Vector3.up * 0.25f;
            // 무장 칸 부품 → 총구 (앞끝 가운데)
            for (int si = 0; si < Def.Slots.Length; si++)
            {
                SlotDef sd = Def.Slots[si];
                if (string.IsNullOrEmpty(sd.Part)) continue;
                GameObject wp = ps.Find(p => p.name == sd.Part);
                if (wp == null) continue;
                Bounds b = LocalBounds(wp);   // 기체 기준 (기수 = +z)
                Vector3 tip = new Vector3(b.center.x, b.center.y, b.max.z);
                if (sd.Turret && TurretYaw == null)
                {
                    // 터렛: 부품 가운데 = 선회·부앙축 · 부품을 부앙축에 붙임
                    TurretYaw = new GameObject("TurretYaw").transform;
                    TurretYaw.SetParent(transform, false);
                    TurretYaw.localPosition = b.center;
                    TurretPitch = new GameObject("TurretPitch").transform;
                    TurretPitch.SetParent(TurretYaw, false);
                    wp.transform.SetParent(TurretPitch, true);
                    AddMuzzle(TurretPitch, tip - b.center);
                }
                else AddMuzzle(transform, tip);
                slotMuzzle[si] = muzzles[muzzles.Count - 1];
            }
            if (muzzles.Count == 0) { AddMuzzle(transform, new Vector3(-1.5f, 0f, size.z * 0.45f)); AddMuzzle(transform, new Vector3(1.5f, 0f, size.z * 0.45f)); }
            Vector3 g0 = Local(muzzles[0].position), g1 = Local(muzzles[muzzles.Count - 1].position);
            GunL = g0.x <= g1.x ? g0 : g1;
            GunR = g0.x <= g1.x ? g1 : g0;
            RailL = new Vector3(-size.x * 0.3f, 0f, 0f);
            RailR = new Vector3(size.x * 0.3f, 0f, 0f);
            // v102 무장창 문 (이름에 VentralDoor): 윗변이 경첩 · 닫으면 안쪽으로 90° 누움 · 처음엔 닫힘
            foreach (GameObject p in ps)
            {
                if (!p.name.Contains("VentralDoor")) continue;
                Bounds db = LocalBounds(p);
                var hinge = new GameObject("DoorHinge").transform;
                hinge.SetParent(transform, false);
                hinge.localPosition = new Vector3(db.center.x, db.max.y, db.center.z);
                p.transform.SetParent(hinge, true);
                doors.Add(hinge);
                doorShut.Add(Quaternion.Euler(0f, 0f, db.center.x < 0f ? 90f : -90f));
            }
            SetBay(0f);
            // v103 가변 추진기 (이름에 Nacelle · 쪽마다 한 묶음 · 몸통 가운데를 축으로 위아래로 돎)
            foreach (string side in new[] { "_L", "_R" })
            {
                List<GameObject> grp = ps.FindAll(p => p.name.Contains("Nacelle") && p.name.EndsWith(side));
                if (grp.Count == 0) continue;
                GameObject body = grp.Find(p => p.name.Contains("NacelleBody")) ?? grp[0];
                var piv = new GameObject("Nacelle" + side).transform;
                piv.SetParent(transform, false);
                piv.localPosition = LocalBounds(body).center;
                foreach (GameObject g in grp) g.transform.SetParent(piv, true);
                nacelles.Add(piv);
            }
            // 분사구 빛 · 불꽃 자리 (부품 뒤끝 가운데)
            foreach (GameObject p in ps)
            {
                string n = p.name;
                if (!(n.Contains("Nozzle") || n.Contains("Thruster") || n.Contains("IonCore") || n.Contains("Exhaust"))) continue;
                Bounds nb = LocalBounds(p);
                if (!n.Contains("IonCore") && nozzles.Count < 4)
                {
                    nozzles.Add(new Vector4(nb.center.x, nb.center.y, nb.min.z, Mathf.Clamp(Mathf.Min(nb.extents.x, nb.extents.y) * 0.8f, 0.3f, 1.6f)));
                    // v117 애프터버너 자리: 분사구 뒤끝 가운데 · 가변 추진기(Drift)면 그 축과 함께 돎 · 반지름은 가로·세로 따로 (Delta 슬릿 = 납작)
                    if (mounts == null) mounts = new List<NozzleMount>();
                    var mt = new GameObject("NozzleMount").transform;
                    mt.SetParent(transform, false);
                    mt.localPosition = new Vector3(nb.center.x, nb.center.y, nb.min.z);
                    mt.localRotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
                    if (p.transform.parent != transform) mt.SetParent(p.transform.parent, true);
                    mounts.Add(new NozzleMount { T = mt, R = new Vector2(Mathf.Clamp(nb.extents.x * 0.85f, 0.25f, 2.2f), Mathf.Clamp(nb.extents.y * 0.85f, 0.18f, 2.2f)) });
                }
                if (lights.Count >= 4) continue;
                var lg = new GameObject("CoreLight").AddComponent<Light>();
                lg.transform.SetParent(transform, false);
                lg.transform.localPosition = LocalBounds(p).center - Vector3.forward * 1.2f;
                if (p.transform.parent != transform) lg.transform.SetParent(p.transform.parent, true);   // v103 가변 추진기와 함께 돎
                lg.type = LightType.Point;
                lg.color = CoreLight;
                lg.range = 8f;
                lg.intensity = 2f;
                lg.shadows = LightShadows.None;
                lights.Add(lg);
            }
            if (nozzles.Count == 0) nozzles.Add(new Vector4(0f, 0f, -size.z * 0.5f, 0.8f));
            return true;
        }

        private void AddMuzzle(Transform parent, Vector3 local)
        {
            var m = new GameObject("Muzzle" + muzzles.Count).transform;
            m.SetParent(parent, false);
            m.localPosition = local;
            muzzles.Add(m);
        }

        private Vector3 Local(Vector3 world) => transform.InverseTransformPoint(world);

        // 부품 메시의 기체 기준 상자 (기체가 돌아 있어도 맞음)
        private Bounds LocalBounds(GameObject p)
        {
            var b = new Bounds();
            bool any = false;
            Matrix4x4 toShip = transform.worldToLocalMatrix;
            foreach (MeshFilter mf in p.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Matrix4x4 m = toShip * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 q = m.MultiplyPoint3x4(c);
                    if (!any) { b = new Bounds(q, Vector3.zero); any = true; } else b.Encapsulate(q);
                }
            }
            return any ? b : new Bounds(Local(p.transform.position), Vector3.zero);
        }

        // 터렛: 선회 무제한 · 부앙 -60°(아래) ~ 20°(위) — 턱 아래 포탑이라 아래를 넓게
        public override bool AimTurret(Vector3 world, float dt)
        {
            if (TurretYaw == null) return false;
            Vector3 lt = transform.InverseTransformDirection(world - TurretYaw.position);
            float wantYaw = Mathf.Atan2(lt.x, lt.z) * Mathf.Rad2Deg;
            float wantEl = Mathf.Clamp(Mathf.Atan2(lt.y, new Vector2(lt.x, lt.z).magnitude) * Mathf.Rad2Deg, -60f, 20f);
            turYaw = Mathf.MoveTowardsAngle(turYaw, wantYaw, 420f * dt);   // v116 240 → 420 · 180 → 320 (Drift = 기체 선회와 따로 조준이 빠른 포탑 기체)
            turEl = Mathf.MoveTowards(turEl, wantEl, 320f * dt);
            TurretYaw.localRotation = Quaternion.Euler(0f, turYaw, 0f);
            TurretPitch.localRotation = Quaternion.Euler(-turEl, 0f, 0f);
            return true;
        }

        public override void SetBay(float open01)
        {
            open01 = Mathf.Clamp01(open01);
            if (Mathf.Abs(open01 - bay) < 0.001f) return;
            bay = open01;
            for (int i = 0; i < doors.Count; i++) if (doors[i] != null) doors[i].localRotation = Quaternion.Slerp(doorShut[i], Quaternion.identity, open01);
        }

        // v103 Drift 앵커: 0 = 뒤로 (비행) · 1 = 아래로 90° (공중 고정)
        public void SetNacelles(float t01)
        {
            t01 = Mathf.Clamp01(t01);
            if (Mathf.Abs(t01 - nacelleT) < 0.001f) return;
            nacelleT = t01;
            float e = t01 * t01 * (3f - 2f * t01);
            foreach (Transform n in nacelles) if (n != null) n.localRotation = Quaternion.Euler(-90f * e, 0f, 0f);
        }

        // v103 Drift 앵커 정면 방어막 (청록 반투명 원판)
        public void SetShield(float a)
        {
            if (shield == null)
            {
                if (a <= 0.01f) return;
                // v157 가운데 성기고 테두리가 밝은 각진 방패 (예전 = 단색 네모 판)
                shield = new GameObject("AnchorShield").transform;
                shield.SetParent(transform, false);
                shield.localPosition = new Vector3(0f, 0f, size.z * 0.62f);
                shield.gameObject.AddComponent<MeshFilter>().sharedMesh = DotFx.Cap;
                shield.gameObject.AddComponent<NoTint>();
                var sr = shield.gameObject.AddComponent<MeshRenderer>();
                shieldMat = DotFx.Film(null, true);
                sr.sharedMaterial = shieldMat;
                sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                sr.receiveShadows = false;
            }
            bool on = a > 0.01f;
            shield.gameObject.SetActive(on);
            if (!on) return;
            shield.localScale = Vector3.one * (size.x * 0.55f * Mathf.Lerp(0.6f, 1f, a));   // 펼쳐지며 커짐
            shieldMat.SetColor("_Color", new Color(0.3f, 0.85f, 1f, a * (0.62f + 0.1f * Mathf.Sin(Time.time * 6f))));
        }

        public override void StowTurret(float dt) { if (TurretYaw != null) AimTurret(TurretYaw.position + transform.forward * 100f, dt); }

        public override void SetHidden(bool on)
        {
            if (on == hidden) return;
            hidden = on;
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = on;
        }

        public override void Thrust(float k)
        {
            if (Mathf.Abs(k - thrust) < 0.02f) return;
            thrust = k;
            Color ec = EngineCol;
            foreach (Light l in lights)
            {
                if (l == null) continue;
                l.intensity = 1.5f + k * 3f;
                l.range = 6f + k * 5f;
                l.color = Color.Lerp(ec, Color.white, 0.25f);   // v117 분사구 빛 = 기체 분사 색 (예전 = 모두 주황 → 파란 분사구 기체와 안 맞음)
            }
        }

        // v117 기체마다 분사 색 (모델의 분사구 발광색: ForwardSwept·Delta = 아틀라스 발광 파랑 · Drift·Lancer = ThrusterCore 주황)
        public override Color EngineCol
        {
            get
            {
                switch (Def != null ? Def.Code : null)
                {
                    case "F04": return new Color(0.28f, 0.78f, 1f);
                    case "F10": return new Color(0.29f, 0.82f, 1f);
                    case "F15": return new Color(1f, 0.66f, 0.26f);
                    default: return new Color(1f, 0.6f, 0.2f);
                }
            }
        }
    }
}
