using UnityEngine;

namespace ProjectN
{
    // ── v225 랜서(대구경 대물 소총) 이펙트 ── (사용자 12-26: 이펙트·격발음·타격음을 강하게 · 꿰뚫는 효과)
    //  총구 = 앞 화염 + 양옆으로 뿜는 제퇴기 + 연기 / 궤적 = 굵은 빛줄기 뒤에 천천히 옅어지는 증기 줄
    //  v234 궤적을 따라 남던 원(충격파 고리)과 총구 앞의 원은 뺌 (사용자 12-27: 어색함) — 쏘는 쪽에 고리를 다시 넣지 말 것
    //  맞은 자리 = 뒤로 튀는 불티와 충격 고리 / 나온 자리 = 쏜 쪽으로 길게 쏟아지는 불줄기와 파편
    //  대형 포탑과 같은 3D 조각(FxPiece) · 조준 중엔 화면이 확대돼 있어 총구 쪽을 줄임 (k)
    public static class LanceFx
    {
        private static Vector3 V(float s) => new Vector3(s, s, s);
        private static float S(Vector3 p, float m, float px) => FxKit.S(p, m, px);
        private static Color A(Color c, float a) => new Color(c.r, c.g, c.b, a);
        private static readonly Color Hot = new Color(1f, 0.95f, 0.78f), Mid = new Color(1f, 0.56f, 0.16f), Vapor = new Color(0.62f, 0.67f, 0.74f), Gray = new Color(0.74f, 0.74f, 0.75f);

        public static void Muzzle(Vector3 tip, Vector3 dir, Vector3 right, Vector3 up, Transform follow, Vector3 vel, float k)
        {
            DotFx.Muzzle(tip + dir * 0.015f, dir, 0.58f * k, null, follow, true);
            for (int s = -1; s <= 1; s += 2)   // 제퇴기: 양옆 뒤로
            {
                Vector3 d = (right * s * 0.9f - dir * 0.42f + up * 0.06f).normalized;
                float w = S(tip, 0.075f * k, 2.5f), l = S(tip, 0.26f * k, 6f);
                FxPiece.Spawn(FxKit.Petals, FxKit.AddFlat, tip - dir * 0.03f, Quaternion.LookRotation(d), new Vector3(w, w, l), new Vector3(w * 1.3f, w * 1.3f, l * 1.15f), Color.Lerp(Hot, Mid, 0.35f), A(Mid, 0f), 0.075f)?.Hold(0.55f).Follow(follow);
                DotFx.Spikes(tip - dir * 0.03f, d, 16f, 3, 0.5f * k, 0.16f * k, Hot, A(Mid, 0f), 0.16f);
                DotFx.Smoke(tip - dir * 0.02f + d * 0.05f, vel + d * Random.Range(0.9f, 1.3f), 0.2f * k, Gray, 0.62f, 0.75f);
            }
            if (k > 0.6f)
                for (int i = 0; i < 3; i++)   // 앞 연기는 위로 · 옆으로 비켜 조준점을 오래 안 가림
                    DotFx.Smoke(tip + dir * (0.06f + 0.07f * i), vel + dir * 0.7f + up * (0.35f + 0.2f * i) + right * ((i - 1) * 0.55f), 0.15f + 0.03f * i, Gray, 0.5f, 0.5f + 0.08f * i);
            FxLight.Pulse(tip + dir * 0.3f, Mid, 4.5f, 11f, 0.09f);
        }

        public static void Trail(OrbitCamera cam, Vector3 from, Vector3 end, Vector3 dir)
        {
            cam.Tracer(end, A(Mid, 0.9f), 0.02f, 0.5f, 0.17f);
            cam.Tracer(end, Hot, 0.009f, 0.2f, 0.13f);
            Vector3 tip = cam.GunTip;
            float len = Vector3.Distance(from, end);
            if (len < 4f) return;
            // 증기 줄: 조금 뒤까지 남음 (총알이 지나간 길)
            BeamLine.Play(tip + dir * 1.2f, end, Mathf.Max(0.05f, 1.6f * FxKit.Px(tip + dir * 6f)), A(Vapor, 0.6f), A(Vapor * 0.6f, 0f), 0.85f, 0f);
        }

