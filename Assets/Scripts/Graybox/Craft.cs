using UnityEngine;

namespace ProjectN
{
    // v100 조종할 수 있는 기체의 공통 바탕 (HERO01 = HeroShip · 함재기 = FighterShip)
    //  HangarModule (격납고 · 직접 조종 · 호위) · OrbitCamera (조종 시점) · GrayboxHUD (조종 HUD)가 이것만 봄
    public abstract class Craft : MonoBehaviour
    {
        public FighterDef Def { get; protected set; }
        // 무장 자리 (기체 기준) · 앞 고정 무장 둘 · 미사일 레일 둘
        public Vector3 GunL { get; protected set; } = new Vector3(-4f, 0f, 6f);
        public Vector3 GunR { get; protected set; } = new Vector3(4f, 0f, 6f);
        public Vector3 RailL { get; protected set; } = new Vector3(-6f, 0f, 0f);
        public Vector3 RailR { get; protected set; } = new Vector3(6f, 0f, 0f);
        public Transform TurretYaw { get; protected set; }
        public Transform TurretPitch { get; protected set; }
        public virtual float Radius => 4.5f;               // 정거장에 부딪히는 공 반지름
        public virtual bool HasTurret => TurretYaw != null;   // 터렛 = 조준점으로 돌며 쏨 · 아니면 기수 고정 무장
        public virtual string Title => Def != null ? Def.Name : "HERO01";

        public abstract Vector3 Eye { get; }             // 1인칭 조종석 (세상 좌표)
        public abstract void Thrust(float k);            // 0 = 대기 · 1 = 순항 · 2 = 부스트
        public abstract void SetHidden(bool on);         // 이 화면에서만 숨김 (조종석)
        public virtual void Rcs(Vector3 push, float yaw, float dt) { }
        public virtual bool AimTurret(Vector3 world, float dt) => false;
        public virtual void StowTurret(float dt) { }
        public virtual Vector3 TurretForward => TurretPitch != null ? TurretPitch.forward : transform.forward;
        public virtual Transform Muzzle(int i) => transform;
        // v102 출격 연출용: 분사구 (기체 기준 자리 xyz + 반지름 w) · 자세 제어 분사 자리 · 바닥에서 가운데까지 높이
        public abstract Vector4[] Nozzles { get; }
        public abstract Vector3[] RcsPoints { get; }
        public abstract float SeatLift { get; }
        public virtual void SetBay(float open01) { }   // v102 무장창 문 (Delta: 평소 닫힘 · 쏠 때 열림)

        // v102 고른 기체 (code = null이면 모함 우주선 탭의 출격 기체) · HERO01 = 결합 상태
        public static Craft Spawn(Vector3 pos, Quaternion rot, string code = null)
        {
            FighterDef d = code != null ? Fighters.Of(code) : Fighters.Selected;
            if (d != null && d.Code != Fighters.Hero && d.Ready)
            {
                FighterShip f = FighterShip.Spawn(d, pos, rot);
                if (f != null) return f;
            }
            return HeroShip.Spawn(pos, rot, true);
        }
    }
}
