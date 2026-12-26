using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // ── v164 회수 ② 선적 (사용자 12-25: 정거장을 수납하는 공간에 싣는 것으로) ──
    //  강선에 걸린 채 바깥 모듈부터 떨어져 안쪽으로 접힘 → 모함이 내려오고 정거장이 끌려 올라가 우물(Mothership.Seat)에 앉음
    //  → 도킹 클램프가 물면 끝. 출격 연출(정거장 투하)의 거꾸로
    //  v173 바닥문이 닫히던 것은 뺌 (사용자 12-26: 대형 모듈이 문을 뚫고 튀어나옴 · 없어도 됨)
    //  우물 안쪽 (자리 기준): 좌우 ±19 · 앞 28 · 뒤 30 · 아래 26 → 그보다 멀리 뻗은 모듈만 옮김
    public partial class EndCinematic
    {
        private class Fold { public Transform T; public Vector3 P0, C0, C1; public Quaternion R0; public float Yaw, At; public bool Snd; }
        private readonly List<Fold> folds = new List<Fold>();
        private Quaternion stowTurn = Quaternion.identity;   // 배 기준 정거장 방향 (90도 단위)

        // 작은 모듈을 쌓을 자리 (배 기준 · 정거장 가운데에서): 앞뒤 아래 단
        private static readonly Vector3[] Rack = MakeRack();
        private static Vector3[] MakeRack()
        {
            var l = new List<Vector3>();
            foreach (float y in new[] { -8.5f, -17.5f })
            {
                foreach (float z in new[] { 16f, -16f }) foreach (float x in new[] { -13f, 13f, -4.5f, 4.5f }) l.Add(new Vector3(x, y, z));
                foreach (float z in new[] { 24.5f, -24.5f }) foreach (float x in new[] { -6.5f, 6.5f }) l.Add(new Vector3(x, y, z));
            }
            return l.ToArray();
        }

        private void PlanFold(Quaternion ship)
        {
            folds.Clear();
            // 긴 팔이 배 길이 방향으로 오게 · 되도록 조금만 돌림
            float lx = 0f, lz = 0f;
            foreach (ModuleSlot s in station.Slots)
                if (s != null && !s.Fixed && !s.Special && s.Module != null) { lx = Mathf.Max(lx, Mathf.Abs(s.Center.x)); lz = Mathf.Max(lz, Mathf.Abs(s.Center.z)); }
            float yaw = Mathf.DeltaAngle(0f, (Quaternion.Inverse(ship) * stT.rotation).eulerAngles.y), best = 0f, bs = float.MaxValue;
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f, cost = Mathf.Abs(Mathf.DeltaAngle(yaw, a)) + ((i % 2 == 0 ? lx : lz) > 15.5f ? 100f : 0f);
                if (cost < bs) { bs = cost; best = a; }
            }
            stowTurn = Quaternion.Euler(0f, best, 0f);
            Quaternion back = Quaternion.Inverse(stowTurn);
            var far = new List<ModuleSlot>();
            bool low = false;
            foreach (ModuleSlot s in station.Slots)
            {
                if (s == null) continue;
                s.HideFrame();
                if (s.Fixed || s.Top && !s.Arm || s.Module == null) continue;   // v178 버팀대 끝 포탑은 대형 모듈처럼 접음
                Vector3 c = stowTurn * s.Center, half = stowTurn * s.Axis * (s.Shape.Length * 0.5f);
                float x = Mathf.Abs(c.x) + Mathf.Abs(half.x), z = Mathf.Abs(c.z) + Mathf.Abs(half.z);
                if (s.Special || s.Arm || x > 18.6f || z > 27f || x > 11f && z > 21f) { far.Add(s); low |= s.Special || s.Arm; }
            }
            far.Sort((a, b) => b.Center.sqrMagnitude.CompareTo(a.Center.sqrMagnitude));   // 바깥 것부터
            var used = new bool[Rack.Length];
            int ix = 0;
            float bigSide = 0f;
            foreach (ModuleSlot s in far)
            {
                Vector3 c = stowTurn * s.Center, to;
                float turn = 0f;
                if (s.Special || s.Arm)
                {
                    // 대형 모듈: 세로 기둥 밑 앞뒤에 하나씩, 배 길이 방향으로
                    float side = bigSide != 0f ? -bigSide : c.z >= 0f ? 1f : -1f;
                    bigSide = side;
                    to = new Vector3(0f, -19f, side * 15f);
                    turn = Vector3.SignedAngle(new Vector3(c.x, 0f, c.z), new Vector3(0f, 0f, side), Vector3.up);
                    s.HideJoint();
                }
                else
                {
                    int bi = -1;
                    float bd = float.MaxValue;
                    for (int i = 0; i < Rack.Length; i++)
                    {
                        if (used[i] || low && Rack[i].y < -12f) continue;
                        float d = (Rack[i] - c).sqrMagnitude + (Rack[i].y < -12f ? 400f : 0f);
                        if (d < bd) { bd = d; bi = i; }
                    }
                    if (bi >= 0) { used[bi] = true; to = Rack[bi]; } else to = new Vector3(ix % 2 == 0 ? 6f : -6f, -13f, ((ix / 2) % 4 - 1.5f) * 9f);
                }
                Transform t = s.transform;
                folds.Add(new Fold { T = t, P0 = t.localPosition, R0 = t.localRotation, C0 = s.Center, C1 = back * to, Yaw = turn, At = ix });
                ix++;
            }
            foreach (Fold f in folds) f.At = folds.Count > 1 ? f.At / (folds.Count - 1f) : 0f;
        }

        // k 0 = 원래 자리 ~ 1 = 모두 접힘
        private void SetFold(float k, bool fx)
        {
            foreach (Fold f in folds)
            {
                if (f.T == null) continue;
                float u = Mathf.Clamp01((k - f.At * 0.55f) / 0.45f), e = u * u * (3f - 2f * u);
                // 먼저 조금 바깥으로 빠졌다가 아래로 돌아 들어감 (남은 팔을 뚫지 않게)
                Vector3 outw = new Vector3(f.C0.x, 0f, f.C0.z).normalized, mid = f.C0 + outw * 3f + Vector3.down * 11f;
                Vector3 c = Vector3.Lerp(Vector3.Lerp(f.C0, mid, e), Vector3.Lerp(mid, f.C1, e), e);
                Quaternion r = Quaternion.Euler(0f, f.Yaw * e, 0f);
                f.T.localRotation = r * f.R0;
                f.T.localPosition = c + r * (f.P0 - f.C0);
                if (fx && u > 0f && !f.Snd)
                {
                    f.Snd = true;
                    Vector3 w = stT.TransformPoint(f.C0), d = stT.TransformDirection(outw);
                    ShipFlame.Puff(w - d * 2f, -d, 4f);
                    Sfx.Play("ship.clamp", 0.4f, Random.Range(1.15f, 1.4f)); Sfx.Play("fly.rcs", 0.7f, 0.75f);
                }
            }
        }

        private Vector3 SeatAt => ms.W(Mothership.Seat);

        private IEnumerator Stow(Quaternion rot, Vector3 hover, float hang)
        {
            PlanFold(rot);
            float foldLen = folds.Count == 0 ? 0.5f : Mathf.Min(3f, 1.7f + 0.12f * folds.Count), rise = foldLen - 0.35f, seat = rise + 3.3f, bite = seat + 0.55f, len = bite + 1.1f;
            float drop = (hang + Mothership.Seat.y) * 0.4f, puff = rise;   // 모함도 마중 내려옴
            Quaternion q0 = stT.rotation, q1 = rot * stowTurn;
            Vector3 p0 = stT.position, right = Vector3.Cross(Vector3.up, fwd);
            float side = Vector3.Dot(lit, right) >= 0f ? 1f : -1f;
            Vector3 cam0 = o + right * side * (62f + Ext * 0.7f) + fwd * (30f + Ext * 0.4f) + Vector3.down * 20f, cam1 = o + right * side * 58f + fwd * 40f + Vector3.up * (hang - drop - 78f);
            bool s1 = false, s2 = false;
            camFov = 56f;
            yield return Shot(len, (u, s) =>
            {
                SetFold(In(0.15f, foldLen, s), !skip);
                float k = Ease(In(rise, seat, s));
                ms.transform.position = hover + Vector3.down * drop * Ease(In(rise - 0.3f, seat - 0.8f, s));
                stT.position = Vector3.Lerp(p0, SeatAt, k);
                stT.rotation = Quaternion.Slerp(q0, q1, Ease(In(rise - 0.4f, seat - 0.9f, s)));
                Cables(99f);
                ms.SetClamps(1f - Ease(In(seat, bite, s)));
                Look(Vector3.Lerp(cam0, cam1, Ease(In(rise, seat + 0.4f, s))), Vector3.Lerp(o + Vector3.up * hang * 0.3f, ms.W(new Vector3(0f, -26f, Mothership.Seat.z)), Ease(In(rise - 0.6f, seat, s))));
                if (skip) return;
                if (!s1 && s >= rise) { s1 = true; Sfx.Play("ship.winch"); Sfx.Play("ship.rise", 0.7f, 0.9f); }
                if (s >= puff && s < seat - 0.6f) { puff = s + 0.3f; foreach (Vector3 p in Mothership.RcsBelly) ms.Rcs(p + Vector3.up * 2f, new Vector3(Mathf.Sign(p.x), 0.25f, 0f), 7f); }
                if (!s2 && s >= bite - 0.08f)
                {
                    s2 = true;
                    Sfx.Play("ship.clamp");
                    Sfx.Play("ship.seal", 0.7f, 1.1f);
                    foreach (Vector3 p in Mothership.RcsBelly) ms.Rcs(p, Vector3.down, 6f);
                    foreach (Vector3 c in Mothership.ClampTips) DotFx.Spark(ms.W(c), Vector3.down, 1.6f, new Color(1f, 0.72f, 0.35f), 5);
                }
            }, 0.25f);
            Cables(-1f);
        }
    }
}
