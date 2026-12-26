using UnityEngine;

namespace ProjectN
{
    // 예전 2D 도트 그림 이름으로 부르는 이펙트를 같은 크기의 3D 도트 이펙트(DotFx)로 이어 줌 (v156)
    //  metersPerPixel = 예전 그림에서 도트 한 칸의 월드 크기
    //  v177 마지막 그림이던 표적 표시(Fx_reticle)는 화면 꺾쇠(GrayboxHUD.DrawFoeMarks)로 바꿈 → 그림 재생기는 없앰
    public static class PixelFx
    {
        public const string MuzzleFlash = "Fx_muzzle_flash", MuzzleSmoke = "Fx_muzzle_smoke", ShotgunFlash = "Fx_shotgun_flash", ShotgunSmoke = "Fx_shotgun_smoke",
                            Explosion = "Fx_shell_explosion", Hit = "Fx_hit", Flame = "Fx_flame", Puff = "Fx_puff", Splat = "Fx_splat",
                            Pop = "Fx_pop", Starburst = "Fx_starburst", Blast = "Fx_envy_blast", PlayerHit = "Fx_player_hit", SmokePx = "Fx_smoke_px";
        public static bool Unscaled;   // v088 출격 연출 동안 (시간이 멈춰도 실제 시간으로 재생)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Unscaled = false; }

        // 그림 이름 → 3D 도트 (숫자 = 예전 그림에서 그 부분이 차지하던 칸 수)
        public static void Play(string name, Vector3 p, Vector3 dir, float metersPerPixel, Transform follow = null, float speed = 1f,
                                float alpha = 1f, Color? tint = null, Vector3 vel = default, float life = 0f)
        {
            float m = metersPerPixel;
            speed = Mathf.Max(0.05f, speed);
            switch (name)
            {
                case MuzzleFlash: DotFx.Muzzle(p, dir, 26f * m, tint, follow); break;
                case ShotgunFlash: DotFx.Muzzle(p, dir, 34f * m, tint, follow, true); break;
                case MuzzleSmoke: DotFx.Smoke(p, vel, 15f * m, tint ?? GunSmoke, alpha, 0.55f); break;
                case ShotgunSmoke: DotFx.Smoke(p, vel, 24f * m, tint ?? GunSmoke, alpha, 0.7f); break;
                case Explosion: DotFx.Boom(p, 40f * m, tint); break;
                case Blast: DotFx.Boom(p, 48f * m, tint); break;
                case Hit: DotFx.Spark(p, dir, 48f * m, tint, 4, follow); break;
                case PlayerHit: DotFx.Spark(p, dir, 48f * m, tint, 5, follow); break;
                case Flame: DotFx.Flame(p, dir, 30f * m, tint); break;
                case SmokePx: DotFx.Smoke(p, vel, 15f * m, tint ?? Color.white, alpha, 0.9f / speed); break;
                case Pop: DotFx.Pop(p, 16f * m, tint); break;
                case Starburst: DotFx.Flash(p, 32f * m, tint, follow); break;
                default: DotFx.Smoke(p, vel, 40f * m, tint ?? Color.white, alpha, life > 0f ? life : 0.75f / speed); break;
            }
        }
        private static readonly Color GunSmoke = new Color(0.68f, 0.68f, 0.7f, 0.8f);
    }
}
