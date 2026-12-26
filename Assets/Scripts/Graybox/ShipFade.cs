using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectN
{
    // v052 큰 함선(배틀크루저)이 3인칭 화면에서 정거장·플레이어를 가릴 때만 반투명 (가리지 않을 땐 불투명 그대로 → 압도감 연출 유지, 알파 검토 Q01)
    //  판정(0.1초마다): 카메라 → 정거장 가운데·위·아래, 카메라 → 플레이어 선분이 함선 상자(로컬 범위 90%)를 지나면 가림. 1인칭은 안 함
    //  반투명: 재질마다 URP Lit 투명 복사본(깊이 쓰기 켬 → 함선 안쪽 부품끼리 겹쳐 지저분하지 않음)으로 바꿔 끼우고 알파를 0.25초에 1 → 0.22
    //  떨어져 나가는 조각(판재·부위 파괴)은 ShardFx가 Solid(t)로 원래 재질을 돌려받은 뒤 만듦
    public class ShipFade : MonoBehaviour
    {
        public const float Alpha = 0.22f, Speed = 3.2f;

        private class Item { public Renderer r; public Material[] orig, fade; }
        private readonly List<Item> items = new List<Item>();
        private static readonly Dictionary<Material, Material> fadeOf = new Dictionary<Material, Material>();
        private static readonly List<Material> fadeMats = new List<Material>();
        private Bounds local;
        private Station station;
        private float a = 1f, nextCheck;
        private bool want, swapped;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { fadeOf.Clear(); fadeMats.Clear(); }

        public static ShipFade Attach(GameObject ship, Station st, System.Predicate<Renderer> skip = null)
        {
            var f = ship.AddComponent<ShipFade>();
            f.station = st;
            bool any = false;
            Matrix4x4 w2l = ship.transform.worldToLocalMatrix;
            foreach (MeshRenderer r in ship.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (skip != null && skip(r)) continue;
                Material[] o = r.sharedMaterials;
                var fm = new Material[o.Length];
                for (int i = 0; i < o.Length; i++) fm[i] = FadeCopy(o[i]);
                f.items.Add(new Item { r = r, orig = o, fade = fm });
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                // 부품 메시 범위 → 함선 기준 (부품은 회전 없이 자리만, 포탑 받침 아래는 돌아도 범위만 쓰므로 괜찮음)
                Bounds mb = mf.sharedMesh.bounds;
                Matrix4x4 m = w2l * r.transform.localToWorldMatrix;
                for (int c = 0; c < 8; c++)
                {
                    Vector3 p = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((c & 1) == 0 ? -1f : 1f, (c & 2) == 0 ? -1f : 1f, (c & 4) == 0 ? -1f : 1f)));
                    if (!any) { f.local = new Bounds(p, Vector3.zero); any = true; }
                    else f.local.Encapsulate(p);
                }
            }
            f.local.extents *= 0.9f;
            return f;
        }

        // v218 나중에 붙은 부품도 같이 옅어지게 (찢긴 단면)
        public void Include(Renderer r)
        {
            if (r == null) return;
            Material[] o = r.sharedMaterials;
            var fm = new Material[o.Length];
            for (int i = 0; i < o.Length; i++) fm[i] = FadeCopy(o[i]);
            items.Add(new Item { r = r, orig = o, fade = fm });
            if (swapped) r.sharedMaterials = fm;
        }

        private static Material FadeCopy(Material m)
        {
            if (m == null) return null;
            if (fadeOf.TryGetValue(m, out Material f) && f != null) return f;
            f = new Material(m) { name = m.name + "_Fade" };
            if (f.shader != null && f.shader.name == "ProjectN/ToonLit")   // v089 툰 재질(속성 이름이 Lit과 같음)은 투명 복사본만 URP Lit으로
            {
                Shader ls = Shader.Find("Universal Render Pipeline/Lit");
                if (ls != null) f.shader = ls;
            }
            f.SetFloat("_Surface", 1f);
            f.SetFloat("_Blend", 0f);
            f.SetOverrideTag("RenderType", "Transparent");
            f.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            f.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            f.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            f.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            f.SetFloat("_ZWrite", 1f);
            f.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            f.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            f.renderQueue = (int)RenderQueue.Transparent;
            fadeOf[m] = f;
            fadeMats.Add(f);
            return f;
        }

        // 이 아래 렌더러는 원래 재질로 돌려놓고 목록에서 뺌 (떨어져 나가는 부위·판재)
        public static void Solid(Transform t)
        {
            if (t == null) return;
            ShipFade f = t.GetComponentInParent<ShipFade>();
            if (f == null) return;
            for (int i = f.items.Count - 1; i >= 0; i--)
            {
                Item it = f.items[i];
                if (it.r == null) { f.items.RemoveAt(i); continue; }
                if (!it.r.transform.IsChildOf(t)) continue;
                it.r.sharedMaterials = it.orig;
                f.items.RemoveAt(i);
            }
        }

        void LateUpdate()
        {
            if (Time.time >= nextCheck)
            {
                nextCheck = Time.time + 0.1f;
                want = Occluding();
            }
            float target = want ? Alpha : 1f;
            if (Mathf.Approximately(a, target) && swapped == (a < 1f)) return;
            a = Mathf.MoveTowards(a, target, Time.deltaTime * Speed);
            bool on = a < 0.999f;
            if (on != swapped)
            {
                swapped = on;
                foreach (Item it in items) if (it.r != null) it.r.sharedMaterials = on ? it.fade : it.orig;
            }
            if (!on) return;
            foreach (Material m in fadeMats)
            {
                if (m == null || !m.HasProperty("_BaseColor")) continue;
                Color c = m.GetColor("_BaseColor");
                c.a = a;
                m.SetColor("_BaseColor", c);
            }
        }

        void OnDestroy()
        {
            foreach (Item it in items) if (it.r != null) it.r.sharedMaterials = it.orig;
        }

        private bool Occluding()
        {
            OrbitCamera oc = OrbitCamera.Main;
            if (oc == null || oc.FirstPerson || station == null || GetComponent<WarpIn>() != null) return false;
            Vector3 eye = oc.transform.position;
            Vector3 c = station.transform.position;
            float h = station.Extent * 0.6f;
            if (Crosses(eye, c) || Crosses(eye, c + Vector3.up * h) || Crosses(eye, c - Vector3.up * h)) return true;
            TetherPlayer p = TetherPlayer.Main;
            return p != null && Crosses(eye, p.transform.position);
        }

        // 선분이 함선 상자(로컬)를 지나나 (슬랩 검사)
        private bool Crosses(Vector3 a0, Vector3 b0)
        {
            Vector3 p = transform.InverseTransformPoint(a0), q = transform.InverseTransformPoint(b0);
            Vector3 d = q - p, mn = local.min, mx = local.max;
            float t0 = 0f, t1 = 1f;
            for (int i = 0; i < 3; i++)
            {
                if (Mathf.Abs(d[i]) < 1e-6f)
                {
                    if (p[i] < mn[i] || p[i] > mx[i]) return false;
                    continue;
                }
                float ta = (mn[i] - p[i]) / d[i], tb = (mx[i] - p[i]) / d[i];
                if (ta > tb) { float s = ta; ta = tb; tb = s; }
                t0 = Mathf.Max(t0, ta);
                t1 = Mathf.Min(t1, tb);
                if (t0 > t1) return false;
            }
            return true;
        }
    }
}
