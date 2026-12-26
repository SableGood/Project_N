using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v156 공통 3D 도트 이펙트 (사용자 12-25: 대형 포탑 이펙트가 기준 · 다른 이펙트도 맞춰 점검)
    //  예전에 남아 있던 단색 네모 조각(GrayboxFx) · Project_D 2D 도트 그림(PixelFx) · 흐릿한 선을 대형 포탑과 같은 조각(FxPiece + FxGlow 점 디더)으로 바꿈
    //  - 부르는 쪽은 그대로 GrayboxFx.Burst / PixelFx.Play / WeaponFx.… → 여기로 옴
    //  - 색으로 성격을 나눔 (Of · Dusty): 붉은·주황 = 불 (섬광 · 불덩이 · 불티 · 그을음) / 무채색 = 먼지 (조각 · 먼지 덩이) / 파랑·초록·분홍 = 에너지 (섬광 · 고리 · 줄기)
    //  - 크기는 실제 m, 멀면 점 몇 개 이상 (FxKit.S)
    public static class DotFx
    {
        public struct Pal { public Color Hot, Mid, End; public bool Fire; }
        private static readonly Pal FirePal = new Pal { Hot = new Color(1f, 0.95f, 0.72f), Mid = new Color(1f, 0.5f, 0.12f), End = new Color(1f, 0.3f, 0.05f, 0f), Fire = true };
        private static readonly Color Soot = new Color(0.3f, 0.29f, 0.29f, 0.85f), SootEnd = new Color(0.36f, 0.35f, 0.35f, 0f), Black = new Color(0.22f, 0.21f, 0.21f, 1f);

        // 이펙트 시간 (출격 연출처럼 게임이 멈춘 동안은 실제 시간)
        public static float Dt => PixelFx.Unscaled ? Mathf.Min(Time.unscaledDeltaTime, 0.05f) : Time.deltaTime;

        public static bool Dusty(Color c)
        {
            float mx = Mathf.Max(c.r, Mathf.Max(c.g, c.b)), mn = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            return mx <= 0.01f || (mx - mn) / mx < 0.22f;
        }

        // v227 붉은 에너지 (호넷): 붉은색은 저절로 '불'로 보이므로 이 색만 따로 — 연기·그을음 없는 분홍빛 심과 진홍 빛
        public static readonly Color RedEnergy = new Color(1f, 0.1f, 0.16f);
        public static bool IsRed(Color c) => Mathf.Abs(c.r - RedEnergy.r) + Mathf.Abs(c.g - RedEnergy.g) + Mathf.Abs(c.b - RedEnergy.b) < 0.02f;
        private static readonly Pal RedPal = new Pal { Hot = new Color(1f, 0.72f, 0.7f), Mid = new Color(1f, 0.1f, 0.13f), End = new Color(0.75f, 0f, 0.08f, 0f) };

        // 색 → 뜨거운 심 · 가운데 · 꺼질 때 (색이 없거나 흰색 = 기본 불꽃)
        public static Pal Of(Color? tint)
        {
            if (tint == null) return FirePal;
            Color c = tint.Value;
            if (Mathf.Min(c.r, Mathf.Min(c.g, c.b)) > 0.9f) return FirePal;
            if (IsRed(c)) return RedPal;
            Color.RGBToHSV(c, out float h, out float s, out float v);
            if ((h < 0.17f || h > 0.985f) && s >= 0.2f)
                return new Pal { Hot = Color.Lerp(c, new Color(1f, 0.97f, 0.82f), 0.7f), Mid = Color.Lerp(c, FirePal.Mid, 0.4f), End = new Color(c.r, c.g * 0.4f, c.b * 0.2f, 0f), Fire = true };
            Color m = Color.HSVToRGB(h, Mathf.Clamp01(s * 1.35f), Mathf.Max(v, 0.85f));
            return new Pal { Hot = Color.Lerp(m, Color.white, 0.75f), Mid = m, End = new Color(m.r * 0.5f, m.g * 0.5f, m.b * 0.6f, 0f) };
        }

        private static Vector3 V(float s) => new Vector3(s, s, s);
        private static float S(Vector3 p, float m, float px) => FxKit.S(p, m, px);
        private static Color A(Color c, float a) => new Color(c.r, c.g, c.b, a);

        internal static void Spikes(Vector3 p, Vector3 dir, float cone, int n, float reach, float len, Color c0, Color c1, float life, bool solid = false)
        {
            for (int i = 0; i < n; i++)
            {
                Vector3 d = cone >= 180f ? Random.onUnitSphere : FxKit.Cone(dir, cone);
                float w = S(p, len * 0.12f, 1.7f), l = S(p, len * Random.Range(0.7f, 1.25f), 6f), t = life * Random.Range(0.7f, 1.3f);
                // 저항 3/s: 나는 거리 = v (1 - e^-3t) / 3
                float v = reach * Random.Range(0.6f, 1.2f) * 3f / (1f - Mathf.Exp(-3f * t));
                FxPiece.Spawn(FxKit.Spike, solid ? FxKit.AlphaFlat : FxKit.AddFlat, p, Quaternion.LookRotation(d), new Vector3(w, w, l), new Vector3(w * 0.7f, w * 0.7f, l * 0.5f), c0, c1, t)?.Move(d * v, 3f).Stretch();
            }
        }

        // ── 총구 화염 ── L = 화염 길이(m) · wide = 산탄 (부채꼴 화염 + 앞으로 튀는 불티)
        public static void Muzzle(Vector3 p, Vector3 dir, float L, Color? tint = null, Transform follow = null, bool wide = false)
        {
            dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Random.onUnitSphere;
            Pal k = Of(tint);
            float w = S(p, L * 0.42f, 3f), l = S(p, L * Random.Range(0.85f, 1.25f), 7f);
            int petals = wide ? 3 : 1;
            for (int i = 0; i < petals; i++)
            {
                Vector3 d = i == 0 ? dir : FxKit.Cone(dir, 22f);
                float m = i == 0 ? 1f : 0.75f;
                FxPiece.Spawn(FxKit.Petals, FxKit.AddFlat, p, Quaternion.LookRotation(d) * Quaternion.Euler(0f, 0f, Random.Range(0f, 90f)), new Vector3(w, w, l) * (0.9f * m), new Vector3(w * 1.2f, w * 1.2f, l * 1.1f) * m, Color.Lerp(k.Hot, k.Mid, 0.45f), A(k.Mid, 0f), 0.065f)?.Hold(0.6f).Follow(follow);
            }
            FxPiece.Spawn(FxKit.Star, FxKit.AddFlat, p + dir * L * 0.1f, Random.rotation, V(S(p, L * 0.62f, 5f)), V(S(p, L * 0.34f, 3f)), Color.white, A(k.Mid, 0f), 0.06f)?.Hold(0.55f).Follow(follow);
            FxPiece.Spawn(FxKit.Ico, FxKit.AddSoft, p + dir * L * 0.18f, Random.rotation, V(S(p, L * 0.26f, 2f)), V(S(p, L * 0.42f, 3f)), k.Hot, A(k.Mid, 0f), 0.055f)?.Hold(0.5f).Follow(follow);
            if (wide) Spikes(p + dir * L * 0.3f, dir, 16f, 6, L * 3.2f, L * 0.7f, k.Hot, k.End, 0.16f);
            if (L >= 0.4f && !FxLight.Busy && Random.value < 0.5f) FxLight.Pulse(p + dir * L * 0.5f, k.Mid, 2.5f, Mathf.Clamp(L * 9f, 4f, 14f), 0.06f);
        }

        // ── 착탄 ── out = 불티가 튀는 쪽 · R = 튀는 거리(m)
        public static void Spark(Vector3 p, Vector3 outDir, float R, Color? tint = null, int n = 4, Transform follow = null)
        {
            outDir = outDir.sqrMagnitude > 1e-6f ? outDir.normalized : Random.onUnitSphere;
            Pal k = Of(tint);
            FxPiece.Spawn(FxKit.Star, FxKit.AddFlat, p + outDir * R * 0.06f, Random.rotation, V(S(p, R * 0.62f, 5f)), V(S(p, R * 0.26f, 2.5f)), Color.white, A(k.Mid, 0f), 0.085f)?.Hold(0.4f).Follow(follow);
            FxPiece.Spawn(FxKit.Ico, FxKit.AddSoft, p + outDir * R * 0.08f, Random.rotation, V(S(p, R * 0.22f, 2f)), V(S(p, R * 0.42f, 3f)), k.Hot, A(k.Mid, 0f), 0.1f)?.Follow(follow);
            Spikes(p, outDir, 60f, FxPiece.Crowded ? Mathf.Min(n, 2) : n, R * 1.15f, R * 0.45f, k.Hot, k.End, 0.28f);
        }

        // 돌·데브리에 맞음: 회색 부스러기 + 먼지
        public static void Chip(Vector3 p, Vector3 outDir, float R, Color c)
        {
            outDir = outDir.sqrMagnitude > 1e-6f ? outDir.normalized : Random.onUnitSphere;
            FxPiece.Spawn(FxKit.Star, FxKit.AddFlat, p, Random.rotation, V(S(p, R * 0.5f, 4f)), V(S(p, R * 0.2f, 2f)), Color.white, A(c, 0f), 0.07f);
            Spikes(p, outDir, 60f, 3, R, R * 0.3f, A(c, 1f), A(c * 0.7f, 0f), 0.26f, true);
            if (!FxPiece.Crowded) FxPiece.Spawn(FxKit.Ico, FxKit.AlphaSoft, p + outDir * R * 0.15f, Random.rotation, V(S(p, R * 0.2f, 2f)), V(S(p, R * 0.75f, 4f)), A(c, 0.75f), A(c * 0.85f, 0f), Random.Range(0.4f, 0.6f))?.Move(outDir * R * 0.7f, 1.5f).Ease(2.5f);
        }

        // ── 폭발 ── R = 눈에 보이는 반지름. 불 = 대형 포탑 폭발 그대로 (작으면 조각 속도·빛·최소 점 수도 줄임) · 에너지 = 연기 없는 빛 폭발
        public static void Boom(Vector3 p, float R, Color? tint = null, Debris target = null)
        {
            Pal k = Of(tint);
            float r = Mathf.Max(0.05f, R * 0.68f);
            if (k.Fire)
            {
                TurretFx.Begin(Mathf.Clamp(r / 3.5f, 0.12f, 1f), Mathf.Clamp(0.32f + r * 0.13f, 0.32f, 1f));
                TurretFx.Explosion(p, r, Mathf.Clamp(0.45f + r * 0.16f, 0.5f, 1.3f), target);
                TurretFx.End();
                return;
            }
            r = Mathf.Max(r, 5f * FxKit.Px(p));
            FxPiece.Spawn(FxKit.Ico, FxKit.AddSoft, p, Random.rotation, V(r * 0.4f), V(r * 1.5f), Color.white, k.End, 0.22f)?.Mid(k.Hot, 0.4f).Ease(3f);
            FxPiece.Spawn(FxKit.Star, FxKit.AddFlat, p, Random.rotation, V(r * 2.4f), V(r * 1.1f), Color.white, A(k.Mid, 0f), 0.13f)?.Hold(0.4f);
            for (int i = 0; i < 2; i++)
            {
                Vector3 o = Random.insideUnitSphere * r * 0.35f;
                FxPiece.Spawn(FxKit.Ico, FxKit.AddSoft, p + o, Random.rotation, V(r * 0.5f), V(r * Random.Range(1.3f, 1.8f)), k.Hot, k.End, Random.Range(0.35f, 0.5f))?.Mid(A(k.Mid, 0.85f), 0.35f).Move(o * 1.5f, 2f).Ease(2.5f).Spin(Random.insideUnitSphere * 90f);
            }
            FxPiece.Spawn(FxKit.Ring, FxKit.AddFlat, p, Quaternion.identity, V(r * 0.5f), V(r * 2.4f), k.Hot, A(k.Mid, 0f), 0.3f)?.Face(Random.Range(0f, 360f)).Ease(2f);
            Spikes(p, Vector3.up, 180f, FxPiece.Crowded ? 4 : 9, r * 1.8f, r * 0.7f, Color.white, k.End, 0.4f);
            if (!FxLight.Busy) FxLight.Pulse(p, k.Mid, 5f, Mathf.Max(8f, r * 6f), 0.25f);
            HitFlash.Ping(target, 0.8f);
        }

        // ── 섬광 (퍼지는 빛살) ── R = 빛살이 닿는 반지름
        public static void Flash(Vector3 p, float R, Color? tint = null, Transform follow = null)
        {
            Pal k = Of(tint);
            FxPiece.Spawn(FxKit.Star, FxKit.AddFlat, p, Random.rotation, V(S(p, R * 1.5f, 8f)), V(S(p, R * 0.6f, 3f)), Color.white, A(k.Mid, 0f), 0.16f)?.Hold(0.35f).Follow(follow);
            FxPiece.Spawn(FxKit.Ico, FxKit.AddSoft, p, Random.rotation, V(S(p, R * 0.35f, 3f)), V(S(p, R * 0.9f, 5f)), k.Hot, k.End, 0.2f)?.Ease(2.5f).Follow(follow);
            FxPiece.Spawn(FxKit.Ring, FxKit.AddFlat, p, Quaternion.identity, V(S(p, R * 0.25f, 2f)), V(S(p, R * 1.1f, 7f)), k.Hot, A(k.Mid, 0f), 0.28f)?.Face().Ease(2.5f).Follow(follow);
            Spikes(p, Vector3.up, 180f, FxPiece.Crowded ? 3 : 7, R, R * 0.35f, k.Hot, k.End, 0.32f);
        }

        // 작게 톡 터짐 (맞지 않은 탄 · 표식탄)
        public static void Pop(Vector3 p, float R, Color? tint = null)
        {
            Pal k = Of(tint);
            FxPiece.Spawn(FxKit.Star, FxKit.AddFlat, p, Random.rotation, V(S(p, R * 1.4f, 5f)), V(S(p, R * 0.5f, 2f)), Color.white, A(k.Mid, 0f), 0.1f)?.Hold(0.4f);
            FxPiece.Spawn(FxKit.Ring, FxKit.AddFlat, p, Quaternion.identity, V(S(p, R * 0.3f, 2f)), V(S(p, R, 5f)), k.Hot, A(k.Mid, 0f), 0.24f)?.Face().Ease(2.5f);
        }

        // ── 연기 · 김 ── D = 다 퍼졌을 때 지름
        public static void Smoke(Vector3 p, Vector3 vel, float D, Color c, float alpha, float life)
        {
            float a = Mathf.Clamp(c.a * alpha * 1.1f, 0.5f, 1f);   // v172 0.3 → 0.5 (옅게 넓게 깔린 점보다 또렷한 덩이)
            int n = D < 0.12f || FxPiece.Crowded ? 1 : 2;
            for (int i = 0; i < n; i++)
            {
                Vector3 o = i == 0 ? Vector3.zero : Random.onUnitSphere * D * 0.28f;
                float m = i == 0 ? 1f : 0.72f;
                FxPiece.Spawn(FxKit.Ico, FxKit.AlphaSoft, p + o, Random.rotation, V(S(p, D * 0.32f * m, 2f)), V(S(p, D * Random.Range(0.85f, 1.1f) * m, 4f)), A(c, a), A(c * 0.85f, 0f), life * Random.Range(0.85f, 1.2f))
                    ?.Move(vel + Random.insideUnitSphere * D * 0.25f, 0.6f).Ease(2.5f).Spin(Random.insideUnitSphere * 50f);
            }
        }

        // 한 뭉치 (예전 GrayboxFx.Puff): 무채색 = 연기 · 색 있으면 빛 조각
        public static void Puff(Vector3 p, Vector3 vel, float size, Color c, float life)
        {
            if (Dusty(c)) { Smoke(p, vel, size * 1.7f, c, 1f, life * 1.25f); return; }
            Pal k = Of(c);
            FxPiece.Spawn(FxKit.Ico, FxKit.AddSoft, p, Random.rotation, V(S(p, size * 1.05f, 2f)), V(S(p, size * 0.3f, 1f)), k.Hot, k.End, life)?.Mid(k.Mid, 0.4f).Move(vel).Spin(Random.insideUnitSphere * 200f);
        }

        // ── 타는 불 ── n = 타오르는 쪽 · H = 불꽃 높이
        public static void Flame(Vector3 p, Vector3 n, float H, Color? tint = null)
        {
            n = n.sqrMagnitude > 1e-6f ? n.normalized : Vector3.up;
            Pal k = Of(tint);
            for (int i = 0; i < 2; i++)
            {
                float m = i == 0 ? 1f : 0.65f, t = Random.Range(0.3f, 0.5f);
                Vector3 d = FxKit.Cone(n, i == 0 ? 8f : 26f);
                FxPiece.Spawn(FxKit.Ico, FxKit.AddSoft, p + Random.insideUnitSphere * H * 0.12f, Random.rotation, V(S(p, H * 0.42f * m, 3f)), V(S(p, H * 0.12f * m, 1f)), k.Hot, new Color(0.35f, 0.05f, 0.02f, 0f), t)
                    ?.Mid(k.Mid, 0.4f).Move(d * H * 1.9f, 0.8f).Spin(Random.insideUnitSphere * 160f);
            }
            if (Random.value < 0.35f) Spikes(p, n, 40f, 1, H * 1.6f, H * 0.35f, k.Hot, k.End, 0.35f);
        }

        // ── 조각 튀기기 (예전 GrayboxFx.Burst = 단색 네모) ── size = 부서진 것의 크기
        public static void Burst(Vector3 p, float size, Color c)
        {
            if (Dusty(c)) { Rock(p, size * 0.8f, c, Vector3.zero); return; }
            Pal k = Of(c);
            bool crowd = FxPiece.Crowded;
            float R = Mathf.Max(0.12f, size);
            FxPiece.Spawn(FxKit.Star, FxKit.AddFlat, p, Random.rotation, V(S(p, R * 1.5f, 6f)), V(S(p, R * 0.6f, 3f)), Color.white, A(k.Mid, 0f), 0.1f)?.Hold(0.4f);
            for (int i = 0, m = crowd || size < 0.5f ? 1 : 2; i < m; i++)
            {
                Vector3 o = Random.insideUnitSphere * R * (i == 0 ? 0.12f : 0.45f);
                float q = i == 0 ? 1f : 0.62f;
                FxPiece.Spawn(FxKit.Ico, FxKit.AddSoft, p + o, Random.rotation, V(S(p, R * 0.4f * q, 3f)), V(S(p, R * 1.1f * q, 4f)), k.Hot, k.End, Random.Range(0.26f, 0.38f))?.Mid(k.Mid, 0.35f).Move(o * 2.5f, 2f).Ease(2.5f).Spin(Random.insideUnitSphere * 120f);
            }
            int n = crowd ? 4 : Mathf.Clamp(Mathf.RoundToInt(7f + size * 1.4f), 7, 14);
            Spikes(p, Vector3.up, 180f, n, R * 2f, R * 0.6f, k.Hot, k.End, 0.42f);
            if (!k.Fire)
            {
                FxPiece.Spawn(FxKit.Ring, FxKit.AddFlat, p, Quaternion.identity, V(S(p, R * 0.35f, 2f)), V(S(p, R * 1.35f, 7f)), k.Hot, A(k.Mid, 0f), 0.34f)?.Face().Ease(2.5f);
                return;
            }
            if (size < 0.5f) return;
            for (int i = 0, m = crowd ? 1 : size >= 2f ? 4 : 2; i < m; i++)
                FxPiece.Spawn(FxKit.Ico, FxKit.AlphaSoft, p, Random.rotation, Shard(S(p, R * 0.17f, 1.6f)), V(S(p, R * 0.08f, 1f)), Black, A(Black, 0f), Random.Range(0.7f, 1.2f))?.Hold(0.6f).Move(Random.onUnitSphere * Random.Range(2.2f, 4.5f) * Mathf.Sqrt(R), 0.6f).Spin(Random.insideUnitSphere * 500f);
            if (size >= 1.2f && !crowd)
                FxPiece.Spawn(FxKit.Ico, FxKit.AlphaSoft, p, Random.rotation, V(R * 0.4f), V(R * 1.6f), Soot, SootEnd, Random.Range(0.9f, 1.3f))?.Delay(0.07f).Move(Random.insideUnitSphere * R * 0.5f, 0.8f).Ease(3f).Spin(Random.insideUnitSphere * 40f);
        }

        private static Vector3 Shard(float s) => new Vector3(s, s * Random.Range(0.45f, 0.8f), s * Random.Range(0.6f, 1.1f));

        // ── 돌·얼음·데브리가 부서짐 ── 각진 조각 + 먼지 덩이 (빛 없음)
        public static void Rock(Vector3 p, float size, Color c, Vector3 vel)
        {
            bool crowd = FxPiece.Crowded;
            size = Mathf.Max(0.1f, size);
            Color dk = A(c * 0.72f, 1f), lt = A(Color.Lerp(c, Color.white, 0.12f), 1f);
            int n = crowd ? 5 : Mathf.Clamp(Mathf.RoundToInt(8f + size * 1.3f), 8, 16);
            float sp = Mathf.Sqrt(size);
            for (int i = 0; i < n; i++)
            {
                Vector3 d = Random.onUnitSphere;
                Vector3 s0 = Shard(S(p, size * Random.Range(0.16f, 0.38f), 2.2f));
                Color q = i % 3 == 0 ? dk : lt;
                FxPiece.Spawn(FxKit.Ico, FxKit.AlphaSoft, p + d * size * 0.3f, Random.rotation, s0, s0 * 0.55f, q, A(q, 0f), Random.Range(0.8f, 1.6f))
                    ?.Hold(0.65f).Move(vel * 0.5f + d * Random.Range(2f, 6f) * sp, 0.35f).Spin(Random.insideUnitSphere * 320f);
            }
            for (int i = 0, m = crowd ? 1 : 3; i < m; i++)
            {
                Vector3 o = Random.insideUnitSphere * size * 0.35f;
                FxPiece.Spawn(FxKit.Ico, FxKit.AlphaSoft, p + o, Random.rotation, V(S(p, size * 0.45f, 3f)), V(S(p, size * Random.Range(0.9f, 1.35f), 5f)), A(c * 0.85f, 0.9f), A(c * 0.7f, 0f), Random.Range(0.55f, 0.95f))
                    ?.Move(vel * 0.3f + o * 2.6f, 1.2f).Ease(3f).Spin(Random.insideUnitSphere * 50f);
            }
        }

        // ── 적 격추 ── 크기에 맞춘 폭발 · 큰 적은 몸 곳곳이 뒤이어 터짐
        public static void Kill(Vector3 p, float size)
        {
            float R = Mathf.Clamp(size * 1.15f, 1.6f, 42f);
            Boom(p, R);
            int more = size >= 14f ? 5 : size >= 6f ? 3 : size >= 3f ? 1 : 0;
            for (int i = 0; i < more; i++)
            {
                FxPiece.BaseDelay = 0.09f + i * Random.Range(0.08f, 0.13f);
                Boom(p + Random.insideUnitSphere * size * 0.45f, R * Random.Range(0.38f, 0.6f));
            }
            FxPiece.BaseDelay = 0f;
        }

        // ── 도약 ── 기수 쪽 빛줄기 (심 + 바깥 빛) · 앞 고리 · 뒤로 흩어지는 줄기
        public static void Warp(Vector3 p, Vector3 f, float size, Color col, float time)
        {
            f = f.sqrMagnitude > 1e-6f ? f.normalized : Vector3.forward;
            Pal k = Of(Color.Lerp(new Color(0.4f, 0.8f, 1f), col, 0.12f));
            float len = size * 5.5f, px = FxKit.Px(p), w = Mathf.Clamp(size * 0.14f, 0.15f, 4f);
            Vector3 a = p - f * len, b = p + f * size * 0.7f;
            BeamLine.Play(a, b, Mathf.Max(w * 2.6f, 5f * px), A(k.Mid, 0.55f), A(k.Mid, 0f), time * 0.7f);
            BeamLine.Play(a, b, Mathf.Max(w, 2f * px), Color.white, A(k.Mid, 0f), time * 0.85f);
            float R = Mathf.Clamp(size * 0.75f, 1.2f, 60f);
            Quaternion q = Quaternion.LookRotation(f);
            FxPiece.Spawn(FxKit.Star, FxKit.AddFlat, p, Random.rotation, V(S(p, R * 2.4f, 10f)), V(S(p, R * 0.8f, 4f)), Color.white, A(k.Mid, 0f), 0.24f)?.Hold(0.35f);
            FxPiece.Spawn(FxKit.Ico, FxKit.AddSoft, p, Random.rotation, V(S(p, R * 0.5f, 4f)), V(S(p, R * 1.6f, 8f)), k.Hot, k.End, 0.32f)?.Ease(2.5f);
            for (int i = 0; i < 2; i++)
                FxPiece.Spawn(FxKit.Ring, FxKit.AddFlat, p - f * R * 0.7f * i, q, V(S(p, R * 0.35f, 3f)), V(S(p, R * (1.9f - 0.6f * i), 11f)), k.Hot, A(k.Mid, 0f), 0.45f)?.Ease(2.5f).Delay(i * 0.06f);
            Spikes(p, -f, 22f, FxPiece.Crowded ? 4 : 9, R * 4f, R * 1.1f, Color.white, k.End, 0.45f);
            if (!FxLight.Busy) FxLight.Pulse(p, k.Mid, 6f, size * 4f, Mathf.Max(0.3f, time));
        }

        // ── 광선 ── 바깥 빛 + 흰 심 (이어 쏘는 광선은 짧은 life로 계속 부름)
        public static void Beam(Vector3 from, Vector3 to, float width, Color c, float life)
        {
            Camera cam = FxKit.Cam;
            Vector3 ab = to - from, near = from;
            if (cam != null && ab.sqrMagnitude > 1e-6f) near = from + ab * Mathf.Clamp01(Vector3.Dot(cam.transform.position - from, ab) / ab.sqrMagnitude);
            float px = Mathf.Min(FxKit.Px(near), width * 1.5f);
            BeamLine.Play(from, to, Mathf.Max(width * 2.4f, 3f * px), A(c, 0.5f), A(c, 0f), life);
            BeamLine.Play(from, to, Mathf.Max(width * 0.9f, 1.4f * px), Color.Lerp(c, Color.white, 0.75f), A(c, 0f), life);
        }

        // ── 탄피 ── 3D 낮은 면 (황동 · 산탄은 붉은 몸) · 길이 1 · 앞 = +z
        public enum Case { Pistol, Rifle, Shotgun, Grenade }
        private static readonly Mesh[] cases = new Mesh[4];
        public static void Casing(Case kind, Vector3 p, Vector3 vel, float len)
        {
            FxPiece.Spawn(CaseMesh(kind), FxKit.AlphaSoft, p, Random.rotation, V(len), V(len), Color.white, new Color(1f, 1f, 1f, 0f), Random.Range(1.2f, 1.6f))?.Hold(0.8f).Move(vel, 0.1f).Spin(Random.onUnitSphere * Random.Range(500f, 1100f));
        }

        private static Mesh CaseMesh(Case kind)
        {
            int ix = (int)kind;
            if (cases[ix] != null) return cases[ix];
            Color br = new Color(0.98f, 0.76f, 0.34f), dk = new Color(0.55f, 0.38f, 0.14f), rd = new Color(0.82f, 0.18f, 0.14f), mouth = new Color(0.2f, 0.14f, 0.08f);
            var v = new List<Vector3>();
            var c = new List<Color>();
            var t = new List<int>();
            void Seg(float z0, float r0, float z1, float r1, Color q)
            {
                for (int i = 0; i < 6; i++)
                {
                    float a = i * Mathf.PI / 3f, b = (i + 1) * Mathf.PI / 3f;
                    int k = v.Count;
                    v.Add(new Vector3(Mathf.Cos(a) * r0, Mathf.Sin(a) * r0, z0)); v.Add(new Vector3(Mathf.Cos(b) * r0, Mathf.Sin(b) * r0, z0));
                    v.Add(new Vector3(Mathf.Cos(b) * r1, Mathf.Sin(b) * r1, z1)); v.Add(new Vector3(Mathf.Cos(a) * r1, Mathf.Sin(a) * r1, z1));
                    for (int j = 0; j < 4; j++) c.Add(q);
                    t.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
                }
            }
            float r = kind == Case.Rifle ? 0.14f : kind == Case.Shotgun ? 0.19f : 0.25f;
            Seg(-0.5f, 0f, -0.5f, r * 1.12f, dk);
            Seg(-0.5f, r * 1.12f, -0.42f, r * 1.12f, dk);
            if (kind == Case.Shotgun) { Seg(-0.42f, r, -0.14f, r, br); Seg(-0.14f, r, 0.5f, r, rd); Seg(0.5f, r, 0.46f, 0f, mouth); }
            else if (kind == Case.Rifle) { Seg(-0.42f, r, 0.2f, r * 0.94f, br); Seg(0.2f, r * 0.94f, 0.3f, r * 0.6f, br); Seg(0.3f, r * 0.6f, 0.5f, r * 0.6f, br); Seg(0.5f, r * 0.6f, 0.46f, 0f, mouth); }
            else { Seg(-0.42f, r, 0.5f, r, br); Seg(0.5f, r, 0.46f, 0f, mouth); }
            var uv = new Vector2[v.Count];
            for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(0.5f, 0.5f);
            var m = new Mesh { name = "FxCase" + kind, vertices = v.ToArray(), colors = c.ToArray(), uv = uv, triangles = t.ToArray() };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return cases[ix] = m;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { for (int i = 0; i < cases.Length; i++) cases[i] = null; mats.Clear(); cap = null; }

        // ── 재질 ── 색을 정한 더하기 재질 (분사 불꽃 · 늘 켜진 빛: 조각이 아니라 오브젝트에 붙이는 것)
        private static readonly Dictionary<Color, Material> mats = new Dictionary<Color, Material>();
        public static Material Glow(Color c)
        {
            if (mats.TryGetValue(c, out Material m) && m != null) return m;
            m = new Material(FxKit.AddFlat) { name = "DotGlow" };
            m.SetColor("_Color", c);
            return mats[c] = m;
        }

        // 무늬 있는 막 (방벽 · 돔): 밝기 = 켜지는 점 수. 재질마다 따로 (색을 바꿔 가며 씀 → "_Color")
        public static Material Film(Texture tex, bool facet = false)
        {
            var m = new Material(facet ? FxKit.AddSoft : FxKit.AddFlat) { name = "DotFilm" };
            if (tex != null) m.mainTexture = tex;
            m.renderQueue = 3005;
            return m;
        }

        // 앞으로 볼록한 방패 (반지름 1 · 앞 = +z): 가운데 성기고 테두리로 갈수록 빽빽한 각진 판
        private static Mesh cap;
        public static Mesh Cap
        {
            get
            {
                if (cap != null) return cap;
                float[] rad = { 0f, 0.42f, 0.78f, 0.94f, 1f }, z = { 0.3f, 0.25f, 0.11f, 0.03f, 0f }, al = { 0.16f, 0.2f, 0.42f, 1f, 1f };
                const int seg = 12;
                var v = new List<Vector3>();
                var c = new List<Color>();
                var t = new List<int>();
                Vector3 P(int r, int i) { float a = (i + (r % 2) * 0.5f) * Mathf.PI * 2f / seg; return new Vector3(Mathf.Cos(a) * rad[r], Mathf.Sin(a) * rad[r], z[r]); }
                void Tri(Vector3 a, float x, Vector3 b, float y, Vector3 d, float w)
                {
                    int k = v.Count;
                    v.Add(a); v.Add(b); v.Add(d);
                    c.Add(new Color(1f, 1f, 1f, x)); c.Add(new Color(1f, 1f, 1f, y)); c.Add(new Color(1f, 1f, 1f, w));
                    t.AddRange(new[] { k, k + 1, k + 2 });
                }
                for (int i = 0; i < seg; i++) Tri(P(0, 0), al[0], P(1, i), al[1], P(1, i + 1), al[1]);
                for (int r = 1; r < 4; r++)
                    for (int i = 0; i < seg; i++)
                    {
                        // 줄마다 반 칸씩 어긋난 삼각 띠
                        int o = r % 2 == 0 ? 0 : 1;
                        Tri(P(r, i), al[r], P(r + 1, i + o), al[r + 1], P(r, i + 1), al[r]);
                        Tri(P(r + 1, i + o), al[r + 1], P(r + 1, i + o + 1), al[r + 1], P(r, i + 1), al[r]);
                    }
                var uv = new Vector2[v.Count];
                for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(0.5f, 0.5f);
                cap = new Mesh { name = "FxCap", vertices = v.ToArray(), colors = c.ToArray(), uv = uv, triangles = t.ToArray() };
                cap.RecalculateNormals();
                cap.RecalculateBounds();
                return cap;
            }
        }
    }

    // v156 날아가는 빛 탄의 몸 (적 총탄·플라스마 · 플라스마 소총): 바깥 빛 + 흰 심 (각진 덩어리를 길게) · 멀어도 점 몇 개는 보이게 · 뒤로 빛 조각을 흘림
    [DefaultExecutionOrder(590)]
    public class DotShot : MonoBehaviour
    {
        private Transform outer, core;
        private float w, len, trail, next;
        private DotFx.Pal pal;

        public static DotShot Attach(GameObject go, float width, float length, Color c, float trailGap = 0f)
        {
            var s = go.AddComponent<DotShot>();
            s.w = width; s.len = length; s.trail = trailGap; s.pal = DotFx.Of(c);
            s.outer = s.Part("Glow", FxKit.AddSoft, s.pal.Mid);
            s.core = s.Part("Core", FxKit.AddFlat, Color.Lerp(s.pal.Hot, Color.white, 0.6f));
            s.LateUpdate();
            return s;
        }

        private Transform Part(string n, Material m, Color c)
        {
            var g = new GameObject(n);
            g.transform.SetParent(transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = FxKit.Ico;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            var b = new MaterialPropertyBlock();
            b.SetColor("_Color", c);
            r.SetPropertyBlock(b);
            return g.transform;
        }

        void LateUpdate()
        {
            float k = Mathf.Max(0.01f, transform.lossyScale.x), px = FxKit.Px(transform.position) / k;
            float ow = Mathf.Max(w, 2.6f * px), cw = Mathf.Max(w * 0.5f, 1.3f * px), l = Mathf.Max(len, 7f * px);
            outer.localScale = new Vector3(ow, ow, l);
            core.localScale = new Vector3(cw, cw, l * 0.72f);
            outer.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0, 5) * 36f);   // 매 프레임 각이 바뀌어 일렁임
            if (trail <= 0f || Time.time < next || FxPiece.Crowded) return;
            next = Time.time + trail;
            Vector3 p = transform.position - transform.forward * len * k * 0.4f;
            FxPiece.Spawn(FxKit.Ico, FxKit.AddSoft, p, Random.rotation, Vector3.one * FxKit.S(p, w * k * 0.9f, 2f), Vector3.one * FxKit.S(p, w * k * 0.2f, 1f), pal.Mid, pal.End, 0.22f)?.Move(Random.insideUnitSphere * w * k);
        }
    }
}
