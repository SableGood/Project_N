using UnityEngine;

namespace ProjectN
{
    // 척추 보조 AI OR-10N (그레이박스). 게임 시스템 보조 역할만 (스토리에는 관여하지 않음)
    //  - 등: 척추 프레임 + LED 5칸(지금은 융합로 코어 내구도, 나중에 체력·산소·추진제) + 생명선 윈치
    //  - 어깨 센서 암: 가장 가까이 다가오는 위협 쪽으로 찰칵 꺾임, 렌즈 색 초록/노랑/빨강 (폭풍 경고 땐 폭풍 방향)
    //  - 1인칭에선 안 보임 (몸과 함께 숨김, 대사 자막만)
    //  - 대사: 사건마다 건조한 한 줄 (v057 화면 왼쪽 교신 창에서 초상화와 함께 말함 · Comms 대기열)
    public class Companion : MonoBehaviour
    {
        public const string DisplayName = "OR-10N";
        public static Companion Main { get; private set; }   // v052 경고·추천 (침투병 등이 부름)

        // v052 급한 경고 · v057 OR-10N 교신 '경고'로
        public static void Warn(string text)
        {
            if (Main != null) Main.Say(text, 5f, CommsKind.Alert);
            else Comms.Say(text, CommsKind.Alert, 5f);
        }

        public string Line { get; private set; } = "";
        public float LineTime { get; private set; } = -99f;
        public float LineDuration { get; private set; } = 4.5f;

        private static readonly string[] IdleLines =
        {
            "외부 기온 영하 210도. 비공식 권장 조치: 따뜻한 음료 섭취. 현재 보이저-7 내 재고: 0.",
        };

        private TetherPlayer player;
        private OrbitCamera cam;
        private Station station;
        private DebrisSpawner spawner;
        private Transform arm;
        private PlayerModel.Rig orion;   // v036 오리온 관절 (있으면 팔·머리를 움직임)
        private Renderer lens;
        private readonly Renderer[] spine = new Renderer[5];
        private Material green, yellow, red, off;
        private Vector3 threatDir = Vector3.forward;
        private int threatLevel;   // 0 없음, 1 가까움, 2 위험
        private float startTime, nextIdle, lastStormAt = -1f;
        private bool saidStart, saidHalf, saidDead, saidOrbit;
        private float lastOverloadLine = -99f;
        // v052 다음 할 일 추천 (알파 검토: 초반 3분에 할 일을 모름)
        private bool hintUpgrade, hintBuild, hintFp, sawFp, hintGun, hintTp;
        private float nextThrusterHint, nextHe3Hint;
        private float bossWarnedAt = -1f;
        private int killStep, idleIndex;
        private readonly System.Collections.Generic.HashSet<Debris> announced = new System.Collections.Generic.HashSet<Debris>();   // v057 보스·정예 출현 알림
        private float nextEliteScan;

        void Awake()
        {
            Main = this;
            green = GB.Glow(new Color(0.3f, 1f, 0.45f), 2.5f);
            yellow = GB.Glow(new Color(1f, 0.85f, 0.2f), 2.5f);
            red = GB.Glow(new Color(1f, 0.25f, 0.2f), 3f);
            off = GB.Lit(new Color(0.12f, 0.12f, 0.13f));
            BuildBack();
        }

        public void Init(TetherPlayer p, OrbitCamera c, Station s, DebrisSpawner sp)
        {
            player = p; cam = c; station = s; spawner = sp;
            station.SectionChanged += OnSectionChanged;
            startTime = Time.time;
            nextIdle = Time.time + 45f;
        }

