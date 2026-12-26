using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v056 사용자 유인 포탑 모델 (ArtSource/Blend/ManTurret_1·2.blend → tools/export_turret.py → Resources/Turrets/MT_A·MT_B.json)
    //  묶음(움직이는 단위)마다 메시 하나: Base 고정 받침 · Yaw 선회 동체 · Canopy 캐노피(경첩 축) · Pitch 무장 축 · PodL/PodR 무장 포드(수납 때 안쪽으로)
    //  · SpinL/SpinR 개틀링 포신 묶음. 미사일(A)은 같은 메시 하나를 포드 안 자리 18곳에 놓음 (쏘면 숨김, 재장전 때 다시)
    //  재질·텍스처는 ArtModel (atlas = Ships/Tex/mt_a_armor 등, UV 반복). 앞 = +Z
    //  v057 MT_C 레일건(ManTurret_3, Barrel = 포신 · 수납 때 뒤로) · 강화판 MT_A2·MT_B2 (Lv3부터, B2는 4연 개틀링 SpinL2·SpinR2)
    public static class TurretModel
    {
        [System.Serializable] private class GroupJ { public string name, parent; public float[] pos; }
        [System.Serializable] private class SlotJ { public string group; public float[] pos; }
        [System.Serializable] private class ModelJ { public ArtModel.MatJ[] mats; public GroupJ[] groups; public ArtModel.MeshJ[] parts; public ArtModel.MeshJ missile; public SlotJ[] missileSlots; public SlotJ[] muzzles; public SlotJ[] auxMounts; }

        public class Rig
        {
            public Transform root, yaw, canopy, pitch, podL, podR, spinL, spinR, spinL2, spinR2, barrel;
            public readonly List<Transform> missiles = new List<Transform>();
            public readonly List<Transform> muzzles = new List<Transform>();
            public readonly Dictionary<string, Transform> groups = new Dictionary<string, Transform>();   // v059 보조 모듈 움직이는 부품 (HatchL·Cover·Recoil·Dish·WingT …)
            public readonly List<Vector3> auxMounts = new List<Vector3>();   // v059 보조 모듈 장착 자리 (선회 동체 기준, 두 곳)
            public readonly List<Transform> auxParents = new List<Transform>();   // v060 자리마다 붙을 묶음 (null = 선회 동체)
        }

        private static readonly Dictionary<string, ModelJ> models = new Dictionary<string, ModelJ>();
        private static readonly Dictionary<string, Mesh> missileMesh = new Dictionary<string, Mesh>();
        private static readonly Dictionary<string, Material[]> missileMats = new Dictionary<string, Material[]>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { models.Clear(); missileMesh.Clear(); missileMats.Clear(); tierMats.Clear(); }

        public const int Mk2Level = 2;   // v057 이 레벨부터 강화판 모델 (있으면)

        // v059 3단계(Lv5): 강화판 노랑 포인트 → 파랑 (텍스처 _t3 · 노랑·주황 단색과 발광도 파랑)
        private static readonly Dictionary<string, ArtModel.MatJ[]> tierMats = new Dictionary<string, ArtModel.MatJ[]>();
        public static readonly Color Blue = new Color(0.114f, 0.569f, 0.898f), BlueGlow = new Color(0.3f, 0.62f, 1f);

        private static ArtModel.MatJ[] MatsFor(string code, ModelJ j, int tier)
        {
            string key = code + "|" + tier;
            if (tierMats.TryGetValue(key, out ArtModel.MatJ[] ms)) return ms;
            ms = new ArtModel.MatJ[j.mats.Length];
            for (int i = 0; i < ms.Length; i++)
            {
                ArtModel.MatJ o = j.mats[i];
                var m = new ArtModel.MatJ { name = o.name, kind = o.kind, tex = o.tex, col = o.col, emi = o.emi };
                if (m.kind == "glass" && m.name != null && m.name.Contains("AmberGlass")) { m.kind = "canopy"; ms[i] = m; continue; }   // v204 캐노피 = 맑은 유리 (안에 탄 사람이 보이게 · 예전 = 불투명한 금박)
                if (tier >= 3)
                {
                    if (m.kind == "atlas" && !string.IsNullOrEmpty(m.tex) && Resources.Load<Texture2D>("Ships/Tex/" + m.tex + "_t3") != null) m.tex += "_t3";
                    else if (m.col != null && m.col.Length >= 3)   // v059 렌즈도 파랑
                    {
                        Color.RGBToHSV(new Color(m.col[0], m.col[1], m.col[2]), out float h, out float sat, out float v);
                        if (sat > 0.45f && h > 0.02f && h < 0.2f)   // 노랑·주황 → 파랑 (발광은 더 밝은 파랑)
                        {
                            Color c = m.kind == "glow" ? BlueGlow : m.kind == "glass" ? new Color(0.2f, 0.5f, 0.85f) : Color.Lerp(Blue * 0.7f, Blue, Mathf.Clamp01(v));
                            m.col = new[] { c.r, c.g, c.b };
                        }
                    }
                }
                ms[i] = m;
            }
            tierMats[key] = ms;
            return ms;
        }

        public static string AuxCode(int aux) => aux >= 1 && aux <= 6 ? "AUX_" + aux : null;

        public static string CodeOf(ModuleType t, int level = 1)
        {
            string c = t == ModuleType.MannedMissile ? "MT_A" : t == ModuleType.MannedGatling ? "MT_B" : t == ModuleType.MannedRail ? "MT_C" : null;
            if (c != null && level >= Mk2Level && Has(c + "2")) return c + "2";
            return c;
        }

        private static ModelJ Load(string code)
        {
            if (code == null) return null;
            if (models.TryGetValue(code, out ModelJ j)) return j;
            TextAsset ta = Resources.Load<TextAsset>("Turrets/" + code);
            j = ta != null ? JsonUtility.FromJson<ModelJ>(ta.text) : null;
            if (j != null && (j.parts == null || j.parts.Length == 0 || j.groups == null)) j = null;
            models[code] = j;
            return j;
        }

        public static bool Has(string code) => Load(code) != null;

        private static Vector3 V(float[] a) => a != null && a.Length >= 3 ? new Vector3(a[0], a[1], a[2]) : Vector3.zero;

        // 미사일 메시 (발사체 모양으로도 씀, 앞 = +Z, 미사일 뿌리 기준)
        public static bool Missile(string code, out Mesh mesh, out Material[] mats)
        {
            mesh = null; mats = null;
            ModelJ j = Load(code);
            if (j == null || j.missile == null || j.missile.v == null || j.missile.v.Length < 9) return false;
            if (!missileMesh.TryGetValue(code, out mesh) || mesh == null)
            {
                mesh = ArtModel.Build(code + "/Missile", j.missile, j.mats, Vector3.zero, out Material[] ms);
                missileMesh[code] = mesh;
                missileMats[code] = ms;
            }
            mats = missileMats[code];
            return true;
        }

        // parent 아래 localPos에 scale 크기로. collider = 동체·포드에 상자 콜라이더 (데브리·사격·선택이 닿게)
        public static Rig Build(string code, Transform parent, Vector3 localPos, float scale, bool collider, int tier = 0)
        {
            ModelJ j = Load(code);
            if (j == null) return null;
            ArtModel.MatJ[] mats = MatsFor(code, j, tier);
            string key = tier >= 3 ? code + "_t3" : code;
            var rig = new Rig();
            rig.root = new GameObject("TurretModel_" + code).transform;
            rig.root.SetParent(parent, false);
            rig.root.localPosition = localPos;
            rig.root.localScale = Vector3.one * scale;
            var gt = new Dictionary<string, Transform>();
            foreach (GroupJ g in j.groups)
            {
                var t = new GameObject("TM_" + g.name).transform;
                t.SetParent(!string.IsNullOrEmpty(g.parent) && gt.TryGetValue(g.parent, out Transform p) ? p : rig.root, false);
                t.localPosition = V(g.pos);
                gt[g.name] = t;
                rig.groups[g.name] = t;
            }
            if (j.auxMounts != null)
                foreach (SlotJ s in j.auxMounts)
                {
                    rig.auxMounts.Add(V(s.pos));
                    rig.auxParents.Add(!string.IsNullOrEmpty(s.group) && gt.TryGetValue(s.group, out Transform ap) ? ap : null);   // v060 묶음 (포드 위 등) · 없으면 선회 동체
                }
            gt.TryGetValue("Yaw", out rig.yaw);
            gt.TryGetValue("Canopy", out rig.canopy);
            gt.TryGetValue("Pitch", out rig.pitch);
            gt.TryGetValue("PodL", out rig.podL);
            gt.TryGetValue("PodR", out rig.podR);
            gt.TryGetValue("SpinL", out rig.spinL);
            gt.TryGetValue("SpinR", out rig.spinR);
            gt.TryGetValue("SpinL2", out rig.spinL2);
            gt.TryGetValue("SpinR2", out rig.spinR2);
            gt.TryGetValue("Barrel", out rig.barrel);
            foreach (ArtModel.MeshJ p in j.parts)
            {
                if (p.v == null || p.v.Length < 9 || !gt.TryGetValue(p.name, out Transform g)) continue;
                Mesh mesh = ArtModel.Build(key + "/" + p.name, p, mats, Vector3.zero, out Material[] ms);
                var go = new GameObject(p.name + "Mesh");
                go.transform.SetParent(g, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = ms;
                if (collider && (p.name == "Yaw" || p.name.StartsWith("Pod") || p.name == "Base" || p.name == "Barrel")) go.AddComponent<BoxCollider>();   // 메시 범위 상자
            }
            if (j.missileSlots != null && Missile(code, out Mesh mm, out Material[] mmats))
                foreach (SlotJ s in j.missileSlots)
                {
                    if (!gt.TryGetValue(s.group, out Transform g)) continue;
                    var go = new GameObject("PodMissile");
                    go.transform.SetParent(g, false);
                    go.transform.localPosition = V(s.pos);
                    go.AddComponent<MeshFilter>().sharedMesh = mm;
                    go.AddComponent<MeshRenderer>().sharedMaterials = mmats;
                    rig.missiles.Add(go.transform);
                }
            if (j.muzzles != null)
                foreach (SlotJ s in j.muzzles)
                {
                    if (!gt.TryGetValue(s.group, out Transform g)) continue;
                    var t = new GameObject("Muzzle").transform;
                    t.SetParent(g, false);
                    t.localPosition = V(s.pos);
                    rig.muzzles.Add(t);
                }
            return rig;
        }
    }
}
