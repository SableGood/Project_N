using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectN
{
    // 플레이어 (생명선에 묶인 채 정거장 주위에서 움직임)
    //  - 전술 뷰: 정거장을 둘러싼 구면 위를 돎. 플레이어는 화면 가운데 고정, WASD로 돌면 정거장이 돌아가 보임
    //            좌클릭: 모듈(또는 빈 자리) 선택 → 선택 창에서 건설·업그레이드·해체. 누르고 있으면 수리. Esc: 선택 해제
    //  - 1인칭: 자유 이동. WASD 앞뒤좌우(보는 방향 기준 수평), Space 위·Ctrl 아래. 정거장은 뚫지 않고 미끄러짐. 좌클릭: 사격
    //            숫자 1~6: 무장 교체 (WP01~06, Weapons.cs), R: 재장전. 슈트 내구도 0이면 생명선 회수(전술 뷰로, 잠깐 1인칭 불가)
    //            전술 뷰로 돌아가면 구면 반지름으로 부드럽게 돌아감
    //  - 관성 없음 (0.1초 안에 멈춤). 생명선은 에어록에 묶인 연출
    [RequireComponent(typeof(Rigidbody))]
    public class TetherPlayer : MonoBehaviour
    {
        [Header("궤도 이동")]
        public float orbitRadius = 26f;
        public float orbitSpeed = 70f;   // 도/초
        [Header("1인칭 자유 이동")]
        public float fpSpeed = 10f;
        public float maxRange = 70f;     // 정거장 중심에서 이만큼까지 (생명선 길이)
        [Header("슈트 (1인칭 피격)")]
        public float suitRegen = 8f;          // 마지막 피격 4초 뒤부터 초당 회복
        public float recallLock = 6f;         // 생명선 회수 뒤 1인칭 불가 시간
        [Header("수리 (전술 뷰)")]
        public float repairRate = 45f;
        public float repairRange = 32f;   // 궤도 반지름 26m 기준: 그 구획 쪽으로 돌아가면 닿는 거리

        public Quaternion Frame => frame;   // 전술 뷰 기준: Frame*back = 정거장에서 플레이어 쪽(바깥), Frame*up = 화면 위
        public StationSection RepairTarget { get; private set; }
        public bool Repairing { get; private set; }
        public bool RepairTooFar { get; private set; }
        public int Kills { get; private set; }
        public ModuleSlot Selected { get; set; }
        public float LastHitTime { get; private set; } = -99f;    // 1인칭 명중 표시
        public float LastKillTime { get; private set; } = -99f;
        public float LastFriendlyHitTime { get; private set; } = -99f;   // 아군 모듈을 맞힘 (파괴 시험)
        public static bool FpAimValid { get; private set; }   // 1인칭 조준점 (요격 '공중 지원 요청'이 씀)
        public static Vector3 FpAim { get; private set; }
        public static TetherPlayer Main { get; private set; }   // 적(침투병·미사일)이 노리는 플레이어

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { FpAimValid = false; FpAim = Vector3.zero; Main = null; }

        // ── 무장 (1인칭) ──
        public WeaponDef Weapon => WeaponDefs.All[weaponIndex];
        public int WeaponIndex => weaponIndex;
        public int Ammo(int i) => ammo[i];
        public bool Reloading => reloading;
        public float Reload01 => reloading ? 1f - Mathf.Clamp01((reloadEnd - Time.time) / Mathf.Max(0.01f, Weapon.Reload)) : 0f;
        public float Charge01 => charging ? Mathf.Clamp01((Time.time - chargeStart) / Mathf.Max(0.01f, Weapon.Charge)) : 0f;
        public float Gauge => gauge;
        public bool Overheated => overheat;
        public float LastWeakHitTime { get; private set; } = -99f;
        public float LastRepairShotTime { get; private set; } = -99f;
        // v024 탄 퍼짐(원뿔 반각, 도) — 조준점도 이 값으로 벌어짐 · 조준선에 걸린 것 (조준점 색·수리 표시·표식 대상)
        public float SpreadNow => Mathf.Max(Weapon.SpreadBase, bloom);
        public Debris AimDebris { get; private set; }
        public StationSection AimSection { get; private set; }
        public float AimDist { get; private set; } = 999f;
        public Vector3 Velocity => tanVel;
        // ── 슈트 ──
        public const float SuitMax = 100f;
        public float SuitHp { get; private set; } = SuitMax;
        public float LastSuitHitTime { get; private set; } = -99f;
        public Vector3 LastSuitHitFrom { get; private set; }
        public int Recalls { get; private set; }

        private int weaponIndex;
        private readonly int[] ammo = new int[WeaponDefs.All.Length];
        private int burst, shotCount;          // 연사 수(손을 떼면 처음부터) · 예광탄 세기
        private float lastShotTime = -99f, bloom;
        private bool reloading, charging, overheat;
        private float reloadEnd, chargeStart, gauge = 100f, gaugeIdleAt;
        public float Speed => tanVel.magnitude;
        // v016 확장: 정거장이 커지면 궤도 반지름·생명선·수리 거리가 따라 늘어남
        private float OrbitR => station != null ? Mathf.Max(orbitRadius, station.Extent + 9f) : orbitRadius;
        private float RangeR => station != null ? Mathf.Max(maxRange, station.Extent + 45f) : maxRange;
        public Vector3 BackPoint => Anim != null ? Anim.BackPoint : transform.TransformPoint(new Vector3(0f, 0.05f, -0.3f));   // v036 배낭 아래 회색 받침 (생명선 연결) · v041 몸 움직임을 따라감
        public PlayerAnim Anim { get; set; }   // v041 3인칭 움직임 (PlayerAnim이 스스로 등록)
        public bool FirstPerson => cam != null && cam.FirstPerson;
        public float MoveSpeedMax => FirstPerson ? fpSpeed : OrbitSpeedNow * Mathf.Deg2Rad * OrbitR;   // 지금 시점의 최고 이동 속도 (m/s)
        // v044 전술 뷰 공전 속도: 카메라를 가까이 당길수록 느리게 (25m 40°/초 → 100m 이상 70°/초) — 가까이서 건설·수리할 때 화면 쏠림을 줄임
        public float OrbitSpeedNow => cam != null ? orbitSpeed * Mathf.Lerp(40f / 70f, 1f, Mathf.InverseLerp(25f, 100f, cam.Distance)) : orbitSpeed;
        public Vector3 RepairPoint { get; private set; }   // 수리 빔이 닿은 곳 (3인칭 오른팔이 가리킴)
        public Vector3 HandTip => Anim != null && Anim.HasArms ? Anim.HandR : transform.TransformPoint(new Vector3(0.38f, 0.1f, 0.65f));   // 3인칭 수리 빔 시작점

        private Rigidbody rb;
        private OrbitCamera cam;
        private Station station;
        private LineRenderer rope, beam;
        private float nextFire;
        private bool pressOnUi;
        // v027 전술 뷰: 허공 좌클릭 끌기 = 정거장 둘레로 시점 회전 (WASD 공전과 같은 길)
        private const float DragDegPerPx = 0.22f;
        private bool dragView;
        private float dragPx;
        private Vector3 dragMove;
        private Quaternion frame = Quaternion.identity;
        private Vector3 tanVel;
        private float radius;
        private bool wasFirstPerson;
        private const int RopePoints = 32;

        public void Init(OrbitCamera c, Station s)
        {
            cam = c;
            station = s;
            Main = this;
            for (int i = 0; i < ammo.Length && i < WeaponDefs.All.Length; i++) ammo[i] = WeaponDefs.All[i].Mag;
            Vector3 n = transform.position - s.transform.position;
            n = n.sqrMagnitude > 0.01f ? n.normalized : Vector3.back;
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, n);
            if (up.sqrMagnitude < 0.01f) up = Vector3.forward;
            frame = Quaternion.LookRotation(-n, up.normalized);
            radius = orbitRadius;
            transform.SetPositionAndRotation(s.transform.position + n * orbitRadius, frame);
        }

        // 지금 자리 기준으로 전술 뷰 방향을 다시 잡음 (화면 위 = 세상 위에 가깝게)
        private void ResetFrame()
        {
            Vector3 n = rb.position - station.transform.position;
            n = n.sqrMagnitude > 0.01f ? n.normalized : Vector3.back;
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, n);
            if (up.sqrMagnitude < 0.01f) up = Vector3.forward;
            frame = Quaternion.LookRotation(-n, up.normalized);
            radius = (rb.position - station.transform.position).magnitude;
        }

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rope = NewLine("Lifeline", 0.1f, GB.Unlit(new Color(1f, 0.62f, 0.2f)));
            rope.positionCount = RopePoints;
            rope.enabled = true;
            beam = NewLine("RepairBeam", 0.1f, GB.Unlit(new Color(0.4f, 1f, 0.55f)));
        }

        private static LineRenderer NewLine(string name, float width, Material m)
        {
            var lr = new GameObject(name).AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.startWidth = lr.endWidth = width;
            lr.sharedMaterial = m;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;
            return lr;
        }

        void Update()
        {
            if (station == null || cam == null) return;
            Repairing = false;
            RepairTooFar = false;
            RepairTarget = null;
            FpAimValid = false;
            AimDebris = null;
            AimSection = null;
            AimDist = 999f;
            if (station.Dead || GrayboxHUD.Paused) return;
            if (Time.time - LastSuitHitTime > 4f) SuitHp = Mathf.Min(SuitMax, SuitHp + suitRegen * Time.deltaTime);
            UpdateWeapon(cam.FirstPerson);
            if (cam.FirstPerson)
            {
                Transform ct = cam.transform;
                if (Physics.Raycast(ct.position, ct.forward, out RaycastHit ah, 200f, GB.ShootMask, QueryTriggerInteraction.Ignore))
                {
                    FpAim = ah.point;
                    AimDist = ah.distance;
                    AimDebris = ah.collider.GetComponentInParent<Debris>();
                    if (AimDebris == null) AimSection = SectionOf(ah.collider);
                }
                else FpAim = ct.position + ct.forward * 100f;
                FpAimValid = true;
            }
            else
            {
                if (GB.LMBDown)
                {
                    pressOnUi = GrayboxHUD.PointerOverUi;   // 선택 창 위에서 누른 건 창 버튼 몫
                    dragView = false;
                    if (!pressOnUi && !Select()) { dragView = true; dragPx = 0f; }   // v027 허공을 누름 → 끌면 시점 회전, 그냥 떼면 선택 해제
                }
                if (GB.LMB && !pressOnUi)
                {
                    if (!dragView) TryRepair();
                    else
                    {
                        Vector2 d = GB.MouseDelta;
                        dragPx += d.magnitude;
                        if (dragPx > 4f)
                        {
                            // 세상을 잡아 끄는 느낌: 마우스를 오른쪽으로 끌면 정거장이 오른쪽으로 돎 (= 내가 왼쪽으로 돎)
                            float k = DragDegPerPx * Mathf.Deg2Rad * radius;
                            dragMove += (frame * Vector3.right) * (-d.x * k) + (frame * Vector3.up) * (-d.y * k);
                        }
                    }
                }
                else if (dragView)
                {
                    if (dragPx <= 4f) Selected = null;
                    dragView = false;
                }
            }
        }

        void FixedUpdate()
        {
            if (cam == null || station == null) return;
            float dt = Time.fixedDeltaTime;
            Vector3 c = station.transform.position;

            float ix = (GB.Held(Key.D) ? 1f : 0f) - (GB.Held(Key.A) ? 1f : 0f);
            float iz = (GB.Held(Key.W) ? 1f : 0f) - (GB.Held(Key.S) ? 1f : 0f);
            if (cam.FirstPerson) { FreeMove(dt, c, ix, iz); wasFirstPerson = true; dragMove = Vector3.zero; return; }
            if (wasFirstPerson) { wasFirstPerson = false; ResetFrame(); }

            Vector3 n = (rb.position - c).normalized;
            Vector3 f = frame * Vector3.up, r = frame * Vector3.right;
            Vector3 want = f.normalized * iz + r.normalized * ix;
            if (want.sqrMagnitude > 1f) want.Normalize();
            float linSpeed = OrbitSpeedNow * Mathf.Deg2Rad * OrbitR;
            tanVel = Vector3.MoveTowards(tanVel, want * linSpeed, linSpeed * 12f * dt);
            tanVel = Vector3.ProjectOnPlane(tanVel, n);

            Vector3 n2 = (rb.position + tanVel * dt + dragMove - c).normalized;   // v027 허공 끌기 회전도 같이
            dragMove = Vector3.zero;
            Vector3 up = Vector3.ProjectOnPlane(frame * Vector3.up, n2);   // 화면 위 방향을 이어 받음 (극점을 지나도 뒤집히지 않게)
            if (up.sqrMagnitude < 1e-4f) up = Vector3.ProjectOnPlane(frame * Vector3.forward, n2);
            frame = Quaternion.LookRotation(-n2, up.normalized);
            radius = Mathf.MoveTowards(radius, OrbitR, 40f * dt);   // 1인칭에서 돌아오면 구면으로 부드럽게
            rb.MovePosition(c + n2 * radius);
            rb.MoveRotation(frame);   // 전술 뷰: 정거장을 보고 등(OR-10N)이 카메라 쪽
        }

        // 1인칭 자유 이동: 보는 방향 기준 수평 WASD + Space/Ctrl 위·아래, 관성 없음
        private void FreeMove(float dt, Vector3 c, float ix, float iz)
        {
            float iy = (GB.Held(Key.Space) ? 1f : 0f) - (GB.Held(Key.LeftCtrl) || GB.Held(Key.RightCtrl) ? 1f : 0f);
            Vector3 fwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.ProjectOnPlane(cam.transform.up, Vector3.up);   // 똑바로 위·아래를 볼 때
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 want = fwd * iz + right * ix + Vector3.up * iy;
            if (want.sqrMagnitude > 1f) want.Normalize();
            tanVel = Vector3.MoveTowards(tanVel, want * fpSpeed, fpSpeed * 12f * dt);

            Vector3 next = rb.position + Slide(rb.position, tanVel * dt);
            Vector3 off = next - c;
            if (off.magnitude > RangeR) next = c + off.normalized * RangeR;   // 생명선 길이까지
            Quaternion rot = Quaternion.LookRotation(fwd, Vector3.up);
            next = Depenetrate(next, rot);   // v031 흔들리는 모듈이 파고들거나 비벼도 통과하지 않게 밀어냄
            rb.MovePosition(next);
            rb.MoveRotation(rot);
        }

        // v031 몸(캡슐 충돌체)이 정거장 안에 들어가 있으면 바깥으로 밀어냄. 미끄러짐(Slide)은 이미 겹친 면을 못 봐서
        //  (대기권 진입 때 모듈이 흔들려 파고들거나, 면에 비비며 조금씩 들어가면) 통과해 버리던 것을 막음
        private static readonly Collider[] nearCols = new Collider[24];
        private Collider bodyCol;

        private Vector3 Depenetrate(Vector3 pos, Quaternion rot)
        {
            if (bodyCol == null) bodyCol = GetComponent<Collider>();
            if (bodyCol == null) return pos;
            for (int it = 0; it < 3; it++)
            {
                int n = Physics.OverlapSphereNonAlloc(pos, 1.4f, nearCols, GB.StationMask, QueryTriggerInteraction.Ignore);
                bool moved = false;
                for (int i = 0; i < n; i++)
                {
                    Collider o = nearCols[i];
                    if (o == null || o == bodyCol || !o.enabled) continue;
                    if (Physics.ComputePenetration(bodyCol, pos, rot, o, o.transform.position, o.transform.rotation, out Vector3 d, out float dist) && dist > 0.001f)
                    {
                        pos += d * (dist + 0.01f);
                        moved = true;
                    }
                }
                if (!moved) break;
            }
            return pos;
        }

        // 정거장에 부딪히면 그 면을 따라 미끄러짐 (운동학 몸체라 직접 막음)
        private static Vector3 Slide(Vector3 pos, Vector3 delta)
        {
            const float rad = 0.45f, skin = 0.05f;
            Vector3 moved = Vector3.zero;
            for (int i = 0; i < 2 && delta.sqrMagnitude > 1e-8f; i++)
            {
                float dist = delta.magnitude;
                Vector3 dir = delta / dist;
                if (!Physics.SphereCast(pos + moved, rad, dir, out RaycastHit hit, dist + skin, GB.StationMask, QueryTriggerInteraction.Ignore))
                    return moved + delta;
                float step = Mathf.Max(0f, hit.distance - skin);
                moved += dir * step;
                delta = Vector3.ProjectOnPlane(dir * (dist - step), hit.normal);
            }
            return moved;
        }

        void LateUpdate()
        {
            if (station == null) return;
            DrawLifeline();
            beam.enabled = Repairing;
            if (!cam.FirstPerson && Selected != null) SelectOutline.Draw(Selected, cam.Cam);   // v027 고른 모듈 연두 테두리
        }

        // 천천히 흔들리며 휜 생명선 (2차 베지어)
        // v035 생명선: 마디 줄 물리 (베를레 적분, 무중력). 늘어나지 않고 느슨하면 휘어 떠다님, 플레이어가 움직이면 끌려가며 출렁임
        //  - 길이 = 거리 × 1.15 + 1.5m: 멀어지면 바로 풀리고, 가까워지면 초당 4m씩 감김 (감개)
        //  - 정거장 겉면에 걸리면 밀려나 면을 따라 감김 (마디마다 반지름 12cm)
        private Vector3[] rp, rpPrev, guide;
        private float ropeLen, guideW;
        private static readonly Collider[] ropeCols = new Collider[8];
        private const float RopeR = 0.12f;

        // v041 전술 뷰: 플레이어가 정거장 둘레를 빠르게(초당 30m 넘게) 돌아 줄이 채찍처럼 휘둘려 금방 엉킴 →
        //  줄이 갈 '모양'(에어록에서 바깥으로 나와 정거장 둘레를 따라 플레이어까지 도는 호)을 만들어 마디를 그쪽으로 천천히 당기고 더 빨리 멈추게.
        //  모양 위로 느린 출렁임을 얹어 살아 있게. 1인칭은 예전 그대로 (시점을 바꾸면 0.5초에 걸쳐 섞임)
        private float BuildGuide(Vector3 a, Vector3 b, int n)
        {
            if (guide == null || guide.Length != n) guide = new Vector3[n];
            Vector3 c = station.transform.position;
            Vector3 da = a - c, db = b - c;
            float ra = Mathf.Max(0.5f, da.magnitude), rb = Mathf.Max(0.5f, db.magnitude);
            da /= ra; db /= rb;
            float clear = station.Extent + 2f;   // 모듈 끝보다 2m 바깥으로 돎
            Vector3 chord = b - a;
            Vector3 side = Vector3.Cross(chord, (a + b) * 0.5f - c);
            side = side.sqrMagnitude > 1e-4f ? side.normalized : Vector3.up;
            float tt = Time.time, len = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f);
                Vector3 dir = Vector3.Slerp(da, db, t);
                float r = Mathf.Lerp(ra, rb, t);
                r += Mathf.Max(0f, clear - r) * Mathf.SmoothStep(0f, 1f, t / 0.3f);
                float hump = Mathf.Sin(t * Mathf.PI);
                Vector3 g = c + dir * r
                    + side * (hump * 0.8f * Mathf.Sin(tt * 0.6f + t * 2.2f))
                    + dir * (hump * 0.5f * Mathf.Sin(tt * 0.43f + t * 1.7f));
                if (i == 0) g = a;
                else if (i == n - 1) g = b;
                guide[i] = g;
                if (i > 0) len += Vector3.Distance(guide[i - 1], g);
            }
            return len;
        }

        private void DrawLifeline()
        {
            Vector3 a = station.TetherAnchor.position, b = BackPoint;
            int n = RopePoints;
            float dist = Vector3.Distance(a, b);
            float want = Mathf.Max(3f, dist * 1.15f + 1.5f);
            float rawDt = Mathf.Min(Time.deltaTime, 1f / 30f);
            guideW = Mathf.MoveTowards(guideW, cam.FirstPerson ? 0f : 1f, rawDt * 2f);
            if (guideW > 0f)
            {
                float gl = BuildGuide(a, b, n);
                want = Mathf.Lerp(want, Mathf.Max(want, gl * 1.06f + 0.8f), guideW);
            }
            if (rp == null)
            {
                rp = new Vector3[n];
                rpPrev = new Vector3[n];
                for (int i = 0; i < n; i++) rp[i] = rpPrev[i] = guideW > 0f ? guide[i] : Vector3.Lerp(a, b, i / (n - 1f));
                ropeLen = want;
            }
            float dt = rawDt;
            if (dt > 0f)
            {
                ropeLen = want > ropeLen ? want : Mathf.MoveTowards(ropeLen, want, 4f * dt);
                float seg = ropeLen / (n - 1);
                float keep = Mathf.Lerp(0.985f, 0.86f, guideW);   // 조금씩 멈춤 (전술 뷰는 더 빨리)
                float pull = guideW * (1f - Mathf.Exp(-4f * dt));
                for (int i = 1; i < n - 1; i++)
                {
                    Vector3 v = (rp[i] - rpPrev[i]) * keep;
                    rpPrev[i] = rp[i];
                    rp[i] += v;
                    if (pull > 0f)
                    {
                        Vector3 d = (guide[i] - rp[i]) * pull;   // 모양 쪽으로 (속도로 남지 않게 직전 자리도 같이 옮김)
                        rp[i] += d;
                        rpPrev[i] += d * 0.7f;
                    }
                }
                rp[0] = a;
                rp[n - 1] = b;
                for (int it = 0; it < 16; it++)
                {
                    for (int i = 0; i < n - 1; i++)
                    {
                        Vector3 d = rp[i + 1] - rp[i];
                        float len = d.magnitude;
                        if (len <= seg || len < 1e-5f) continue;   // 늘어나지만 않게 (느슨하면 그대로)
                        Vector3 fix = d * ((len - seg) / len);
                        if (i == 0) rp[i + 1] -= fix;
                        else if (i + 1 == n - 1) rp[i] += fix;
                        else { rp[i] += fix * 0.5f; rp[i + 1] -= fix * 0.5f; }
                    }
                    if ((it & 3) == 3) for (int i = 1; i < n - 1; i++) RopeCollide(i);
                }
            }
            for (int i = 0; i < n; i++) rope.SetPosition(i, rp[i]);
        }

        private void RopeCollide(int i)
        {
            Vector3 p = rp[i];
            int c = Physics.OverlapSphereNonAlloc(p, RopeR, ropeCols, GB.StationMask, QueryTriggerInteraction.Ignore);
            for (int k = 0; k < c; k++)
            {
                Collider col = ropeCols[k];
                if (col == null || (col is MeshCollider mc && !mc.convex)) continue;
                Vector3 cp = col.ClosestPoint(p);
                Vector3 d = p - cp;
                float m = d.magnitude;
                if (m < 1e-4f) { p = rpPrev[i]; continue; }   // 안으로 파고듦 → 직전 자리로
                if (m < RopeR) p = cp + d / m * RopeR;
            }
            rp[i] = p;
        }

        // 카메라가 낮은 해상도 텍스처에 그리므로 화면 좌표 대신 비율(뷰포트)로 레이를 만듦
        private bool MouseRay(out Ray ray)
        {
            ray = default;
            if (Mouse.current == null) return false;
            Vector2 mp = Mouse.current.position.ReadValue();
            ray = cam.Cam.ViewportPointToRay(new Vector3(mp.x / Screen.width, mp.y / Screen.height, 0f));
            return true;
        }

        // 모듈이나 빈 자리(트리거)를 누르면 선택, 빈 곳을 누르면 해제
        //  v027 정거장을 맞혔으면 true (빈 곳은 바로 해제하지 않고 끌기인지 볼 때까지 둠)
        private bool Select()
        {
            if (!MouseRay(out Ray ray)) return false;
            if (!Physics.Raycast(ray, out RaycastHit hit, 600f, GB.StationMask, QueryTriggerInteraction.Collide)) return false;
            Selected = hit.collider.GetComponentInParent<ModuleSlot>();
            return true;
        }

        private void TryRepair()
        {
            if (!MouseRay(out Ray ray)) return;
            if (!Physics.Raycast(ray, out RaycastHit hit, 600f, GB.StationMask, QueryTriggerInteraction.Ignore)) return;
            StationSection sec = hit.collider.GetComponentInParent<StationSection>();
            if (sec == null || sec.State == SectionState.Lost || !sec.Damaged) return;   // 멀쩡한 모듈은 선택만
            RepairTarget = sec;
            float rr = Mathf.Max(repairRange, OrbitR * 1.23f);
            if ((hit.point - rb.position).sqrMagnitude > rr * rr) { RepairTooFar = true; return; }
            if (!sec.Repair(repairRate * Time.deltaTime)) return;
            Repairing = true;
            RepairPoint = hit.point;
            beam.SetPosition(0, cam.GunTip);
            beam.SetPosition(1, hit.point);
        }

        // ── 슈트 피격 (침투병 소총탄 PR01, 미사일 PR02 폭발) ──
        public void TakeHit(float dmg, Vector3 from)
        {
            if (station == null || station.Dead || GrayboxHUD.Paused) return;
            SuitHp -= dmg;
            LastSuitHitTime = Time.time;
            LastSuitHitFrom = from;
            if (SuitHp > 0f) return;
            // 생명선 회수: 전술 뷰로 끌려가고 잠깐 1인칭 불가, 슈트는 다시 가득
            SuitHp = SuitMax;
            Recalls++;
            if (cam != null) cam.ForceTactical(recallLock);
        }

        // ── 무장: 교체·재장전·발사 (게이지는 늘 회복) ──
        private void UpdateWeapon(bool fp)
        {
            float now = Time.time;
            WeaponDef cutter = WeaponDefs.Cutter;
            if (now >= gaugeIdleAt) gauge = Mathf.Min(cutter.Gauge, gauge + cutter.GaugeRegen * Time.deltaTime);
            if (overheat && gauge >= cutter.Gauge) overheat = false;
            WeaponDef w = Weapon;
            bloom = w.SpreadRecover > 0f ? Mathf.Max(w.SpreadBase, bloom - w.SpreadRecover * Time.deltaTime) : w.SpreadBase;
            if (reloading && now >= reloadEnd) { reloading = false; ammo[weaponIndex] = w.Mag; }
            if (!fp) { charging = false; return; }

            for (int i = 0; i < WeaponDefs.All.Length && i < 9; i++)
                if (i != weaponIndex && GB.Pressed((Key)((int)Key.Digit1 + i))) { Switch(i); w = Weapon; }
            if (GB.Pressed(Key.R)) StartReload();
            // v039 우클릭 보조 사격 (WP06 공중 폭발탄): 누르고 있으면 AltRate로 연사, 한 발에 탄 AltCost발
            if (w.AltRate > 0f && GB.Locked && GB.RMB && !GB.LMB)
            {
                charging = false;
                if (reloading || now < nextFire) return;
                if (ammo[weaponIndex] < w.AltCost) { StartReload(); return; }
                nextFire = now + 1f / w.AltRate;
                FireAirburst(w);
                cam.Recoil(w);
                cam.Recoil(w);   // 묵직하게 (반동 두 번 몫)
                cam.FireFx(w);
                for (int i = 0; i < w.AltCost; i++) Consume(w);
                return;
            }
            if (!GB.Locked || !GB.LMB) { charging = false; return; }

            switch (w.Kind)
            {
                case WeaponKind.Rail:   // 누르고 0.8초 차지 → 발사 (떼면 취소)
                    if (reloading || now < nextFire) break;
                    if (ammo[weaponIndex] <= 0) { StartReload(); break; }
                    if (!charging) { charging = true; chargeStart = now; }
                    if (now - chargeStart < w.Charge) break;
                    charging = false;
                    FireRail(w);
                    cam.Recoil(w);
                    cam.FireFx(w);
                    Consume(w);
                    nextFire = now + Mathf.Max(0f, w.Interval - w.Charge);
                    break;
                case WeaponKind.Cutter:   // 게이지 100 = 5초 연속, 바닥나면 가득 찰 때까지 과열
                {
                    if (overheat || now < nextFire) break;
                    nextFire = now + w.Interval;
                    float cost = w.Gauge / (w.GaugeTime * w.Rate);
                    FireCutter(w);
                    if (LastRepairShotTime >= now) cost *= 1f - w.RepairGaugeSave;   // v042 아군 수리 땐 게이지를 덜 씀 (10초 연속)
                    gauge -= cost;
                    gaugeIdleAt = now + 0.6f;
                    if (gauge <= 0f) { gauge = 0f; overheat = true; }
                    cam.Recoil(w);
                    break;
                }
                default:
                    if (reloading || now < nextFire) break;
                    if (ammo[weaponIndex] <= 0) { StartReload(); break; }
                    nextFire = now + w.Interval;
                    if (w.Kind == WeaponKind.Pellets) FirePellets(w);
                    else FireHitscan(w);
                    cam.Recoil(w);
                    cam.FireFx(w);
                    Consume(w);
                    break;
            }
        }

        public float SwitchDelay { get; private set; } = 0.25f;   // v042 마지막 무기 교체 시간 (플레어가 끼면 0.15초)

        private void Switch(int i)
        {
            SwitchDelay = Mathf.Min(Weapon.SwitchTime, WeaponDefs.All[i].SwitchTime);
            weaponIndex = i;
            reloading = false;
            charging = false;
            bloom = WeaponDefs.All[i].SpreadBase;
            burst = 0;
            nextFire = Mathf.Max(nextFire, Time.time + SwitchDelay);
            if (Weapon.Mag > 0 && ammo[i] <= 0) StartReload();
        }

        private void StartReload()
        {
            WeaponDef w = Weapon;
            if (w.Mag <= 0 || reloading || ammo[weaponIndex] >= w.Mag) return;
            reloading = true;
            charging = false;
            reloadEnd = Time.time + w.Reload;
        }

        private void Consume(WeaponDef w)
        {
            if (w.Mag <= 0) return;
            ammo[weaponIndex] = Mathf.Max(0, ammo[weaponIndex] - 1);
            if (ammo[weaponIndex] == 0) StartReload();
        }

        // v024: 지금 퍼짐(원뿔 반각) 안에서 방향 하나 — 실제 탄과 조준점이 같은 값을 씀
        private Vector3 SpreadDir(float half)
        {
            Transform c = cam.transform;
            if (half <= 0f) return c.forward;
            Vector2 r = Random.insideUnitCircle * half;
            return Quaternion.AngleAxis(r.x, c.up) * Quaternion.AngleAxis(r.y, c.right) * c.forward;
        }

        // 한 발 쏜 뒤 퍼짐이 늘어남 (SpreadLateFrom발째부터 크게). 잠깐 멈추면 연사 수는 처음부터
        private void Bloom(WeaponDef w)
        {
            float now = Time.time;
            if (now - lastShotTime > w.Interval * 1.6f) burst = 0;
            lastShotTime = now;
            burst++;
            shotCount++;
            float step = w.SpreadLateFrom > 0 && burst >= w.SpreadLateFrom ? w.SpreadStepLate : w.SpreadStep;
            bloom = Mathf.Min(Mathf.Max(w.SpreadMax, w.SpreadBase), Mathf.Max(bloom, w.SpreadBase) + step);
        }

        private void FireHitscan(WeaponDef w)
        {
            Vector3 end = Shot(w, SpreadDir(SpreadNow), w.Damage, w.KnockSpeed);
            Bloom(w);
            bool flare = w.Kind == WeaponKind.Flare;
            if (w.TracerEvery > 0)
            {
                bool tr = shotCount % w.TracerEvery == 0;   // N발마다 예광탄
                cam.Tracer(end, tr ? w.TracerAlt : w.Tracer, 0.004f, tr ? 0.06f : 0.03f, tr ? 0.08f : 0.04f);
            }
            else cam.Tracer(end, w.Tracer, 0.004f, flare ? 0.09f : 0.05f, flare ? 0.14f : 0.05f);
            if (flare) PixelFx.Play(PixelFx.Pop, end, Vector3.zero, 0.03f, null, 1f, 1f, w.Tracer);
        }

        // 산탄: 지금 퍼짐(기본 반각 9° = 부채꼴 18°, 쏘면 +1.5°) 안 6발, 대상 하나가 다 맞으면 넉백 9 m/s
        private void FirePellets(WeaponDef w)
        {
            float half = SpreadNow;
            for (int i = 0; i < w.Pellets; i++)
            {
                Vector3 end = Shot(w, SpreadDir(half), w.Damage, w.KnockSpeed / Mathf.Max(1, w.Pellets));
                cam.Tracer(end, w.Tracer, 0.003f, 0.03f, 0.05f);
            }
            Bloom(w);
        }

        // 레일건: 일직선 관통 (지날 때마다 -20%), 정거장에 닿으면 멈춤
        private void FireRail(WeaponDef w)
        {
            Transform c = cam.transform;
            Vector3 from = c.position, dir = c.forward, end = from + dir * w.Range;
            RaycastHit[] hits = Physics.RaycastAll(from, dir, w.Range, GB.ShootMask, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            float dmg = w.Damage;
            var done = new System.Collections.Generic.HashSet<Debris>();
            foreach (RaycastHit h in hits)
            {
                Debris d = h.collider.GetComponentInParent<Debris>();
                if (d == null) { Apply(w, h, dmg, dir, 0f); end = h.point; break; }
                if (!done.Add(d)) continue;
                Apply(w, h, dmg, dir, 0f);
                dmg *= 1f - w.PierceFalloff;
            }
            // v041 더 굵고 오래 남는 빔 + 맞은 곳 충격파
            //  v042 빔을 감던 번개(꺾인 선)는 뺌 → 직선 궤적을 따라 고리가 줄지어 생겼다 앞쪽부터 사라짐 (코일 가속의 흔적)
            cam.Tracer(end, w.Tracer, 0.014f, 0.42f, 0.34f);                                    // 빛 번짐
            cam.Tracer(end, Color.Lerp(w.Tracer, Color.white, 0.6f), 0.007f, 0.12f, 0.24f);     // 심
            Vector3 s0 = from + dir * 3f;   // 고리는 눈앞을 가리지 않게 3m 앞부터
            float bl = Vector3.Dot(end - s0, dir);
            if (bl > 1f)
            {
                int rings = Mathf.Clamp(Mathf.RoundToInt(bl / 4f), 2, 14);
                Color rc = Color.Lerp(w.Tracer, Color.white, 0.3f);
                for (int i = 0; i < rings; i++)
                {
                    float t = (i + 0.5f) / rings;
                    GrayboxFx.Ring(s0 + dir * (bl * t), dir, Mathf.Lerp(0.32f, 0.14f, t), rc, 0.03f, Mathf.Lerp(0.26f, 0.12f, t));
                }
            }
            PixelFx.Play(PixelFx.Starburst, end, Vector3.zero, 0.03f, null, 1.2f, 1f, w.Tracer);
            GrayboxFx.Ring(end, -dir, 0.9f, Color.Lerp(w.Tracer, Color.white, 0.4f), 0.06f, 0.14f);
        }

        // v039 WP06 우클릭: 스마트 시한 신관 공중 폭발탄 (거리측정기 연동)
        //  조준선을 따라가다 표적에 맞거나 가까이(반경의 80% + 크기 절반) 지나면 그 자리, 정거장 겉면이면 1m 앞, 아무것도 없으면 사거리 끝에서 터짐
        private void FireAirburst(WeaponDef w)
        {
            Transform c = cam.transform;
            Vector3 from = c.position, dir = c.forward;
            float burstT = w.Range;
            Debris direct = null;
            if (Physics.Raycast(from, dir, out RaycastHit hit, w.Range, GB.ShootMask, QueryTriggerInteraction.Ignore))
            {
                direct = hit.collider.GetComponentInParent<Debris>();
                burstT = direct != null ? hit.distance : Mathf.Max(0.5f, hit.distance - 1f);
            }
            float near = w.AltRadius * 0.8f;
            foreach (Debris d in Debris.All)
            {
                if (d == null || d == direct || d.Hp01 <= 0f) continue;
                Vector3 o = d.transform.position - from;
                float t = Vector3.Dot(o, dir);
                if (t <= 1f || t >= burstT) continue;
                float rr = near + d.Size * 0.5f;
                if ((o - dir * t).sqrMagnitude > rr * rr) continue;
                burstT = t;
                direct = d;
            }
            Vector3 at = from + dir * burstT;
            Bloom(w);
            cam.Tracer(at, w.TracerAlt, 0.005f, 0.07f, 0.1f);
            AirburstShell.Launch(cam.GunTip, at, w, direct, this);
        }

        // 공중 폭발탄이 맞힘 (명중 표시 · 처치 수)
        public void AltHit(bool kill)
        {
            LastHitTime = Time.time;
            if (kill) { Kills++; LastKillTime = Time.time; }
        }

        private void FireCutter(WeaponDef w)
        {
            Vector3 end = Shot(w, cam.transform.forward, w.Damage, 0f);
            cam.Tracer(end, Time.time - LastRepairShotTime < 0.05f ? new Color(0.4f, 1f, 0.55f) : w.Tracer, 0.006f, 0.08f, w.Interval * 1.1f);
        }

        // 레이 하나. 맞은 곳 반환
        private Vector3 Shot(WeaponDef w, Vector3 dir, float dmg, float knock)
        {
            Vector3 from = cam.transform.position;
            if (!Physics.Raycast(from, dir, out RaycastHit hit, w.Range, GB.ShootMask, QueryTriggerInteraction.Ignore)) return from + dir * w.Range;
            Apply(w, hit, dmg * w.Falloff(hit.distance), dir, knock);   // v042 회전 산탄총 14~28m 감쇄
            return hit.point;
        }

        // 맞은 것: 데브리·적(약점·부위)·적 투사체 / 아군 모듈 (오사 배율, 절단기는 수리)
        private void Apply(WeaponDef w, RaycastHit hit, float dmg, Vector3 dir, float knock)
        {
            Debris d = hit.collider.GetComponentInParent<Debris>();
            if (d != null)
            {
                LastHitTime = Time.time;
                if (hit.collider.GetComponent<Weakpoint>() != null) LastWeakHitTime = Time.time;
                WeaponFx.HitSpark(hit.point, dir, 0.6f);   // v027 Project_D 몹 피격 도트 (1인칭은 가까워 작게)
                Debris.FpHitting = true;   // v042 표식 보너스 1인칭 몫(+20%)
                bool killed = d.HitFp(dmg, hit.collider, cam.transform.position, w);
                Debris.FpHitting = false;
                if (killed) { Kills++; LastKillTime = Time.time; return; }
                if (knock > 0f) d.Knock(dir * knock);
                if (w.SuppressSlow > 0f) d.SlowFor(w.SuppressSlow, w.SuppressTime);
                if (w.BurnDps > 0f && d.Kind == TargetKind.Enemy) d.Burn(w.BurnDps, w.BurnTime);
                if (w.MarkBonus > 0f) d.Mark(w.MarkBonus, w.MarkTime);
                return;
            }
            // v028 큰 잔해: 맞으면 밀림 (물리 몸체) · v043 판재 잔해는 깎여 부서짐
            WreckBurn wreck = hit.collider.GetComponentInParent<WreckBurn>();
            if (wreck != null)
            {
                WeaponFx.HitSpark(hit.point, dir, 0.6f);
                if (wreck.IsPlate) { LastHitTime = Time.time; wreck.HitPlate(dmg, hit.point, dir); return; }
                if (hit.rigidbody != null && !hit.rigidbody.isKinematic)
                    hit.rigidbody.AddForceAtPosition(dir * Mathf.Clamp(dmg * 0.05f, 0.2f, 6f), hit.point, ForceMode.Impulse);
                return;
            }
            // 아군 정거장 (연결관·빈 자리 뼈대는 그 자리 모듈, 비었으면 코어)
            StationSection sec = SectionOf(hit.collider);
            if (sec == null || sec.State == SectionState.Lost) return;
            if (w.RepairHps > 0f)
            {
                if (sec.Repair(w.RepairHps * w.Interval)) LastRepairShotTime = Time.time;
                return;
            }
            if (w.FriendlyMul <= 0f) return;
            sec.Damage(dmg * w.FriendlyMul, hit.point, dir, 0.5f);
            LastHitTime = LastFriendlyHitTime = Time.time;
        }

        // 맞은 콜라이더 → 아군 모듈 (연결관·빈 자리 뼈대는 그 자리 모듈, 비었으면 코어)
        private static StationSection SectionOf(Collider col)
        {
            StationSection sec = col.GetComponentInParent<StationSection>();
            if (sec != null) return sec.State == SectionState.Lost ? null : sec;   // v028 떨어져 나간 잔해는 아군 모듈 아님
            ModuleSlot slot = col.GetComponentInParent<ModuleSlot>();
            return slot != null ? (slot.Module != null ? slot.Module : slot.Station.Core) : null;
        }
    }

    // v027 고른 모듈 테두리 (Project_D 포탑 선택 TowerOutline의 X-Ray 외곽선): 연두색, 가려져도 보임.
    //  모듈 렌더러들을 매 프레임 그 자리 그대로 두 번 그림 (스텐실 표시 → 바깥 테두리). 오브젝트를 만들지 않아 정거장 실루엣(StationWire) 복제에 안 섞임
    //  멀리 뻗은 채집관·흡입구는 뺌 (480m 관에 테두리가 생기고 중심이 틀어짐)
    public static class SelectOutline
    {
        public static Color Color = new Color(198f / 255f, 231f / 255f, 167f / 255f, 1f);   // v028 #C6E7A7 (전술 뷰 선택 네모와 같은 색)
        public static float WidthPx = 1.5f;   // 도트 렌더 텍스처 픽셀
        private static Material mask, edge;
        private static bool tried;
        private static ModuleSlot lastSlot;
        private static StationSection lastModule;
        private static float nextScan;
        private static readonly List<MeshRenderer> rs = new List<MeshRenderer>();
        private static readonly List<Mesh> ms = new List<Mesh>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { tried = false; mask = edge = null; lastSlot = null; lastModule = null; rs.Clear(); ms.Clear(); }

        public static void Draw(ModuleSlot slot, Camera cam)
        {
            if (slot == null || cam == null) return;
            if (!tried)
            {
                tried = true;
                Shader sm = Resources.Load<Shader>("Shaders/OutlineMask"), se = Resources.Load<Shader>("Shaders/OutlineEdge");
                if (sm != null && se != null && sm.isSupported && se.isSupported)
                {
                    mask = new Material(sm) { name = "OutlineMask (runtime)" };
                    edge = new Material(se) { name = "OutlineEdge (runtime)" };
                }
                else Debug.LogWarning("[SelectOutline] Resources/Shaders/OutlineMask·OutlineEdge 셰이더가 없거나 지원 안 됨");
            }
            if (mask == null) return;
            if (slot != lastSlot || slot.Module != lastModule || Time.time >= nextScan) Scan(slot);
            if (rs.Count == 0) return;

            Bounds b = default;
            bool any = false;
            for (int i = 0; i < rs.Count; i++)
            {
                if (rs[i] == null || !rs[i].enabled || !rs[i].gameObject.activeInHierarchy) continue;
                if (!any) { b = rs[i].bounds; any = true; } else b.Encapsulate(rs[i].bounds);
            }
            if (!any) return;
            edge.SetColor("_Color", Color);
            edge.SetFloat("_Width", WidthPx);
            edge.SetVector("_Center", b.center);
            var pm = new RenderParams(mask) { camera = cam, layer = GB.StationLayer, shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off, receiveShadows = false };
            var pe = new RenderParams(edge) { camera = cam, layer = GB.StationLayer, shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off, receiveShadows = false };
            for (int i = 0; i < rs.Count; i++)
            {
                MeshRenderer r = rs[i];
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || ms[i] == null) continue;
                Matrix4x4 m = r.localToWorldMatrix;
                for (int s = 0; s < ms[i].subMeshCount; s++)
                {
                    Graphics.RenderMesh(pm, ms[i], s, m);
                    Graphics.RenderMesh(pe, ms[i], s, m);
                }
            }
        }

        private static void Scan(ModuleSlot slot)
        {
            lastSlot = slot;
            lastModule = slot.Module;
            nextScan = Time.time + 0.5f;
            rs.Clear();
            ms.Clear();
            Transform root = slot.Module != null ? slot.Module.transform : slot.transform;
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (r == null || r.gameObject.layer != GB.StationLayer) continue;
                string n = r.name;
                if (n == "CollectorPipe" || n == "Scoop" || n == "Flame" || n.StartsWith("Crack") || n.StartsWith("Smoke")) continue;
                if (r.GetComponent<NoTint>() != null) continue;   // v028 추진기 화염 판 등 (모듈 몸이 아님)
                MeshFilter f = r.GetComponent<MeshFilter>();
                if (f == null || f.sharedMesh == null) continue;
                rs.Add(r);
                ms.Add(f.sharedMesh);
            }
        }
    }
}
