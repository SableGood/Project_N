using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectN
{
    // v003 시점 두 가지 (V로 전환, 0.3초 부드럽게 넘어감)
    //  - 전술 뷰: 플레이어 뒤 바깥쪽 멀리에서 플레이어 너머 정거장을 봄. 플레이어는 늘 화면 가운데
    //            (플레이어가 WASD로 정거장 주위를 돌면 정거장이 돌아가 보임). 마우스 커서 보임. 휠로 확대·축소
    //  - 1인칭: 플레이어 눈. 처음엔 바깥(데브리 오는 쪽)을 봄. 마우스 잠금, 마우스로 시점 (Esc 풀기, 클릭 다시 잠금)
    public class OrbitCamera : MonoBehaviour
    {
        [Header("전술 뷰")]
        public float viewDistance = 55f;    // 플레이어에서 카메라까지 (시작값)
        public float minDistance = 25f, maxDistance = 100f;
        public float zoomStep = 0.85f;      // 휠 한 칸에 거리 ×0.85 (확대) / ÷0.85 (축소)
        public float viewLift = 0.12f;      // 살짝 위에서 (거리 대비)
        [Header("1인칭")]
        public float sensitivity = 0.1f;
        [Header("전환")]
        public float blendTime = 0.3f;

        public bool FirstPerson { get; private set; }
        public Camera Cam => cam;
        public Vector3 GunTip => FirstPerson && fpTip != null ? fpTip.position
            : (player != null ? player.transform.TransformPoint(new Vector3(0.38f, 0.1f, 0.65f)) : transform.position);

        private TetherPlayer player;
        private Transform focus;
        private Renderer[] body;
        private float fpYaw, fpPitch;
        private Camera cam;
        private GameObject fpGun;
        private Transform fpTip;
        private Vector3 blendFromPos;
        private Quaternion blendFromRot;
        private float blendFromFov, blendT = 1f;
        private float dist, distTarget;

        public void Init(TetherPlayer p, Transform stationRoot)
        {
            player = p;
            focus = stationRoot;
            body = p.GetComponentsInChildren<Renderer>();
        }

        void Awake()
        {
            cam = GetComponent<Camera>();
            dist = distTarget = viewDistance;
            fpGun = GB.Prim(PrimitiveType.Cube, "FPGun", transform, new Vector3(0.2f, -0.19f, 0.5f), new Vector3(0.07f, 0.09f, 0.4f), GB.Lit(new Color(0.25f, 0.27f, 0.3f)), default, false);
            GB.Prim(PrimitiveType.Cube, "FPGunStripe", fpGun.transform, new Vector3(0f, 0.55f, 0.1f), new Vector3(0.6f, 0.15f, 0.5f), GB.Lit(new Color(0.95f, 0.55f, 0.15f)), default, false);
            fpTip = new GameObject("FPGunTip").transform;
            fpTip.SetParent(transform, false);
            fpTip.localPosition = new Vector3(0.2f, -0.18f, 0.72f);
            fpGun.SetActive(false);
        }

        void Start() { SetLock(false); }

        private static void SetLock(bool on)
        {
            Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !on;
        }

        void LateUpdate()
        {
            if (GB.Pressed(Key.V)) SetFirstPerson(!FirstPerson);
            if (player == null || focus == null) return;

            Vector3 p = player.transform.position;
            Vector3 n = (p - focus.position).normalized;
            Vector3 pos;
            Quaternion rot;
            float fov;
            if (FirstPerson)
            {
                if (GB.Pressed(Key.Escape)) SetLock(false);
                else if (!GB.Locked && GB.LMBDown) SetLock(true);
                if (GB.Locked)
                {
                    Vector2 d = GB.MouseDelta;
                    fpYaw += d.x * sensitivity;
                    fpPitch = Mathf.Clamp(fpPitch - d.y * sensitivity, -85f, 85f);
                }
                rot = Quaternion.Euler(fpPitch, fpYaw, 0f);
                pos = p + n * 0.55f;   // 머리는 바깥쪽
                fov = 75f;
            }
            else
            {
                float s = GB.Scroll;
                if (s != 0f) distTarget = Mathf.Clamp(distTarget * (s > 0f ? zoomStep : 1f / zoomStep), minDistance, maxDistance);
                dist = Mathf.Lerp(dist, distTarget, 1f - Mathf.Exp(-14f * Time.deltaTime));   // 짧게 따라감 (관성 없음)

                Quaternion fr = player.Frame;
                Vector3 up = fr * Vector3.up;
                pos = p + n * dist + up * (dist * viewLift);
                rot = Quaternion.LookRotation(p - pos, up);
                fov = 50f;
            }

            if (blendT < 1f)
            {
                blendT = Mathf.Min(1f, blendT + Time.deltaTime / Mathf.Max(0.01f, blendTime));
                float e = Mathf.SmoothStep(0f, 1f, blendT);
                transform.SetPositionAndRotation(Vector3.Lerp(blendFromPos, pos, e), Quaternion.Slerp(blendFromRot, rot, e));
                cam.fieldOfView = Mathf.Lerp(blendFromFov, fov, e);
            }
            else
            {
                transform.SetPositionAndRotation(pos, rot);
                cam.fieldOfView = fov;
            }
        }

        private void SetFirstPerson(bool on)
        {
            blendFromPos = transform.position;
            blendFromRot = transform.rotation;
            blendFromFov = cam.fieldOfView;
            blendT = 0f;
            FirstPerson = on;
            if (on)
            {
                // 바깥(정거장 반대쪽)을 보며 시작
                Vector3 n = player != null && focus != null ? (player.transform.position - focus.position).normalized : Vector3.forward;
                fpYaw = Mathf.Atan2(n.x, n.z) * Mathf.Rad2Deg;
                fpPitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(n.y, -1f, 1f)) * Mathf.Rad2Deg, -85f, 85f);
                SetLock(true);
            }
            else SetLock(false);
            fpGun.SetActive(on);
            if (body != null) foreach (Renderer r in body) if (r != null) r.enabled = !on;
        }
    }
}
