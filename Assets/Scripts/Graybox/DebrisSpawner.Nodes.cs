using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v139 트리톤이 아닌 작전 지역의 진행 (구성·수치 = StageDef · 적 = StageEnemies)
    //  이오(Strike): 3초에 궤도 포대 셋 → 5:00까지 모두 부수기 · 지나면 남은 포대가 다가오며 연달아 쏨 · 70초마다 방사선 폭풍 10초 (동력 -25%) · 다 부수면 10초 뒤 주포대
    //  토성 고리(Storm): 파편 소나기 아홉 번 (한쪽 → 두쪽 → 사방) · 5:00에 얼음 위성 조각이 다가옴 (닿기 전에 부수기 · 맞고도 버티면 그것도 끝)
    //  미란다(Siege): 모함 없이 1~4방향 동시 습격 · 예고 8초 · 5:30에 쌍둥이 포격함이 마주 보는 두 쪽에서
    //  카론(Escort · v148): 정거장 곁에 멈춘 모함(EscortShip)이 도약을 준비하는 330초 동안 정거장과 모함을 같이 지킴 · 5:00에 공성함 · 준비가 끝나고 공성함이 없으면 도약
    //  방향은 판마다 처음 정한 FrontDir을 0으로 돌려 씀 (Part.Dir 0 앞 · 1 오른쪽 · 2 뒤 · 3 왼쪽)
    public partial class DebrisSpawner
    {
        private static StageDef Def => Stages.Now;
        public static DebrisSpawner Now { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetNodeStatics() { Now = null; StrikeOver = false; }

        private static Wave W(float at, Ev ev, string label, params Part[] parts) => new Wave { At = at, Ev = ev, Label = label, Parts = parts };

        private static readonly Wave[] StrikeWaves =
        {
            W(22f, Ev.Drones, "군집 자폭정 ×12", P(0, WSwarm, 12)),
            W(52f, Ev.Boarders, "외벽 침투병 ×2 + 교란 드론 ×3", P(2, WBoarder, 2), P(2, WDrone, 3)),
            W(86f, Ev.CryoDrones, "냉각 제압정 ×2 + 교란 드론 ×3", P(1, WCryo, 2), P(1, WDrone, 3)),
            W(120f, Ev.Drones, "교란 드론 ×6 + 군집 자폭정 ×14", P(0, WDrone, 6), P(2, WSwarm, 14)),
            W(158f, Ev.CarrierStorm, "강습 수송선 ×2 + 교란 드론 ×4", P(3, WCarrier, 2), P(3, WDrone, 4)),
            W(196f, Ev.Boarders, "외벽 침투병 ×4 + 군집 자폭정 ×16", P(1, WBoarder, 4), P(0, WSwarm, 16)),
            W(236f, Ev.CryoDrones, "냉각 제압정 ×2 + 강습 수송선", P(2, WCryo, 2), P(0, WCarrier, 1)),
            W(276f, Ev.Drones, "교란 드론 ×6 + 군집 자폭정 ×18", P(1, WDrone, 6), P(3, WSwarm, 18)),
        };

        private static readonly Wave[] SiegeWaves =
        {
            W(15f, Ev.Drones, "군집 자폭정 ×10", P(0, WSwarm, 10)),
            W(38f, Ev.Drones, "교란 드론 ×6", P(1, WDrone, 3), P(3, WDrone, 3)),
            W(64f, Ev.Boarders, "외벽 침투병 ×2 + 교란 드론 ×3", P(2, WBoarder, 2), P(0, WDrone, 3)),
            W(90f, Ev.CryoDrones, "냉각 제압정 ×2 + 교란 드론 ×4", P(1, WCryo, 2), P(3, WDrone, 4)),
            W(116f, Ev.Boarders, "외벽 침투병 ×4 + 군집 자폭정 ×14", P(0, WBoarder, 2), P(2, WBoarder, 2), P(1, WSwarm, 14)),
            W(142f, Ev.CarrierStorm, "강습 수송선 + 교란 드론 ×4", P(3, WCarrier, 1), P(1, WDrone, 4)),
            W(170f, Ev.Drones, "사방 · 군집 자폭정 ×28", P(0, WSwarm, 7), P(1, WSwarm, 7), P(2, WSwarm, 7), P(3, WSwarm, 7)),
            W(200f, Ev.Gunship, "궤도 포격함 + 외벽 침투병 ×3", P(2, WGunship, 1), P(0, WBoarder, 3)),
            W(232f, Ev.CryoDrones, "냉각 제압정 ×2 + 교란 드론 ×4", P(1, WCryo, 1), P(3, WCryo, 1), P(2, WDrone, 4)),
            W(262f, Ev.CarrierStorm, "강습 수송선 ×2 + 군집 자폭정 ×16", P(0, WCarrier, 1), P(2, WCarrier, 1), P(1, WSwarm, 16)),
            W(292f, Ev.Boarders, "사방 · 외벽 침투병 ×4 + 교란 드론 ×6", P(0, WBoarder, 1), P(1, WBoarder, 1), P(2, WBoarder, 1), P(3, WBoarder, 1), P(0, WDrone, 3), P(2, WDrone, 3)),
        };

        // v148 카론: Rd를 더한 것 = 모함을 노림 (모함 바깥쪽에서) · 방향 1 = 모함 쪽
        private const int Rd = 100;
        private static readonly Wave[] EscortWaves =
        {
            W(16f, Ev.Drones, "교란 드론 ×4", P(1, WDrone + Rd, 4)),
            W(40f, Ev.Drones, "교란 드론 ×5 + 군집 자폭정 ×10", P(1, WDrone + Rd, 5), P(0, WSwarm, 10)),
            W(66f, Ev.Boarders, "외벽 침투병 ×2 + 교란 드론 ×4", P(1, WBoarder + Rd, 2), P(3, WDrone, 4)),
            W(94f, Ev.CryoDrones, "냉각 제압정 ×2 + 외벽 침투병 ×2", P(1, WCryo + Rd, 2), P(2, WBoarder, 2)),
            W(122f, Ev.CarrierStorm, "강습 수송선 + 교란 드론 ×5", P(1, WCarrier + Rd, 1), P(0, WDrone, 5)),
            W(150f, Ev.Drones, "교란 드론 ×6 + 군집 자폭정 ×16", P(1, WDrone + Rd, 6), P(2, WSwarm, 16)),
            W(180f, Ev.CryoDrones, "냉각 제압정 ×2 + 외벽 침투병 ×2", P(1, WCryo + Rd, 2), P(0, WBoarder, 2)),
            W(210f, Ev.Gunship, "궤도 포격함 + 교란 드론 ×7", P(0, WGunship, 1), P(1, WDrone + Rd, 7)),
            W(242f, Ev.CarrierStorm, "강습 수송선 ×2 + 냉각 제압정", P(1, WCarrier + Rd, 2), P(3, WCryo, 1)),
            W(270f, Ev.Boarders, "외벽 침투병 ×4 + 군집 자폭정 ×18", P(1, WBoarder + Rd, 4), P(2, WSwarm, 18)),
        };

        // 파편 소나기: At부터 Len초 · Gap초마다 하나 · Chunk = 덩어리 비율 · Dirs = 방향들
        private struct Shower { public float At, Len, Gap, Chunk; public int[] Dirs; }
        private static Shower Sh(float at, float len, float gap, float chunk, params int[] dirs) => new Shower { At = at, Len = len, Gap = gap, Chunk = chunk, Dirs = dirs };
        private static readonly Shower[] Showers =
        {
            Sh(18f, 16f, 0.85f, 0f, 0), Sh(50f, 18f, 0.75f, 0.04f, 1), Sh(84f, 20f, 0.65f, 0.06f, 3), Sh(120f, 20f, 0.6f, 0.08f, 2),
            Sh(154f, 22f, 0.55f, 0.08f, 0, 1), Sh(190f, 22f, 0.5f, 0.1f, 2, 3), Sh(224f, 18f, 0.36f, 0.12f, 1), Sh(254f, 16f, 0.36f, 0.1f, 3), Sh(280f, 14f, 0.32f, 0.08f, 0, 1, 2, 3),
        };

        private readonly List<Enemy> targets = new List<Enemy>();   // 이오 포대 · 보스
        private int showerIx, sayIx;
        private float showerEnd = -1f, nextShard, clearAt = -1f, nextSay = 3f, radAt = 60f, bossAt = -1f;
        private bool nodeBoss, iceHit, targetsUp, jumpTold, jumped;
        private float nextExtra = -1f;
        private static EscortShip Escort => EscortShip.Now;
        private Shower shower;

        public static bool StrikeOver { get; private set; }   // 이오 제한 시간이 지남
        public const float RadEvery = 70f, RadLen = 10f, RadWarn = 8f, RadCut = 0.25f;
        public float RadIn => Def.Rad && !StageCleared ? radAt - Elapsed : -1f;   // 방사선 폭풍까지 (음수 = 지금 몰아치는 중이면 -RadLen까지)
        public bool RadNow => Def.Rad && !StageCleared && Elapsed >= radAt;

        private int TargetsLeft { get { if (NetWorld.Guest) return netTargets; int n = 0; foreach (Enemy e in targets) if (e != null && e.Alive) n++; return n; } }
        private int Turn(int d) => (FrontDir + d) % 4;

        // 위기 띠의 낮은 줄: 지금 무엇을 해야 하는지 + 남은 시간
        public bool NodeStatus(out string text, out string num)
        {
            text = num = null;
            if (Def.HasInfinite || StageCleared || station == null || station.Dead) return false;
            if (Def.Sub) return SubStatus(out text, out num);   // v178
            if (Def.Rule == StageRule.Escort) return false;   // v148 모함 선체·도약 준비 줄을 따로 그림 (GrayboxHUD.Support)
            float left = Mathf.Max(0f, Def.Length - Elapsed);
            string clock = $"{Mathf.FloorToInt(left / 60f)}:{Mathf.FloorToInt(left % 60f):00}";
            switch (Def.Rule)
            {
                case StageRule.Strike:
                    if (nodeBoss) return false;
                    if (!targetsUp) return false;
                    text = $"포대 {TargetsLeft}기 남음"; num = StrikeOver ? "일제 사격" : clock;
                    return bossAt < 0f;
                default:
                    if (nodeBoss) return false;
                    text = "버티기"; num = clock;
                    return true;
            }
        }
        // 토성: 얼음 위성 조각이 닿기까지 (초)
        public float IceEta { get { if (!nodeBoss) return -1f; foreach (Debris e in Debris.All) if (e is EnemyIceberg i && i.Alive) return i.Eta; return -1f; } }

        private void StartNode()
        {
            StrikeOver = false;
            if (Def.StartHe3 > 0f) station.AddHe3(Def.StartHe3);   // 이오: 대형 포탑을 바로 지을 몫
            QueueNode();
        }

        private void QueueNode()
        {
            pending = null;
            if (Def.Sub) { if (Def.Form == StationForm.Line && FrontDir % 2 == 1) FrontDir = (FrontDir + 1) % 4; QueueSub(); return; }   // v178 일자형 = 앞을 남·북으로 (팔은 동서)
            if (Def.Rule == StageRule.Storm)
            {
                if (showerIx >= Showers.Length) return;
                Shower s = Showers[showerIx];
                var p = new Pending { At = t0 + s.At, Ev = Ev.Storm, Label = s.Chunk >= 0.08f ? "고리 파편과 얼음 덩어리" : "고리 파편" };
                foreach (int d in s.Dirs) p.Dirs.Add(Turn(d));
                p.Run = () => { shower = s; showerEnd = Time.time + s.Len; nextShard = Time.time; };
                pending = p;
                return;
            }
            Wave[] ws = Def.Rule == StageRule.Strike ? StrikeWaves : Def.Rule == StageRule.Escort ? EscortWaves : SiegeWaves;
            if (waveIx >= ws.Length) return;
            Wave w = ws[waveIx];
            var q = new Pending { At = t0 + w.At, Ev = w.Ev, Label = w.Label, Foes = FoesOf(w) };
            foreach (Part pt in w.Parts) if (!q.Dirs.Contains(Turn(pt.Dir))) q.Dirs.Add(Turn(pt.Dir));
            q.Run = () => RunNodeWave(w);
            pending = q;
        }

        private void RunNodeWave(Wave w)
        {
            foreach (Part pt in w.Parts)
            {
                Vector3 d = PartDir(Turn(pt.Dir));
                bool big = Big(pt.What % 100);
                int n = Crew.Count(ThreatLevel.Count(pt.N, big), big, out float hp);   // v193 · v198
                using var crew = Crew.With(hp);
                if (pt.What >= Rd) { Raiders(pt.What - Rd, n); continue; }   // v148
                switch (pt.What)
                {
                    case WDrone: Drones(d, n); break;
                    case WSwarm: Swarm(d, n); break;
                    case WBoarder: Group<EnemyBoarder>(EnemyDefs.Boarder, d, n, 4f); break;
                    case WCryo: Group<EnemyCryo>(EnemyDefs.Cryo, d, n, 10f); break;
                    case WCarrier: Group<EnemyCarrier>(EnemyDefs.Carrier, d, n, 12f); break;
                    case WGunship: Group<EnemyGunship>(EnemyDefs.Gunship, d, n, 22f); break;   // v198 두 척 이상일 때 벌어지게
                }
            }
        }

        private void UpdateNode(float now, float t)
        {
            if (Def.Say != null && sayIx < Def.Say.Length && t >= nextSay)
            {
                Comms.Say(Def.Say[sayIx], sayIx == 0 ? CommsKind.Alert : CommsKind.Info, 7f);
                sayIx++;
                nextSay = t + 8f;
            }
            if (StageCleared)
            {
                station.EnvCut = 0f;
                if (clearAt > 0f && now >= clearAt) { clearAt = -1f; station.CompleteStage(Def.Bonus); }
                return;
            }
            if (pending != null && now >= pending.At)
            {
                System.Action r = pending.Run;
                if (Def.Rule == StageRule.Storm) showerIx++; else if (!Def.Sub) waveIx++;
                r();
                if (Def.Sub) QueueSub(); else QueueNode();
            }
            UpdateRad(t);   // v178 이오만 → 방사선이 도는 행성 모두
            switch (Def.Rule)
            {
                case StageRule.Sub: UpdateSub(now, t); break;
                case StageRule.Strike: UpdateStrike(now, t); break;
                case StageRule.Storm: UpdateStorm(now, t); break;
                case StageRule.Escort: UpdateEscort(now, t); break;
                default: UpdateSiege(now, t); break;
            }
        }

        private void Trickle(float now, float gap, float chunk)
        {
            if (now < next) return;
            next = now + gap * Random.Range(0.7f, 1.3f) / (ThreatLevel.More * Crew.More);
            SpawnStage(SkyDir(Random.onUnitSphere), Random.value < chunk);
        }

        // 방사선 폭풍: 동력이 줄어 여유가 없으면 모듈이 꺼짐
        private void UpdateRad(float t)
        {
            if (!Def.Rad) return;
            bool rad = t >= radAt;
            station.EnvCut = rad ? RadCut : 0f;
            if (rad && t >= radAt + RadLen) radAt += RadEvery;
        }

        // ── 이오 ──
        private void UpdateStrike(float now, float t)
        {
            if (!targetsUp && t >= 3f)
            {
                targetsUp = true;
                for (int i = 0; i < 3; i++)
                {
                    Vector3 d = Quaternion.AngleAxis(i * 120f + Random.Range(-14f, 14f), Vector3.up) * Flat(FrontDir);
                    targets.Add(SpawnAtDir<EnemyBattery>(StageEnemyDefs.Battery, d, StageEnemyDefs.BatteryDist, Random.Range(4f, 26f), ThreatLevel.Hp * Crew.Boss));
                }
                Sfx.Play("alarm", 0.9f, 0.75f);
            }
            Trickle(now, 6f, 0.05f);
            if (!StrikeOver && t >= Def.Length && targetsUp && TargetsLeft > 0)
            {
                StrikeOver = true;
                Comms.Say("시간이 다 됐습니다. 남은 포대가 다가오며 연달아 쏩니다.", CommsKind.Alert, 8f);
            }
            if (targetsUp && !nodeBoss && TargetsLeft == 0)
            {
                if (bossAt < 0f) { bossAt = now + 10f; pending = null; waveIx = StrikeWaves.Length; Comms.Say("포대를 모두 부쉈습니다. 큰 반응 하나가 접근합니다.", CommsKind.Alert, 7f); }
                else if (now >= bossAt)
                {
                    nodeBoss = true;
                    targets.Clear();
                    using (Crew.With(Crew.Boss)) targets.Add(SpawnAtDir<EnemyMainBattery>(StageEnemyDefs.MainBattery, Flat(FrontDir), 190f, 24f, HpMul));
                    int dn = Crew.Count(3);
                    Drones(PartDir(Turn(1)), dn); Drones(PartDir(Turn(3)), dn);
                }
            }
            if (nodeBoss && TargetsLeft == 0) Clear("이오 주포대 파괴. 이 구역은 정리됐습니다.");
        }

        // ── 토성 고리 ──
        private void UpdateStorm(float now, float t)
        {
            float hard = 1f + 0.9f * Mathf.Clamp01(t / Def.Length);
            if (now < showerEnd)
            {
                while (now >= nextShard)
                {
                    nextShard += shower.Gap / (ThreatLevel.More * Crew.More);
                    Shard(DirVec(Turn(shower.Dirs[Random.Range(0, shower.Dirs.Length)])), Random.value < shower.Chunk, hard);
                }
            }
            else if (t > 6f) Trickle(now, 7f, 0f);
            if (!nodeBoss && t >= Def.Length)
            {
                nodeBoss = true;
                pending = null;
                targets.Clear();
                using var crew = Crew.With(Crew.Boss);
                EnemyIceberg ice = SpawnAtDir<EnemyIceberg>(StageEnemyDefs.Iceberg, Flat(FrontDir), 240f, 40f, HpMul, false);   // 도약해 오는 것이 아님
                if (ice != null) ice.gameObject.AddComponent<GrowIn>();
                targets.Add(ice);
                Comms.Say("얼음 위성 조각이 곧장 다가옵니다. 닿기 전에 부수십시오.", CommsKind.Alert, 9f);
                Sfx.Play("alarm", 1f, 0.7f);
            }
            if (nodeBoss && TargetsLeft == 0) Clear(iceHit ? "충돌을 버텼습니다. 고리 궤도를 벗어납니다." : "얼음 위성 조각 파괴. 고리 궤도를 벗어납니다.");
        }

        private void Shard(Vector3 dir, bool chunk, float hard)
        {
            Vector3 d = Jitter(dir, 0.3f);
            Debris x = SpawnAt(station.transform.position + d * (spawnRadius + Random.Range(0f, 14f)), chunk, -1f, chunk ? 1.1f : 1.45f, 1.15f);
            if (x != null) x.Toughen(hard);
        }

        // 얼음 위성 조각이 흘리는 파편
        public static void Shed(Vector3 at, int n, bool chunk)
        {
            if (Now == null) return;
            for (int i = 0; i < n; i++) Now.SpawnAt(at + Random.insideUnitSphere * 8f, chunk && i < 2, -1f, 1.3f, 1.1f);
        }
        public static void IceHit() { if (Now != null) Now.iceHit = true; }

        // ── 미란다 ──
        private void UpdateSiege(float now, float t)
        {
            Trickle(now, 8f, 0.04f);
            if (!nodeBoss && t >= Def.Length)
            {
                nodeBoss = true;
                pending = null;
                targets.Clear();
                using var crew = Crew.With(Crew.Boss);
                var a = SpawnAtDir<EnemyTwin>(StageEnemyDefs.Twin, Flat(FrontDir), 135f, 24f, HpMul);
                var b = SpawnAtDir<EnemyTwin>(StageEnemyDefs.Twin, -Flat(FrontDir), 135f, 24f, HpMul);
                if (a != null) a.Mate = b;
                if (b != null) b.Mate = a;
                targets.Add(a);
                targets.Add(b);
                Comms.Say("쌍둥이 포격함입니다. 둘이 서로 지켜 줍니다. 하나에 화력을 모으십시오.", CommsKind.Alert, 9f);
            }
            if (nodeBoss && TargetsLeft == 0) Clear("쌍둥이 포격함 격파. 매복 구역을 빠져나갑니다.");
        }

        // ── 카론 (v148) ──
        // 모함 바깥쪽에서 도약해 들어와 모함에 붙음
        private void Raiders(int what, int n)
        {
            EscortShip es = Escort;
            Vector3 outD = Flat(Turn(1));
            for (int i = 0; i < n; i++)
            {
                Vector3 d = Quaternion.AngleAxis(Random.Range(-60f, 60f), Vector3.up) * outD;
                Vector3 c = es != null ? es.Center : station.transform.position;
                Vector3 pos = c + d * Random.Range(120f, 150f) + Vector3.up * Random.Range(10f, 60f) + Random.insideUnitSphere * 6f;
                Quaternion rot = Quaternion.LookRotation((c - pos).normalized, Vector3.up);
                Enemy e;
                switch (what)
                {
                    case WBoarder: e = Enemy.Spawn<EnemyBoarder>(EnemyDefs.Boarder, station, pos, rot, HpMul, DmgMul); break;
                    case WCryo: e = Enemy.Spawn<EnemyCryo>(EnemyDefs.Cryo, station, pos, rot, HpMul, DmgMul); break;
                    case WCarrier: e = Enemy.Spawn<EnemyCarrier>(EnemyDefs.Carrier, station, pos, rot, HpMul, DmgMul); break;
                    case WGunship: e = Enemy.Spawn<EnemyGunship>(EnemyDefs.Gunship, station, pos, rot, HpMul, DmgMul); break;
                    default: e = Enemy.Spawn<EnemyDrone>(EnemyDefs.Drone, station, pos, rot, HpMul, DmgMul); break;
                }
                if (es != null) e.Raid(es);
            }
        }

        private void UpdateEscort(float now, float t)
        {
            Trickle(now, 8f, 0.03f);
            if (!targetsUp && t >= 1f)
            {
                targetsUp = true;
                if (EscortShip.Create(station, Flat(Turn(1))) == null) Debug.LogWarning("[카론] 모함 모델이 없음 → 정거장만 지킴");
            }
            EscortShip es = Escort;
            if (!nodeBoss && t >= Def.Length)
            {
                nodeBoss = true;
                pending = null;
                targets.Clear();
                // 정거장과 모함에서 모두 약 110m인 앞쪽 자리
                Vector3 f = Flat(FrontDir), o = Flat(Turn(1)), c = station.transform.position;
                using var crew = Crew.With(Crew.Boss);
                EnemySiege b = SpawnAtDir<EnemySiege>(StageEnemyDefs.Siege, f, 260f, 40f, HpMul);
                if (b != null) b.Hold(c + f * 98f + o * 46f + Vector3.up * 26f);
                targets.Add(b);
                nextExtra = now + 20f;
                Comms.Say("공성함입니다. 큰 포로 모함만 노립니다. 충전하는 동안 화력을 모아 끊으십시오.", CommsKind.Alert, 9f);
                Sfx.Play("alarm", 1f, 0.7f);
            }
            if (nextExtra > 0f && now >= nextExtra)   // 보스전 · 준비가 덜 끝났을 때의 증원
            {
                nextExtra = now + 24f;
                Raiders(WDrone, Crew.Count(4));
                if (Random.value < 0.4f) Raiders(WBoarder, 1);
            }
            if (es != null && !es.Alive && !es.Leaving) { pending = null; nextExtra = -1f; return; }   // 모함이 부서지는 중 (곧 작전 실패)
            bool done = es == null || es.Jump >= 1f, bossDown = nodeBoss && TargetsLeft == 0;
            if (done && !jumpTold)
            {
                jumpTold = true;
                if (!bossDown) Comms.Say(nodeBoss ? "도약 준비가 끝났지만 공성함 때문에 움직일 수 없습니다. 먼저 부수십시오." : "도약 준비가 끝났습니다.", CommsKind.Warn, 7f);
            }
            if (!bossDown || jumped) return;
            if (!done)
            {
                if (!iceHit) { iceHit = true; Comms.Say("공성함 격파. 도약 준비가 끝날 때까지 모함을 지키십시오.", CommsKind.Info, 7f); }   // iceHit을 '한 번만' 표시로 씀
                return;
            }
            jumped = true;
            nextExtra = -1f;
            if (es != null) es.JumpOut();
            Clear("EXODUS가 도약했습니다. 작전 성공입니다.");
        }

        private static Vector3 Flat(int dir) { Vector3 f = DirVec(dir); f.y = 0f; return f.normalized; }

        private T SpawnAtDir<T>(EnemyDef def, Vector3 flat, float dist, float alt, float hp, bool warp = true) where T : Enemy
        {
            Vector3 pos = station.transform.position + flat * dist + Vector3.up * alt;
            return Enemy.Spawn<T>(def, station, pos, Quaternion.LookRotation(-flat, Vector3.up), hp, DmgMul, warp);
        }

        private void Clear(string say)
        {
            StageCleared = true;
            NodeStars.Mark(station, Elapsed);   // v181
            pending = null;
            showerEnd = -1f;
            clearAt = Time.time + 6f;   // 터지는 걸 보고 나서 결과로
            Comms.Say(say, CommsKind.Info, 6f);
            Sfx.Play("st.upgrade");
        }
    }
}
