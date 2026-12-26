using UnityEngine;

namespace ProjectN
{
    // v109 싱글 보완 HUD: 전술 뷰 위 가운데 띠 — 지휘 링크 중이면 남겨 둔 자리(선외 활동 몸 · 유인 포탑 AI · 함재기 AI)의 상태와 'T 돌아가기',
    //  전술 감속 중이면 배율. 링크 중 몸·기체가 맞으면 띠가 빨갛게 깜빡임
    public partial class GrayboxHUD
    {
        private void DrawLinkBanner(float k)
        {
            bool linked = orbit.Linked;
            if (!linked) return;   // v133 감속 표시는 뺌 (늘 걸려 있어 알릴 것이 없음) · 자리 = 콘솔 바로 위
            string main = null, sub = null;
            bool hurt = false;
            if (linked)
            {
                switch (orbit.LinkFrom)
                {
                    case OrbitCamera.View.Gun:
                    {
                        MannedTurret t = MannedTurret.Active;
                        main = "지휘 링크 · 대형 포탑 AI 사수";
                        sub = t != null && t.Live ? $"{t.Name} · 피해 {OrionDuty.TurretAi * 100f:0}%" : "포탑 작동 불가";
                        break;
                    }
                    case OrbitCamera.View.Pilot:
                    {
                        HangarModule hg = HangarModule.Piloted;
                        main = "지휘 링크 · 기체 AI 호위";
                        if (hg != null && hg.Ship != null)
                        {
                            sub = $"{hg.Ship.Title} · 선체 {hg.Hull01 * 100f:0}%" + (HangarModule.Unlimited ? "" : $" · 에너지 {hg.SortieLeft:0}초") + (hg.State == HangarModule.Mode.Returning || hg.State == HangarModule.Mode.Landing ? " · 귀환 중" : "");
                            hurt = Time.time - hg.LastHitTime < 0.6f;
                        }
                        break;
                    }
                    default:
                        main = "지휘 링크 · 선외 활동 대기";
                        sub = $"슈트 {player.SuitHp / Mathf.Max(1f, TetherPlayer.SuitMax) * 100f:0}%" + (TetherPlayer.ShieldMax > 0f ? $" · 방어막 {player.Shield:0}" : "") + " · 몸은 밖에 있음";
                        hurt = Time.time - player.LastSuitHitTime < 0.6f;
                        break;
                }
            }
            // v138 글만: 위기 아래 가운데
            float y = 46f, w = (main != null ? WU(p9, main) : 0f) + (sub != null ? 8f + WU(p7, sub) : 0f) + 12f + WU(p7, "T 돌아가기"), x = Mathf.Floor((VW - w) * 0.5f);
            bool blink = hurt && Mathf.Repeat(Time.time, 0.2f) < 0.1f;
            Color c = hurt ? (blink ? Color.white : Threat) : Ivory;
            if (main != null) x += T(x, y, main, p9, c) + 8f;
            if (sub != null) x += T(x, y + 2f, sub, p7, hurt ? Threat : Soft) + 12f;
            x += T(x, y + 2f, "T", p7, Act) + 3f;
            T(x, y + 2f, "돌아가기", p7, Ivory);
        }
    }
}
