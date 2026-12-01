using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectN
{
    // v003 플레이어: 정거장을 둘러싼 구면 위를 도는 이동 (생명선에 묶인 채 정거장 주위를 빙 돎)
    //  - 전술 뷰: 플레이어는 화면 가운데 고정, WASD로 돌면 정거장이 돌아가 보임. 좌클릭(구획): 수리
    //  - 1인칭: 바깥을 보고 쏨. WASD는 보는 방향 기준으로 같은 구면 위를 이동. 좌클릭: 사격
    //  - 관성 없음 (0.1초 안에 멈춤). 생명선은 에어록에 묶인 연출
    [RequireComponent(typeof(Rigidbody))]
    public class TetherPlayer : MonoBehaviour
    {
        [Header("궤도 이동")]
        public float orbitRadius = 26f;
        public float orbitSpeed = 70f;   // 도/초
        [Header("사격 (1인칭)")]
        public float fireRate = 9f;
        public float bulletDamage = 12f;
        [Header("수리 (전술 뷰)")]
        public float repairRate = 45f;
        public float repairRange = 32f;   // 궤도 반지름 26m 기준: 그 구획 쪽으로 돌아가면 닿는 거리

        public Quaternion Frame => frame;   // 전술 뷰 기준: Frame*back = 정거장에서 플레이어 쪽(바깥), Frame*up = 화면 위
        public StationSection RepairTarget { get; private set; }
        public bool Repairing { get; private set; }
        public bool RepairTooFar { get; private set; }
        public int Kills { get; private set; }
        public float Speed => tanVel.magnitude;
        public Vector3 BackPoint => transform.TransformPoint(new Vector3(0f, 0.25f, -0.55f));

        private Rigidbody rb;
        private OrbitCamera cam;
        private Station station;
        private LineRenderer rope, beam;
        private float nextFire;
        private Quaternion frame = Quaternion.identity;
        private Vector3 tanVel;
        private const int RopePoints = 24;

        public void Init(OrbitCamera c, Station s)
        {
            cam = c;
            station = s;
            Vector3 n = transform.position - s.transform.position;
            n = n.sqrMagnitude > 0.01f ? n.normalized : Vector3.back;
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, n);
            if (up.sqrMagnitude < 0.01f) up = Vector3.forward;
            frame = Quaternion.LookRotation(-n, up.normalized);
            transform.SetPositionAndRotation(s.transform.position + n * orbitRadius, frame);
        }

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rope = NewLine("Lifeline", 0.08f, GB.Unlit(new Color(1f, 0.62f, 0.2f)));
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
            if (station.Dead) return;
            if (cam.FirstPerson)
            {
                if (GB.Locked && GB.LMB && Time.time >= nextFire) Fire();
            }
            else if (GB.LMB) TryRepair();
        }

        void FixedUpdate()
        {
            if (cam == null || station == null) return;
            float dt = Time.fixedDeltaTime;
            Vector3 c = station.transform.position;
            Vector3 n = (rb.position - c).normalized;

            float ix = (GB.Held(Key.D) ? 1f : 0f) - (GB.Held(Key.A) ? 1f : 0f);
            float iz = (GB.Held(Key.W) ? 1f : 0f) - (GB.Held(Key.S) ? 1f : 0f);
            Vector3 f, r;
            if (cam.FirstPerson)
            {
                f = Vector3.ProjectOnPlane(cam.transform.forward, n);
                r = Vector3.ProjectOnPlane(cam.transform.right, n);
                if (f.sqrMagnitude < 1e-4f) f = Vector3.Cross(r, n);   // 정거장(또는 바깥)을 똑바로 볼 때
            }
            else
            {
                f = frame * Vector3.up;
                r = frame * Vector3.right;
            }
            Vector3 want = f.normalized * iz + r.normalized * ix;
            if (want.sqrMagnitude > 1f) want.Normalize();
            float linSpeed = orbitSpeed * Mathf.Deg2Rad * orbitRadius;
            tanVel = Vector3.MoveTowards(tanVel, want * linSpeed, linSpeed * 12f * dt);
            tanVel = Vector3.ProjectOnPlane(tanVel, n);

            Vector3 n2 = (rb.position + tanVel * dt - c).normalized;
            Vector3 up = Vector3.ProjectOnPlane(frame * Vector3.up, n2);   // 화면 위 방향을 이어 받음 (극점을 지나도 뒤집히지 않게)
            if (up.sqrMagnitude < 1e-4f) up = Vector3.ProjectOnPlane(frame * Vector3.forward, n2);
            frame = Quaternion.LookRotation(-n2, up.normalized);
            rb.MovePosition(c + n2 * orbitRadius);

            Quaternion face = frame;   // 전술 뷰: 정거장을 보고 등(OR-10N)이 카메라 쪽
            if (cam.FirstPerson)
            {
                Vector3 look = Vector3.ProjectOnPlane(cam.transform.forward, n2);
                if (look.sqrMagnitude > 1e-4f) face = Quaternion.LookRotation(look, n2);
            }
            rb.MoveRotation(face);
        }

        void LateUpdate()
        {
            if (station == null) return;
            DrawLifeline();
            beam.enabled = Repairing;
        }

        // 천천히 흔들리며 휜 생명선 (2차 베지어)
        private void DrawLifeline()
        {
            Vector3 a = station.TetherAnchor.position, b = BackPoint;
            Vector3 ab = b - a;
            float dist = ab.magnitude;
            Vector3 dir = dist > 0.001f ? ab / dist : Vector3.forward;
            Vector3 side = Vector3.Cross(dir, Vector3.up);
            if (side.sqrMagnitude < 0.01f) side = Vector3.Cross(dir, Vector3.right);
            side.Normalize();
            Vector3 sag = Quaternion.AngleAxis(Mathf.Sin(Time.time * 0.7f) * 50f, dir) * side;
            Vector3 ctrl = (a + b) * 0.5f + sag * (dist * 0.12f + 0.3f);
            for (int i = 0; i < RopePoints; i++)
            {
                float t = i / (RopePoints - 1f);
                float u = 1f - t;
                rope.SetPosition(i, u * u * a + 2f * u * t * ctrl + t * t * b);
            }
        }

        private void TryRepair()
        {
            if (Mouse.current == null) return;
            Vector2 mp = Mouse.current.position.ReadValue();
            // 카메라가 낮은 해상도 텍스처에 그리므로 화면 좌표 대신 비율(뷰포트)로 레이를 만듦
            Ray ray = cam.Cam.ViewportPointToRay(new Vector3(mp.x / Screen.width, mp.y / Screen.height, 0f));
            if (!Physics.Raycast(ray, out RaycastHit hit, 600f, GB.StationMask, QueryTriggerInteraction.Ignore)) return;
            StationSection sec = hit.collider.GetComponentInParent<StationSection>();
            if (sec == null || sec.State == SectionState.Lost) return;
            RepairTarget = sec;
            if ((hit.point - rb.position).sqrMagnitude > repairRange * repairRange) { RepairTooFar = true; return; }
            if (!sec.Repair(repairRate * Time.deltaTime)) return;
            Repairing = true;
            beam.SetPosition(0, cam.GunTip);
            beam.SetPosition(1, hit.point);
        }

        private void Fire()
        {
            nextFire = Time.time + 1f / fireRate;
            Transform c = cam.transform;
            Vector3 end = c.position + c.forward * 150f;
            if (Physics.Raycast(c.position, c.forward, out RaycastHit hit, 150f, GB.ShootMask, QueryTriggerInteraction.Ignore))
            {
                end = hit.point;
                Debris d = hit.collider.GetComponentInParent<Debris>();
                if (d != null && d.Hit(bulletDamage)) Kills++;
            }
            GrayboxFx.Line(cam.GunTip, end, new Color(1f, 0.85f, 0.4f), 0.05f, 0.05f);
        }
    }
}
