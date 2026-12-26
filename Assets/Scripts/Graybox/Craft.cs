using System.Collections.Generic;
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
        public virtual float Radius => 4.5f;               // 크기 어림 (적 탄·데브리 맞음 · 스킬 둘레) — v121부터 정거장 충돌은 HullBox
        public virtual bool HasTurret => TurretYaw != null;   // 터렛 = 조준점으로 돌며 쏨 · 아니면 기수 고정 무장
        public virtual string Title => Def != null ? Def.Name : "HERO01";

        public virtual bool PilotVisible => false;      // v167 유리 캐노피가 있어 밖에서 조종사가 보임
        public abstract Vector3 Eye { get; }             // 1인칭 조종석 (세상 좌표)

        // v121 정거장 충돌 = 기체 모양에 맞춘 상자 (기체 기준 가운데 · 반 크기) — 사용자: 크기에 비해 충돌이 크고 정거장에 내려앉거나 다가가기 어려움
        //  예전 = 날개폭 기준 공 하나 (ForwardSwept 반지름 5m인데 실제 두께는 3m → 위아래로 3.5m씩 떠 있었음)
        //  상자 = 모델 범위 × (0.88 · 0.9 · 0.92) (날개 끝·기수가 가늘어서 조금 안으로) · 함재기 = 모델 크기 · 그 밖 = 처음 쓸 때 메시 범위로
        protected bool hullReady;
        protected Vector3 hullCenter, hullHalf;
        private BoxCollider hullBox;
        public Vector3 HullCenter { get { EnsureHull(); return hullCenter; } }
        public Vector3 HullHalf { get { EnsureHull(); return hullHalf; } }
        protected static readonly Vector3 HullTrim = new Vector3(0.88f, 0.9f, 0.92f);

        protected virtual void EnsureHull()
        {
            if (hullReady) return;
            hullReady = true;
            Bounds b = default;
            bool any = false;
            Matrix4x4 w2l = transform.worldToLocalMatrix;
            foreach (MeshFilter mf in GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                Renderer r = mf.GetComponent<Renderer>();
                Material mat = r != null ? r.sharedMaterial : null;
                string sh = mat != null && mat.shader != null ? mat.shader.name : "";
                if (sh.Contains("FxGlow") || sh.Contains("Additive") || sh.Contains("Particle")) continue;   // 불꽃·빛 조각 빼고
                Bounds mb = mf.sharedMesh.bounds;
                Matrix4x4 m = w2l * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                    Vector3 q = m.MultiplyPoint3x4(c);
                    if (!any) { b = new Bounds(q, Vector3.zero); any = true; }
                    else b.Encapsulate(q);
                }
            }
            if (!any) b = new Bounds(Vector3.zero, Vector3.one * Radius * 2f);
            hullCenter = b.center;
            hullHalf = Vector3.Max(Vector3.Scale(b.extents, HullTrim), Vector3.one * 0.8f);
        }

        // 겹침 풀기용 충돌체 (Physics.ComputePenetration) — 트리거 · Ignore Raycast 층이라 사격·조준·데브리에는 안 걸림
        public BoxCollider HullBox
        {
            get
            {
                if (hullBox != null) return hullBox;
                EnsureHull();
                var go = new GameObject("HullBox");
                go.layer = 2;   // Ignore Raycast
                go.transform.SetParent(transform, false);
                hullBox = go.AddComponent<BoxCollider>();
                hullBox.isTrigger = true;
                hullBox.center = hullCenter;
                hullBox.size = hullHalf * 2f;
                return hullBox;
            }
        }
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

        // v117 애프터버너: 분사구 자리 (T.forward = 뿜는 쪽 · 가변 추진기와 함께 돎) · R = 분사구 반지름 (가로 · 세로, 슬릿은 납작) · 분사 색
        public struct NozzleMount { public Transform T; public Vector2 R; }
        protected List<NozzleMount> mounts;
        public virtual List<NozzleMount> NozzleMounts
        {
            get
            {
                if (mounts != null) return mounts;
                mounts = new List<NozzleMount>();
                foreach (Vector4 n in Nozzles)
                {
                    var t = new GameObject("NozzleMount").transform;
                    t.SetParent(transform, false);
                    t.localPosition = new Vector3(n.x, n.y, n.z);
                    t.localRotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
                    mounts.Add(new NozzleMount { T = t, R = new Vector2(n.w, n.w) });
                }
                return mounts;
            }
        }
        public virtual Color EngineCol => new Color(1f, 0.6f, 0.2f);   // 주황 (HERO01 분사구 = 호박색)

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
