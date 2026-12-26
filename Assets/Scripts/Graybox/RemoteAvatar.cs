using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v168 다른 사람의 플레이어: 받은 상태(AvatarState)를 모아 두고 조금 늦게(Delay) 사이를 채워 그림 → 끊겨 와도 매끈함
    //  - 몸·총·OR-10N·조종석 앉은 모습은 내 플레이어와 같은 코드(PlayerAnim)가 그림 · 여기서는 자리·생명선·총구 불꽃·소리만
    //  - 시험: F1 창 '동료 보기' = 내 상태를 바이트로 바꿔 초당 20번, 몇 개는 일부러 잃어버리고 1.2초 늦게 되돌려 받음 → 다른 사람 눈에 내가 어떻게 보이는지
    public class RemoteAvatar : MonoBehaviour, IPlayerTarget
    {
        // v182 적은 가까운 사람을 노림 → 동료도 표적 (맞는 것은 그 사람 화면에서)
        Vector3 IPlayerTarget.Pos => transform.position;
        Vector3 IPlayerTarget.Velocity => State.Vel;
        bool IPlayerTarget.Exposed => Has && State.Outside && !Quiet;
        void IPlayerTarget.TakeHit(float dmg, Vector3 from) { }
        public static readonly List<RemoteAvatar> All = new List<RemoteAvatar>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { All.Clear(); echo = null; }

        public string Name = "동료";
        public Color Tint = new Color(0.45f, 0.85f, 1f);
        private readonly MateOutline outline = new MateOutline(), rideLine = new MateOutline();   // v207 몸 · v208 탈것 둘레의 선 (Tint 색)
        public float Delay = 0.12f;            // 받은 시각보다 이만큼 늦게 그림 (한두 묶음을 잃어도 이어지게)
        public AvatarState State { get; private set; }
        public bool Shown { get; private set; }
        public bool Has { get; private set; }  // 상태를 한 번이라도 받음
        public bool Quiet => Has && Net.Online && Time.unscaledTime - heard > 2.5f;   // v174 소식이 끊김 (20초 뒤에는 방에서 빠짐)
        private float heard;
        public Vector3 TagPoint => AvatarSeats.ShipOf(State) is Craft c && c != null ? c.transform.position + Vector3.up * (c.Radius * 0.6f + 1f) : anim != null ? anim.HeadPoint + Vector3.up * 0.45f : transform.position + Vector3.up;

        private readonly List<AvatarState> buf = new List<AvatarState>();
        private PlayerModel.Rig rig;
        private PlayerAnim anim;
        private LineRenderer rope;
        private Renderer lens;
        private Station station;
        private float clock = -1f;             // 보낸 쪽 시계로 지금 그리는 때
        private int shots = -1;
        private byte suit;
        private int gear;
        private bool visible = true;
        private static readonly Vector3[] ropeP = new Vector3[18];
        private static Material green, yellow, red;

        public static RemoteAvatar Spawn(string name, Station st)
        {
            var go = new GameObject("Avatar_" + name);
            var r = go.AddComponent<RemoteAvatar>();
            r.Name = name;
            r.station = st;
            r.rig = PlayerModel.Build(go.transform, new Vector3(0f, -0.9f, 0f), false);
            if (r.rig == null) { Destroy(go); return null; }
            GB.SetLayer(go, GB.PlayerLayer);
            r.anim = go.AddComponent<PlayerAnim>();
            r.anim.Bind(r.rig);
            r.lens = r.rig.LensRenderer;
            r.rope = new GameObject("Lifeline").AddComponent<LineRenderer>();
            r.rope.transform.SetParent(go.transform, false);
            r.rope.useWorldSpace = true;
            r.rope.startWidth = r.rope.endWidth = 0.1f;
            r.rope.positionCount = ropeP.Length;
            r.rope.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.rope.receiveShadows = false;
            BeamTex.Apply(r.rope, BeamTex.Style.Rope, new Color(0.45f, 0.8f, 1f), 0.35f);   // 내 생명선(주황)과 다른 색
            All.Add(r);
            if (Net.Shared) PlayerTargets.All.Add(r);
            return r;
        }

        public void SetTint(Color c) { Tint = c; if (rope != null) BeamTex.Apply(rope, BeamTex.Style.Rope, c, 0.35f); }   // v199 생명선도 그 사람 색
        void OnDestroy() { All.Remove(this); PlayerTargets.All.Remove(this); }

        public void Push(in AvatarState s)
        {
            heard = Time.unscaledTime;
            int i = buf.Count;
            while (i > 0 && buf[i - 1].Time > s.Time) i--;   // 순서가 바뀌어 와도
            if (i > 0 && Mathf.Approximately(buf[i - 1].Time, s.Time)) return;
            buf.Insert(i, s);
            if (buf.Count > 64) buf.RemoveAt(0);
        }

        void LateUpdate()
        {
            if (buf.Count == 0) { Show(false); return; }
            float dt = Net.Online ? Mathf.Min(Time.unscaledDeltaTime, 0.1f) : Time.deltaTime, newest = buf[buf.Count - 1].Time;   // v171 보낸 쪽과 같은 실제 시간
            // 시계: 가장 새것 - Delay 를 천천히 따라감 (크게 어긋나면 바로 맞춤)
            float want = newest - Delay;
            if (clock < 0f || Mathf.Abs(want - clock) > 1f) clock = want;
            else clock += dt * Mathf.Clamp(1f + (want - clock) * 2f, 0.8f, 1.25f);
            while (buf.Count > 2 && buf[1].Time <= clock) buf.RemoveAt(0);
            AvatarState s;
            if (buf.Count >= 2 && clock <= buf[1].Time)
                s = AvatarState.Lerp(buf[0], buf[1], Mathf.InverseLerp(buf[0].Time, buf[1].Time, clock));
            else
            {
                s = buf[buf.Count - 1];
                float ahead = Mathf.Clamp(clock - s.Time, 0f, 0.25f);   // 끊김: 0.25초까지는 가던 대로
                if (s.Outside) s.Pos += s.Vel * ahead;
            }
            State = s;
            Has = true;
            transform.SetPositionAndRotation(s.Pos, s.Rot);
            if (s.Suit != suit) { suit = s.Suit; PlayerModel.ApplySuit(rig, Upgrades.ModelOf((SuitKind)suit)); }
            if (s.Gear != gear) { gear = s.Gear; PlayerModel.ApplyGear(rig, gear); }   // v188
            if (rig != null && s.Paint != rig.Paint) PlayerModel.ApplyPaint(rig, s.Paint);   // v195
            // 내가 앉은 자리와 같으면(시험) 겹치므로 숨김
            AvatarState me = TetherPlayer.Main != null && TetherPlayer.Main.Anim != null ? TetherPlayer.Main.Anim.State : default;
            bool seat = s.Seated && AvatarSeats.Find(s, out _, out _) && !(me.Seated && me.Seat == s.Seat);
            Show(!Cine.Active && (s.Outside || seat));
            anim.VelMax = 12f;
            if (dt > 0f) anim.Drive(s, dt);
            Lens(s);
            Rope(s);
            int who = All.IndexOf(this);
            if (Shown) outline.Draw(transform, who, Tint, FxKit.Cam);   // v207
            if (!Cine.Active && s.Seated && !(me.Seated && me.Seat == s.Seat)) rideLine.Draw(AvatarSeats.RideOf(s), who, Tint, FxKit.Cam);   // v208
            if (shots < 0) shots = s.Shots;
            else if (s.Shots != shots)
            {
                int n = Mathf.Min(3, (ushort)(s.Shots - shots));
                shots = s.Shots;
                if (Shown && s.Outside) for (int i = 0; i < n; i++) Fire(s);
            }
        }

        private void Show(bool on)
        {
            Shown = on;
            if (visible == on) return;
            visible = on;
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true)) if (r != rope) r.enabled = on;
        }

        private void Lens(in AvatarState s)
        {
            if (lens == null) return;
            if (green == null)
            {
                green = GB.Glow(new Color(0.3f, 1f, 0.45f), 2.5f);
                yellow = GB.Glow(new Color(1f, 0.85f, 0.2f), 2.5f);
                red = GB.Glow(new Color(1f, 0.25f, 0.2f), 3f);
            }
            lens.sharedMaterial = s.OrionLevel == 2 ? red : s.OrionLevel == 1 ? yellow : green;
        }

        // 생명선: 배낭 → 에어록 고리 (가운데가 조금 처진 곡선)
        private void Rope(in AvatarState s)
        {
            bool on = Shown && s.Outside && station != null && station.TetherAnchor != null;
            if (rope.enabled != on) rope.enabled = on;
            if (!on) return;
            Vector3 a = station.TetherAnchor.position, b = anim.BackPoint, d = b - a, c = station.transform.position;
            float len = d.magnitude;
            Vector3 mid = (a + b) * 0.5f, outw = (mid - c).sqrMagnitude > 0.01f ? (mid - c).normalized : Vector3.up;
            Vector3 bow = (outw * 0.18f + Vector3.up * Mathf.Sin(Time.time * 0.7f) * 0.03f) * len;
            for (int i = 0; i < ropeP.Length; i++)
            {
                float u = i / (ropeP.Length - 1f);
                ropeP[i] = a + d * u + bow * (4f * u * (1f - u));
            }
            rope.SetPositions(ropeP);
        }

        // 다른 사람이 쏨: 총구 불꽃 + 날아가는 탄 + 그 자리 소리 (피해는 방장이 계산)
        private void Fire(in AvatarState s)
        {
            if (s.Weapon < 0 || s.Weapon >= WeaponDefs.All.Length) return;
            WeaponDef w = WeaponDefs.All[s.Weapon];
            Vector3 from = anim.GunTip, to = s.Aim, d = to - from;
            if (d.sqrMagnitude < 0.01f) return;
            DotFx.Muzzle(from, d, Mathf.Max(0.3f, w.FlashSize), w.FlashTint);
            if (w.Kind != WeaponKind.Cutter) WeaponFx.Bullet(w.Kind == WeaponKind.Rail ? FireStyle.Rail : FireStyle.Smg, from, to);
            Sfx.At("fp." + w.Code, from, 0.55f);
        }

        // ── 시험: 내 상태를 되돌려 받음 ──
        private static RemoteAvatar echo;
        public static bool EchoOn => echo != null;
        public static void ToggleEcho(Station st)
        {
            if (echo != null) { Destroy(echo.gameObject); echo = null; return; }
            echo = Spawn("나 (1.2초 전)", st);
            if (echo != null) echo.gameObject.AddComponent<EchoFeed>().To = echo;
        }

        // 보내기 흉내: 초당 20번 · 바이트로 바꿨다 되돌림 · 100개에 5개는 잃어버림 · 옆으로 2.5m 비켜 세움
        private class EchoFeed : MonoBehaviour
        {
            public RemoteAvatar To;
            private readonly Queue<byte[]> line = new Queue<byte[]>();
            private readonly System.IO.MemoryStream ms = new System.IO.MemoryStream();
            private float next;
            private AvatarState mine;
            public static int Bytes;
            void Update()
            {
                TetherPlayer p = TetherPlayer.Main;
                if (p == null || To == null || Time.time < next) return;
                next = Time.time + 0.05f;
                p.Fill(ref mine);
                AvatarState s = mine;
                if (s.Outside) s.Pos += p.transform.right * 2.5f;
                ms.SetLength(0);
                using (var w = new System.IO.BinaryWriter(ms, System.Text.Encoding.UTF8, true)) s.Write(w);
                Bytes = (int)ms.Length;
                line.Enqueue(ms.ToArray());
                while (line.Count > 24)   // 1.2초 뒤에 도착
                {
                    byte[] b = line.Dequeue();
                    if (Random.value < 0.05f) continue;
                    using (var r = new System.IO.BinaryReader(new System.IO.MemoryStream(b))) To.Push(AvatarState.Read(r));
                }
            }
        }
    }
}
