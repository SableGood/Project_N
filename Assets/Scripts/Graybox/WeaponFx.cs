using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // 요격 포탑 발사 연출 (Project_D 포탑 무기 연출을 가져와 우주 거리에 맞게 키움)
    //  - 총구 화염(도트 시트) · 빠르게 날아가는 탄(BulletFx) · 탄피(무중력이라 돌며 떠가다 사라짐)
    //    v041 쏜 뒤 총구 연기는 뺌 (우주 배경과 안 맞음)
    //  - 레일건 빔 · 화염 방사 · 유탄·박격포 포탄(Shell) · 폭발 · 구름(끈끈이·연막)
    public static class WeaponFx
    {
        public const float Scale = 1.6f;   // Project_D보다 카메라가 멀어 이펙트를 키움

        private static Dictionary<string, Sprite> atlas;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { atlas = null; }

        // Project_D TechFx 낱장 모음 (shell 탄피 · grenade 유탄 · bomblet 소폭탄 · ember 불씨 …), 1유닛 너비
        public static Sprite Atlas(string name)
        {
            if (atlas == null)
            {
                atlas = new Dictionary<string, Sprite>();
                Texture2D tex = Resources.Load<Texture2D>("Fx/Fx_tech_atlas");
                TextAsset info = Resources.Load<TextAsset>("Fx/Fx_tech_atlas");
                if (tex != null && info != null)
                {
                    tex.filterMode = FilterMode.Point;
                    tex.wrapMode = TextureWrapMode.Clamp;
                    var inv = System.Globalization.CultureInfo.InvariantCulture;
                    foreach (string line in info.text.Split('\n'))
                    {
                        string[] v = line.Trim().Split(' ');
                        if (v.Length < 7) continue;
                        int x = int.Parse(v[1]), y = int.Parse(v[2]), w = int.Parse(v[3]), h = int.Parse(v[4]);
                        var piv = new Vector2(float.Parse(v[5], inv), float.Parse(v[6], inv));
                        atlas[v[0]] = Sprite.Create(tex, new Rect(x, tex.height - y - h, w, h), piv, w, 0, SpriteMeshType.FullRect);
                    }
                }
            }
            return atlas.TryGetValue(name, out Sprite s) ? s : null;
        }

        // 총구 화염 (v041 연기 없음)
        public static void Flash(FireStyle style, Transform muzzle, Vector3 dir, float mul = 1f)   // v058 mul = 화염 크기 배율 (유인 개틀링 1.5)
        {
            if (muzzle == null) return;
            Vector3 p = muzzle.position;
            Sfx.Turret(style, p);   // v052 포탑 사격 소리 (같은 묶음은 최소 간격·동시 수 제한)
            switch (style)
            {
                case FireStyle.Shotgun:
                    PixelFx.Play(PixelFx.ShotgunFlash, p, dir, 0.7f / 30f * Scale, muzzle);
                    return;
                case FireStyle.Rail:
                    PixelFx.Play(PixelFx.MuzzleFlash, p, dir, 0.8f / 22f * Scale, muzzle, 1f, 1f, new Color(0.6f, 0.95f, 1f));
                    return;
                case FireStyle.Flamer:
                    return;
                case FireStyle.Grenade:
                case FireStyle.Mortar:
                    PixelFx.Play(PixelFx.MuzzleFlash, p, dir, 0.9f / 22f * Scale, muzzle);
                    return;
                case FireStyle.Sniper:
                    PixelFx.Play(PixelFx.MuzzleFlash, p, dir, 1.0f / 22f * Scale, muzzle);
                    return;
            }
            float size = (style == FireStyle.Smg || style == FireStyle.Minigun ? 0.55f : style == FireStyle.Precision ? 0.85f : 0.7f) * mul;
            PixelFx.Play(PixelFx.MuzzleFlash, p, dir, size / 22f * Scale, muzzle);
        }

        // 탄 (머리 밝고 꼬리 투명). 분류별 길이·굵기·속도·색 (Project_D BulletFx 분류 색)
        public static void Bullet(FireStyle style, Vector3 from, Vector3 to, bool tracer = false)
        {
            switch (style)
            {
                case FireStyle.Smg:
                case FireStyle.Minigun: BulletFx.Spawn(from, to, 0.5f, 0.6f, 125f, "#f2ffd6", "#a8e85c", 0.2f); break;
                case FireStyle.Shotgun: BulletFx.Spawn(from, to, 0.34f, 0.55f, 110f, "#fff6d0", "#ffd23f", 0.2f); break;
                case FireStyle.Precision: BulletFx.Spawn(from, to, 1.4f, 1.25f, 145f, "#ffe8d6", "#ff7a2e", 0.45f); break;
                case FireStyle.MG:
                case FireStyle.Gatling:
                    if (tracer) BulletFx.Spawn(from, to, 1.3f, 1.3f, 125f, "#ffd0c0", "#ff3a22", 0.6f);
                    else BulletFx.Spawn(from, to, 1.3f, 1.1f, 125f, "#ffd6cc", "#ff4a3a", 0.35f);
                    break;
                case FireStyle.Sniper: BulletFx.Spawn(from, to, 2.6f, 1.45f, 230f, "#ffffff", "#8fd2ff", 0.55f, 0.35f); break;
                default: BulletFx.Spawn(from, to, 1.1f, 1f, 130f, "#fffff0", "#ffcc59", 0.35f); break;
            }
        }

        // 레일건 빔: 굵은 빛줄기가 잠깐 남았다 가늘어지며 사라짐
        public static void Beam(Vector3 from, Vector3 to, float width, Color c, float life)
        {
            var go = new GameObject("RailBeam");
            go.AddComponent<FxBeam>().Init(from, to, width * Scale, c, life);
        }

        // 화염 방사: 불꽃 그림 몇 장이 총구에서 앞으로 날아감
        public static void FlameStream(Vector3 from, Vector3 dir, float range)
        {
            for (int i = 0; i < 3; i++)
            {
                Vector3 d = (dir + Random.insideUnitSphere * 0.18f).normalized;
                float spd = range / Random.Range(0.45f, 0.6f);
                PixelFx.Play(PixelFx.Flame, from + d * Random.Range(0f, 1.5f), Vector3.up, 0.09f * Scale * Random.Range(0.8f, 1.3f), null, Random.Range(0.8f, 1.2f), 0.9f, null, d * spd);
            }
        }

        public static void Explosion(Vector3 pos, float radius)
        {
            // v027 Project_D 'envy' 폭발 (128칸, 가장 넓을 때 ~105px → 예전 폭발과 같은 크기가 되게 radius/32)
            Sfx.At("exp.small", pos, Mathf.Clamp(radius / 4f, 0.5f, 1.2f));   // v052
            PixelFx.Play(PixelFx.Blast, pos, Vector3.zero, radius / 32f, null, Random.Range(0.9f, 1.1f));
        }

        // v027 Project_D 몹 피격 (Fx_hit: 불꽃 십자 + 튀는 불티, 때린 쪽 → 맞은 쪽 방향). 매번 (예전 50%), 크기는 맞은 것 크기만큼
        public static void HitSpark(Vector3 pos, Vector3 dir, float size = 1f)
        {
            float k = size < 1f ? Mathf.Max(0.4f, size) : Mathf.Lerp(1f, 2.4f, Mathf.InverseLerp(1f, 10f, size));
            PixelFx.Play(PixelFx.Hit, pos, dir, k * Scale / 80f, null, 1f, 1f);
        }

        // 탄피 (v016: Project_D 탑뷰 사격의 도트 탄피 HitEffects.EjectCasing): 총구 뒤 옆으로 튀어나와 돌며 떠가다 사라짐 (무중력)
        //  권총탄(SMG·미니건) · 소총탄(소총·정밀·기관총·개틀링) · 산탄 · 저격(소총탄을 크게) · 유탄(짧고 굵은 탄피를 크게)
        //  레일건(에너지)·화염 방사·박격포(앞으로 장전)는 탄피 없음. 쏠 때마다 하나씩이라 연사가 빠르면 그만큼 줄지어 나옴
        public static void Casing(FireStyle style, Vector3 muzzle, Vector3 dir, Vector3 up, float rate = 1f)
        {
            CasingFx.Kind kind;
            float len;
            switch (style)
            {
                case FireStyle.Smg: case FireStyle.Minigun: kind = CasingFx.Kind.Pistol; len = 0.1f; break;
                case FireStyle.Rifle: case FireStyle.Precision: case FireStyle.MG: case FireStyle.Gatling: kind = CasingFx.Kind.Rifle; len = 0.15f; break;
                case FireStyle.Shotgun: kind = CasingFx.Kind.Shotgun; len = 0.16f; break;
                case FireStyle.Sniper: kind = CasingFx.Kind.Rifle; len = 0.3f; break;
                case FireStyle.Grenade: kind = CasingFx.Kind.Grenade; len = 0.28f; break;
                default: return;
            }
            Vector3 side = Vector3.Cross(up, dir).normalized;
            Vector3 p = muzzle - dir * 0.45f;
            float scatter = rate >= 6f ? 0.3f : 1f;   // 연사가 빠르면 같은 쪽으로 줄지어 (덜 흩어짐)
            Vector3 v = side * Random.Range(2f, 2f + 1.2f * scatter) + up * Random.Range(1.3f, 1.3f + 1.1f * scatter) - dir * Random.Range(0.2f, 0.2f + 0.6f * scatter);
            CasingFx.Spawn(kind, p, v, len * Scale * Random.Range(0.95f, 1.05f));
        }
    }

    // 도트 탄피 (Project_D HitEffects의 코드 그림 그대로 + 유탄). 스프라이트 하나씩 모아서 돌림 (오브젝트 재사용)
    public class CasingFx : MonoBehaviour
    {
        public enum Kind { Pistol, Rifle, Shotgun, Grenade }
        public const int Max = 160;
        public const float Life = 1.4f;

        private class Piece { public SpriteRenderer sr; public Vector3 vel; public float age, spin, roll; }
        private static CasingFx instance;
        private static Sprite[] sprites;
        private readonly List<Piece> active = new List<Piece>();
        private readonly Stack<SpriteRenderer> pool = new Stack<SpriteRenderer>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { instance = null; sprites = null; }

        public static void Spawn(Kind kind, Vector3 pos, Vector3 vel, float size)
        {
            if (instance == null) instance = new GameObject("CasingFx").AddComponent<CasingFx>();
            Ensure();
            if (instance.active.Count >= Max) instance.active[0].age = Life;   // 가장 오래된 것부터 지움
            SpriteRenderer sr = instance.pool.Count > 0 ? instance.pool.Pop() : instance.Make();
            sr.sprite = sprites[(int)kind];
            sr.color = Color.white;
            sr.transform.position = pos;
            sr.transform.localScale = Vector3.one * size;
            sr.gameObject.SetActive(true);
            instance.active.Add(new Piece { sr = sr, vel = vel, spin = Random.Range(720f, 1440f) * (Random.value < 0.5f ? -1f : 1f), roll = Random.Range(0f, 360f) });
        }

        private SpriteRenderer Make()
        {
            var go = new GameObject("Casing");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sharedMaterial = PixelFx.SpriteMat();
            sr.sortingOrder = 15;
            return sr;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            Camera c = Camera.main;
            Quaternion face = c != null ? c.transform.rotation : Quaternion.identity;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                Piece p = active[i];
                p.age += dt;
                if (p.age >= Life || p.sr == null)
                {
                    if (p.sr != null) { p.sr.gameObject.SetActive(false); pool.Push(p.sr); }
                    active.RemoveAt(i);
                    continue;
                }
                Transform t = p.sr.transform;
                t.position += p.vel * dt;
                p.roll += p.spin * dt;
                t.rotation = face * Quaternion.Euler(0f, 0f, p.roll);
                float k = p.age / Life;
                p.sr.color = new Color(1f, 1f, 1f, k < 0.65f ? 1f : Mathf.Lerp(1f, 0f, (k - 0.65f) / 0.35f));
            }
        }

        // 도트 탄피 (왼쪽 = 바닥/뇌관, 오른쪽 = 입구). L/M/D 황동 밝음·중간·어두움, K 입구, r/R/X 빨강(산탄 플라스틱), . 투명
        private static void Ensure()
        {
            if (sprites != null) return;
            sprites = new Sprite[4];
            sprites[(int)Kind.Pistol] = Pixel(new[] { "MLLL", "DMMK", "DDDD" });                                   // 짧고 굵은 권총탄
            sprites[(int)Kind.Rifle] = Pixel(new[] { "MLLLLM..", "DMMMMMMK", "DDDDDM.." });                        // 길고 목이 가는 소총탄
            sprites[(int)Kind.Shotgun] = Pixel(new[] { "MLrrrR", "DMRRRX", "DMRRRX", "DDXXXX" });                  // 황동 바닥 + 빨간 몸통
            sprites[(int)Kind.Grenade] = Pixel(new[] { "MLLLLLM", "DMMMMMK", "DMMMMMK", "DMMMMMK", "DDDDDDM" });   // 유탄: 짧고 굵은 대구경
        }

        private static Sprite Pixel(string[] rows)
        {
            int h = rows.Length, w = rows[0].Length;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    Color c;
                    switch (rows[h - 1 - y][x])
                    {
                        case 'L': c = new Color(1f, 0.87f, 0.48f); break;
                        case 'M': c = new Color(0.88f, 0.66f, 0.26f); break;
                        case 'D': c = new Color(0.6f, 0.42f, 0.15f); break;
                        case 'K': c = new Color(0.32f, 0.22f, 0.1f); break;
                        case 'r': c = new Color(0.95f, 0.32f, 0.26f); break;
                        case 'R': c = new Color(0.78f, 0.17f, 0.15f); break;
                        case 'X': c = new Color(0.48f, 0.08f, 0.08f); break;
                        default: c = new Color(0f, 0f, 0f, 0f); break;
                    }
                    tex.SetPixel(x, y, c);
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), w);
        }
    }

    // 날아가는 탄 (Project_D BulletFx): 짧은 선이 총구에서 맞은 곳까지 빠르게 날아감 (판정은 쏘는 순간)
    public class BulletFx : MonoBehaviour
    {
        private class Shot { public LineRenderer lr; public Vector3 from, dir; public float dist, travel, speed, length, trail; public Color trailColor; }
        private class Linger { public LineRenderer lr; public float life, max; public Color col; }
        private static BulletFx instance;
        private readonly List<Shot> active = new List<Shot>();
        private readonly List<Linger> lingers = new List<Linger>();
        private readonly Stack<LineRenderer> pool = new Stack<LineRenderer>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { instance = null; }

        private static Color H(string hex) { ColorUtility.TryParseHtmlString(hex, out Color c); return c; }
        private static Color Sat(Color c) { float l = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f; return Color.Lerp(new Color(l, l, l, c.a), c, 0.5f); }

        // len·width·speed는 Project_D 값 (×WeaponFx.Scale·속도 ×2), trail = 맞은 뒤 남는 잔상(초)
        public static void Spawn(Vector3 from, Vector3 to, float len, float widthMul, float speed, string head, string tail, float glow, float trail = 0f)
        {
            Vector3 d = to - from;
            float dist = d.magnitude;
            if (dist < 0.3f) return;
            if (instance == null) instance = new GameObject("BulletFx").AddComponent<BulletFx>();
            if (instance.active.Count > 160) return;
            float s = WeaponFx.Scale;
            Color hc = Sat(H(head)), tc = Sat(H(tail));
            tc.a = 0f;
            LineRenderer lr = instance.Take(tc, hc, 0.035f * widthMul * s * 1.6f);
            Vector3 dir = d / dist;
            float first = Mathf.Min(dist, len * s * 0.5f);
            lr.SetPosition(0, from);
            lr.SetPosition(1, from + dir * first);
            lr.enabled = true;
            Color trailC = Sat(H(tail));
            instance.active.Add(new Shot { lr = lr, from = from, dir = dir, dist = dist, travel = first, speed = speed * 2f, length = len * s * 1.5f, trail = trail, trailColor = trailC });
        }

        private LineRenderer Take(Color tail, Color head, float width)
        {
            LineRenderer lr = pool.Count > 0 ? pool.Pop() : Create();
            lr.startColor = tail;
            lr.endColor = head;
            lr.widthMultiplier = width;
            return lr;
        }

        private LineRenderer Create()
        {
            var go = new GameObject("Bullet");
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.sharedMaterial = BeamTex.Mat(BeamTex.Style.Soft);   // v047 가운데 심 + 흐린 가장자리 (단색이면 눈이 아픔)
            lr.textureMode = LineTextureMode.Stretch;
            lr.numCapVertices = 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            return lr;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                Shot s = active[i];
                s.travel += s.speed * dt;
                if (s.travel - s.length >= s.dist)
                {
                    if (s.trail > 0f)
                    {
                        LineRenderer t = Take(new Color(s.trailColor.r, s.trailColor.g, s.trailColor.b, 0f), s.trailColor, s.lr.widthMultiplier * 0.5f);
                        t.SetPosition(0, s.from);
                        t.SetPosition(1, s.from + s.dir * s.dist);
                        t.enabled = true;
                        lingers.Add(new Linger { lr = t, life = s.trail, max = s.trail, col = s.trailColor });
                    }
                    s.lr.enabled = false;
                    pool.Push(s.lr);
                    active.RemoveAt(i);
                    continue;
                }
                float headD = Mathf.Min(s.travel, s.dist), tailD = Mathf.Clamp(s.travel - s.length, 0f, s.dist);
                s.lr.SetPosition(0, s.from + s.dir * tailD);
                s.lr.SetPosition(1, s.from + s.dir * headD);
            }
            for (int i = lingers.Count - 1; i >= 0; i--)
            {
                Linger l = lingers[i];
                l.life -= dt;
                if (l.life <= 0f) { l.lr.enabled = false; pool.Push(l.lr); lingers.RemoveAt(i); continue; }
                float a = l.life / l.max * 0.6f;
                l.lr.startColor = new Color(l.col.r, l.col.g, l.col.b, 0f);
                l.lr.endColor = new Color(l.col.r, l.col.g, l.col.b, a);
            }
        }
    }

    // 레일건 빔 (굵게 → 가늘게, 바깥 빛 한 겹)
    public class FxBeam : MonoBehaviour
    {
        private LineRenderer core, glow;
        private float life, max, width;
        private Color col;

        public void Init(Vector3 a, Vector3 b, float w, Color c, float t)
        {
            width = w; col = c; life = max = t;
            core = Line("Core", a, b, 1);
            glow = Line("Glow", a, b, 0);
            Update();
        }

        private LineRenderer Line(string n, Vector3 a, Vector3 b, int order)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.SetPosition(0, a);
            lr.SetPosition(1, b);
            // v047 심 = 앞으로 흐르는 마디 빔 · 바깥 빛 = 흐린 가장자리
            lr.sharedMaterial = order == 1 ? BeamTex.Mat(BeamTex.Style.Beam, 2.5f, 3f) : BeamTex.Mat(BeamTex.Style.Soft);
            lr.textureMode = order == 1 ? LineTextureMode.Tile : LineTextureMode.Stretch;
            lr.sortingOrder = order;
            lr.numCapVertices = 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            return lr;
        }

        void Update()
        {
            life -= Time.deltaTime;
            if (life <= 0f) { Destroy(gameObject); return; }
            float k = life / max;
            core.widthMultiplier = width * (0.35f + 0.65f * k);
            core.startColor = core.endColor = Color.Lerp(col, Color.white, 0.6f * k);
            glow.widthMultiplier = width * 3f * k;
            glow.startColor = glow.endColor = new Color(col.r, col.g, col.b, 0.35f * k);
        }
    }

    // 떠다니는 낱장 (탄피·소폭탄): 돌며 날아가다 끝에 흐려짐
    public class FxSprite : MonoBehaviour
    {
        private Vector3 vel;
        private float spin, life, max, roll;
        private SpriteRenderer sr;

        public static FxSprite Spawn(Sprite sprite, Vector3 pos, Vector3 vel, float size, float spin, float life)
        {
            if (sprite == null) return null;
            var go = new GameObject("FxSprite");
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * size;
            var f = go.AddComponent<FxSprite>();
            f.sr = go.AddComponent<SpriteRenderer>();
            f.sr.sprite = sprite;
            f.sr.sharedMaterial = PixelFx.SpriteMat();
            f.sr.sortingOrder = 15;
            f.vel = vel; f.spin = spin; f.life = f.max = life; f.roll = Random.Range(0f, 360f);
            return f;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            life -= dt;
            if (life <= 0f) { Destroy(gameObject); return; }
            transform.position += vel * dt;
            roll += spin * dt;
            Camera c = Camera.main;
            if (c != null) transform.rotation = c.transform.rotation * Quaternion.Euler(0f, 0f, roll);
            float a = Mathf.Clamp01(life / (max * 0.35f));
            sr.color = new Color(1f, 1f, 1f, a);
        }
    }

    // 유탄·박격포 포탄: 맞힐 자리(데브리가 갈 곳)로 날아가 터짐. 박격포는 위로 휘어 날아감
    public class Shell : MonoBehaviour
    {
        private Vector3 a, ctrl, b;
        private float t, dur, roll;
        private TechNode node;
        private Station st;
        private float dmg;
        private SpriteRenderer sr;

        public static void Launch(Vector3 from, Vector3 to, Vector3 up, bool lob, float speed, TechNode n, float damage, Station station)
        {
            var go = new GameObject("Shell");
            go.transform.position = from;
            var s = go.AddComponent<Shell>();
            s.a = from; s.b = to; s.node = n; s.st = station; s.dmg = damage;
            float dist = Vector3.Distance(from, to);
            s.ctrl = (from + to) * 0.5f;   // v027 진공이라 포물선 없이 일직선 (박격포·유탄 모두)
            s.dur = Mathf.Max(0.15f, dist / speed);
            s.sr = go.AddComponent<SpriteRenderer>();
            s.sr.sprite = WeaponFx.Atlas("grenade");
            s.sr.sharedMaterial = PixelFx.SpriteMat();
            go.transform.localScale = Vector3.one * (lob ? 0.22f : 0.18f) * WeaponFx.Scale;   // v029 박격포·유탄·공중 지원 포탄 작게 (0.5·0.4 → 0.22·0.18)
        }

        void Update()
        {
            t += Time.deltaTime / dur;
            float u = Mathf.Min(1f, t);
            Vector3 p = (1 - u) * (1 - u) * a + 2f * (1 - u) * u * ctrl + u * u * b;
            transform.position = p;
            roll += 540f * Time.deltaTime;
            Camera c = Camera.main;
            if (c != null) transform.rotation = c.transform.rotation * Quaternion.Euler(0f, 0f, roll);
            // v027 연기 꼬리 없앰 (깔끔하게)
            if (t < 1f) return;
            Detonate(b, node, dmg, st);
            Destroy(gameObject);
        }

        // 폭발 (집속탄 소폭탄·끈끈이·연막 구름까지)
        public static void Detonate(Vector3 at, TechNode n, float damage, Station st)
        {
            float r = n.SplashR > 0f ? n.SplashR : 4f;
            WeaponFx.Explosion(at, r);
            TurretModule.AreaDamage(at, r, damage, damage * (n.SplashMul > 0f ? n.SplashMul : 0.7f), n, st);
            switch (n.Gimmick)
            {
                case Gimmick.Cluster:
                    for (int i = 0; i < Mathf.RoundToInt(n.V1); i++)
                    {
                        Vector3 off = Random.onUnitSphere * Random.Range(r * 0.6f, r * 1.4f);
                        FxBomblet.Spawn(at, at + off, Random.Range(0.25f, 0.5f), n, damage * n.V2, st);
                    }
                    break;
                case Gimmick.Sticky:
                    FxCloud.Spawn(at, r, n.V2, FxCloud.Kind.Sticky, n.V1);
                    break;
                case Gimmick.Smoke:
                    FxCloud.Spawn(at, r * 1.2f, n.V2, FxCloud.Kind.Smoke, n.V1);
                    break;
            }
        }
    }

    // 집속탄 소폭탄: 흩어져 날아가 작게 터짐
    public class FxBomblet : MonoBehaviour
    {
        private Vector3 a, b;
        private float t, dur, dmg;
        private TechNode node;
        private Station st;

        public static void Spawn(Vector3 from, Vector3 to, float time, TechNode n, float damage, Station station)
        {
            FxSprite s = FxSprite.Spawn(WeaponFx.Atlas("bomblet"), from, Vector3.zero, 0.15f * WeaponFx.Scale, 720f, time + 0.05f);
            if (s == null) return;
            var b = s.gameObject.AddComponent<FxBomblet>();
            b.a = from; b.b = to; b.dur = time; b.node = n; b.dmg = damage; b.st = station;
        }

        void Update()
        {
            t += Time.deltaTime / dur;
            transform.position = Vector3.Lerp(a, b, Mathf.Min(1f, t));
            if (t < 1f) return;
            float r = (node.SplashR > 0f ? node.SplashR : 4f) * 0.55f;
            PixelFx.Play(PixelFx.Pop, b, Vector3.zero, r / 9f, null, 1f, 1f, new Color(1f, 0.8f, 0.5f));
            TurretModule.AreaDamage(b, r, dmg, dmg, node, st);
            Destroy(this);
        }
    }

    // 끈끈이 구름(안의 데브리 감속) · 연막(안의 데브리가 부딪혀 주는 피해 감소)
    public class FxCloud : MonoBehaviour
    {
        public enum Kind { Sticky, Smoke }
        private Kind kind;
        private float radius, life, amount, nextPuff;

        public static void Spawn(Vector3 at, float radius, float time, Kind k, float amount)
        {
            var go = new GameObject("Cloud_" + k);
            go.transform.position = at;
            var c = go.AddComponent<FxCloud>();
            c.kind = k; c.radius = radius; c.life = time; c.amount = amount;
            if (k == Kind.Sticky) PixelFx.Play(PixelFx.Splat, at, Vector3.zero, radius / 22f, null, 1f, 0.9f, new Color(0.6f, 1f, 0.55f));
        }

        void Update()
        {
            life -= Time.deltaTime;
            if (life <= 0f) { Destroy(gameObject); return; }
            Vector3 c = transform.position;
            float r2 = radius * radius;
            foreach (Debris d in Debris.All)
            {
                if (d == null || (d.transform.position - c).sqrMagnitude > r2) continue;
                if (kind == Kind.Sticky) d.Slow(amount);
                else d.SoftenImpact(amount, 0.25f);
            }
            if (Time.time < nextPuff) return;
            nextPuff = Time.time + 0.22f;
            Color col = kind == Kind.Sticky ? new Color(0.6f, 1f, 0.55f) : new Color(0.8f, 0.83f, 0.9f);
            PixelFx.Play(PixelFx.Puff, c + Random.insideUnitSphere * radius * 0.7f, Vector3.up, radius / 26f * Random.Range(0.8f, 1.2f), null, 0.7f, 0.7f, col);
        }
    }
}
