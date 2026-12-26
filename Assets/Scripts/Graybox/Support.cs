using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectN
{
    // v147 작전 중 모함 지원 (사용자 12-25: 모함을 작전에서도 쓰기) — H로 목록을 열고 1·2 (전술 뷰에선 눌러도 됨)
    //  1 궤도 포격: EXODUS가 도약해 들어와 표적에 함포 5발 (고른 적·겨눈 적 → 없으면 가장 많이 모인 곳) · 큰 반경 피해
    //  2 보급 투하: 보급정이 정거장으로 → He-3 · 모든 모듈 수리 · 슈트·탄약 · 소모품 하나씩
    //  - 재사용은 따로 · 한 번에 하나만 · 수치 = Tuning.Sup* (csv_tuning) · 모함 탭 강화 CANNON · DROPPOD
    //  - 모함은 보고 있는 쪽 하늘에 나타남 (정거장에서 약 570m) · 적 모함이 정박한 쪽을 피해 옆으로 · 충돌체 없음
    //  - Host = 이미 정거장 곁에 있는 모함 (v148 모함을 지키는 작전) → 도약하지 않고 그 자리에서 쏘고 내림
    public class Support : MonoBehaviour
    {
        public const int Strike = 0, Drop = 1, Count = 2;
        public static readonly string[] Name = { "궤도 포격", "보급 투하" };
        public static Support Now { get; private set; }
        public static bool Open { get; private set; }
        public static Mothership Host;
        private static int usedFrame = -1;
        public static bool Grab => Open || Time.frameCount == usedFrame;   // 숫자 키를 이 목록이 쓰는 중 (고른 그 프레임까지 → 무기가 바뀌지 않게)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Now = null; Open = false; Host = null; usedFrame = -1; }

        private const int Shells = 5;
        private const float ShellGap = 0.34f, ChargeTime = 1.3f, ArriveTime = 1.1f, LeaveTime = 1f, PodTime = 3f, Reach = 330f;
        private static readonly Color Beam = new Color(0.45f, 0.86f, 1f);

        private Station station;
        private DebrisSpawner spawner;
        private readonly float[] readyAt = new float[Count];
        private Mothership ship;
        private bool guest;        // 도약해 온 모함 (끝나면 떠남)
        private bool told;
        private Debris target;

        public int Busy { get; private set; } = -1;          // 하는 중인 지원 (-1 = 없음)
        public Vector3 Aim { get; private set; }             // 포격 지점
        public float FireAt { get; private set; } = -1f;     // 첫 발 시각 (-1 = 포격 중이 아님)
        public bool Marking => Busy == Strike && FireAt > 0f;

        public static float Radius => Tuning.SupStrikeRadius;
        public static float CoolOf(int i) => i == Strike ? Tuning.SupStrikeCool : Tuning.SupDropCool;
        public static int DropHe3 => Mathf.RoundToInt(Tuning.SupDropHe3 * (1f + ShipUps.Val("DROPPOD")));
        public static float DropRepair => Tuning.SupDropRepair * (1f + ShipUps.Val("DROPPOD"));
        public float Left(int i) => Mathf.Max(0f, readyAt[i] - Time.time);
        public bool AnyReady => Busy < 0 && (Left(Strike) <= 0f || Left(Drop) <= 0f);
        public float Soonest => Mathf.Min(Left(Strike), Left(Drop));

        public static Support Create(Station st, DebrisSpawner sp)
        {
            var s = new GameObject("모함 지원").AddComponent<Support>();
            s.station = st;
            s.spawner = sp;
            for (int i = 0; i < Count; i++) s.readyAt[i] = Time.time + Tuning.SupFirst;
            Now = s;
            Open = false;
            return s;
        }

        void OnDestroy() { if (Now == this) { Now = null; Open = false; } }

        public static void Close() { if (!Open) return; Open = false; Sfx.Play("ui.click"); }

        private bool CanUse => !Stages.Now.No(Ban.Support) && station != null && !station.Dead && !GameFlow.InMenu && GameFlow.TestCraft == null && !GrayboxHUD.Paused && !GrayboxHUD.TestOpen
            && !Cine.Active && (spawner == null || !spawner.StageCleared || spawner.Infinite);

        void Update()
        {
            if (!CanUse) { if (Open && !GrayboxHUD.Paused) Open = false; return; }
            if (!told && Soonest <= 0f && Time.timeScale > 0f)
            {
                told = true;
                Comms.Say("모함 지원을 부를 수 있습니다. H — 궤도 포격, 보급 투하.", CommsKind.Info, 6f);
            }
            if (GB.Pressed(Key.H))
            {
                if (Open) Close();
                else
                {
                    if (TetherPlayer.PanelOpen) TetherPlayer.ClosePanels();
                    Open = true;
                    Sfx.Play("ui.open");
                }
            }
            if (!Open) return;
            for (int i = 0; i < Count; i++) if (GB.Pressed((Key)((int)Key.Digit1 + i))) Call(i);
        }

        // 못 부르는 까닭 (null = 부를 수 있음)
        public string Block(int i)
        {
            if (Busy >= 0) return Busy == i ? "진행 중" : "모함이 바쁨";
            float l = Left(i);
            if (l > 0f) return $"{Mathf.CeilToInt(l)}초";
            if (i == Strike && Pick() == null) return "표적 없음";
            return null;
        }

        // 표적 이름 (목록에 보임)
        public string TargetLine()
        {
            Debris d = Pick();
            if (d == null) return "가까운 적이 없음";
            int n = Near(d.transform.position, Radius);
            return n > 1 ? $"표적 {d.Label} 외 {n - 1}" : $"표적 {d.Label}";
        }

        public bool Call(int i)
        {
            string why = Block(i);
            if (why != null)
            {
                Alerts.Push($"{Name[i]}: {why}", new Color(1f, 0.6f, 0.4f), 1.6f);
                Sfx.Play("ui.deny");
                return false;
            }
            Open = false;
            usedFrame = Time.frameCount;
            Debris want = i == Strike ? Pick() : null;
            Sfx.Play("ui.select");
            if (Net.Ask(NetCmd.Support, null, i + ":" + (want != null ? want.NetId : 0))) return true;   // v183 손님
            Begin(i, want);
            return true;
        }
        private Debris asked;      // 부른 사람이 고른 표적 (포격)
        private bool playing;      // 이 컴퓨터에서 그리는 중
        private void Begin(int i, Debris want)
        {
            Busy = i;
            playing = true;
            asked = want;
            readyAt[i] = Time.time + CoolOf(i);
            NetWorld.SendCall(i, want);
            StartCoroutine(i == Strike ? RunStrike() : RunDrop());
        }
        // ── v183 멀티 ──
        public void NetCall(int i, Debris want) { if (i >= 0 && i < Count && Busy < 0 && Left(i) <= 0f && !Stages.Now.No(Ban.Support) && (i != Strike || (Can(want) ? want : Pick()) != null)) Begin(i, Can(want) ? want : null); }   // 방장: 손님이 부름
        public void NetRun(int i, Debris want) { if (!playing && i >= 0 && i < Count) Begin(i, want); }      // 손님: 같은 장면을 그림 (피해 · 수리 · He-3은 방장 것)
        public void NetReady(int busy, float[] left)
        {
            for (int i = 0; i < Count; i++) readyAt[i] = Time.time + left[i];
            if (!playing) Busy = busy;
        }

        // ── 표적: 고른 적 → 겨눈 적 → 기체가 잠근 적 → 가장 많이 모인 곳 ──
        private static bool Can(Debris d) => d != null && d is Enemy e && e.Alive && !(e is EnemyBattlecruiser b && b.Parked);

        private Debris Pick()
        {
            TetherPlayer p = TetherPlayer.Main;
            if (p != null && Can(p.SelectedTarget)) return p.SelectedTarget;
            if (p != null && p.Eva && Can(p.AimDebris)) return p.AimDebris;
            if (HangarModule.Piloted != null && Can(HangarModule.Piloted.LockTarget)) return HangarModule.Piloted.LockTarget;
            if (station == null) return null;
            Vector3 c = station.transform.position;
            Debris best = null;
            float bs = 0f;
            foreach (Debris d in Debris.All)
            {
                if (!Can(d) || (d.transform.position - c).sqrMagnitude > Reach * Reach) continue;
                float s = Score(d.transform.position);
                if (s > bs) { bs = s; best = d; }
            }
            return best;
        }

        private static float Score(Vector3 at)
        {
            float s = 0f, r2 = Radius * Radius;
            foreach (Debris d in Debris.All)
                if (Can(d) && (d.transform.position - at).sqrMagnitude <= r2) s += 6f + ((Enemy)d).Def.Reward;
            return s;
        }

        private static int Near(Vector3 at, float r)
        {
            int n = 0;
            foreach (Debris d in Debris.All) if (Can(d) && (d.transform.position - at).sqrMagnitude <= r * r) n++;
            return n;
        }

        private void Track()
        {
            if (!Can(target))
            {
                // 표적이 사라지면 조준한 곳에서 가까운 적으로 (없으면 그 자리)
                target = null;
                float bd = 70f * 70f;
                foreach (Debris d in Debris.All)
                {
                    if (!Can(d)) continue;
                    float q = (d.transform.position - Aim).sqrMagnitude;
                    if (q < bd) { bd = q; target = d; }
                }
            }
            if (target != null) Aim = target.AimFrom(Aim) + target.Velocity * 0.1f;
        }

        // ── 모함 들어오기 · 떠나기 ──
        private Vector3 Stand(Vector3 look)
        {
            Vector3 c = station.transform.position;
            look.y = 0f;
            look = look.sqrMagnitude > 0.01f ? look.normalized : Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, look);
            Vector3 a = c + look * 430f + side * 300f + Vector3.up * 240f, b = c + look * 430f - side * 300f + Vector3.up * 240f;
            EnemyBattlecruiser cv = spawner != null ? spawner.Carrier : null;
            if (cv == null) return Random.value < 0.5f ? a : b;
            Vector3 e = cv.transform.position;
            return (a - e).sqrMagnitude > (b - e).sqrMagnitude ? a : b;
        }

        private IEnumerator Arrive(Vector3 look, Vector3 faceTo)
        {
            guest = Host == null;
            if (!guest) { ship = Host; yield break; }
            Vector3 at = Stand(look);
            ship = Mothership.Spawn(at, Mothership.Level(faceTo - at));
            if (ship == null) yield break;   // 모델이 없으면 포격·보급만
            ship.Lights(Mothership.Room.Outside);
            ship.ArriveWarp(at, 1f);
            JumpFx.Arrive(ship, at, 0.4f);   // v202
            Sfx.Play("en.warpbig", 0.8f, 1.25f);
            for (float t = 0f; t < ArriveTime; t += Time.deltaTime)
            {
                ship.ArriveWarp(at, 1f - Mathf.Clamp01(t / 0.4f));
                yield return null;
            }
            ship.ArriveWarp(at, 0f);
            ship.SetThrust(0.12f);
        }

        private IEnumerator Leave()
        {
            if (ship != null && guest)
            {
                float go = LeaveTime - JumpFx.Slide;   // v202 충전 → 도약
                bool gone = false;
                for (float t = 0f; t < LeaveTime && ship != null; t += Time.deltaTime)
                {
                    if (t < go) JumpFx.Spool(ship, t / go);
                    else
                    {
                        if (!gone) { gone = true; Sfx.Play("en.warpbig", 0.6f, 1.5f); JumpFx.Depart(ship); }
                        ship.Warp(Mathf.Min(0.99f, (t - go) / JumpFx.Slide));
                    }
                    yield return null;
                }
                if (ship != null) Destroy(ship.gameObject);
            }
            ship = null;
        }

        // ── 1 궤도 포격 ──
        private IEnumerator RunStrike()
        {
            target = Can(asked) ? asked : Pick();
            Aim = target != null ? target.transform.position : station.transform.position + Vector3.up * 80f;
            Comms.Say(Host != null ? $"{Mothership.ShipName}, 함포를 돌립니다." : $"{Mothership.ShipName}, 도약합니다. 궤도 포격 준비.", CommsKind.Warn, 3.5f);
            FireAt = Time.time + ArriveTime + ChargeTime;
            Coroutine arr = StartCoroutine(Arrive(Aim - station.transform.position, Aim));
            while (Time.time < FireAt - ChargeTime) { Track(); yield return null; }
            yield return arr;
            FireAt = Time.time + ChargeTime;
            Sfx.Play("mt.rail.charge", 0.7f, 0.8f);
            while (Time.time < FireAt)
            {
                Track();
                float c01 = 1f - (FireAt - Time.time) / ChargeTime;
                if (ship != null) for (int i = 0; i < 2; i++) FxPiece.Spawn(FxKit.Star, FxKit.AddFlat, Gun(i), Random.rotation, Vector3.one * (4f + c01 * 14f), Vector3.one * (3f + c01 * 8f), Color.Lerp(Beam, Color.white, c01 * 0.6f), new Color(Beam.r, Beam.g, Beam.b, 0f), 0.06f);
                yield return null;
            }
            float mul = 1f + ShipUps.Val("CANNON");
            for (int i = 0; i < Shells; i++)
            {
                Track();
                Vector3 p = Aim + (i == 0 ? Vector3.zero : Random.insideUnitSphere * Radius * 0.45f);
                Shell(i, p, Tuning.SupStrikeDamage * mul);
                for (float t = 0f; t < ShellGap; t += Time.deltaTime) yield return null;
            }
            FireAt = -1f;
            for (float t = 0f; t < 0.7f; t += Time.deltaTime) yield return null;
            Busy = -1;
            playing = false;
            yield return Leave();
        }

        // 곁에 멈춘 모함(Host)에 붙은 적을 쏠 땐 함포가 자기 선체를 지나가므로 위에서 내리꽂음
        private Vector3 Gun(int i)
        {
            if (ship == null || !guest && (Aim - ship.transform.position).sqrMagnitude < 150f * 150f) return Aim + new Vector3(i % 2 == 0 ? -40f : 40f, 380f, 0f);
            return ship.W(Mothership.RcsBow[i % 2] + Vector3.forward * 4f);
        }

        private void Shell(int i, Vector3 p, float dmg)
        {
            Vector3 from = Gun(i);
            TurretFx.RailShot(from, p, 3.4f, Beam, null);
            TurretFx.Explosion(p, Radius * 0.55f, 1.3f);
            Sfx.Play("mt.rail.fire", 0.55f, 0.72f);
            Sfx.At("mt.exp", p, 1.2f, 0.8f);
            float r = Radius, hpMul = spawner != null ? spawner.HpMul : 1f;
            var list = new List<Debris>(Debris.All);
            foreach (Debris d in list)
            {
                if (d == null || !d.Alive) continue;
                float dist = Mathf.Max(0f, d.Hollow ? d.Gap(p) : Vector3.Distance(d.transform.position, p) - d.Size * 0.4f);   // v217
                if (dist > r) continue;
                float k = Mathf.Lerp(1f, 0.45f, dist / r);
                // 적 체력은 시간이 갈수록 늘어서 포격도 같이 · 엘리트·보스는 절반만
                if (d is Enemy) { if (Can(d)) d.HitFrom(dmg * k * hpMul * (d.Elite ? 0.5f : 1f), from, null); }
                else d.Hit(dmg * k);
            }
        }

        // ── 2 보급 투하 ──
        private IEnumerator RunDrop()
        {
            Camera cam = Camera.main;
            Vector3 look = cam != null ? cam.transform.forward : Vector3.forward;
            Comms.Say($"{Mothership.ShipName}, 보급정을 보냅니다.", CommsKind.Info, 3.5f);
            yield return StartCoroutine(Arrive(look, station.transform.position));
            for (float t = 0f; t < 0.4f; t += Time.deltaTime) yield return null;
            Vector3 c = station.transform.position;
            Vector3 from = ship != null ? ship.W(Mothership.WellBottom + Vector3.down * 6f) : c + look.normalized * 400f + Vector3.up * 200f;
            Vector3 dir = Vector3.ProjectOnPlane(from - c, Vector3.up).normalized;
            Vector3 to = c + dir * (station.Extent + 9f) + Vector3.up * 10f, mid = Vector3.Lerp(from, to, 0.55f) + Vector3.down * 30f;
            Transform pod = MakePod();
            var fl = new[] { ShipFlame.Create(pod, new Vector3(0f, 0f, -3f), Vector3.back, 0.9f, 2f, 11f, Mothership.IonBlue, 14f) };
            Sfx.At("mt.msl.launch", from, 1f, 0.7f);
            Vector3 prev = from;
            for (float t = 0f; t < PodTime; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / PodTime);
                u = 1f - (1f - u) * (1f - u);   // 빠르게 와서 정거장 곁에서 느려짐
                Vector3 p = (1f - u) * (1f - u) * from + 2f * (1f - u) * u * mid + u * u * to;
                pod.position = p;
                if ((p - prev).sqrMagnitude > 1e-5f) pod.rotation = Quaternion.LookRotation((p - prev).normalized, Vector3.up);
                prev = p;
                fl[0].Set(1f - u * 0.85f);
                yield return null;
            }
            Deliver(to);
            Destroy(pod.gameObject);
            Busy = -1;
            playing = false;
            yield return Leave();
        }

        private static Transform MakePod()
        {
            var root = new GameObject("보급정").transform;
            void B(string n, Vector3 p, Vector3 s, Hull.Skin skin)
            {
                var go = new GameObject(n);
                go.transform.SetParent(root, false);
                go.transform.localPosition = p;
                go.AddComponent<MeshFilter>().sharedMesh = Enemy.SkinBox(s, skin, "Pod" + n);
                go.AddComponent<MeshRenderer>().sharedMaterial = Hull.Mat(skin);
            }
            B("Body", Vector3.zero, new Vector3(2.6f, 2.6f, 4.8f), Hull.Skin.ExtArmor);
            B("Band", new Vector3(0f, 0f, 0.6f), new Vector3(2.8f, 2.8f, 0.8f), Hull.Skin.Hazard);
            B("Nose", new Vector3(0f, 0f, 2.7f), new Vector3(2f, 2f, 0.7f), Hull.Skin.Bolted);
            B("Tail", new Vector3(0f, 0f, -2.7f), new Vector3(2f, 2f, 0.6f), Hull.Skin.Manifold);
            for (int i = 0; i < 4; i++) B("Fin" + i, new Vector3(i % 2 == 0 ? -1.6f : 1.6f, i < 2 ? -1.6f : 1.6f, -1.4f), new Vector3(0.5f, 0.5f, 2.2f), Hull.Skin.Bolted);
            return root;
        }

        private void Deliver(Vector3 at)
        {
            Color g = new Color(0.45f, 1f, 0.6f);
            GrayboxFx.Burst(at, 4f, new Color(1f, 0.8f, 0.4f));
            GrayboxFx.Ring(at, Vector3.up, 7f, g, 0.3f, 0.6f);
            Sfx.Play("st.upgrade");
            int he = DropHe3, n = 0;
            station.AddHe3(he);
            foreach (StationSection s in new List<StationSection>(station.Sections))
            {
                if (s == null || s.State == SectionState.Lost || !s.Repair(s.MaxHp * DropRepair)) continue;
                n++;
                GrayboxFx.Line(at, s.Center, g, 0.16f, 0.5f);
            }
            EscortShip.Now?.Repair(0.15f);   // v148 곁에 있는 모함도
            TetherPlayer.Main?.Resupply();
            Upgrades.GiveCons();
            Alerts.Push($"보급 도착 · He-3 +{he}" + (n > 0 ? $" · 모듈 {n}개 수리" : "") + " · 탄약 · 소모품", g, 4f);
            Comms.Say("보급을 받았습니다.", CommsKind.Info, 3f);
        }
    }
}
