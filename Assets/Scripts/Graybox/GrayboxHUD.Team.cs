using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v170 작전 중 동료 표시: 레이더 밑 명단(이름 · 체력 · 하는 일) · 머리 위 이름표 · 화면 밖 화살표 · 레이더 점 · 신호(가운데 단추)
    //  RemoteAvatar가 없으면(싱글) 아무것도 그리지 않음
    public partial class GrayboxHUD
    {
        private readonly Dictionary<int, RemoteAvatar> mates = new Dictionary<int, RemoteAvatar>();
        private float nextSend;
        private AvatarState mine;
        private bool teamHooked;

        private static string DoingText(in AvatarState s) => s.Mode == AvatarMode.Gunner ? "포탑" : s.Mode == AvatarMode.Pilot ? "조종" : s.Mode == AvatarMode.Hub ? "지휘" : s.Mode == AvatarMode.Reel ? "회수 중" : s.Repairing ? "수리" : s.Reaching ? "작업" : "선외";

        // 매 프레임 (작전 중): 방에 있는 사람마다 모습 하나 · 내 상태는 초당 20번
        private Station sizeTold;
        private void TeamTick()
        {
            if (station != null && sizeTold != station && !Cine.Active && !GameFlow.InMenu && station.Size > 1)   // v206 작전 첫머리에 한 번
            {
                sizeTold = station;
                Alerts.Push($"{station.Size}명 · {Crew.RoomText(station.Size, Stages.Now)}", new Color(0.7f, 0.9f, 1f), 7f);
            }
            Pings.Tick();
            NetSession s = NetSession.Now;
            if (s == null && mates.Count > 0)   // v171 방이 끊김 → 동료 모습을 치움 (혼자 이어 감)
            {
                foreach (RemoteAvatar a in mates.Values) if (a != null) Destroy(a.gameObject);
                mates.Clear();
                teamHooked = false;
            }
            if (s != null)
            {
                if (!teamHooked) { teamHooked = true; s.AvatarIn += OnAvatar; }
                foreach (NetPlayer p in s.Players)
                {
                    if (p.Me || !p.Test && !p.Away) continue;
                    if (mates.TryGetValue(p.Id, out RemoteAvatar a) && a != null) continue;
                    a = RemoteAvatar.Spawn(p.Name, station);
                    if (a == null) continue;
                    a.SetTint(p.Color);
                    mates[p.Id] = a;
                    if (p.Test) a.gameObject.AddComponent<TestAlly>().Init(a, station, p);
                }
                foreach (int id in new List<int>(mates.Keys))
                    if (!s.Players.Exists(p => p.Id == id && (p.Test || p.Away))) { if (mates[id] != null) Destroy(mates[id].gameObject); mates.Remove(id); }
                TeamSend();
            }
            if ((s != null || RemoteAvatar.All.Count > 0) && !Paused && !Modal && !Cine.Active && UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.middleButton.wasPressedThisFrame) PingNow(s);
        }
        // 내 상태 보내기: 초당 20번 · v174 연출이나 결과 화면을 보는 동안에도 (안 그러면 동료 쪽에서 '응답 없음'이 됨)
        private void TeamSend()
        {
            NetSession s = NetSession.Now;
            if (s == null || !Net.Online || player == null || Time.unscaledTime < nextSend) return;
            nextSend = Time.unscaledTime + 0.05f;
            player.Fill(ref mine);
            s.SendAvatar(mine);
        }
        private void OnAvatar(int id, AvatarState st) { if (mates.TryGetValue(id, out RemoteAvatar a) && a != null) a.Push(st); }
        private void TeamEnd() { if (teamHooked && NetSession.Now != null) NetSession.Now.AvatarIn -= OnAvatar; }

        // 신호: 보는 쪽 적(2.5도 안) → 모듈(다쳤으면 수리) → 그 방향 120m
        private void PingNow(NetSession s)
        {
            Ray ray = orbit.Boarded ? cam.ScreenPointToRay(UnityEngine.InputSystem.Mouse.current.position.ReadValue()) : new Ray(cam.transform.position, cam.transform.forward);
            Debris best = null;
            float bs = 2.5f;
            foreach (Debris d in Debris.All)
            {
                if (d == null || !d.Alive || d.Kind == TargetKind.Projectile) continue;
                Vector3 to = d.AimFrom(ray.origin) - ray.origin;
                float a = Vector3.Angle(ray.direction, to) - (d.Kind == TargetKind.Enemy ? 0.8f : 0f);
                if (to.magnitude < 500f && a < bs) { bs = a; best = d; }
            }
            Pings.Kind k = Pings.Kind.Here;
            Component on = best;
            Vector3 at = ray.GetPoint(120f);
            if (best != null) { k = Pings.Kind.Enemy; at = best.transform.position; }
            else if (Physics.Raycast(ray, out RaycastHit h, 600f, GB.StationMask, QueryTriggerInteraction.Ignore))
            {
                at = h.point;
                StationSection sec = h.collider.GetComponentInParent<StationSection>();
                if (sec != null && sec.Damaged) { k = Pings.Kind.Repair; on = sec; at = sec.Center; }
            }
            NetPlayer me = s?.Me;
            Pings.Mark m = Pings.Add(k, at, on, me != null ? me.Name : "나", me != null ? me.Color : Act);
            s?.SendPing(m);
        }

        private float TeamRows { get { int n = RemoteAvatar.All.Count; foreach (NetNote o in NetSession.Notes) if (o.Age < NetSession.NoteLife) n++; return n > 0 ? n * 12f + 4f : 0f; } }

        // v200 방장이 빨강이라 색만으로는 위급한지 모름 → 깜빡임
        private static Color LowHp => Mathf.Repeat(Time.unscaledTime * 3f, 1f) < 0.5f ? Threat : Ivory;

        // 레이더 밑 명단
        private void DrawTeam(float x, float y)
        {
            if (Event.current.type != EventType.Repaint) return;
            float bar = x + 60f;   // 체력 막대는 가장 긴 이름 뒤에 (이름은 최대 12자)
            foreach (RemoteAvatar a in RemoteAvatar.All) bar = Mathf.Max(bar, x + 14f + WU(p7, a.Name));
            foreach (RemoteAvatar a in RemoteAvatar.All)
            {
                AvatarState s = a.State;
                BoxU(x, y + 2f, 3f, 5f, a.Tint);
                T(x + 7f, y, a.Name, p7, Ivory);
                float hp = s.Hp / 100f;
                Line01(bar, y + 4f, 24f, hp, hp < 0.35f ? LowHp : a.Tint);
                bool quiet = a.Quiet;
                T(bar + 29f, y, quiet ? "응답 없음" : DoingText(s), p7, quiet ? Threat : Soft);
                y += 12f;
            }
            foreach (NetNote o in NetSession.Notes)   // v174 방금 들어오고 나간 사람
            {
                float left = NetSession.NoteLife - o.Age;
                if (left <= 0f) continue;
                float k = Mathf.Clamp01(left / 0.5f);
                Color c = o.Bad ? Threat : Soft;
                BoxU(x, y + 2f, 3f, 5f, new Color(o.Color.r, o.Color.g, o.Color.b, k * 0.5f));
                T(x + 7f, y, o.Text, p7, new Color(c.r, c.g, c.b, k));
                y += 12f;
            }
        }

        // 머리 위 이름표 · 화면 밖이면 가장자리 세모
        private void DrawMates(float k)
        {
            if (Event.current.type != EventType.Repaint) return;
            foreach (RemoteAvatar a in RemoteAvatar.All)
            {
                AvatarState s = a.State;
                if (!a.Has || s.Mode == AvatarMode.Hub) continue;
                float dist = Vector3.Distance(MePos, a.TagPoint);
                if (!Marker(a.TagPoint, a.Tint, $"{a.Name} {dist:0}m", -3f, out Vector2 c, true) || dist > 90f) continue;
                BoxU(c.x / P - 12f, c.y / P - 5f, 24f, 2f, new Color(0f, 0f, 0f, 0.55f));   // 체력
                BoxU(c.x / P - 12f, c.y / P - 5f, Mathf.Round(24f * s.Hp / 100f), 2f, s.Hp < 35 ? LowHp : a.Tint);
            }
            foreach (Pings.Mark m in Pings.All)
            {
                Vector3 p = m.Now;
                float age = Time.unscaledTime - m.At, a = Mathf.Clamp01((Pings.Life - age) / 0.6f);
                var col = new Color(m.Color.r, m.Color.g, m.Color.b, a);
                if (!Marker(p, col, $"{m.Who} · {Pings.Text(m.Kind)} {Vector3.Distance(MePos, p):0}m", -4f, out Vector2 c, true)) continue;
                float r = 7f + 14f * Mathf.Clamp01(1f - age / 0.35f);   // 처음에 크게 → 모임
                Poly(c.x, c.y + 0f, r * P * 0.5f, 4, 0f, col, Mathf.Max(1f, P), 0f);
                BoxU(c.x / P - 1f, c.y / P - 1f, 2f, 2f, col);
            }
        }

        // 화면 안 = 그 자리 (글은 위에) → true · 밖 = 가장자리 세모 + 글 → false
        private bool Marker(Vector3 world, Color c, string text, float pri, out Vector2 at, bool mate = false)
        {
            // v200 동료: 글자는 상아색 + 그 사람 색 조각 (파랑·보라 글자는 어두워 안 읽힘 · 빨강은 적 이름표와 헷갈림)
            Color ink = mate ? new Color(Ivory.r, Ivory.g, Ivory.b, c.a) : c, chip = mate ? c : default;
            Vector3 vp = cam.WorldToViewportPoint(world);
            bool behind = vp.z < 0f;
            if (behind || vp.x < 0.02f || vp.x > 0.98f || vp.y < 0.03f || vp.y > 0.97f)
            {
                Vector2 v = EdgeDir(vp, behind);
                float m = 0.43f / Mathf.Max(Mathf.Abs(v.x), Mathf.Abs(v.y));
                at = new Vector2((0.5f + v.x * m) * Screen.width, (1f - (0.5f + v.y * m)) * Screen.height);
                Poly(at.x, at.y, 4f * P, 3, Mathf.Atan2(-v.y * Screen.height, v.x * Screen.width), c, Mathf.Max(1f, P), 0f);
                AddLabel(new Vector2(at.x, at.y + 6f * P), text, ink, pri, chip);
                return false;
            }
            at = new Vector2(vp.x * Screen.width, (1f - vp.y) * Screen.height);
            AddLabel(new Vector2(at.x, at.y - 15f * P), text, ink, pri, chip);
            return true;
        }
    }

    // 가상 동료 (대기실 '가상 동료 넣기' · 시험용): 정거장 둘레를 날며 가까운 적을 겨눔 — 쏘는 모습만 있고 피해는 없음
    //  상태를 바이트로 바꿨다 되돌리고 100개에 5개는 잃어버려, 실제 연결과 같은 길을 지남
    //  v208 지어진 대형 포탑이나 나가 있는 함재기가 있으면 15초씩 번갈아 탐 (캐노피 · 표시등 · 테두리를 혼자 확인)
    public class TestAlly : MonoBehaviour
    {
        private RemoteAvatar to;
        private Station st;
        private AvatarState s;
        private Vector3 goal, vel;
        private float nextGoal, nextSend, nextShot, reloadAt = -9f, look;
        private int mag = 30, id;
        private float nextRide = 6f;
        private MannedTurret gun;
        private HangarModule bay;
        private readonly System.IO.MemoryStream ms = new System.IO.MemoryStream();

        public void Init(RemoteAvatar a, Station station, NetPlayer p)
        {
            to = a; st = station; id = p.Id;
            nextRide = Time.time + 4f + 3f * p.Id;
            Vector3 c = st.transform.position;
            s.Pos = c + Quaternion.Euler(0f, 90f * p.Id + 45f * (p.Id / 4), 0f) * Vector3.forward * (st.Extent + 14f) + Vector3.up * 4f;
            s.Rot = Quaternion.LookRotation((s.Pos - c).normalized);
            s.Mode = AvatarMode.Eva; s.Seat = 0; s.Hp = 100; s.Suit = p.Suit; s.Weapon = (sbyte)(p.Id == 2 ? 1 : 0);
            goal = s.Pos;
        }

        void Update()
        {
            if (st == null || to == null) return;
            float dt = Time.deltaTime, now = Time.time;
            if (dt <= 0f) return;
            Vector3 c = st.transform.position;
            Ride(now);
            if (now >= nextGoal || (goal - s.Pos).sqrMagnitude < 9f)
            {
                nextGoal = now + Random.Range(5f, 9f);
                Vector3 d = Quaternion.AngleAxis(Random.Range(-70f, 70f), Vector3.up) * Vector3.ProjectOnPlane(s.Pos - c, Vector3.up).normalized;
                goal = c + d * (st.Extent + Random.Range(9f, 22f)) + Vector3.up * Random.Range(-5f, 14f);
            }
            Vector3 want = Vector3.ClampMagnitude((goal - s.Pos) * 0.8f, 10f), o = s.Pos - c;
            if (o.magnitude < st.Extent + 5f) want += o.normalized * 8f;   // 정거장을 뚫지 않게
            vel = Vector3.MoveTowards(vel, want, 9f * dt);
            if (s.Seated) { vel = Vector3.zero; s.Pos = goal = gun != null ? gun.RiderPoint : bay.Ship.transform.position; }
            s.Vel = vel;
            s.Pos += vel * dt;
            Debris t = null;
            float bs = s.Seated ? 220f : 130f;
            foreach (Debris d in Debris.All)
            {
                if (d == null || !d.Alive || d.Kind != TargetKind.Enemy) continue;
                float r = d.Gap(s.Pos);
                if (r < bs) { bs = r; t = d; }
            }
            s.Aiming = true;
            look += dt * 12f;
            Vector3 aim = t != null ? t.AimFrom(s.Pos) : s.Pos + Quaternion.Euler(8f * Mathf.Sin(now * 0.4f), look, 0f) * Vector3.forward * 60f;
            s.Aim = Vector3.Lerp(s.Aim == Vector3.zero ? aim : s.Aim, aim, 1f - Mathf.Exp(-5f * dt));
            Vector3 f = s.Aim - s.Pos;
            if (f.sqrMagnitude > 1f) s.Rot = Quaternion.Slerp(s.Rot, Quaternion.LookRotation(f, Vector3.up), 1f - Mathf.Exp(-6f * dt));
            if (gun != null) gun.NetAim(id, (byte)(t != null ? 3 : 1), s.Aim);
            s.Reloading = now < reloadAt + 1.9f;
            s.Reload01 = s.Reloading ? (now - reloadAt) / 1.9f : 0f;
            if (t != null && !s.Seated && !s.Reloading && now >= nextShot)
            {
                nextShot = now + (s.Weapon == 1 ? 0.8f : mag % 5 == 1 ? 0.55f : 0.1f);
                s.Shots++;
                if (--mag <= 0) { mag = s.Weapon == 1 ? 8 : 30; reloadAt = now; }
            }
            s.OrionDir = t != null ? t.transform.position - s.Pos : f;
            s.OrionLevel = (byte)(t == null ? 0 : bs < 40f ? 2 : 1);
            if (now < nextSend) return;
            nextSend = now + 0.05f;
            s.Time = now;
            ms.SetLength(0);
            using (var w = new System.IO.BinaryWriter(ms, System.Text.Encoding.UTF8, true)) s.Write(w);
            if (Random.value < 0.05f) return;
            ms.Position = 0;
            using (var r = new System.IO.BinaryReader(ms, System.Text.Encoding.UTF8, true)) to.Push(AvatarState.Read(r));
        }

        // v208 타고 내리기: 번호가 홀수면 대형 포탑부터, 짝수면 함재기부터 찾음
        private void Ride(float now)
        {
            if (s.Seated)
            {
                bool ok = gun != null ? gun.Live && !gun.Wrecked && gun.RemoteBy == id : bay != null && Out(bay);
                if (ok && now < nextRide) return;
                if (gun != null) { s.Pos = gun.ExitPoint + gun.transform.up * 3f; gun.NetAim(id, 0, Vector3.zero); }
                gun = null; bay = null;
                s.Mode = AvatarMode.Eva; s.Seat = 0;
                goal = s.Pos;
                nextGoal = now + 3f;
                nextRide = now + 15f;
                return;
            }
            if (now < nextRide) return;
            nextRide = now + 3f;
            if (id % 2 == 1 ? !Gun() && !Bay() : !Bay() && !Gun()) return;
            nextRide = now + 15f;
        }
        private static bool Out(HangarModule h) => h != null && h.Ship != null && !h.Aboard && h.RemotePilot < 0 && h.State == HangarModule.Mode.Escort;
        private bool Gun()
        {
            foreach (ModuleSlot sl in st.Slots)
            {
                if (sl == null || sl.Module == null || !sl.Module.TryGetComponent(out MannedTurret t) || !t.Live || t.Wrecked || t.Manned) continue;
                gun = t; s.Mode = AvatarMode.Gunner; s.Seat = sl.Key;
                gun.NetAim(id, 1, s.Aim);
                return true;
            }
            return false;
        }
        private bool Bay()
        {
            foreach (HangarModule h in HangarModule.Live)
            {
                if (!Out(h) || h.Section == null || h.Section.Slot == null) continue;
                foreach (RemoteAvatar a in RemoteAvatar.All) if (a != null && a.State.Seated && a.State.Seat == h.Section.Slot.Key) return false;
                bay = h; s.Mode = AvatarMode.Pilot; s.Seat = h.Section.Slot.Key;
                return true;
            }
            return false;
        }
        void OnDestroy() { if (gun != null) gun.NetAim(id, 0, Vector3.zero); }
    }
}
