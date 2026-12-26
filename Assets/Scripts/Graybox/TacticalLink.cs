using UnityEngine;

namespace ProjectN
{
    // v065 OR-10N 원격 전술 링크: 전술 표지 (탑승 중 고른 적 하나)
    //  표지한 적 = 요격 포탑·HERO01 오토 파일럿·드론이 먼저 노림 (InterceptorFire.Score · HangarModule.Shoot · DroneBayModule.PickTarget)
    //  + 받는 피해 + (Debris.Mark, 1인칭은 표식 상한 20%) · 유지 LinkMarkTime초 · 재사용 LinkCooldown초
    //  진로 그림은 GrayboxHUD.Orion (기본 = 표지한 적, 위협 경로 강화 = 다가오는 모든 적)
    public static class TacticalLink
    {
        public static Debris Target { get; private set; }
        private static float until, readyAt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Target = null; until = readyAt = 0f; }

        public static bool Active => Target != null && Target.Alive && Time.time < until;
        public static bool Is(Debris d) => d != null && d == Target && Active;
        public static float Left => Active ? until - Time.time : 0f;
        public static float ReadyIn => Mathf.Max(0f, readyAt - Time.time);

        public static bool CanMark(Debris d, out string why)
        {
            why = null;
            if (Upgrades.Orion != OrionKind.Link) { why = "링크 갈래 필요"; return false; }
            if (d == null || !d.Alive) { why = "표적 없음"; return false; }
            if (d.Kind == TargetKind.Projectile) { why = "탄은 안 됨"; return false; }
            if (Is(d)) { why = "표지 중"; return false; }
            if (ReadyIn > 0f) { why = $"재사용 {ReadyIn:0}초"; return false; }
            return true;
        }

        public static bool Mark(Debris d)
        {
            if (!CanMark(d, out string why)) { Sfx.Play("ui.deny"); if (why != null) Alerts.Push("전술 표지: " + why, new Color(1f, 0.6f, 0.4f), 1.6f); return false; }
            Target = d;
            until = Time.time + Upgrades.LinkMarkTime;
            readyAt = Time.time + Upgrades.LinkCooldown;
            using (NetWorld.Me()) d.Mark(Upgrades.LinkMarkBonus, Upgrades.LinkMarkTime);
            Sfx.Play("ui.select");
            Comms.Say($"전술 표지: {d.Label}. 전 포탑 집중 사격. 받는 피해 +{Upgrades.LinkMarkBonus * 100f:0}%.", CommsKind.Info, 3f);
            return true;
        }
    }
}
