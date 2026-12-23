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
            if (!linked && !SingleAssist.Slowing) return;
            string slow = SingleAssist.Slowing ? $"전술 감속 {SingleAssist.Scale * 100f:0}%" : null;
            string main = null, sub = null;
            Color mc = SelectCol;
            bool hurt = false;
            if (linked)
            {
                switch (orbit.LinkFrom)
                {
                    case OrbitCamera.View.Gun:
                    {
                        MannedTurret t = MannedTurret.Active;
                        main = "지휘 링크 · 대형 포탑 AI 사수";
                        sub = t != null && t.Live ? $"{t.Name} · 피해 {Tuning.TurretAiMul * 100f:0}%" : "포탑 작동 불가";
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
                        mc = HangarModule.HeroCol;
                        break;
                    }
                    default:
                        main = "지휘 링크 · 선외 활동 대기";
                        sub = $"슈트 {player.SuitHp / Mathf.Max(1f, TetherPlayer.SuitMax) * 100f:0}%" + (TetherPlayer.ShieldMax > 0f ? $" · 방어막 {player.Shield:0}" : "") + " · 몸은 밖에 있음";
                        hurt = Time.time - player.LastSuitHitTime < 0.6f;
                        break;
                }
            }
            float h = Mathf.Round(uL * 1.55f), pad = Mathf.Round(14f * k), gap = Mathf.Round(14f * k);
            string key = linked ? "T 돌아가기" : null;
            float wMain = main != null ? label.CalcSize(new GUIContent(main)).x : 0f;
            float wSub = sub != null ? small.CalcSize(new GUIContent(sub)).x : 0f;
            float wKey = key != null ? label.CalcSize(new GUIContent(key)).x + 12f * k : 0f;
            float wSlow = slow != null ? small.CalcSize(new GUIContent(slow)).x : 0f;
            float w = pad * 2f + wMain + (sub != null ? gap + wSub : 0f) + (key != null ? gap + wKey : 0f) + (slow != null ? (linked ? gap : 0f) + wSlow : 0f);
            Rect r = new Rect(Mathf.Round((Screen.width - w) * 0.5f), Mathf.Round(10f * k), Mathf.Round(w), h);
            bool blink = hurt && Mathf.Repeat(Time.time, 0.2f) < 0.1f;
            Fill(r, blink ? new Color(0.35f, 0.04f, 0.03f, 0.92f) : PanelBg);
            Fill(new Rect(r.x, r.yMax - 1f, r.width, 1f), PanelLine);
            Fill(new Rect(r.x, r.y, r.width, Mathf.Max(2f, Mathf.Round(2f * k))), hurt ? Threat : linked ? mc : new Color(Accent.r, Accent.g, Accent.b, 0.6f));
            uiRects.Add(r);
            float x = r.x + pad;
            if (main != null) { Text(new Rect(x, r.y, wMain + 4f, h), main, label, hurt ? Threat : mc, TextAnchor.MiddleLeft); x += wMain + gap; }
            if (sub != null) { Text(new Rect(x, r.y, wSub + 4f, h), sub, small, MenuText, TextAnchor.MiddleLeft); x += wSub + gap; }
            if (key != null)
            {
                Rect kr = new Rect(x, r.y + h * 0.18f, wKey, h * 0.64f);
                Fill(kr, new Color(mc.r, mc.g, mc.b, 0.18f));
                Text(kr, key, label, Color.white, TextAnchor.MiddleCenter);
                x += wKey + gap;
            }
            if (slow != null) Text(new Rect(x, r.y, wSlow + 4f, h), slow, small, Accent, TextAnchor.MiddleLeft);
        }
    }
}