        // 들어간 자리 · mul = 남은 힘 (1 → 뚫을수록 작아짐)
        public static void Hit(Vector3 p, Vector3 n, Vector3 dir, float mul, Color c, bool rock, Color dust = default)
        {
            float r = Mathf.Lerp(0.85f, 1.5f, mul);
            Vector3 back = Vector3.Slerp(-dir, n.sqrMagnitude > 0.1f ? n : -dir, 0.55f).normalized;
            FxPiece.Spawn(FxKit.Star, FxKit.AddFlat, p + back * 0.1f, Random.rotation, V(S(p, r * 2.1f, 11f)), V(S(p, r * 0.8f, 4f)), Color.white, A(Mid, 0f), 0.15f)?.Hold(0.4f);
            FxPiece.Spawn(FxKit.Ico, FxKit.AddSoft, p + back * 0.12f, Random.rotation, V(S(p, r * 0.5f, 4f)), V(S(p, r * 1.25f, 7f)), Hot, A(Mid, 0f), 0.24f)?.Mid(Mid, 0.45f).Ease(2.5f);
            FxPiece.Spawn(FxKit.Ring, FxKit.AddFlat, p + back * 0.08f, Quaternion.LookRotation(-dir), V(S(p, r * 0.4f, 3f)), V(S(p, r * 2.7f, 13f)), Hot, A(Mid, 0f), 0.27f)?.Ease(2.8f);
            DotFx.Spikes(p, back, 46f, FxPiece.Crowded ? 5 : 10, r * 4.2f, r * 0.95f, Hot, A(Mid, 0f), 0.4f);
            if (rock) DotFx.Rock(p, 0.8f * r, dust, back * 1.5f);
            else DotFx.Smoke(p + back * 0.2f, back * 1.6f, r * 1.1f, new Color(0.34f, 0.33f, 0.33f), 0.8f, 0.7f);
            FxLight.Pulse(p + back * 0.5f, Mid, 5f, 14f, 0.13f);
        }

        // 나온 자리: 쏜 쪽으로 길게 쏟아짐
        public static void Exit(Vector3 p, Vector3 dir, float mul, Color c, bool rock, Color dust, float size)
        {
            float r = Mathf.Lerp(0.8f, 1.35f, mul) * Mathf.Lerp(1f, 1.5f, Mathf.InverseLerp(1f, 6f, size));
            float was = FxPiece.BaseDelay;
            FxPiece.BaseDelay = 0.03f;
            float w = S(p, r * 0.75f, 4f), l = S(p, r * 3.4f, 14f);
            Quaternion q = Quaternion.LookRotation(dir);
            FxPiece.Spawn(FxKit.Petals, FxKit.AddFlat, p, q, new Vector3(w * 0.7f, w * 0.7f, l * 0.7f), new Vector3(w * 1.5f, w * 1.5f, l * 1.2f), Color.Lerp(Hot, Mid, 0.3f), A(Mid, 0f), 0.2f)?.Hold(0.45f).Ease(2f);
            FxPiece.Spawn(FxKit.Ico, FxKit.AddSoft, p + dir * r * 0.4f, Random.rotation, V(S(p, r * 0.6f, 4f)), V(S(p, r * 1.7f, 8f)), Hot, new Color(0.6f, 0.12f, 0.03f, 0f), 0.34f)?.Mid(Mid, 0.4f).Ease(2.5f).Move(dir * r * 3f, 2f);
            FxPiece.Spawn(FxKit.Ring, FxKit.AddFlat, p + dir * 0.15f, q, V(S(p, r * 0.4f, 3f)), V(S(p, r * 2.2f, 10f)), Hot, A(Mid, 0f), 0.3f)?.Ease(2.5f).Move(dir * r * 4f, 2f);
            DotFx.Spikes(p, dir, 15f, FxPiece.Crowded ? 5 : 11, r * 8f, r * 1.7f, Hot, A(Mid, 0f), 0.45f);
            Color ch = rock ? dust : new Color(0.27f, 0.27f, 0.29f);
            for (int i = 0, m = FxPiece.Crowded ? 3 : 7; i < m; i++)
            {
                float s = S(p, r * Random.Range(0.12f, 0.26f), 2f);
                FxPiece.Spawn(FxKit.Ico, FxKit.AlphaSoft, p + Random.insideUnitSphere * r * 0.25f, Random.rotation, new Vector3(s, s * 0.6f, s * 0.9f), V(s * 0.5f), A(ch, 1f), A(ch, 0f), Random.Range(0.7f, 1.3f))
                    ?.Hold(0.6f).Move(FxKit.Cone(dir, 24f) * Random.Range(5f, 13f), 0.5f).Spin(Random.insideUnitSphere * 520f);
            }
            DotFx.Smoke(p + dir * r * 0.6f, dir * 3.4f, r * 1.5f, rock ? dust : new Color(0.3f, 0.29f, 0.29f), 0.75f, 0.9f);
            FxPiece.BaseDelay = was;
            FxLight.Pulse(p + dir * 0.6f, Mid, 4f, 12f, 0.16f);
        }
    }
}