        private void BuildBack()
        {
            Transform t = transform;
            // v036 블렌더 모델: 오리온 = 배낭 오른쪽 옆면에서 솟은 관절 팔(카메라 머리가 센서). LED 5칸은 배낭 뒤 탱크 사이 세로줄
            PlayerModel.Rig rig = PlayerModel.Last;
            if (rig != null && rig.Root != null && rig.Root.IsChildOf(t) && rig.Head != null && rig.LensRenderer != null)
            {
                orion = rig;
                arm = rig.Head;
                lens = rig.LensRenderer;
                // v041 LED는 몸통에 붙임 (3인칭에서 몸이 기울고 떠도 배낭에 붙어 따라감)
                Transform back = rig.Body != null ? rig.Body : t;
                for (int i = 0; i < spine.Length; i++)
                {
                    Vector3 lp = back.InverseTransformPoint(rig.Root.TransformPoint(PlayerModel.Led(i)));   // v053 배낭 가운데 세로 띠
                    spine[i] = GB.Prim(PrimitiveType.Cube, "AXIS_LED" + i, back, lp, new Vector3(0.035f, 0.035f, 0.012f), off, default, false).GetComponent<Renderer>();
                }
                return;
            }
            Material frame = GB.Lit(new Color(0.22f, 0.23f, 0.25f));
            Material accent = GB.Lit(new Color(0.95f, 0.55f, 0.15f));
            GB.Prim(PrimitiveType.Cube, "AXIS_Spine", t, new Vector3(0f, 0.2f, -0.5f), new Vector3(0.14f, 0.95f, 0.1f), frame, default, false);
            for (int i = 0; i < spine.Length; i++)
                spine[i] = GB.Prim(PrimitiveType.Cube, "AXIS_LED" + i, t, new Vector3(0f, -0.15f + i * 0.16f, -0.56f), new Vector3(0.09f, 0.07f, 0.04f), off, default, false).GetComponent<Renderer>();
            GB.Prim(PrimitiveType.Cylinder, "AXIS_Winch", t, new Vector3(0f, 0.25f, -0.6f), new Vector3(0.32f, 0.07f, 0.32f), accent, new Vector3(90f, 0f, 0f), false);
            arm = BuildArm("AXIS_SensorArm", t, new Vector3(0.3f, 0.62f, -0.3f), 1f, frame, out lens);
        }

        private Transform BuildArm(string name, Transform parent, Vector3 localPos, float scale, Material frame, out Renderer lensRenderer)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = localPos;
            GB.Prim(PrimitiveType.Cube, "Seg", pivot, new Vector3(0f, 0f, 0.16f) * scale, new Vector3(0.06f, 0.06f, 0.32f) * scale, frame, default, false);
            GB.Prim(PrimitiveType.Cube, "Head", pivot, new Vector3(0f, 0f, 0.34f) * scale, new Vector3(0.14f, 0.1f, 0.12f) * scale, frame, default, false);
            lensRenderer = GB.Prim(PrimitiveType.Cube, "Lens", pivot, new Vector3(0f, 0f, 0.41f) * scale, new Vector3(0.07f, 0.07f, 0.03f) * scale, green, default, false).GetComponent<Renderer>();
            return pivot;
        }

        void OnDestroy()
        {
            if (Main == this) Main = null;
            if (station != null) station.SectionChanged -= OnSectionChanged;
        }

        private void OnSectionChanged(StationSection s)
        {
            if (s.IsCore) return;
            if (s.State == SectionState.Wrecked) Say($"{s.DisplayName} 파괴. 기능 정지, 잔해 상태로 유지 중. 수리를 권장합니다.");
            else if (s.State == SectionState.Lost) Say($"{s.DisplayName} 분리. 회수 불가. 빈 자리에 다시 지을 수 있습니다.");
            else Say($"{s.DisplayName} 복구 완료. 본 유닛의 용접 품질은 규격 이내입니다.");
        }

        public void Say(string text, float duration = 4.5f) => Say(text, duration, KindOf(text));

        public void Say(string text, float duration, CommsKind kind)
        {
            Line = text;
            LineTime = Time.time;
            LineDuration = duration;
            Comms.Say(text, kind, duration);   // v057 교신 창
        }

        // 말 종류: "경고"로 시작 = 경고 · 파괴·손상·부족·하강·미만·실패 = 주의 · 그 밖 = 알림
        private static CommsKind KindOf(string t)
        {
            if (t.StartsWith("경고")) return CommsKind.Alert;
            if (t.Contains("파괴") || t.Contains("손상") || t.Contains("부족") || t.Contains("하강") || t.Contains("미만") || t.Contains("실패") || t.Contains("분리")) return CommsKind.Warn;
            return CommsKind.Info;
        }

        void Update()
        {
            if (station == null || player == null) return;
            FindThreat();
            Material lm = threatLevel == 2 ? red : threatLevel == 1 ? yellow : green;
            bool talking = Comms.Talking;   // v057 교신 창에서 말하는 동안
            bool blink = talking && Mathf.Repeat(Time.time, 0.25f) < 0.12f;   // 말할 때 렌즈 깜빡임
            lens.sharedMaterial = blink ? off : lm;

            float hp01 = station.Core.Hp / station.Core.MaxHp;
            int lit = Mathf.CeilToInt(hp01 * spine.Length - 0.001f);
            Material sm = hp01 > 0.6f ? green : hp01 > 0.3f ? yellow : red;
            for (int i = 0; i < spine.Length; i++) spine[i].sharedMaterial = i < lit ? sm : off;

            Events();
        }

