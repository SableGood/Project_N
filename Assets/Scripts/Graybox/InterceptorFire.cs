using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // 요격 모듈 = 포탑 27종 (TurretArt 모델 · v151) + 줄기별 사격 (TechNode 기믹)
    //  - 조준: 머리 좌우·위아래. 포탄(유탄·박격포)은 데브리가 갈 자리를 앞서 노림, 박격포는 좌우만 돌고 포탄이 위로 휘어 날아감
    //  - 쌍열(중화기)은 양쪽 총구를 번갈아. 개틀링은 다른 표적도 같이. 미니건은 쏠수록 빨라짐
    //  - 판정은 쏘는 순간 (탄 그림은 따라감). 포탄은 닿을 때 터짐
    //  - v154 이펙트·소리 = InterceptorFx (대형 포탑 것을 작게) · 쏠 때 포(rig.Gun)가 뒤로 밀렸다 돌아옴
    //  - v155 유도탄은 표적을 따라 휘어 감 · 다연장 = 저마다 다른 표적 · 모함 화력 유도 = EXODUS가 함포로 쏨
    public partial class TurretModule
    {
        private const float GrenadeSpeed = 45f, MortarSpeed = 45f;   // v155 유도탄 38 → 45
        private TurretRig rig;
        private readonly List<Debris> pdTargets = new List<Debris>();
        private static readonly List<Debris> line = new List<Debris>();
        private int shotCount, muzzleIdx;
        private float spin01, nextStrike, kick, kickTime = 0.1f, kickAmt;
        private int strikeLeft;
        private float strikeAt;
        private readonly List<Debris> strike = new List<Debris>();

        private void BuildPd(TechNode n)
        {
            rig = TurretArt.Build(n.Code, device);
            spin01 = 0f;
            shotCount = 0;
            nextStrike = Time.time + Mathf.Max(1f, n.V2);
            pdTargets.Clear();
            strikeLeft = 0;
            kick = 0f;
        }

        private void UpdatePd(TechNode n, Station st)
        {
            float dt = Time.deltaTime;
            bool salvo = n.Gimmick == Gimmick.Barrage || n.Gimmick == Gimmick.AirStrike;
            int want = n.Gimmick == Gimmick.Multi ? 1 + Mathf.RoundToInt(n.V1) : salvo ? 3 : 1;
            if (Time.time >= nextScan || pdTargets.Count == 0 || !ValidPd(pdTargets[0], n, st))
            {
                nextScan = Time.time + 0.2f;
                FindPd(n, st, want);
            }
            Debris aim = pdTargets.Count > 0 ? pdTargets[0] : null;

            if (n.Gimmick == Gimmick.SpinUp)
                spin01 = aim != null ? Mathf.Min(1f, spin01 + dt / Mathf.Max(0.1f, n.V2)) : Mathf.Max(0f, spin01 - dt * 2f / Mathf.Max(0.1f, n.V2));
            for (int i = 0; i < rig.Spinners.Count; i++)
                if (rig.Spinners[i] != null) rig.Spinners[i].Rotate(Vector3.forward, rig.SpinSpeeds[i] * (aim != null ? 1f + spin01 : 0.1f) * dt, Space.Self);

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

            // 반동: 포가 뒤로 밀렸다 돌아옴
            if (kick > 0f) kick = Mathf.Max(0f, kick - dt / kickTime);
            if (rig.Gun != rig.Root) rig.Gun.localPosition = Vector3.back * (kickAmt * kick * kick);

            if (n.Gimmick == Gimmick.AirStrike)
            {
                if (Time.time >= nextStrike) nextStrike = Time.time + (CallStrike(n, st) ? n.V2 : 1f);
                StrikeStep(n, st);
            }

            if (aim == null || Time.time < nextFire) return;
            Vector3 want3 = aimPos - rig.Pitch.position;
            float err = Vector3.Angle(rig.Pitch.forward, want3);
            if (err > 6f) return;
            float rate = n.Rate * st.RateMul(sec) * OrionDuty.FireMul(sec) * SuitParts.TurretMul * (n.Gimmick == Gimmick.SpinUp ? 1f + n.V1 * spin01 : 1f);
            nextFire = Time.time + 1f / Mathf.Max(0.05f, rate);
            FirePd(aim, aimPos, n, st);
            if (n.Gimmick != Gimmick.Multi) return;
            for (int i = 1; i < pdTargets.Count; i++)
                if (pdTargets[i] != null) FirePd(pdTargets[i], Lead(pdTargets[i], n, rig.Pitch.position), n, st);   // 개틀링: 다른 표적도 같이
        }

        // 포탄은 날아가는 동안 데브리가 갈 자리를 노림
        private Vector3 Lead(Debris d, TechNode n, Vector3 from)
        {
            Vector3 p = d.AimFrom(from);
            if (!n.Shell) return p;
            float spd = n.Fire == FireStyle.Mortar ? MortarSpeed : GrenadeSpeed;
            Vector3 a = p;
            for (int i = 0; i < 2; i++) p = a + d.Velocity * (Vector3.Distance(from, p) / spd);
            if (d.Size >= 12f) p = d.SkinAt(p, (p - from).normalized);
            return p;
        }

        private void FirePd(Debris d, Vector3 aimPos, TechNode n, Station st)
        {
            if (d == null || rig.Muzzles.Count == 0) return;
            Transform mz = rig.Muzzles[muzzleIdx++ % rig.Muzzles.Count];
            Vector3 from = mz.position, dir = (aimPos - from).normalized;
            shotCount++;
            Kick(n.Fire);

            if (n.Shell)
            {
                bool lob = n.Fire == FireStyle.Mortar;
                float spd = lob ? MortarSpeed : GrenadeSpeed;
                InterceptorFx.ShellFire(n.Fire, mz, mz.forward, n.Gimmick == Gimmick.Sticky);
                Shell.Launch(from, aimPos, mz.forward, lob, spd, n, n.Damage, st, lob ? d : null);
                if (n.Gimmick == Gimmick.Barrage || n.Gimmick == Gimmick.AirStrike)   // 다연장: 2발 더 (60%) · v155 저마다 다른 표적 (모자라면 같은 표적 옆)
                    for (int i = 0; i < 2; i++)
                    {
                        Transform m2 = rig.Muzzles[muzzleIdx++ % rig.Muzzles.Count];
                        Debris o = pdTargets.Count > i + 1 ? pdTargets[i + 1] : null;
                        Vector3 at = o != null ? o.AimFrom(m2.position) : aimPos + Vector3.ProjectOnPlane(Random.onUnitSphere, dir).normalized * (n.SplashR * Random.Range(0.6f, 1.1f));
                        InterceptorFx.ShellFire(n.Fire, m2, m2.forward, false);
                        Shell.Launch(m2.position, at, m2.forward, lob, spd * Random.Range(0.9f, 1.05f), n, n.Damage * 0.6f, st, o);
                    }
                return;
            }

            switch (n.Gimmick)
            {
                case Gimmick.Pellets:
                    InterceptorFx.Muzzle(n.Fire, mz, dir);
                    InterceptorFx.Casing(n.Fire, mz, mountUp);
                    for (int i = 0; i < Mathf.RoundToInt(n.V1); i++)
                    {
                        Vector3 pd = Quaternion.AngleAxis(Random.Range(-n.V2, n.V2) * 0.5f, mountUp) * Quaternion.AngleAxis(Random.Range(-n.V2, n.V2) * 0.25f, Vector3.Cross(mountUp, dir)) * dir;
                        Vector3 a = from;
                        Debris prev = null;
                        for (int k = 0; k <= Mathf.RoundToInt(n.V4); k++)   // v158 관통 파편포: 뚫고 나가 뒤의 것까지
                        {
                            float left = n.Range - (a - from).magnitude;
                            Debris h = left > 1f ? FirstOnRay(a, pd, left, prev) : null;
                            if (k > 0 && h == null) break;
                            Vector3 e = h != null ? InterceptorFx.Skin(h, h.Size >= 30f ? a + pd * (hitAt + 20f) : h.transform.position, pd) : a + pd * left;
                            InterceptorFx.Tracer(n.Fire, a, e, h, false);
                            if (h == null) break;
                            prev = h;
                            if (!Apply(h, n.Damage, n, st, pd)) h.Knock(pd * n.V3);
                            a = e;
                        }
                    }
                    return;
                case Gimmick.Pierce:
                case Gimmick.PierceCharge:
                case Gimmick.PierceN:
                case Gimmick.Trinity:
                    Pierce(mz, dir, d, n, st);
                    return;
                case Gimmick.Flamer:
                    InterceptorFx.Plasma(mz, dir, n.Range);
                    tmp.Clear();
                    tmp.AddRange(Debris.All);
                    foreach (Debris o in tmp)
                    {
                        if (o == null || o.Kind == TargetKind.Projectile) continue;
                        Vector3 to = o.AimFrom(from) - from;
                        if (o.Gap(from) > n.Range || Vector3.Angle(dir, to) > n.V1 * 0.5f) continue;
                        InterceptorFx.PlasmaHit(o, to.normalized);
                        if (!Apply(o, n.Damage, n, st, dir)) o.Burn(n.V2, n.V3);
                    }
                    return;
            }
            Vector3 skin = InterceptorFx.Skin(d, d.Size >= 30f ? aimPos : d.transform.position, dir);
            if (n.Fire == FireStyle.Precision || n.Fire == FireStyle.Sniper)   // 입자포 · 가속포: 빛줄기
            {
                float size = d.Size;
                bool kill = Apply(d, n.Damage, n, st, dir);
                InterceptorFx.Hit(skin, size, kill, d, n.Damage);
                InterceptorFx.Beam(n, mz, dir, skin, false);
                return;
            }
            InterceptorFx.Muzzle(n.Fire, mz, dir);
            InterceptorFx.Casing(n.Fire, mz, mountUp);
            InterceptorFx.Tracer(n.Fire, from, skin, d, shotCount % 2 == 0, n.Gimmick == Gimmick.Burn);
            Apply(d, n.Damage, n, st, dir);
        }

        // 쏠 때마다 포가 뒤로 (크기 m · 돌아오는 초)
        private void Kick(FireStyle f)
        {
            kick = 1f;
            switch (f)
            {
                case FireStyle.Smg:
                case FireStyle.Minigun: kickAmt = 0.05f; kickTime = 0.09f; break;
                case FireStyle.MG:
                case FireStyle.Gatling: kickAmt = 0.09f; kickTime = 0.11f; break;
                case FireStyle.Shotgun: kickAmt = 0.16f; kickTime = 0.2f; break;
                case FireStyle.Sniper: kickAmt = 0.34f; kickTime = 0.55f; break;
                case FireStyle.Grenade: kickAmt = 0.22f; kickTime = 0.35f; break;
                case FireStyle.Precision:
                case FireStyle.Rail: kickAmt = 0.12f; kickTime = 0.28f; break;
                case FireStyle.Flamer:
                case FireStyle.Mortar: kickAmt = 0.03f; kickTime = 0.12f; break;
                default: kickAmt = 0.1f; kickTime = 0.16f; break;
            }
        }

        // 관통: 관통 입자포(-20%씩) · 축전(3발마다 2.5배 굵은 빔) · 관통 가속포(3개 더) · 공명 관통포(5개, +20%씩)
        private void Pierce(Transform mz, Vector3 dir, Debris first, TechNode n, Station st)
        {
            Vector3 from = mz.position;
            float range = n.Range;
            bool charged = n.Gimmick == Gimmick.PierceCharge && n.V2 > 0f && shotCount % Mathf.Max(1, Mathf.RoundToInt(n.V2)) == 0;
            float wide = charged ? Mathf.Max(0.5f, n.V4) : 0.5f;   // v158 과충전 입자포의 굵은 빔은 둘레까지 쓸고 감
            line.Clear();
            foreach (Debris o in Debris.All)
            {
                if (o == null || o.Kind == TargetKind.Projectile) continue;
                if (o == first || o.LineHit(from, dir, range, wide, out _)) line.Add(o);
            }
            float Along(Debris o) => o.LineHit(from, dir, 9999f, wide, out float al) ? al : 0f;
            line.Sort((a, b) => Along(a).CompareTo(Along(b)));
            float dmg = n.Damage * (charged ? n.V3 : 1f);
            int limit = n.Gimmick == Gimmick.PierceN ? 1 + Mathf.RoundToInt(n.V1) : n.Gimmick == Gimmick.Trinity ? Mathf.RoundToInt(n.V1) : 999;
            for (int i = 0; i < line.Count && i < limit; i++)
            {
                Debris o = line[i];
                Vector3 skin = InterceptorFx.Skin(o, o.Size >= 30f ? from + dir * (Along(o) + 20f) : o.transform.position, dir);
                float size = o.Size;
                InterceptorFx.Hit(skin, size, Apply(o, dmg, n, st, dir), o, dmg);
                if (n.Gimmick == Gimmick.Pierce || n.Gimmick == Gimmick.PierceCharge) dmg *= 1f - n.V1;
                else if (n.Gimmick == Gimmick.Trinity) dmg *= 1f + n.V2;
            }
            InterceptorFx.Beam(n, mz, dir, from + dir * range, charged);
        }

        // 데브리 하나 맞힘 (덩어리 배율·처형·제압·화상·표식). 부서지면 true
        private bool Apply(Debris d, float dmg, TechNode n, Station st, Vector3 dir)
        {
            if (d == null) return false;
            bool exec = (n.Gimmick == Gimmick.Execute || n.Gimmick == Gimmick.HeadHunter) && d.Hp01 <= n.V1 && !d.Elite;   // 엘리트(포격함)는 처형 안 됨
            Vector3 p = d.transform.position;
            Vector3 shooter = rig != null ? rig.Pitch.position : p - dir * 10f;
            float sz = d.Size;
            bool killed = d.HitFrom(exec ? 1e6f : dmg * (d.IsChunk ? n.ChunkMul : 1f), shooter, n);
            if (killed)
            {
                st.AddModuleKill();
                pdTargets.Remove(d);
                if (exec)
                {
                    InterceptorFx.Break(p, sz);   // v154
                    if (n.Gimmick == Gimmick.HeadHunter) nextFire = Time.time;   // 처형하면 바로 장전
                }
                return true;
            }
            if (n.SuppressSlow > 0f) d.SlowFor(n.SuppressSlow, n.SuppressTime);
            if (n.Gimmick == Gimmick.Burn) d.Burn(n.V1, n.V2);
            if (n.Gimmick == Gimmick.Mark) MarkGroup(d, n);
            return false;
        }

        // v158 표식: 맞은 것 + (광역·통합) 둘레 18m 안에서 가까운 것부터 V3개까지 · V4 = 다른 요격 모듈도 먼저 쏨
        private static readonly List<Debris> mark = new List<Debris>();
        private static void MarkGroup(Debris d, TechNode n)
        {
            int left = Mathf.RoundToInt(n.V3) - 1;
            MarkOne(d, d, n);
            if (left <= 0) return;
            Vector3 c = d.transform.position;
            mark.Clear();
            foreach (Debris o in Debris.All)
                if (o != null && o != d && o.Alive && o.Threat && o.Kind != TargetKind.Projectile && (o.transform.position - c).sqrMagnitude < 18f * 18f) mark.Add(o);
            mark.Sort((a, b) => (a.transform.position - c).sqrMagnitude.CompareTo((b.transform.position - c).sqrMagnitude));
            for (int i = 0; i < mark.Count && i < left; i++) MarkOne(mark[i], d, n);
        }

        private static void MarkOne(Debris o, Debris from, TechNode n)
        {
            if (o != from && !o.Marked) DotFx.Beam(from.transform.position, o.transform.position, 0.1f, InterceptorFx.Mark, 0.18f);   // 표식이 옮겨 가는 가는 빛줄기
            o.Mark(n.V1, n.V2);
            if (n.V4 > 0f) o.Focus(n.V2);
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
                float dist = o.Size >= 12f ? Mathf.Max(0f, o.Gap(at)) : Vector3.Distance(o.transform.position, at);   // v159 큰 적은 겉면까지
                if (dist > (o.Size >= 12f ? r : r + o.Size * 0.5f)) continue;
                float dmg = (dist <= inner ? core : edge) * (o.IsChunk && n != null ? n.ChunkMul : 1f);
                if (o.HitFrom(dmg, at, n)) { if (st != null) st.AddModuleKill(); }
            }
        }

        // v155 모함 화력 유도: 8초마다 EXODUS가 함포 V1발 (0.24초 간격 · 저마다 다른 표적 · 모자라면 처음부터 다시)
        //  순서 = 표적 지시기·마커 플레어가 찍은 것 → 위협이 몰린 곳 → 덩어리 → 큰 것 (예전 = 하늘에서 포탄이 떨어짐)
        private bool CallStrike(TechNode n, Station st)
        {
            Vector3 c = st.transform.position;
            strike.Clear();
            line.Clear();
            foreach (Debris d in Debris.All)
                if (d != null && d.Threat && d.Kind != TargetKind.Projectile && d.Gap(c) < n.Range) line.Add(d);
            if (line.Count == 0) return false;
            bool dense = Densest(c, n.Range, n.SplashR * 1.6f, out Vector3 at);
            float Rank(Debris d) => (d.Marked ? -4000f : 0f) + (dense && (d.transform.position - at).sqrMagnitude < n.SplashR * n.SplashR ? -2000f : 0f) + (d.IsChunk ? -1000f : 0f) - d.Size * 5f + (d.transform.position - c).magnitude;
            line.Sort((a, b) => Rank(a).CompareTo(Rank(b)));
            strikeLeft = Mathf.RoundToInt(n.V1);
            strikeAt = Time.time + 0.5f;
            for (int i = 0; i < strikeLeft; i++) strike.Add(line[i % line.Count]);
            InterceptorFx.Aim(strike);
            return true;
        }

        private void StrikeStep(TechNode n, Station st)
        {
            if (strikeLeft <= 0 || Time.time < strikeAt) return;
            strikeAt = Time.time + 0.24f;
            Debris d = strike[strike.Count - strikeLeft--];
            if (d == null || !d.Alive) d = strike.Find(o => o != null && o.Alive);   // 먼저 부서졌으면 남은 것으로
            if (d == null) { strikeLeft = 0; return; }
            Vector3 p = d.AimFrom(st.transform.position + Random.insideUnitSphere * 60f);   // v159 큰 배는 여기저기
            if (d.Size >= 12f) p = d.SkinAt(p, (p - st.transform.position).normalized);
            InterceptorFx.ShipGun(st, p, n.SplashR, strikeLeft);
            AreaDamage(p, n.SplashR, n.Damage, n.Damage * n.SplashMul, n, st);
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

        private float hitAt;   // FirstOnRay가 걸린 거리
        private Debris FirstOnRay(Vector3 from, Vector3 dir, float range, Debris skip = null)
        {
            Debris best = null;
            float bestAlong = range;
            foreach (Debris o in Debris.All)
            {
                if (o == null || o == skip || o.Kind == TargetKind.Projectile) continue;
                if (!o.LineHit(from, dir, bestAlong, 0.6f, out float along)) continue;
                bestAlong = hitAt = along;
                best = o;
            }
            return best;
        }

        private bool ValidPd(Debris d, TechNode n, Station st) => InRangePd(d, n) && ClearPd(d);

        // 싼 검사 (종류·위협·사거리)
        private bool InRangePd(Debris d, TechNode n)
        {
            if (d == null) return false;
            if (!d.Threat) return false;
            if (d.Kind == TargetKind.Projectile && !(n.Gimmick == Gimmick.SpinUp && n.V4 > 0f && d is EnemyShot es && es.Rocket)) return false;   // 요격 = 데브리·적 본체 (투사체는 방어 몫 · v158 탄막 속사포만 적 유도탄도)
            float gap = d.Gap(rig.Pitch.position);   // v159 겉면까지
            return gap <= n.Range && (gap >= n.MinRange || d.Size >= 30f);
        }

        // 비싼 검사 (정거장에 가렸나: 선 하나 쏨)
        private bool ClearPd(Debris d) => !Physics.Linecast(rig.Pitch.position, d.AimFrom(rig.Pitch.position), GB.StationMask, QueryTriggerInteraction.Ignore);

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

        private static float Score(Debris d, TechNode n, Vector3 c) => (d.transform.position - c).magnitude - (n.ChunksFirst && d.IsChunk ? 1000f : 0f) - (TacticalLink.Is(d) ? 5000f : 0f)   // v065 OR-10N 전술 표지 먼저
            - (d.Focused ? 2500f : 0f) - (d.Kind == TargetKind.Projectile ? 3000f : 0f);   // v158 통합 표적 지시기가 찍은 것 · 탄막 속사포의 적 유도탄 먼저
    }
}
