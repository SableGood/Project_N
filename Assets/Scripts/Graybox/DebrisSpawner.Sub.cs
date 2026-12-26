using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // ── v178 작은 작전의 진행 (StageNodes): 습격 대본 · 파편 소나기 · 목표 넷 ──
    //  Hold 정한 시간 버티기 · Mine 정한 양 채굴 · Hunt 지나가는 보급선 격침 · Break 큰 덩어리 부수기
    //  방향 = 처음 정한 FrontDir을 0으로 (Part.Dir 0 앞 · 1 오른쪽 · 2 뒤 · 3 왼쪽) · 시간 제한이 없는 목표는 마지막 습격 셋을 되풀이
    public partial class DebrisSpawner
    {
        private static readonly string[] WhatName = { "", "", "교란 드론", "외벽 침투병", "냉각 제압정", "강습 수송선", "궤도 포격함", "", "", "군집 자폭정" };
        private static Wave Q(float at, params Part[] ps)
        {
            string label = "";
            for (int i = 0; i < ps.Length; i++)   // v205 같은 적은 방향이 달라도 한 번만 적음
            {
                int n = 0;
                bool told = false;
                for (int k = 0; k < ps.Length; k++) if (ps[k].What == ps[i].What) { if (k < i) told = true; n += ps[k].N; }
                if (!told) label += (label.Length > 0 ? " + " : "") + WhatName[ps[i].What] + (n > 1 ? " ×" + n : "");
            }
            int big = 0;
            foreach (Part p in ps) big = Mathf.Max(big, p.What == WSwarm ? WDrone : p.What);
            Ev ev = big == WGunship ? Ev.Gunship : big == WCarrier ? Ev.CarrierStorm : big == WCryo ? Ev.CryoDrones : big == WBoarder ? Ev.Boarders : Ev.Drones;
            return new Wave { At = at, Ev = ev, Label = label, Parts = ps };
        }

        // v205 적을 두세 배로 · 습격 간격 30 → 22초 (사용자 12-26: 앞 세 작전이 너무 쉽고 적의 수가 너무 적음)
        //  예전엔 초당 적 체력이 4~12로 트리톤 보스 작전(26)의 절반도 안 됐음 → 해왕성 16 · 14(짓지 못함) · 23 · 목성·천왕성 11~28 · 명왕성 22~44 · 토성은 파편이 주라 7~10
        //  늘린 것은 작은 적(군집 · 드론 · 침투병)이 대부분 — 큰 적의 내구도는 그대로 (사용자 12-25: 내구도는 낮추고 수를 늘리는 쪽)
        private static readonly Dictionary<string, Wave[]> SubWaves = new Dictionary<string, Wave[]>
        {
            ["nep1"] = new[]
            {
                Q(18f, P(0, WSwarm, 12)), Q(40f, P(0, WDrone, 4), P(1, WDrone, 4)), Q(62f, P(0, WBoarder, 3), P(0, WSwarm, 8)), Q(84f, P(1, WDrone, 7), P(3, WSwarm, 8)),
                Q(108f, P(0, WCryo, 1), P(0, WDrone, 5)), Q(132f, P(0, WSwarm, 14), P(2, WSwarm, 8)), Q(156f, P(1, WBoarder, 4), P(0, WDrone, 5)), Q(180f, P(0, WCarrier, 1), P(0, WSwarm, 12)),
                Q(204f, P(2, WCryo, 1), P(0, WDrone, 8)), Q(228f, P(1, WSwarm, 18), P(0, WBoarder, 3)), Q(252f, P(0, WCarrier, 1), P(3, WDrone, 7), P(0, WSwarm, 8)), Q(278f, P(1, WCryo, 2), P(0, WSwarm, 18), P(2, WBoarder, 3)),
            },
            ["nep2"] = new[]
            {
                Q(24f, P(0, WDrone, 6)), Q(46f, P(1, WSwarm, 14)), Q(68f, P(0, WBoarder, 3), P(2, WDrone, 4)), Q(90f, P(0, WSwarm, 9), P(2, WSwarm, 9)),
                Q(112f, P(3, WDrone, 8), P(3, WBoarder, 2)), Q(134f, P(1, WCryo, 1), P(0, WSwarm, 12)), Q(156f, P(0, WDrone, 6), P(2, WDrone, 6)), Q(178f, P(1, WBoarder, 3), P(3, WSwarm, 14)),
                Q(200f, P(0, WCryo, 2), P(2, WDrone, 5)), Q(220f, P(0, WSwarm, 12), P(2, WSwarm, 12), P(0, WBoarder, 2)),
            },
            ["nep3"] = new[]
            {
                Q(22f, P(0, WSwarm, 16)), Q(44f, P(1, WDrone, 5), P(3, WDrone, 5)), Q(66f, P(0, WBoarder, 4), P(0, WSwarm, 12)), Q(88f, P(2, WCryo, 1), P(2, WDrone, 6), P(0, WSwarm, 8)),
                Q(110f, P(0, WDrone, 10), P(1, WBoarder, 3)), Q(132f, P(3, WCarrier, 1), P(1, WSwarm, 16)), Q(156f, P(0, WGunship, 1), P(2, WDrone, 6)), Q(180f, P(1, WSwarm, 14), P(3, WSwarm, 14)),
                Q(204f, P(1, WCryo, 2), P(0, WDrone, 8)), Q(228f, P(2, WCarrier, 1), P(0, WBoarder, 4), P(0, WSwarm, 10)), Q(252f, P(1, WGunship, 1), P(3, WSwarm, 14)), Q(276f, P(0, WSwarm, 18), P(2, WDrone, 8), P(0, WBoarder, 4)),
            },
            ["jup1"] = new[]
            {
                Q(18f, P(0, WDrone, 9)), Q(40f, P(1, WCryo, 2), P(1, WSwarm, 8)), Q(62f, P(0, WSwarm, 20)), Q(84f, P(2, WCarrier, 1), P(2, WDrone, 8)),
                Q(106f, P(0, WGunship, 1), P(1, WDrone, 6)), Q(130f, P(1, WSwarm, 18), P(3, WDrone, 8)), Q(152f, P(0, WCarrier, 2), P(0, WSwarm, 10)), Q(176f, P(2, WGunship, 1), P(0, WDrone, 8)),
                Q(200f, P(1, WCryo, 3), P(3, WSwarm, 16)), Q(222f, P(0, WGunship, 1), P(2, WCarrier, 1)), Q(246f, P(1, WSwarm, 22), P(0, WDrone, 10), P(3, WBoarder, 4)),
            },
            ["jup2"] = new[]
            {
                Q(24f, P(0, WDrone, 7)), Q(46f, P(0, WSwarm, 16)), Q(68f, P(1, WBoarder, 3), P(0, WDrone, 4)), Q(90f, P(3, WSwarm, 10), P(1, WDrone, 5)),
                Q(112f, P(2, WCryo, 1), P(0, WSwarm, 10)), Q(136f, P(0, WDrone, 10), P(0, WBoarder, 2)), Q(160f, P(1, WSwarm, 14), P(3, WSwarm, 10)), Q(184f, P(0, WCarrier, 1), P(2, WDrone, 6)),
                Q(208f, P(1, WCryo, 2), P(0, WSwarm, 14)), Q(230f, P(0, WBoarder, 4), P(2, WDrone, 8)), Q(250f, P(0, WCarrier, 1), P(1, WSwarm, 18), P(3, WDrone, 6)),
            },
            ["jup3"] = new[]
            {
                Q(26f, P(0, WDrone, 6)), Q(52f, P(1, WSwarm, 14)), Q(80f, P(0, WDrone, 5), P(2, WDrone, 5)), Q(108f, P(2, WCryo, 1), P(2, WSwarm, 10)),
                Q(138f, P(0, WSwarm, 18)), Q(166f, P(1, WDrone, 8), P(3, WBoarder, 3)), Q(194f, P(0, WCryo, 1), P(1, WSwarm, 12)), Q(222f, P(3, WDrone, 9), P(0, WSwarm, 10)),
                Q(252f, P(0, WCarrier, 1), P(1, WDrone, 8)), Q(280f, P(0, WSwarm, 16), P(2, WDrone, 8)),
            },
            ["sat1"] = new[]
            {
                Q(60f, P(1, WDrone, 7)), Q(104f, P(3, WSwarm, 14)), Q(138f, P(1, WBoarder, 3), P(1, WDrone, 4)), Q(172f, P(3, WSwarm, 16)),
                Q(204f, P(1, WDrone, 8), P(3, WDrone, 5)), Q(238f, P(1, WSwarm, 14), P(3, WSwarm, 12), P(1, WBoarder, 2)),
            },
            ["sat2"] = new[]
            {
                Q(36f, P(0, WDrone, 6)), Q(66f, P(1, WSwarm, 14)), Q(96f, P(0, WBoarder, 3), P(2, WDrone, 4)), Q(126f, P(2, WDrone, 8)),
                Q(154f, P(0, WSwarm, 14), P(1, WBoarder, 2)), Q(184f, P(2, WCryo, 1), P(0, WDrone, 6)), Q(214f, P(1, WSwarm, 16), P(3, WDrone, 6)), Q(244f, P(0, WSwarm, 16), P(2, WBoarder, 3)),
            },
            ["sat3"] = new[]
            {
                Q(36f, P(0, WDrone, 6)), Q(64f, P(1, WSwarm, 12)), Q(92f, P(0, WDrone, 8)), Q(122f, P(2, WSwarm, 14), P(0, WBoarder, 2)),
                Q(152f, P(0, WDrone, 6), P(3, WDrone, 6)), Q(182f, P(1, WSwarm, 16), P(2, WCryo, 1)), Q(212f, P(0, WDrone, 8), P(1, WSwarm, 12)), Q(242f, P(0, WSwarm, 14), P(2, WSwarm, 10), P(1, WBoarder, 3)),
            },
            ["ura1"] = new[]
            {
                Q(16f, P(0, WSwarm, 16)), Q(38f, P(1, WDrone, 5), P(3, WDrone, 5)), Q(60f, P(2, WBoarder, 4), P(0, WDrone, 5)), Q(82f, P(1, WCryo, 1), P(3, WSwarm, 16)),
                Q(104f, P(0, WCarrier, 1), P(2, WDrone, 8)), Q(128f, P(0, WSwarm, 9), P(1, WSwarm, 9), P(2, WSwarm, 9), P(3, WSwarm, 9)), Q(152f, P(2, WGunship, 1), P(0, WDrone, 6)), Q(176f, P(1, WCryo, 2), P(3, WBoarder, 4)),
                Q(198f, P(0, WSwarm, 14), P(2, WSwarm, 14)), Q(222f, P(0, WGunship, 1), P(1, WDrone, 5), P(3, WDrone, 5)), Q(248f, P(0, WBoarder, 3), P(2, WBoarder, 3), P(1, WSwarm, 12), P(3, WSwarm, 12)),
            },
            ["ura2"] = new[]
            {
                Q(24f, P(1, WDrone, 7)), Q(46f, P(3, WSwarm, 16)), Q(68f, P(0, WBoarder, 3), P(0, WDrone, 4)), Q(92f, P(2, WDrone, 10)),
                Q(116f, P(1, WCryo, 1), P(3, WSwarm, 12)), Q(140f, P(0, WSwarm, 18), P(2, WBoarder, 2)), Q(164f, P(1, WDrone, 7), P(3, WDrone, 7)), Q(188f, P(2, WCarrier, 1), P(0, WSwarm, 12)),
                Q(212f, P(1, WCryo, 2), P(3, WDrone, 6)), Q(236f, P(0, WSwarm, 12), P(2, WSwarm, 12), P(1, WBoarder, 3)), Q(254f, P(1, WDrone, 8), P(3, WDrone, 8)),
            },
            ["ura3"] = new[]
            {
                Q(30f, P(0, WDrone, 7)), Q(54f, P(1, WSwarm, 14)), Q(78f, P(2, WDrone, 8)), Q(102f, P(0, WBoarder, 3), P(0, WSwarm, 8)),
                Q(126f, P(3, WSwarm, 18)), Q(150f, P(1, WCryo, 1), P(1, WDrone, 6)), Q(174f, P(0, WDrone, 7), P(2, WDrone, 7)), Q(198f, P(3, WBoarder, 4), P(1, WSwarm, 12)),
                Q(222f, P(0, WCryo, 2), P(2, WSwarm, 12)), Q(246f, P(0, WDrone, 8), P(1, WSwarm, 14), P(3, WBoarder, 3)),
            },
            ["plu1"] = new[]
            {
                Q(20f, P(0, WDrone, 10)), Q(42f, P(1, WSwarm, 18)), Q(64f, P(0, WCarrier, 1), P(0, WDrone, 8)), Q(88f, P(2, WCryo, 2), P(0, WSwarm, 14)),
                Q(112f, P(0, WGunship, 1), P(1, WDrone, 6)), Q(136f, P(1, WSwarm, 16), P(3, WSwarm, 14)), Q(160f, P(3, WCarrier, 2), P(0, WDrone, 6)), Q(184f, P(0, WGunship, 1), P(2, WSwarm, 16)),
                Q(208f, P(1, WCryo, 3), P(3, WDrone, 8)), Q(232f, P(0, WBoarder, 5), P(2, WSwarm, 18)), Q(254f, P(0, WGunship, 1), P(1, WCarrier, 1), P(3, WDrone, 8)),
            },
            ["plu2"] = new[]
            {
                Q(16f, P(0, WDrone, 14)), Q(36f, P(1, WSwarm, 26)), Q(56f, P(0, WCryo, 2), P(2, WDrone, 10)), Q(78f, P(3, WBoarder, 6), P(1, WSwarm, 14)),
                Q(100f, P(0, WCarrier, 2), P(1, WDrone, 10)), Q(122f, P(0, WGunship, 1), P(2, WSwarm, 22)), Q(146f, P(1, WCryo, 2), P(3, WCryo, 2), P(0, WDrone, 8)), Q(170f, P(0, WSwarm, 22), P(2, WSwarm, 22)),
                Q(194f, P(0, WGunship, 1), P(2, WGunship, 1), P(1, WDrone, 8)), Q(218f, P(1, WCarrier, 2), P(3, WBoarder, 7), P(0, WSwarm, 16)), Q(242f, P(0, WGunship, 1), P(1, WCryo, 2), P(3, WSwarm, 24)), Q(266f, P(0, WCarrier, 2), P(2, WDrone, 14), P(1, WSwarm, 18)),
                Q(290f, P(0, WGunship, 2), P(1, WDrone, 12), P(3, WSwarm, 26)),
            },
            ["plu3"] = new[]
            {
                Q(20f, P(0, WDrone, 9)), Q(42f, P(1, WSwarm, 18)), Q(64f, P(0, WBoarder, 4), P(0, WDrone, 5)), Q(88f, P(2, WCryo, 1), P(2, WDrone, 8)),
                Q(112f, P(0, WCarrier, 1), P(1, WSwarm, 16)), Q(136f, P(3, WDrone, 12)), Q(160f, P(0, WGunship, 1), P(2, WSwarm, 14)), Q(184f, P(1, WCryo, 2), P(3, WSwarm, 16)),
                Q(208f, P(0, WCarrier, 1), P(2, WBoarder, 5)), Q(232f, P(0, WDrone, 10), P(1, WSwarm, 18)), Q(256f, P(0, WGunship, 1), P(3, WDrone, 8)), Q(280f, P(0, WSwarm, 16), P(1, WSwarm, 16), P(2, WBoarder, 4)),
            },
        };

        private static readonly Dictionary<string, Shower[]> SubShowers = new Dictionary<string, Shower[]>
        {
            // 일자형: 넓은 옆면(남·북)으로 번갈아
            ["sat1"] = new[]
            {
                Sh(18f, 14f, 0.8f, 0f, 0), Sh(46f, 14f, 0.7f, 0.04f, 2), Sh(74f, 14f, 0.6f, 0.06f, 0), Sh(116f, 16f, 0.6f, 0.06f, 2), Sh(146f, 16f, 0.55f, 0.08f, 0, 2), Sh(188f, 16f, 0.45f, 0.08f, 0), Sh(212f, 14f, 0.45f, 0.1f, 2), Sh(248f, 14f, 0.4f, 0.1f, 0, 2),
            },
            ["sat2"] = new[] { Sh(20f, 12f, 0.9f, 0f, 1), Sh(62f, 14f, 0.8f, 0.04f, 3), Sh(110f, 14f, 0.7f, 0.05f, 0), Sh(158f, 16f, 0.6f, 0.06f, 2), Sh(206f, 16f, 0.55f, 0.08f, 1, 3), Sh(246f, 14f, 0.5f, 0.08f, 0) },
            ["sat3"] = new[] { Sh(70f, 10f, 0.9f, 0f, 2), Sh(120f, 12f, 0.8f, 0f, 3), Sh(172f, 12f, 0.7f, 0f, 1), Sh(222f, 12f, 0.6f, 0f, 0) },
        };

        public int Hits { get; private set; }        // 격침 · 파괴한 수
        public int Missed { get; private set; }      // 놓친 보급선
        private const int ConvoyMax = 12;
        private int convoys;
        private float nextConvoy = 18f, nextIce = 8f;
        private bool heard, retreat;

        private static float SubAt<T>(T[] list, int ix, System.Func<T, float> at, float gap, out T item)
        {
            item = default;
            if (list == null || list.Length == 0) return -1f;
            if (ix < list.Length) { item = list[ix]; return at(item); }
            if (Def.Goal == NodeGoal.Hold || Def.Goal == NodeGoal.Hunt) return -1f;
            int n = Mathf.Min(3, list.Length), over = ix - list.Length;
            item = list[list.Length - n + over % n];
            return at(list[list.Length - 1]) + gap * (over + 1);
        }

        private void QueueSub()
        {
            pending = null;
            if (StageCleared) return;
            SubWaves.TryGetValue(Def.Id, out Wave[] ws);
            SubShowers.TryGetValue(Def.Id, out Shower[] ss);
            float wa = SubAt(ws, waveIx, q => q.At, 26f, out Wave w), sa = SubAt(ss, showerIx, q => q.At, 48f, out Shower s);
            if (wa < 0f && sa < 0f) return;
            heard = false;
            if (sa >= 0f && (wa < 0f || sa < wa))
            {
                var p = new Pending { At = t0 + sa, Ev = Ev.Storm, Label = s.Chunk >= 0.08f ? "고리 파편과 얼음 덩어리" : "고리 파편" };
                foreach (int d in s.Dirs) p.Dirs.Add(Turn(d));
                p.Run = () => { showerIx++; shower = s; showerEnd = Time.time + s.Len; nextShard = Time.time; };
                pending = p;
                return;
            }
            var q2 = new Pending { At = t0 + wa, Ev = w.Ev, Label = w.Label, Foes = FoesOf(w) };
            foreach (Part pt in w.Parts) if (!q2.Dirs.Contains(Turn(pt.Dir))) q2.Dirs.Add(Turn(pt.Dir));
            q2.Run = () => { waveIx++; RunNodeWave(w); };
            pending = q2;
        }

        private void UpdateSub(float now, float t)
        {
            // 암흑: 화면 예고 대신 OR-10N이 방향만 말함
            if (Def.No(Ban.Radar) && !heard && pending != null && now >= pending.At - 6f)
            {
                heard = true;
                Comms.Say(pending.Dirs.Count >= 4 ? "사방에서 소리가 납니다." : $"{DirText(pending.Dirs)}쪽에서 소리가 납니다.", CommsKind.Warn, 4f);
            }
            if (now < showerEnd)
            {
                float hard = 1f + 0.5f * Mathf.Clamp01(t / 270f);
                while (now >= nextShard)
                {
                    nextShard += shower.Gap / (ThreatLevel.More * Crew.More);
                    Shard(DirVec(Turn(shower.Dirs[Random.Range(0, shower.Dirs.Length)])), Random.value < shower.Chunk, hard);
                }
            }
            else if (t > 6f) Trickle(now, SubShowers.ContainsKey(Def.Id) ? 8f : 6f, Def.Goal == NodeGoal.Break ? 0f : 0.05f);

            switch (Def.Goal)
            {
                case NodeGoal.Mine:
                    if (station.Mined >= Def.Count) Clear("목표량을 채웠습니다. 회수합니다.");
                    break;
                case NodeGoal.Hunt:
                    if (convoys < ConvoyMax && t >= nextConvoy) { nextConvoy = t + 44f; Convoy(2); }
                    if (Hits >= Def.Count) Clear("보급선을 충분히 끊었습니다. 이 구역은 끝났습니다.");
                    else if (ConvoyMax - Missed < Def.Count) station.FailStage("보급선을 너무 많이 놓침");
                    break;
                case NodeGoal.Break:
                    if (t >= nextIce)
                    {
                        nextIce = t + Mathf.Lerp(13f, 9.5f, Mathf.Clamp01(t / 200f));
                        Debris d = SpawnAt(station.transform.position + SkyDir(Jitter(DirVec(Random.Range(0, 4)), 0.35f)) * (spawnRadius + 6f), true, Random.Range(3.8f, 4.8f), 1.15f, 0.75f);
                        if (d != null) d.Toughen(1.5f * Crew.Amount / Crew.Hp);   // v198 목표 수는 그대로 → 인원 몫은 체력으로
                    }
                    if (Hits >= Def.Count) Clear("얼음을 다 캤습니다. 회수합니다.");
                    break;
                default:
                    if (t >= Def.Length) Clear("시간이 됐습니다. 적이 물러납니다.");
                    break;
            }
            if (StageCleared && !retreat) { retreat = true; Retreat(); }
        }

        // 끝나면 남은 적은 도약해 물러남 (결과를 기다리는 동안 맞지 않게)
        private void Retreat()
        {
            foreach (Debris d in new List<Debris>(Debris.All))
            {
                if (!(d is Enemy e) || !e.Alive) continue;
                DotFx.Warp(e.transform.position, e.transform.forward, Mathf.Clamp(e.Size * 2f, 3f, 16f), e.Def.Color, 0.6f);
                Destroy(e.gameObject);
            }
        }

        // 보급선: 정거장 곁 55~75m를 곧장 지나감
        private void Convoy(int n)
        {
            float a = Random.Range(0f, 360f);
            Vector3 f = Quaternion.AngleAxis(a, Vector3.up) * Vector3.forward, side = Vector3.Cross(Vector3.up, f) * (Random.value < 0.5f ? 1f : -1f), c = station.transform.position;
            float off = Random.Range(52f, 66f), up = Random.Range(8f, 22f);
            using var crew = Crew.With(Crew.Amount);   // v198 척 수는 그대로
            for (int i = 0; i < n && convoys < ConvoyMax; i++)
            {
                convoys++;
                Vector3 at = c - f * (185f + i * 17f) + side * (off + (i % 2) * 9f) + Vector3.up * (up + i * 3f);
                EnemyFreighter e = Enemy.Spawn<EnemyFreighter>(StageEnemyDefs.Freighter, station, at, Quaternion.LookRotation(f, Vector3.up), HpMul, DmgMul);
                e.Heading = f;
            }
            string dn = DirText(new List<int> { DirIndex(-f) });
            Comms.Say($"보급선 {n}척이 {dn}쪽에서 들어옵니다.", CommsKind.Info, 5f);
        }
        private static int DirIndex(Vector3 d)
        {
            int best = 0;
            float bs = -2f;
            for (int i = 0; i < 4; i++) { float s = Vector3.Dot(Flat(i), d); if (s > bs) { bs = s; best = i; } }
            return best;
        }

        public static void Sunk() { if (NetWorld.Guest) return; using (NetWorld.Tell()) if (Now != null && Def.Goal == NodeGoal.Hunt) { Now.Hits++; Alerts.Push($"보급선 격침 {Now.Hits} / {Def.Count}", new Color(0.7f, 0.9f, 1f), 3f); } }
        public static void Slipped() { if (NetWorld.Guest) return; using (NetWorld.Tell()) if (Now != null && !Now.StageCleared) { Now.Missed++; Alerts.Push("보급선을 놓침", new Color(1f, 0.6f, 0.4f), 3f); } }
        public static void ChunkBroken()
        {
            if (NetWorld.Guest || Now == null || !Def.Sub || Def.Goal != NodeGoal.Break || Now.StageCleared) return;
            Now.Hits++;
            Now.station.EarnHe3(25f);
            using (NetWorld.Tell()) Alerts.Push($"얼음 채굴 {Now.Hits} / {Def.Count} · He-3 +25", new Color(0.82f, 0.92f, 1f), 3f);
        }

        // 위기 띠의 낮은 줄
        private bool SubStatus(out string text, out string num)
        {
            string C(float s) => $"{Mathf.FloorToInt(s / 60f)}:{Mathf.FloorToInt(s % 60f):00}";
            switch (Def.Goal)
            {
                case NodeGoal.Mine: text = "채굴"; num = $"{Mathf.FloorToInt(station.Mined):N0} / {Def.Count:N0}"; break;
                case NodeGoal.Hunt: text = Missed > 0 ? $"보급선 격침 · 놓침 {Missed}" : "보급선 격침"; num = $"{Hits} / {Def.Count}"; break;
                case NodeGoal.Break: text = "얼음 덩어리 파괴"; num = $"{Hits} / {Def.Count}"; break;
                default: text = "버티기"; num = C(Mathf.Max(0f, Def.Length - Elapsed)); break;
            }
            return true;
        }
    }

    // v178 보급선: 싸우지 않고 곧장 지나감 (모델 = 강습 수송선) · 끝까지 가면 놓친 것
    public class EnemyFreighter : EnemyCarrier
    {
        public Vector3 Heading = Vector3.forward;
        public override void NetWrite(System.IO.BinaryWriter w, bool late) { base.NetWrite(w, late); NetWorld.V3(w, Heading); }
        public override void NetRead(System.IO.BinaryReader r) { base.NetRead(r); Heading = NetWorld.V3(r); }
        public override string Status => "통과 중";
        protected override float KeepRange => 500f;
        protected override Vector3 Think(float dt)
        {
            Face(Heading, 60f);
            if (!Puppet && Vector3.Dot(Pos - station.transform.position, Heading) > 185f)
            {
                DebrisSpawner.Slipped();
                DotFx.Warp(Pos, Heading, 10f, Def.Color, 0.6f);
                hp = 0f;
                Destroy(gameObject);
                return Vector3.zero;
            }
            return Heading * Def.Speed;
        }
        protected override void OnDie() { base.OnDie(); DebrisSpawner.Sunk(); }
    }
}
