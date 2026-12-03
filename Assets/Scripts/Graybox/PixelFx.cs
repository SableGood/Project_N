using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // 도트 이펙트 재생기 (Project_D PixelFx를 가져옴)
    //  - 그림: Resources/Fx/Fx_<이름>.png (격자 프레임) · 정보: Fx_<이름>.txt "프레임수 열수 칸너비 칸높이 fps 기준점X 기준점Y 반복(0/1)"
    //  - 카메라를 보는 판. 그림은 '오른쪽을 향해' 그려져 있어 화면에서의 방향만큼 돌리고, 왼쪽을 향하면 좌우 반전
    //  - metersPerPixel = 도트 한 칸의 월드 크기. follow(따라감)·vel(날아감)·life(반복 그림을 이 시간 동안) 선택
    public class PixelFx : MonoBehaviour
    {
        public const string MuzzleFlash = "Fx_muzzle_flash", MuzzleSmoke = "Fx_muzzle_smoke", ShotgunFlash = "Fx_shotgun_flash", ShotgunSmoke = "Fx_shotgun_smoke",
                            Explosion = "Fx_shell_explosion", Hit = "Fx_hit", Flame = "Fx_flame", Reticle = "Fx_reticle", Puff = "Fx_puff", Splat = "Fx_splat",
                            Pop = "Fx_pop", Starburst = "Fx_starburst", Blast = "Fx_envy_blast", PlayerHit = "Fx_player_hit", SmokePx = "Fx_smoke_px";
        public static int MaxActive = 220;

        private class Clip { public Sprite[] frames; public float fps; public bool loop; }
        private class Live
        {
            public SpriteRenderer sr; public Clip clip; public float t, speed, angle, life;
            public Transform follow; public bool following; public Vector3 local, vel; public Vector3 dir;
        }

        private static PixelFx instance;
        private static Material mat;
        private static readonly Dictionary<string, Clip> clips = new Dictionary<string, Clip>();
        private readonly List<Live> active = new List<Live>();
        private readonly Stack<SpriteRenderer> pool = new Stack<SpriteRenderer>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { instance = null; clips.Clear(); }

        public static Material SpriteMat()
        {
            if (mat == null) mat = new Material(Shader.Find("Sprites/Default"));
            return mat;
        }

        // worldDir: 이펙트가 향할 월드 방향 (화면에 투영해 각도를 구함). zero면 오른쪽
        public static void Play(string name, Vector3 pos, Vector3 worldDir, float metersPerPixel, Transform follow = null, float speed = 1f,
                                float alpha = 1f, Color? tint = null, Vector3 vel = default, float life = 0f)
        {
            Clip clip = Load(name);
            if (clip == null) return;
            Ensure();
            if (instance.active.Count >= MaxActive) return;
            SpriteRenderer sr = instance.pool.Count > 0 ? instance.pool.Pop() : instance.Create();
            sr.sprite = clip.frames[0];
            Color tc = tint ?? Color.white;
            sr.color = new Color(tc.r, tc.g, tc.b, alpha);
            sr.transform.position = pos;
            sr.transform.localScale = Vector3.one * Mathf.Max(0.0005f, metersPerPixel);
            sr.gameObject.SetActive(true);
            var l = new Live { sr = sr, clip = clip, speed = Mathf.Max(0.05f, speed), follow = follow, following = follow != null, vel = vel, dir = worldDir, life = life };
            if (follow != null) l.local = follow.InverseTransformPoint(pos);
            instance.active.Add(l);
            instance.Orient(l);
        }

        private static void Ensure()
        {
            if (instance != null) return;
            instance = new GameObject("PixelFx").AddComponent<PixelFx>();
        }

        private static Clip Load(string name)
        {
            if (clips.TryGetValue(name, out Clip c)) return c;
            c = null;
            Texture2D tex = Resources.Load<Texture2D>("Fx/" + name);
            TextAsset info = Resources.Load<TextAsset>("Fx/" + name);
            if (tex != null && info != null)
            {
                string[] v = info.text.Trim().Split(new[] { ' ', '\t', '\r', '\n' }, System.StringSplitOptions.RemoveEmptyEntries);
                if (v.Length >= 8)
                {
                    var inv = System.Globalization.CultureInfo.InvariantCulture;
                    int n = int.Parse(v[0]), cols = int.Parse(v[1]), fw = int.Parse(v[2]), fh = int.Parse(v[3]);
                    float fps = float.Parse(v[4], inv), px = float.Parse(v[5], inv), py = float.Parse(v[6], inv);
                    tex.filterMode = FilterMode.Point;
                    tex.wrapMode = TextureWrapMode.Clamp;
                    var frames = new Sprite[n];
                    var pivot = new Vector2(px / fw, 1f - py / fh);
                    for (int i = 0; i < n; i++)
                    {
                        int x = (i % cols) * fw, y = (i / cols) * fh;
                        frames[i] = Sprite.Create(tex, new Rect(x, tex.height - y - fh, fw, fh), pivot, 1f, 0, SpriteMeshType.FullRect);
                        frames[i].name = name + "_" + i;
                    }
                    c = new Clip { frames = frames, fps = Mathf.Max(1f, fps), loop = v[7] == "1" };
                }
            }
            if (c == null) Debug.LogWarning("[PixelFx] " + name + " 그림(.png)이나 정보(.txt)가 없음 (Resources/Fx)");
            clips[name] = c;
            return c;
        }

        private SpriteRenderer Create()
        {
            var go = new GameObject("Fx");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sharedMaterial = SpriteMat();
            sr.sortingOrder = 20;
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sr.receiveShadows = false;
            return sr;
        }

        // 화면에서의 방향 → 판 돌리기 (왼쪽을 향하면 좌우 반전)
        private void Orient(Live l)
        {
            Camera c = Camera.main;
            if (c == null) return;
            float ang = 0f;
            if (l.dir.sqrMagnitude > 1e-6f)
            {
                float x = Vector3.Dot(l.dir, c.transform.right), y = Vector3.Dot(l.dir, c.transform.up);
                if (Mathf.Abs(x) + Mathf.Abs(y) > 1e-5f) ang = Mathf.Atan2(y, x) * Mathf.Rad2Deg;
            }
            bool flip = ang > 90f || ang < -90f;
            if (flip) ang = ang > 0f ? ang - 180f : ang + 180f;
            l.sr.flipX = flip;
            l.sr.transform.rotation = c.transform.rotation * Quaternion.Euler(0f, 0f, ang);
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                Live l = active[i];
                l.t += dt * l.speed;
                int f = Mathf.FloorToInt(l.t * l.clip.fps);
                bool end = l.following && l.follow == null;   // 따라가던 것이 사라짐
                if (l.life > 0f) { if (l.t >= l.life) end = true; f %= l.clip.frames.Length; }
                else if (f >= l.clip.frames.Length) { if (l.clip.loop) { l.t = 0f; f = 0; } else end = true; }
                if (end) { l.sr.gameObject.SetActive(false); pool.Push(l.sr); active.RemoveAt(i); continue; }
                l.sr.sprite = l.clip.frames[f];
                if (l.follow != null) l.sr.transform.position = l.follow.TransformPoint(l.local);
                else if (l.vel != Vector3.zero) l.sr.transform.position += l.vel * dt;
                Orient(l);
            }
        }
    }
}