        void LateUpdate()
        {
            if (player == null || cam == null) return;
            float k = 1f - Mathf.Exp(-18f * Time.deltaTime);   // 빠르게 꺾임
            Quaternion threatRot = Look(threatDir);
            if (orion != null)
            {
                // 오리온: 평소엔 앞을 천천히 둘러보고(좌우 ±30°, 위아래 살짝), 위협이 있으면 카메라 머리가 그쪽으로 꺾임 · 팔 마디도 조금 따라 기움
                float tt = Time.time;
                Quaternion idle = player.transform.rotation * Quaternion.Euler(8f + Mathf.Sin(tt * 0.37f) * 6f, Mathf.Sin(tt * 0.23f) * 30f, 0f);
                arm.rotation = Quaternion.Slerp(arm.rotation, threatLevel > 0 ? threatRot : idle, threatLevel > 0 ? k : k * 0.25f);
                if (orion.Arm2 != null)
                {
                    Vector3 local = player.transform.InverseTransformDirection(threatLevel > 0 ? threatDir : player.transform.forward);
                    Quaternion lean = Quaternion.Euler(Mathf.Clamp(-local.y, -0.4f, 0.4f) * 20f, 0f, Mathf.Clamp(-local.x, -0.6f, 0.6f) * 15f);
                    orion.Arm2.localRotation = Quaternion.Slerp(orion.Arm2.localRotation, lean, k * 0.5f);
                }
                return;
            }
            Quaternion rest = player.transform.rotation * Quaternion.Euler(-25f, 25f, 0f);
            arm.rotation = Quaternion.Slerp(arm.rotation, threatLevel > 0 ? threatRot : rest, k);
        }

        private static Quaternion Look(Vector3 dir)
        {
            if (dir.sqrMagnitude < 1e-6f) dir = Vector3.forward;
            Vector3 up = Mathf.Abs(Vector3.Dot(dir.normalized, Vector3.up)) > 0.98f ? Vector3.forward : Vector3.up;
            return Quaternion.LookRotation(dir, up);
        }

        private void FindThreat()
        {
            threatLevel = 0;
            float best = float.MaxValue;
            bool chunk = false;
            Vector3 pp = player.transform.position, st = station.transform.position;
            foreach (Debris d in Debris.All)
            {
                if (d == null) continue;
                Vector3 p = d.transform.position;
                if (!d.Threat) continue;
                float dist = Vector3.Distance(p, pp);
                if (dist < best) { best = dist; threatDir = (p - pp).normalized; chunk = d.IsChunk; }
            }
            if (best < 22f || (chunk && best < 60f)) threatLevel = 2;
            else if (best < 50f) threatLevel = 1;
            if (spawner != null && spawner.StormWarning) { threatLevel = 2; threatDir = spawner.StormDir; }
        }

        // v052 다음 할 일: 말하는 중이 아닐 때 하나씩 (한 번만 또는 쉬는 시간을 두고)
        private void Hints(float now)
        {
            if (station.Dead) return;
            if (cam != null && cam.Eva) sawFp = true;
            // 보스 30초 전 (보스마다 한 번) — v055 사령부 Lv4 위협 예측이면 60초 전
            float warnAt = Upgrades.Forecast ? 60f : 30f;   // v057 OR-10N 위협 예측
            if (spawner != null && spawner.BossIn > 0f && spawner.BossIn < warnAt && (bossWarnedAt < 0f || now - bossWarnedAt > 90f))
            {
                bossWarnedAt = now;
                Warn($"대형 함선 도약 신호 감지. {Mathf.CeilToInt(spawner.BossIn)}초 뒤 도착합니다. 정거장을 정비하십시오.");
                return;
            }
            if (now - LineTime < 8f) return;
            float t = now - startTime;
            if (now >= nextThrusterHint)
                foreach (StationSection m in station.Sections)
                {
                    if (m == null || m.Type != ModuleType.Thruster || m.State == SectionState.Lost || m.Hp01 > 0.6f) continue;
                    nextThrusterHint = now + 40f;
                    Say("추진기 손상. 탑승 중 좌클릭을 누르고 있으면 원격 수리합니다. 궤도 유지가 우선입니다.");
                    return;
                }
            if (!hintUpgrade && t > 45f && CanAffordUpgrade())
            {
                hintUpgrade = true;
                Say("추천: 모듈 업그레이드. 요격 모듈을 누르고 아래 명령판에서 갈래를 고르십시오.", 6f);
                return;
            }
            if (!hintBuild && t > 90f && station.He3 >= 150f)
                foreach (ModuleSlot s in station.Slots)
                {
                    if (s == null || s.Fixed || s.Module != null || !s.Attached) continue;
                    hintBuild = true;
                    Say("추천: 빈 자리에 모듈 건설. 반투명 틀을 누르면 지을 수 있습니다.", 6f);
                    return;
                }
            if (!hintFp && !sawFp && t > 120f)
            {
                hintFp = true;
                Say("B: 선외 활동. 약점과 함선 부위는 직접 쏴야 부서집니다. 표적은 제가 잠가 드리죠.", 6f);
                return;
            }
            if (!hintTp && sawFp && cam != null && cam.Eva && t > 60f)
            {
                hintTp = true;
                Say("V: 1인칭과 3인칭 전환. 사령부를 겨누고 F면 탑승, B면 생명선을 감아 에어록으로 돌아갑니다.", 6f);
                return;
            }
            if (!hintGun && MannedTurret.Active != null && cam != null && cam.Boarded)
            {
                hintGun = true;
                Say("유인 포탑 설치 완료. 지금은 수납 상태입니다. 선외 활동 중 포탑을 겨누고 F를 누르면 탑승해 전개합니다.", 6f);
                return;
            }
            if (station.He3 >= 300f && now >= nextHe3Hint && t > 60f)
            {
                nextHe3Hint = now + 75f;
                Say($"He-3 {station.He3:0} 비축. 쌓아 두기보다 업그레이드를 권장합니다.");
            }
        }

