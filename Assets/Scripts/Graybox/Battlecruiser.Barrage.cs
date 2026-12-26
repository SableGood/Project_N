using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // ── v219 3페이즈 융단 폭격 (사용자 12-26: 범위 표시 없이 미사일과 빔포가 무차별로 쏟아지는 연출) ──
    //  예전 = 정거장 위 붉은 띠 + 배 밑 12m에서 폭탄이 한 줄로 떨어짐 (너무 낮아 쏟아지는 것이 안 보임)
    //  이제 = 정거장 꼭대기 36m 위를 지나는 동안 배 밑바닥 곳곳에서 미사일이 1초에 28발, 빔포가 12줄기 (한 줄로 늘어선 다섯 문이 차례로 + 아무 데나)
    //  - 정거장 위에서 나온 것만 진짜 (미사일 = 쏘아 떨어뜨릴 수 있음 · 빔 = 바로 닿음), 나머지는 정거장 옆 허공으로 지나가는 빛줄기 (피해 없음 · 통신 없음)
    //  - 멀티: 미사일은 방장이 만들어 보내고, 빔과 빛줄기는 저마다 그림 (정거장 피해는 방장만 셈 — StationSection.Damage)
    public partial class EnemyBattlecruiser
    {
        public const float RainGap = 0.035f, LanceGap = 0.17f, RowGap = 0.8f, RowStep = 0.05f;
        public const float RainDamage = 8f, LanceDamage = 8f, LancePlayer = 8f;
        private static readonly Color LanceCol = new Color(1f, 0.46f, 0.26f);
        private float nextRain, nextLance, nextRow, nextRowShot, rowZ, nextLanceSfx;
        private int rowLeft, rowDir = 1;

        private void Barrage(Vector3 c)
        {
            float now = Time.time, foot = Mathf.Min(station.Extent, 42f);
            // 미사일 비
            if (nextRain < now - 0.2f) nextRain = now;
            for (; nextRain <= now; nextRain += RainGap)
            {
                Vector3 at = Belly(c, foot, 0.27f, out bool over);
                if (!over) Streak(at);
                else if (!Puppet) EnemyShot.Bomb(station, at, Vector3.down * Random.Range(15f, 23f) + heading * flySpd * 0.15f + Random.insideUnitSphere * 2f, RainDamage * DmgMul);
            }
            // 빔포: 아무 데나
            if (now >= nextLance) { nextLance = now + LanceGap * Random.Range(0.5f, 1.5f); Vector3 at = Belly(c, foot, 0.45f, out bool over); Lance(at, over); }
            // 빔포: 좌우로 늘어선 다섯 문이 차례로
            if (rowLeft <= 0 && now >= nextRow)
            {
                nextRow = now + RowGap * Random.Range(0.8f, 1.2f);
                rowLeft = 5;
                rowDir = -rowDir;
                rowZ = Random.value < 0.65f ? Mathf.Clamp(transform.InverseTransformPoint(c).z + Random.Range(-foot, foot) * 0.7f / Scale, -44f, 48f) : Random.Range(-44f, 48f);
                nextRowShot = now;
            }
            while (rowLeft > 0 && now >= nextRowShot)
            {
                rowLeft--;
                nextRowShot += RowStep;
                Vector3 l = OnBelly(new Vector3(rowDir * (rowLeft - 2) * 9.5f + Random.Range(-1f, 1f), 0f, rowZ + Random.Range(-1.5f, 1.5f)));
                Vector3 at = transform.TransformPoint(l);
                Lance(at, Over(at, c, foot));
            }
        }

        // 배 밑바닥의 한 점 (aim의 비율만큼은 정거장 위에서)
        private Vector3 Belly(Vector3 c, float foot, float aim, out bool over)
        {
            Vector3 l;
            if (Random.value < aim)
            {
                Vector2 r = Random.insideUnitCircle * foot;
                l = transform.InverseTransformPoint(c + new Vector3(r.x, 0f, r.y));
            }
            else l = new Vector3(Random.Range(-21f, 21f), 0f, Random.Range(-46f, 50f));
            Vector3 at = transform.TransformPoint(OnBelly(l));
            over = Over(at, c, foot);
            return at;
        }
        private static bool Over(Vector3 at, Vector3 c, float foot) => new Vector2(at.x - c.x, at.z - c.z).sqrMagnitude < foot * foot * 1.1f;
        private Vector3 OnBelly(Vector3 l)
        {
            l.x = Mathf.Clamp(l.x, -21f, 21f);
            l.z = Mathf.Clamp(l.z, -46f, 50f);
            if (l.z > SeamZ && partHp[l.x > 0f ? HullR : HullL] <= 0f) l.x = Mathf.Clamp(l.x, -8f, 8f);   // 떨어져 나간 앞 토막 자리에서는 안 나옴
            l.y = -13f;
            return l;
        }

        // 빗나가는 미사일: 길게 끌리는 불빛이 아래로 (보이기만)
        private void Streak(Vector3 at)
        {
            Vector3 v = Vector3.down * Random.Range(40f, 62f) + heading * 5f + Random.insideUnitSphere * 4f;
            float w = Mathf.Max(0.8f, 1.6f * FxKit.Px(at));
            FxPiece.Spawn(FxKit.Spike, FxKit.AddFlat, at, Quaternion.LookRotation(v), new Vector3(w, w, 7f), new Vector3(w * 0.8f, w * 0.8f, 11f), new Color(1f, 0.86f, 0.5f), new Color(1f, 0.28f, 0.06f, 0f), Random.Range(1.6f, 2.4f))
                ?.Mid(new Color(1f, 0.55f, 0.18f), 0.55f).Move(v).Stretch();
            if (Random.value < 0.25f && !FxPiece.Crowded) DotFx.Smoke(at, Vector3.down * 8f, 6f, new Color(0.62f, 0.61f, 0.6f), 0.8f, 0.9f);
        }

        // 빔포 한 줄기: 밑바닥에서 곧장 아래로 · 정거장에 닿으면 그 자리가 터짐
        private void Lance(Vector3 at, bool over)
        {
            Vector3 dir = (Vector3.down + Random.insideUnitSphere * 0.06f).normalized, end = at + dir * 280f;
            float dmg = LanceDamage * DmgMul;
            if (over)
            {
                if (PhaseBarrier.Any && PhaseBarrier.Cross(at, at + dir * 140f, out Vector3 bp, dmg)) end = bp;
                else if (Physics.Raycast(at, dir, out RaycastHit h, 280f, GB.StationMask, QueryTriggerInteraction.Ignore))
                {
                    end = h.point;
                    StationSection s = h.collider.GetComponentInParent<StationSection>();
                    if (s != null && s.State != SectionState.Lost) s.Damage(dmg, h.point, dir, 1.2f);
                    DotFx.Boom(h.point, 3.4f);
                }
                IPlayerTarget pl = PlayerTargets.Near(at);
                if (pl != null && SegDist(at, end, pl.Pos) < 1.3f) pl.TakeHit(LancePlayer * DmgMul, end);
                HangarModule hc = HangarModule.Hittable;
                if (hc != null && SegDist(at, end, hc.ShipPos) < hc.HitRadius + 0.8f && !hc.ShieldBlocks(at)) hc.TakeHit(dmg, at);
            }
            DotFx.Beam(at, end, 1.5f, LanceCol, 0.2f);
            DotFx.Muzzle(at, dir, 5f, LanceCol);
            if (Time.time >= nextLanceSfx) { nextLanceSfx = Time.time + 0.11f; Sfx.At("en.lance", at, 1f, Random.Range(0.92f, 1.08f)); }
        }
    }
}
