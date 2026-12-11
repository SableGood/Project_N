using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // 요격 모듈 = Project_D 포탑 (TurretArt 모델·강화 부품) + 갈래별 사격 (TechNode 기믹을 데브리에 맞게)
    //  - 조준: 머리 좌우·위아래. 포탄(유탄·박격포)은 데브리가 갈 자리를 앞서 노림, 박격포는 좌우만 돌고 포탄이 위로 휘어 날아감
    //  - 쌍열(중화기)은 양쪽 총구를 번갈아. 개틀링은 다른 표적도 같이. 미니건은 쏠수록 빨라짐
    //  - 판정은 쏘는 순간 (탄 그림은 따라감). 포탄은 닿을 때 터짐
    public partial class TurretModule
    {
        private const float PdScale = 0.9f;        // Project_D 포탑 크기 (받침 2m → 1.8m)
        private const float GrenadeSpeed = 45f, MortarSpeed = 38f;
        private TurretRig rig;
        private readonly List<Debris> pdTargets = new List<Debris>();
        private static readonly List<Debris> line = new List<Debris>();
        private int shotCount, muzzleIdx;
        private float spin01, nextStrike;

        private void BuildPd(TechNode n)
        {
            rig = TurretArt.Build(string.IsNullOrEmpty(n.Model) ? "TR010" : n.Model, n.Code, n.PdStage, device, Vector3.zero, Quaternion.identity, PdScale);
            spin01 = 0f;
            shotCount = 0;
            nextStrike = Time.time + Mathf.Max(1f, n.V2);
            pdTargets.Clear();
        }

        private void UpdatePd(TechNode n, Station st)
        {
            float dt = Time.deltaTime;
            int want = n.Gimmick == Gimmick.Multi ? 1 + Mathf.RoundToInt(n.V1) : 1;
            if (Time.time >= nextScan || pdTargets.Count == 0 || !ValidPd(pdTargets[0], n, st))
            {
                nextScan = Time.time + 0.2f;
                FindPd(n, st, want);
            }
            Debris aim = pdTargets.Count > 0 ? pdTargets[0] : null;

            if (n.Gimmick == Gimmick.SpinUp)
                spin01 = aim != null ? Mathf.Min(1f, spin01 + dt / Mathf.Max(0.1f, n.V2)) : Mathf.Max(0f, spin01 - dt * 2f / Mathf.Max(0.1f, n.V2));
            for (int i = 0; i < rig.Spinners.Count; i++)
                if (rig.Spinners[i] != null) rig.Spinners[i].Rotate(rig.SpinAxes[i], rig.SpinSpeeds[i] * (aim != null ? 1f + spin01 : 0.1f) * dt, Space.Self);

            Quaternion yawWant = device.rotation, pitchWant = Quaternion.identity;
            Vector3 aimPos = aim != null ? Lead(aim, n, rig.Pitch.position) : Vector3.zero;
            if (aim != null)
            {
                Vector3 to = aimPos - rig.Pitch.position;
                Vector3 flat = Vector3.ProjectOnPlane(to, mountUp);
                yawWant = flat.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(flat, mountUp) : rig.Yaw.rotation;
                float pitch = Mathf.Clamp(Mathf.Atan2(Vector3.Dot(to, mountUp), flat.magnitude) * Mathf.Rad2Deg, -10f, 80f);
                // v027 박격포도 일직선 탄도라 다른 포처럼 위아래로 겨눔
                pitchWant = Quaternion.Euler(-pitch, 0f, 0f);
            }
            float turn = (aim != null ? 400f : 80f) * dt;
            rig.Yaw.rotation = Quaternion.RotateTowards(rig.Yaw.rotation, yawWant, turn);
            rig.Pitch.localRotation = Quaternion.RotateTowards(rig.Pitch.localRotation, pitchWant, turn);

            if (n.Gimmick == Gimmick.AirStrike && Time.time >= nextStrike)
                nextStrike = Time.time + (AirStrike(n, st) ? n.V2 : 1f);

            if (aim == null || Time.time < nextFire) return;
            Vector3 want3 = aimPos - rig.Pitch.position;
            float err = Vector3.Angle(rig.Pitch.forward, want3);
            if (err > 6f) return;
            float rate = n.Rate * st.RateMul(sec) * (n.Gimmick == Gimmick.SpinUp ? 1f + n.V1 * spin01 : 1f);
            nextFire = Time.time + 1f / Mathf.Max(0.05f, rate);
            FirePd(aim, aimPos, n, st);
            for (int i = 1; i < pdTargets.Count; i++)
                if (pdTargets[i] != null) FirePd(pdTargets[i], Lead(pdTargets[i], n, rig.Pitch.position), n, st);   // 개틀링: 다른 표적도 같이
        }

        // 포탄은 날아가는 동안 데브리가 갈 자리를 노림
        private Vector3 Lead(Debris d, TechNode n, Vector3 from)
        {
            Vector3 p = d.transform.position;
            if (!n.Shell) return p;
            float spd = n.Fire == FireStyle.Mortar ? MortarSpeed : GrenadeSpeed;
            for (int i = 0; i < 2; i++) p = d.transform.position + d.Velocity * (Vector3.Distance(from, p) / spd);
            return p;
        }

        private void FirePd(Debris d, Vector3 aimPos, TechNode n, Station st)
        {
            if (d == null || rig.Muzzles.Count == 0) return;
            Transform mz = rig.Muzzles[muzzleIdx++ % rig.Muzzles.Count];
            Vector3 from = mz.position, dir = (aimPos - from).normalized;
            shotCount++;
            WeaponFx.Flash(n.Fire, mz, dir);
            WeaponFx.Casing(n.Fire, from, dir, mountUp, n.Rate);

            if (n.Shell)
            {
                bool lob = n.Fire == FireStyle.Mortar;
                float spd = lob ? MortarSpeed : GrenadeSpeed;
                Shell.Launch(from, aimPos, mountUp, lob, spd, n, n.Damage, st);
                if (n.Gimmick == Gimmick.Barrage || n.Gimmick == Gimmick.AirStrike)   // 포격 지원: 주변에 2발 더 (60%)
                    for (int i = 0; i < 2; i++)
                    {
                        Vector3 off = Vector3.ProjectOnPlane(Random.onUnitSphere, dir).normalized * (n.SplashR * Random.Range(1f, 1.6f));
                        Shell.Launch(from, aimPos + off, mountUp, lob, spd * Random.Range(0.9f, 1.1f), n, n.Damage * 0.6f, st);
                    }
                return;
            }

            switch (n.Gimmick)
            {
                case Gimmick.Pellets:
                    for (int i = 0; i < Mathf.RoundToInt(n.V1); i++)
                    {
                        Vector3 pd = Quaternion.AngleAxis(Random.Range(-n.V2, n.V2) * 0.5f, mountUp) * Quaternion.AngleAxis(Random.Range(-n.V2, n.V2) * 0.25f, Vector3.Cross(mountUp, dir)) * dir;
                        Debris h = FirstOnRay(from, pd, n.Range);
                        Vector3 end = h != null ? h.transform.position : from + pd * n.Range;
                        WeaponFx.Bullet(n.Fire, from, end);
                        if (h != null && !Apply(h, n.Damage, n, st, pd)) h.Knock(pd * n.V3);
                    }
                    return;
                case Gimmick.Pierce:
                case Gimmick.PierceCharge:
                case Gimmick.PierceN:
                case Gimmick.Trinity:
                    Pierce(from, dir, d, n, st);
                    return;
                case Gimmick.Flamer:
                    WeaponFx.FlameStream(from, dir, n.Range);
                    tmp.Clear();
                    tmp.AddRange(Debris.All);
                    foreach (Debris o in tmp)
                    {
                        if (o == null || o.Kind == TargetKind.Projectile) continue;
                        Vector3 to = o.transform.position - from;
                        if (to.sqrMagnitude > n.Range * n.Range || Vector3.Angle(dir, to) > n.V1 * 0.5f) continue;
                        if (!Apply(o, n.Damage, n, st, dir)) o.Burn(n.V2, n.V3);
                    }
                    return;
            }
            WeaponFx.Bullet(n.Fire, from, d.transform.position, shotCount % 3 == 0);
            Apply(d, n.Damage, n, st, dir);
        }

        // 관통: 레일건(-20%씩) · 충전식(3발마다 2.5배 굵은 빔) · 관통 저격(3개 더) · 일석삼조(5개, +20%씩)
        private void Pierce(Vector3 from, Vector3 dir, Debris first, TechNode n, Station st)
        {
            float range = n.Range;
            line.Clear();
            foreach (Debris o in Debris.All)
            {
                if (o == null || o.Kind == TargetKind.Projectile) continue;
                Vector3 rel = o.transform.position - from;
                float along = Vector3.Dot(rel, dir);
                float rad = o.Size * 0.6f + 0.5f;
                if (o == first || (along > 0f && along < range && (rel - dir * along).sqrMagnitude < rad * rad)) line.Add(o);
            }
            line.Sort((a, b) => Vector3.Dot(a.transform.position - from, dir).CompareTo(Vector3.Dot(b.transform.position - from, dir)));
            bool charged = n.Gimmick == Gimmick.PierceCharge && n.V2 > 0f && shotCount % Mathf.Max(1, Mathf.RoundToInt(n.V2)) == 0;
            float dmg = n.Damage * (charged ? n.V3 : 1f);
            int limit = n.Gimmick == Gimmick.PierceN ? 1 + Mathf.RoundToInt(n.V1) : n.Gimmick == Gimmick.Trinity ? Mathf.RoundToInt(n.V1) : 999;
            for (int i = 0; i < line.Count && i < limit; i++)
            {
                Apply(line[i], dmg, n, st, dir);
                if (n.Gimmick == Gimmick.Pierce || n.Gimmick == Gimmick.PierceCharge) dmg *= 1f - n.V1;
                else if (n.Gimmick == Gimmick.Trinity) dmg *= 1f + n.V2;
            }
            Vector3 end = from + dir * range;
            if (n.Fire == FireStyle.Rail) WeaponFx.Beam(from, end, charged ? 0.45f : 0.16f, new Color(0.55f, 0.95f, 1f), charged ? 0.4f : 0.18f);
            else WeaponFx.Bullet(n.Fire, from, end);
        }

        // 데브리 하나 맞힘 (덩어리 배율·처형·제압·화상·표식). 부서지면 true
        private bool Apply(Debris d, float dmg, TechNode n, Station st, Vector3 dir)
        {
            if (d == null) return false;
            bool exec = (n.Gimmick == Gimmick.Execute || n.Gimmick == Gimmick.HeadHunter) && d.Hp01 <= n.V1 && !d.Elite;   // 엘리트(포격함)는 처형 안 됨
            Vector3 p = d.transform.position;
            Vector3 shooter = rig != null ? rig.Pitch.position : p - dir * 10f;
            bool killed = d.HitFrom(exec ? 1e6f : dmg * (d.IsChunk ? n.ChunkMul : 1f), shooter, n);
            WeaponFx.HitSpark(p - dir * d.Size * 0.35f, dir, d.Size);   // v027 표면쯤에서, 함선 크기만큼
            if (killed)
            {
                st.AddModuleKill();
                pdTargets.Remove(d);
                if (exec)
                {
                    PixelFx.Play(PixelFx.Starburst, p, Vector3.zero, 0.03f * WeaponFx.Scale, null, 1.2f, 1f, new Color(1f, 0.4f, 0.35f));
                    if (n.Gimmick == Gimmick.HeadHunter) nextFire = Time.time;   // 처형하면 바로 장전
                }
                return true;
            }
            if (n.SuppressSlow > 0f) d.SlowFor(n.SuppressSlow, n.SuppressTime);
            if (n.Gimmick == Gimmick.Burn) d.Burn(n.V1, n.V2);
            if (n.Gimmick == Gimmick.Mark) d.Mark(n.V1, n.V2);
            return false;
        }

        // 폭발 피해: 가운데(1.5m 또는 반경 30% 안)는 core, 나머지 edge
        public static void AreaDamage(Vector3 at, float r, float core, float edge, TechNode n, Station st)
        {
            tmp.Clear();
            tmp.AddRange(Debris.All);
            float inner = Mathf.Max(1.5f, r * 0.3f);
            foreach (Debris o in tmp)
            {
                if (o == null || o.Kind == TargetKind.Projectile) continue;
                float dist = Vector3.Distance(o.transform.position, at);
                if (dist > r + o.Size * 0.5f) continue;
                float dmg = (dist <= inner ? core : edge) * (o.IsChunk && n != null ? n.ChunkMul : 1f);
                if (o.HitFrom(dmg, at, n)) { if (st != null) st.AddModuleKill(); }
            }
        }

        // 공중 지원: C-2 마커 플레어(표식) 찍힌 대상 → (v057) 위협이 가장 많이 몰린 곳 → 가장 큰(덩어리 먼저) 다가오는 것에 포탄 V1발
        //  v057 예전엔 1인칭 조준점(플레이어 커서)에 몇 초마다 떨어져 거슬림 → 커서 대신 밀집 지역 포격
        private bool AirStrike(TechNode n, Station st)
        {
            Vector3 c = st.transform.position, target;
            Debris marked = null;
            float ms = float.MaxValue;
            foreach (Debris d in Debris.All)
            {
                if (d == null || !d.Marked || !d.Threat || d.Kind == TargetKind.Projectile) continue;
                float s = (d.transform.position - c).magnitude;
                if (s < ms) { ms = s; marked = d; }
            }
            if (marked != null) target = marked.transform.position + marked.Velocity * 1f;
            else if (Densest(c, n.Range, n.SplashR * 1.6f, out Vector3 dense)) target = dense;
            else
            {
                Debris best = null;
                float score = float.MaxValue;
                foreach (Debris d in Debris.All)
                {
                    if (d == null || !d.Threat || d.Kind == TargetKind.Projectile) continue;
                    float s = (d.transform.position - c).magnitude - (d.IsChunk ? 1000f : 0f) - d.Size * 5f;
                    if (s < score) { score = s; best = d; }
                }
                if (best == null) return false;
                target = best.transform.position + best.Velocity * 1f;
            }
            PixelFx.Play(PixelFx.Reticle, target, Vector3.zero, n.SplashR / 20f, null, 1f, 1f, new Color(1f, 0.55f, 0.3f), default, 1.1f);
            for (int i = 0; i < Mathf.RoundToInt(n.V1); i++)
            {
                Vector3 from = target + mountUp * Random.Range(45f, 60f) + Random.insideUnitSphere * 12f;
                Shell.Launch(from, target + Random.insideUnitSphere * n.SplashR, mountUp, false, Random.Range(45f, 60f), n, n.Damage, st);
            }
            return true;
        }

        // v057 사거리 안 위협 중 반경 r 안에 다른 위협이 가장 많은 것 (2개 이상일 때만) → 그 무리 가운데
        private static bool Densest(Vector3 c, float range, float r, out Vector3 at)
        {
            at = Vector3.zero;
            int best = 1;
            float r2 = r * r, rg2 = range * range;
            foreach (Debris a in Debris.All)
            {
                if (a == null || !a.Threat || a.Kind == TargetKind.Projectile || (a.transform.position - c).sqrMagnitude > rg2) continue;
                int cnt = 0;
                Vector3 sum = Vector3.zero;
                foreach (Debris b in Debris.All)
                {
                    if (b == null || !b.Threat || b.Kind == TargetKind.Projectile) continue;
                    if ((b.transform.position - a.transform.position).sqrMagnitude > r2) continue;
                    cnt++;
                    sum += b.transform.position + b.Velocity;
                }
                if (cnt > best) { best = cnt; at = sum / cnt; }
            }
            return best > 1;
        }

        private Debris FirstOnRay(Vector3 from, Vector3 dir, float range)
        {
            Debris best = null;
            float bestAlong = range;
            foreach (Debris o in Debris.All)
            {
                if (o == null || o.Kind == TargetKind.Projectile) continue;
                Vector3 rel = o.transform.position - from;
                float along = Vector3.Dot(rel, dir);
                float rad = o.Size * 0.6f + 0.6f;
                if (along <= 0f || along >= bestAlong || (rel - dir * along).sqrMagnitude > rad * rad) continue;
                bestAlong = along;
                best = o;
            }
            return best;
        }

        private bool ValidPd(Debris d, TechNode n, Station st) => InRangePd(d, n) && ClearPd(d);

        // 싼 검사 (종류·위협·사거리)
        private bool InRangePd(Debris d, TechNode n)
        {
            if (d == null) return false;
            if (d.Kind == TargetKind.Projectile || !d.Threat) return false;   // 요격 = 데브리·적 본체 (투사체는 방어 몫)
            float dist2 = (d.transform.position - rig.Pitch.position).sqrMagnitude;
            return dist2 <= n.Range * n.Range && dist2 >= n.MinRange * n.MinRange;
        }

        // 비싼 검사 (정거장에 가렸나: 선 하나 쏨)
        private bool ClearPd(Debris d) => !Physics.Linecast(rig.Pitch.position, d.transform.position, GB.StationMask, QueryTriggerInteraction.Ignore);

        // v040: 사거리 안 후보를 먼저 점수순으로 줄 세우고, 가림 검사(Linecast)는 앞에서부터 필요한 수가 찰 때까지만
        //  (예전엔 사거리 안 모든 데브리에 선을 쏨 → 데브리가 많을수록 포탑마다 0.2초에 수십 번)
        private void FindPd(TechNode n, Station st, int want)
        {
            pdTargets.Clear();
            Vector3 c = st.transform.position;
            line.Clear();
            foreach (Debris d in Debris.All) if (InRangePd(d, n)) line.Add(d);
            if (line.Count > 1) line.Sort((a, b) => Score(a, n, c).CompareTo(Score(b, n, c)));
            for (int i = 0; i < line.Count && pdTargets.Count < want; i++)
                if (ClearPd(line[i])) pdTargets.Add(line[i]);
        }

        private static float Score(Debris d, TechNode n, Vector3 c) => (d.transform.position - c).magnitude - (n.ChunksFirst && d.IsChunk ? 1000f : 0f) - (TacticalLink.Is(d) ? 5000f : 0f);   // v065 OR-15N 전술 표지 먼저
    }
}