        // v057 보스·정예가 전투 구역에 들어오면 한 번씩 알림
        private void AnnounceElites()
        {
            announced.RemoveWhere(x => x == null);
            foreach (Debris d in Debris.All)
            {
                if (d == null || !d.Alive || announced.Contains(d)) continue;
                bool boss = d is IBoss;
                if (!boss && !d.Elite) continue;
                announced.Add(d);
                string nm = d is Enemy e ? e.Def.Name : d.Label;
                if (boss) Say($"경고: {nm} 전투 구역 진입. 함선 부위부터 노리십시오.", 6f, CommsKind.Alert);
                else Say($"정예 개체 {nm} 확인. 일반 개체보다 단단합니다.", 5f, CommsKind.Warn);
            }
        }

        private bool CanAffordUpgrade()
        {
            foreach (StationSection m in station.Sections)
            {
                if (m == null || m.State != SectionState.Intact) continue;
                if (m.Node != null) { foreach (TechNode n in TechTree.Children(m.Node)) if (station.CanUpgradeTo(m, n)) return true; }
                else if (station.CanUpgrade(m)) return true;
            }
            return false;
        }

        private void Events()
        {
            float now = Time.time;
            if (!saidStart && now - startTime > 1.2f) { saidStart = true; Say("시스템 기동. 소유주 생체 신호 정상. 생명선 연결 확인."); }
            if (spawner != null && spawner.StormWarning && !Mathf.Approximately(lastStormAt, spawner.StormAt))
            {
                lastStormAt = spawner.StormAt;
                Say(spawner.EventIsEnemy ? $"경고: {spawner.EventLabel} 접근. 센서 암이 방향을 가리킵니다." : "경고: 데브리 밀집 접근. 센서 암이 방향을 가리킵니다.");
            }
            if (now >= nextEliteScan) { nextEliteScan = now + 0.5f; AnnounceElites(); }
            if (!saidHalf && station.Core.Hp < station.Core.MaxHp * 0.5f) { saidHalf = true; Say("융합로 코어 내구도 50% 미만. 소유주 생존 확률 계산은 생략합니다."); }
            if (player.Kills >= (killStep + 1) * 15) { killStep++; Say("적대 개체 소멸. 보건 매뉴얼 4조에 따라 규정 칭찬을 출력합니다. ...수고하셨습니다. [출력 종료]", 6f); }
            if (!station.Dead && station.Overloaded && now - lastOverloadLine > 25f)
            {
                lastOverloadLine = now;
                Say("동력 부족. 우선순위가 낮은 모듈부터 차단합니다.");
            }
            if (!station.Dead && station.OrbitRate < 0f && !saidOrbit) { saidOrbit = true; Say("궤도 고도 하강 중. 추진기 상태를 확인하십시오."); }
            if (saidOrbit && station.OrbitRate >= 0f && station.Orbit >= 99.9f) saidOrbit = false;
            if (station.Dead && !saidDead)
            {
                saidDead = true;
                if (station.OrbitLost) Say("궤도 유지 실패. 대기권 진입까지 남은 시간 계산은 생략합니다. ...보고 종료.", 8f);
                else Say("융합로 정지. 소유주 생체 신호 정상. ...보고 종료.", 8f);
            }
            Hints(now);
            if (now >= nextIdle && now - LineTime > 8f)
            {
                nextIdle = now + Random.Range(40f, 70f);
                Say(IdleLines[idleIndex++ % IdleLines.Length]);
            }
        }
    }
}
