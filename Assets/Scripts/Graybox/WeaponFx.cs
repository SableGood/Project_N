using UnityEngine;

namespace ProjectN
{
    // 보조 장비 · 함재기 · 드론 · 개인 화기가 쓰는 사격 연출 묶음
    //  v154 요격 모듈은 InterceptorFx로 옮김 · v156 여기 남은 것도 대형 포탑과 같은 3D 도트로 (DotFx · TracerFx · BeamLine)
    public static class WeaponFx
    {
        public const float Scale = 1.6f;   // Project_D보다 카메라가 멀어 이펙트를 키움

        // 총구 화염 + 사격 소리 · mul = 화염 크기 배율
        public static void Flash(FireStyle style, Transform muzzle, Vector3 dir, float mul = 1f)
        {
            if (muzzle == null) return;
            Vector3 p = muzzle.position;
            Sfx.Turret(style, p);   // v052 포탑 사격 소리 (같은 묶음은 최소 간격·동시 수 제한)
            float size = (style == FireStyle.Smg || style == FireStyle.Minigun ? 0.65f : style == FireStyle.Grenade || style == FireStyle.Mortar || style == FireStyle.Sniper || style == FireStyle.Rail ? 1.1f : 0.85f) * mul * Scale;
            DotFx.Muzzle(p, dir, size, style == FireStyle.Rail ? InterceptorFx.Cyan : (Color?)null, muzzle, style == FireStyle.Shotgun);
        }

        // 날아가는 탄 (그림만 · 맞은 자리 불꽃은 부르는 쪽) · tracer = 굵고 밝은 예광탄
        public static void Bullet(FireStyle style, Vector3 from, Vector3 to, bool tracer = false)
        {
            float k = style == FireStyle.Smg || style == FireStyle.Minigun ? 0.4f : style == FireStyle.Shotgun ? 0.36f : style == FireStyle.Sniper ? 0.8f : 0.55f;
            var s = new TracerFx.Spec { From = from, To = to, Bright = tracer, K = k, KP = 0.5f };
            if (style == FireStyle.Smg || style == FireStyle.Minigun) TracerFx.Fire(s, 420f, 9f * k, 0.24f * k, new Color(0.96f, 1f, 0.8f), new Color(0.55f, 0.9f, 0.3f));   // 작은 총 = 연두 (예전 색 규칙)
            else if (style == FireStyle.Sniper) TracerFx.Fire(s, 700f, 14f * k, 0.3f * k, Color.white, new Color(0.45f, 0.8f, 1f));
            else TurretFx.GatlingTracer(s);
        }

        // 광선
        public static void Beam(Vector3 from, Vector3 to, float width, Color c, float life) => DotFx.Beam(from, to, width * Scale * 0.5f, c, life);

        public static void Explosion(Vector3 pos, float radius)
        {
            Sfx.At("exp.small", pos, Mathf.Clamp(radius / 4f, 0.5f, 1.2f));   // v052
            DotFx.Boom(pos, radius * 0.95f);
        }

        // 맞은 자리 불꽃 (dir = 탄이 날아온 방향 → 불티는 쏜 쪽으로 튐). 크기는 맞은 것 크기만큼
        public static void HitSpark(Vector3 pos, Vector3 dir, float size = 1f, Color? tint = null)
        {
            float k = size < 1f ? Mathf.Max(0.4f, size) : Mathf.Lerp(1f, 2.4f, Mathf.InverseLerp(1f, 10f, size));
            DotFx.Spark(pos, -dir, k, tint);
        }
    }

    // 탄피 (1인칭 배출구 · 산탄총 드럼) → DotFx.Casing (3D 낮은 면 · 돌며 떠가다 점점이 사라짐)
    public static class CasingFx
    {
        public enum Kind { Pistol, Rifle, Shotgun, Grenade }
        public static void Spawn(Kind kind, Vector3 pos, Vector3 vel, float size) => DotFx.Casing((DotFx.Case)(int)kind, pos, vel, size);
    }
}
