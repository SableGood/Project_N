using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectN
{
    // ── v066 건설 모듈 공사 ──
    //  건설·강화·보조 모듈 장착은 즉시 끝나지 않고 건설 모듈(예전 융합로 코어 자리)의 작업용 기계팔이 시간을 들여 진행
    //  - 기본 시간 (Lv1): 일반 건설 10초 / 강화 7초 · 유인 포탑 14 / 10 (보조 모듈 장착 6) · 대형 모듈 20 / 14 · 고정 모듈 강화 10 (추진기 5)
    //  - 속도 = 건설 모듈 Rate × (내구도 50% 미만이면 0.7) × (짓는 모듈을 절단기로 쏘면 2배)
    //  - 동시 작업 칸 = 건설 모듈 Stat (Lv1~3 1칸 · Lv4~5 2칸). 가득 차면 새 명령 거절 · 건설 모듈 자신의 강화는 즉시 (v069)
    //  - 건설 모듈이 잔해·꺼짐이면 모든 공사가 멈추고 새 명령도 막힘
    //  - 짓는 모듈: 내구도 20%에서 진행만큼 차오름, 끝날 때까지 작동 안 함. 부서지면 비용 50% 환급 (건설 모듈 Lv5 70%) · 취소(C)는 전액
    //  v069 겉모습: 짓는 모듈 = 청록 홀로그램 + 트러스 뼈대가 차오름 · v070 강화도 같은 트러스 (큼직하게, Scaffold)
    //   기계팔 = 건설 모듈 사방 옆면(추진기는 대각선)에 접이식 팔 4개, 일감에 가까운 팔이 펴져 용접 (나머지는 접힘)
    public class Construction : MonoBehaviour
    {
        public enum Kind { Build, Upgrade, Aux }

        public class Job
        {
            public Kind Kind;
            public StationSection Target;
            public string Label;
            public float Need, Done;
            public int Cost;
            public float PowerAdd, DragAdd;   // v132 끝나면 늘어날 동력 · 궤도 하중 (미리 잡아 둠)
            public System.Action OnDone;
            public float BoostUntil;
            public bool Dead;
            public Scaffold Rig;
            public float Frac => Need > 0f ? Mathf.Clamp01(Done / Need) : 1f;
        }

        public readonly List<Job> Jobs = new List<Job>();
        private Station st;
        private readonly List<Arm> arms = new List<Arm>();
        private StationSection armHost;
        private static readonly Color WeldCol = new Color(1f, 0.85f, 0.45f);

        public StationSection Builder => st != null ? st.Builder : null;
        public int Level => Builder != null ? Builder.Level : 1;
        public int SlotsMax => Builder != null ? Mathf.Max(1, Mathf.RoundToInt(Builder.Def.Stat[Level - 1])) + (st != null ? Crew.Jobs(st.Size) : 0) : 1;   // v206 인원만큼 더
        public float Speed => Builder == null ? 0f : Builder.Def.Rate[Level - 1] * (Builder.Hp01 < 0.5f ? 0.7f : 1f) * (1f + ShipUps.Val("ENGINEER")) * Stages.Now.BuildSpeed;   // v146 모함 강화
        public float RefundRate => Level >= 5 ? 0.7f : 0.5f;
        public bool Halted => Builder == null || !Builder.Operational;
        public int Active => Jobs.Count;
        public float Left(Job j) => Mathf.Max(0f, (j.Need - j.Done) / Mathf.Max(0.01f, Speed));

        public void Init(Station s) { st = s; }

        // 새 공사를 못 받는 이유 (null이면 받음)
        public string Block()
        {
            if (Builder == null) return "건설 모듈 없음";
            if (Builder.State == SectionState.Wrecked) return "건설 모듈 잔해 (수리 먼저)";
            if (!Builder.Operational) return "건설 모듈 꺼짐 (동력)";
            if (Jobs.Count >= SlotsMax) return $"작업 칸 가득 ({Jobs.Count}/{SlotsMax})";
            return null;
        }

        // 확장 단계 제한 (null이면 지을 수 있음): 사방 줄기 깊이 ≤ 건설 모듈 레벨 (Lv5 무제한) · 특수 자리 Lv2
        public string ReachBlock(ModuleSlot slot)
        {
            if (slot == null || slot.Fixed || slot.Top) return null;
            int lv = Level;
            if (slot.Special) return lv >= 2 ? null : "건설 모듈 Lv2 필요";
            if (lv >= 5 || slot.Depth <= lv) return null;
            return $"건설 모듈 Lv{slot.Depth} 필요";
        }

        public Job JobOf(StationSection m)
        {
            foreach (Job j in Jobs) if (j.Target == m && !j.Dead) return j;
            return null;
        }

        public Job Add(Kind kind, StationSection target, float baseTime, int cost, string label, System.Action done = null)
        {
            var j = new Job { Kind = kind, Target = target, Need = Mathf.Max(0.5f, baseTime), Cost = cost, Label = label, OnDone = done };
            if (kind != Kind.Aux && target != null) j.Rig = Scaffold.Make(transform, target, kind == Kind.Build, st.transform.position);
            Jobs.Add(j);
            if (kind == Kind.Upgrade && target != null) target.Upgrading = true;
            Sfx.At("st.build", target != null ? target.Center : transform.position, 0.8f, 0.8f);
            return j;
        }

        // v069 취소 (C): 비용 전액 돌려받음 · 짓던 모듈은 사라짐
        public bool Cancel(Job j)
        {
            int i = Jobs.IndexOf(j);
            if (i < 0 || j.Dead) return false;
            if (NetWorld.Guest) { if (j.Target != null) Net.Ask(NetCmd.Cancel, j.Target.Slot); Sfx.Play("ui.click"); return true; }   // v183
            st.AddHe3(j.Cost);
            if (j.Kind == Kind.Build && j.Target != null)
            {
                st.Unregister(j.Target);
                j.Target.Remove();
            }
            Drop(i);
            Sfx.Play("ui.click");
            Alerts.Push($"건설 취소: {j.Label} · He-3 {j.Cost} 돌려받음", new Color(1f, 0.8f, 0.45f), 2.5f);
            return true;
        }

        // 절단기로 짓는 모듈을 쏘는 중: 0.25초 동안 2배
        public bool Boost(StationSection m)
        {
            Job j = JobOf(m);
            if (j == null) return false;
            if (NetWorld.Guest && NetWorld.Mine && Time.time >= nextBoost) { nextBoost = Time.time + 0.18f; Net.Ask(NetCmd.Boost, m.Slot); }   // v183
            j.BoostUntil = Time.time + 0.25f;
            return true;
        }

        private float nextBoost;

        // ── v183 손님: 방장의 공사 목록 → 뼈대 · 기계팔 · 진행 막대만 같이 ──
        public class NetJob { public Kind Kind; public StationSection Target; public string Label; public float Need, Done; public int Cost; }
        public void NetSync(List<NetJob> list)
        {
            for (int i = Jobs.Count - 1; i >= 0; i--)
            {
                Job j = Jobs[i];
                if (list.Exists(n => n.Target == j.Target && n.Kind == j.Kind)) continue;
                bool done = j.Kind != Kind.Build && j.Target != null && j.Target.State == SectionState.Intact && j.Frac > 0.93f;
                StationSection m = j.Target;
                string label = j.Label;
                Kind k = j.Kind;
                Drop(i);
                if (!done) continue;
                GrayboxFx.Burst(m.Center, 2f, new Color(1f, 0.62f, 0.2f));
                Sfx.At("st.upgrade", m.Center);
                Alerts.Push($"{(k == Kind.Aux ? "장착" : "강화")} 완료: {label}", new Color(1f, 0.8f, 0.45f), 2.5f);
            }
            foreach (NetJob n in list)
            {
                Job j = Jobs.Find(q => q.Target == n.Target && q.Kind == n.Kind) ?? Add(n.Kind, n.Target, n.Need, n.Cost, n.Label);
                j.Need = n.Need;
                j.Done = n.Done;
            }
        }
        private void NetFrame(float dt, float now)
        {
            for (int i = Jobs.Count - 1; i >= 0; i--)
            {
                Job j = Jobs[i];
                if (j.Target == null || j.Target.State == SectionState.Lost || st.Dead) { Drop(i); continue; }
                bool paused = Halted || (j.Kind != Kind.Build && j.Target.State == SectionState.Wrecked);
                if (!paused) j.Done = Mathf.Min(j.Need, j.Done + dt * Speed * (now < j.BoostUntil ? 2f : 1f));
                if (j.Rig != null) j.Rig.Tick(j.Frac, paused);
            }
            UpdateArms(dt, now);
        }

        // 짓던 모듈이 부서짐 (StationSection.Damage 안에서 부르므로 지우는 건 다음 Update)
        public void BuildDestroyed(StationSection m)
        {
            Job j = JobOf(m);
            if (j != null) j.Dead = true;
        }

        void Update()
        {
            if (st == null) return;
            float dt = Time.deltaTime, now = Time.time;
            if (NetWorld.Guest) { NetFrame(dt, now); return; }   // v183
            for (int i = Jobs.Count - 1; i >= 0; i--)
            {
                Job j = Jobs[i];
                if (j.Dead)
                {
                    int back = Mathf.FloorToInt(j.Cost * RefundRate);
                    st.AddHe3(back);
                    if (j.Target != null)
                    {
                        GrayboxFx.Burst(j.Target.Center, 3f, new Color(1f, 0.5f, 0.25f));
                        st.Unregister(j.Target);
                        j.Target.Remove();
                    }
                    Alerts.Push($"건설 중이던 {j.Label} 파괴 · He-3 {back} 환급", new Color(1f, 0.5f, 0.35f), 3f);
                    Drop(i);
                    continue;
                }
                if (j.Target == null || j.Target.State == SectionState.Lost || st.Dead) { Drop(i); continue; }
                bool paused = Halted || (j.Kind != Kind.Build && j.Target.State == SectionState.Wrecked);
                if (!paused)
                {
                    j.Done += dt * Speed * (now < j.BoostUntil ? 2f : 1f);
                    if (j.Kind == Kind.Build) j.Target.BuildHp(j.Frac);
                }
                if (j.Rig != null) j.Rig.Tick(j.Frac, paused);
                if (j.Done >= j.Need) Complete(i);
            }
            UpdateArms(dt, now);
        }

        private void Complete(int i)
        {
            Job j = Jobs[i];
            StationSection m = j.Target;
            Drop(i);
            if (j.Kind == Kind.Build)
            {
                m.FinishBuilding();
                st.Expand(m.Slot);
                st.Builds++;
                GrayboxFx.Burst(m.Center, 2.2f, new Color(0.45f, 0.9f, 1f));
                Sfx.At("st.build", m.Center);
                Alerts.Push($"건설 완료: {j.Label}", new Color(0.55f, 0.95f, 1f), 2.5f);
            }
            else
            {
                if (j.Kind == Kind.Upgrade) m.Upgrading = false;
                j.OnDone?.Invoke();
                GrayboxFx.Burst(m.Center, 2f, new Color(1f, 0.62f, 0.2f));
                Sfx.At("st.upgrade", m.Center);
                Alerts.Push($"{(j.Kind == Kind.Aux ? "장착" : "강화")} 완료: {j.Label}", new Color(1f, 0.8f, 0.45f), 2.5f);
            }
        }

        private void Drop(int i)
        {
            Job j = Jobs[i];
            if (j.Target != null && j.Kind == Kind.Upgrade) j.Target.Upgrading = false;
            if (j.Rig != null) Destroy(j.Rig.gameObject);
            Jobs.RemoveAt(i);
        }

        void OnDestroy()
        {
            foreach (Job j in Jobs) if (j.Rig != null) Destroy(j.Rig.gameObject);
        }

        // ── 접이식 작업 팔 (건설 모듈 북·동·남·서 옆면) ──
        private class Arm
        {
            public Vector3 face;                 // 바깥 방향 (수평)
            public Transform shoulder, elbow, tip;
            public LineRenderer weld;
            public Quaternion fold;
            public float deploy, nextPick, nextSpark;
            public Vector3 weldAt;
            public Job job;
        }
        public const float UpperLen = 3.2f, ForeLen = 3f;

        private void UpdateArms(float dt, float now)
        {
            StationSection b = Builder;
            if (b == null || b.State == SectionState.Lost) return;
            if (armHost != b) { armHost = b; arms.Clear(); MakeArms(b); }
            // 일감마다 그 쪽을 보는 팔 하나 (겹치면 다음으로 가까운 팔)
            foreach (Arm a in arms) a.job = null;
            if (!Halted)
                foreach (Job j in Jobs)
                {
                    if (j.Dead || j.Target == null || (j.Kind != Kind.Build && j.Target.State == SectionState.Wrecked)) continue;
                    Vector3 to = j.Target.Center - b.Center;
                    to.y = 0f;
                    Arm best = null;
                    float bd = -9f;
                    foreach (Arm a in arms)
                    {
                        if (a.job != null) continue;
                        float d = to.sqrMagnitude > 0.01f ? Vector3.Dot(a.face, to.normalized) : 0f;
                        if (d > bd) { bd = d; best = a; }
                    }
                    if (best != null) best.job = j;
                }
            foreach (Arm a in arms)
            {
                if (a.shoulder == null) continue;
                Job j = a.job;
                bool work = j != null;
                a.deploy = Mathf.MoveTowards(a.deploy, work ? 1f : 0f, dt * 1.4f);
                Quaternion want = a.fold;
                if (work)
                {
                    if (now >= a.nextPick) { a.nextPick = now + Random.Range(0.25f, 0.6f); a.weldAt = j.Target.RandomPoint(); }
                    Vector3 dir = a.weldAt - a.shoulder.position;
                    if (dir.sqrMagnitude > 0.01f) want = Quaternion.LookRotation(dir.normalized, a.face);
                }
                float e = a.deploy * a.deploy * (3f - 2f * a.deploy);
                a.shoulder.rotation = Quaternion.Slerp(a.shoulder.rotation, Quaternion.Slerp(a.fold, want, e), 1f - Mathf.Exp(-5f * dt));
                float bend = Mathf.Lerp(-165f, -18f + 6f * Mathf.Sin(now * 1.7f + a.face.x * 3f), e);
                a.elbow.localRotation = Quaternion.Euler(bend, 0f, 0f);
                bool weld = work && a.deploy > 0.92f;
                a.weld.enabled = weld;
                if (!weld) continue;
                a.weld.SetPosition(0, a.tip.position);
                a.weld.SetPosition(1, a.weldAt);
                Color wc = WeldCol * (1.6f + 0.4f * Random.value);
                wc.a = 1f;
                a.weld.startColor = a.weld.endColor = wc;
                if (now >= a.nextSpark)
                {
                    a.nextSpark = now + (now < j.BoostUntil ? 0.03f : 0.06f);
                    Vector3 n = a.weldAt - j.Target.Center;
                    WeldSparks(a.weldAt, n.sqrMagnitude > 1e-4f ? n.normalized : Vector3.up, now < j.BoostUntil);
                }
            }
        }

        // v122 용접 불똥 (사용자: 건설·강화 불똥이 잘 안 보임 → 더 크고 강하게) — 2D 작은 그림 → 3D 도트 (FxGlow · 멀어도 점 몇 개는 보이게)
        //  용접 자리 별 섬광 + 겉에서 튀어 나가는 불티 4~7줄(꼬리가 늘어짐) + 가끔 녹은 방울 + 깜빡이는 빛 · 서두름(부스트) = 더 많이
        private float nextWeldLight;
        private void WeldSparks(Vector3 p, Vector3 n, bool rush)
        {
            Color hot = new Color(1f, 0.97f, 0.8f), ember = new Color(1f, 0.45f, 0.08f, 0f);
            float s = FxKit.S(p, 1.1f, 7f);
            FxPiece.Spawn(FxKit.Star, FxKit.AddFlat, p + n * 0.15f, Random.rotation, Vector3.one * s, Vector3.one * s * 0.4f, Color.white, new Color(WeldCol.r, WeldCol.g, WeldCol.b, 0f), 0.08f);
            FxPiece.Spawn(FxKit.Ico, FxKit.AddSoft, p + n * 0.15f, Random.rotation, Vector3.one * s * 0.45f, Vector3.one * s * 0.7f, hot, new Color(1f, 0.6f, 0.2f, 0f), 0.1f);
            if (FxPiece.Crowded) return;
            int k = Random.Range(4, 8) + (rush ? 3 : 0);
            for (int i = 0; i < k; i++)
            {
                Vector3 d = FxKit.Cone(n, 70f);
                float w = FxKit.S(p, 0.07f, 1.4f), l = FxKit.S(p, 0.8f, 6f);
                FxPiece.Spawn(FxKit.Spike, FxKit.AddFlat, p, Quaternion.LookRotation(d), new Vector3(w, w, l), new Vector3(w * 0.7f, w * 0.7f, l * 0.5f),
                    i % 3 == 0 ? Color.white : new Color(1f, 0.85f, 0.4f), ember, Random.Range(0.35f, 0.75f))?.Move(d * Random.Range(9f, 22f), 1.4f).Stretch();
            }
            if (Random.value < 0.35f)
            {
                float ds = FxKit.S(p, 0.16f, 2f);
                FxPiece.Spawn(FxKit.Ico, FxKit.AddFlat, p, Random.rotation, Vector3.one * ds, Vector3.one * ds * 0.6f, new Color(1f, 0.8f, 0.35f), ember, Random.Range(0.7f, 1.1f))
                    ?.Move(FxKit.Cone(n, 50f) * Random.Range(3f, 6f), 0.6f);
            }
            if (Time.time >= nextWeldLight) { nextWeldLight = Time.time + Random.Range(0.08f, 0.16f); FxLight.Pulse(p + n * 0.6f, WeldCol, 3.5f, 10f, 0.07f); }
        }

        private void MakeArms(StationSection b)
        {
            Material steel = Hull.Mat(Hull.Skin.Bolted);
            Material joint = GB.Lit(new Color(0.95f, 0.7f, 0.2f));
            Material claw = GB.Lit(new Color(0.25f, 0.27f, 0.3f));
            Vector3 c = b.Center;
            Vector3[] faces = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };
            foreach (Vector3 f in faces)
            {
                var a = new Arm { face = f };
                Vector3 wp = c + f * (Hull.BigApothem + 0.35f) + Vector3.up * 1.6f;
                a.fold = Quaternion.LookRotation(Vector3.down, f);
                GB.Prim(PrimitiveType.Cube, "ArmBase", b.transform, b.transform.InverseTransformPoint(wp - f * 0.2f), new Vector3(1.3f, 1.3f, 1.3f), steel, Quaternion.LookRotation(f).eulerAngles, false);
                a.shoulder = new GameObject("BuildArm").transform;
                a.shoulder.SetParent(b.transform, false);
                a.shoulder.position = wp;
                a.shoulder.rotation = a.fold;
                GB.Prim(PrimitiveType.Cube, "Joint0", a.shoulder, Vector3.zero, Vector3.one * 0.75f, joint, default, false);
                GB.Prim(PrimitiveType.Cube, "Upper", a.shoulder, new Vector3(0f, 0f, UpperLen * 0.5f), new Vector3(0.42f, 0.42f, UpperLen), steel, default, false);
                GB.Prim(PrimitiveType.Cube, "Piston", a.shoulder, new Vector3(0f, 0.32f, UpperLen * 0.4f), new Vector3(0.14f, 0.14f, UpperLen * 0.6f), joint, default, false);
                a.elbow = new GameObject("Elbow").transform;
                a.elbow.SetParent(a.shoulder, false);
                a.elbow.localPosition = new Vector3(0f, 0f, UpperLen);
                GB.Prim(PrimitiveType.Cube, "Joint1", a.elbow, Vector3.zero, Vector3.one * 0.6f, joint, default, false);
                GB.Prim(PrimitiveType.Cube, "Fore", a.elbow, new Vector3(0f, 0f, ForeLen * 0.5f), new Vector3(0.32f, 0.32f, ForeLen), steel, default, false);
                GB.Prim(PrimitiveType.Cube, "ClawL", a.elbow, new Vector3(0.18f, 0f, ForeLen + 0.25f), new Vector3(0.1f, 0.26f, 0.6f), claw, new Vector3(0f, -15f, 0f), false);
                GB.Prim(PrimitiveType.Cube, "ClawR", a.elbow, new Vector3(-0.18f, 0f, ForeLen + 0.25f), new Vector3(0.1f, 0.26f, 0.6f), claw, new Vector3(0f, 15f, 0f), false);
                a.tip = new GameObject("Tip").transform;
                a.tip.SetParent(a.elbow, false);
                a.tip.localPosition = new Vector3(0f, 0f, ForeLen + 0.5f);
                a.elbow.localRotation = Quaternion.Euler(-165f, 0f, 0f);
                a.weld = new GameObject("WeldBeam").AddComponent<LineRenderer>();
                a.weld.useWorldSpace = true;
                a.weld.positionCount = 2;
                a.weld.startWidth = 0.22f;   // v122 굵게 (예전 0.14)
                a.weld.endWidth = 0.1f;
                BeamTex.Apply(a.weld, BeamTex.Style.Beam, WeldCol, 1.5f, 3f);
                a.weld.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                a.weld.enabled = false;
                arms.Add(a);
            }
            b.RefreshParts();
        }
    }

    // ── v069 공사 뼈대 · v070 통일 + 크게 ──
    //  건설·강화 모두 같은 트러스 비계 (스타크래프트 2 테란 건설처럼 큼직하게): 모듈 둘레를 감싸는 트러스 각기둥 (기둥 4줄 + 일정 간격 가로대)
    //  진행만큼 한쪽 끝부터 차오름 (긴 축이 세로면 아래에서 위로, 아니면 정거장 쪽 끝부터) · 끝나면 사라짐
    //  상자는 모듈 자리 축 기준(대각선 자리 대형 모듈도 모듈과 나란히) · 트러스 면이 모듈 면과 나란함
    public class Scaffold : MonoBehaviour
    {
        public const float PostApo = 0.5f, RingApo = 0.38f, Gap = 0.35f, Step = 3.4f;
        private readonly List<GameObject> parts = new List<GameObject>();
        private readonly List<float> at = new List<float>();
        private static Material[] trussMats;

        public static Scaffold Make(Transform parent, StationSection target, bool build, Vector3 stationCenter)
        {
            var go = new GameObject(build ? "BuildTruss" : "UpgradeTruss");
            go.transform.SetParent(parent, true);
            var s = go.AddComponent<Scaffold>();
            s.MakeTruss(target, stationCenter);
            return s;
        }

        // 트러스 재질: 빈 자리 트러스 텍스처를 밝게 + 조금 빛나게 (어두운 우주에서도 보이게)
        private static Material[] TrussMats()
        {
            if (trussMats != null && trussMats[0] != null) return trussMats;
            trussMats = new Material[6];
            Material a = new Material(Hull.CutoutMat(Hull.Skin.TrussXbrace)), b = new Material(Hull.CutoutMat(Hull.Skin.TrussWarren));
            foreach (Material m in new[] { a, b })
            {
                m.SetColor("_BaseColor", new Color(1.15f, 1.08f, 0.92f));
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(0.16f, 0.14f, 0.1f));
            }
            for (int i = 0; i < 6; i++) trussMats[i] = i % 2 == 0 ? a : b;
            return trussMats;
        }

        private void MakeTruss(StationSection target, Vector3 stationCenter)
        {
            // 틀: 자리 축(수평이면 그대로, 세로면 앞을 +Z) · 위 = 세상 위
            Vector3 ax = target.Slot != null ? target.Slot.Axis : Vector3.forward;
            Vector3 flat = new Vector3(ax.x, 0f, ax.z);
            Quaternion q = Quaternion.LookRotation(flat.sqrMagnitude > 0.01f ? flat.normalized : Vector3.forward, Vector3.up);
            Quaternion iq = Quaternion.Inverse(q);
            // 틀 안 범위 (메시 범위 8 모서리)
            Vector3 mn = Vector3.one * 1e9f, mx = -mn;
            bool any = false;
            foreach (MeshFilter mf in target.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null || mf.GetComponent<Renderer>() == null || !mf.GetComponent<Renderer>().enabled) continue;
                Bounds lb = mf.sharedMesh.bounds;
                for (int c = 0; c < 8; c++)
                {
                    Vector3 lp = lb.center + Vector3.Scale(lb.extents, new Vector3((c & 1) == 0 ? -1f : 1f, (c & 2) == 0 ? -1f : 1f, (c & 4) == 0 ? -1f : 1f));
                    Vector3 fp = iq * mf.transform.TransformPoint(lp);
                    mn = Vector3.Min(mn, fp);
                    mx = Vector3.Max(mx, fp);
                    any = true;
                }
            }
            if (!any) { Bounds wb = target.WorldBounds; mn = iq * wb.min; mx = iq * wb.max; Vector3 t0 = Vector3.Min(mn, mx); mx = Vector3.Max(mn, mx); mn = t0; }
            float pad = PostApo + Gap;
            mn -= Vector3.one * pad;
            mx += Vector3.one * pad;
            Vector3 size = mx - mn, center = (mn + mx) * 0.5f;
            // 긴 축 → 기둥 방향. 세로면 아래부터, 아니면 정거장 쪽부터
            int ax0 = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
            Vector3 A = Ax(ax0), U = Ax((ax0 + 1) % 3), V = Ax((ax0 + 2) % 3);
            float len = Vector3.Dot(size, A), hu = Vector3.Dot(size, U) * 0.5f, hv = Vector3.Dot(size, V) * 0.5f;
            float sgn = ax0 == 1 ? 1f : (Vector3.Dot(q * center - stationCenter, q * A) >= 0f ? 1f : -1f);
            Vector3 start = center - A * sgn * len * 0.5f, along = A * sgn;
            int n = Mathf.Max(2, Mathf.CeilToInt(len / Step));
            float seg = len / n;
            Material[] tm = TrussMats();
            Vector2[] cs = { new Vector2(hu, hv), new Vector2(-hu, hv), new Vector2(-hu, -hv), new Vector2(hu, -hv) };
            for (int k = 0; k <= n; k++)
            {
                float f = k / (float)n;
                Vector3 ring = start + along * (seg * k);
                for (int c = 0; c < 4; c++)   // 가로대 고리 (4변)
                {
                    Vector3 p0 = ring + U * cs[c].x + V * cs[c].y, p1 = ring + U * cs[(c + 1) % 4].x + V * cs[(c + 1) % 4].y;
                    Beam(q, p0, p1, tm, RingApo, f);
                }
                if (k == n) break;
                for (int c = 0; c < 4; c++)   // 기둥 4줄 (이번 칸)
                {
                    Vector3 p0 = ring + U * cs[c].x + V * cs[c].y;
                    Beam(q, p0, p0 + along * seg, tm, PostApo, (k + 0.5f) / n);
                }
            }
        }

        private static Vector3 Ax(int i) => i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward;

        // 틀 좌표 a → b 트러스 각기둥 (축은 틀의 축 중 하나 → 면이 틀과 나란함)
        private void Beam(Quaternion q, Vector3 a, Vector3 b, Material[] tm, float apo, float showAt)
        {
            Vector3 d = b - a;
            float l = d.magnitude;
            if (l < 0.05f) return;
            PrismSpec ps = PrismSpec.Make(4, apo, l, Mathf.Max(0.25f, l / (apo * 8f)));
            ps.AxisV = true;
            ps.NoCaps = true;
            GameObject go = Hull.Body("Truss", transform, Vector3.zero, Quaternion.identity, ps, tm, false);
            go.transform.SetPositionAndRotation(q * ((a + b) * 0.5f), q * Quaternion.FromToRotation(Vector3.up, d / l));
            go.SetActive(false);
            parts.Add(go);
            at.Add(showAt);
        }

        public void Tick(float frac, bool paused)
        {
            for (int i = 0; i < parts.Count; i++)
            {
                bool on = frac + 0.02f >= at[i];
                if (parts[i] != null && parts[i].activeSelf != on) parts[i].SetActive(on);
            }
        }
    }

    // ── v066 정비형 슈트 원격 건설: 선외 활동 중 빈 자리·모듈을 겨누고 F(v069, 예전 C) → 숫자 키로 건설·강화 (공사는 건설 모듈이 함) ──
    public static class RemoteBuild
    {
        public static ModuleSlot Open { get; private set; }
        public const float Range = 70f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Open = null; }

        public class Option { public string Label, Sub; public bool Can; public System.Func<bool> Act; }

        public static bool Allowed => Upgrades.Suit == SuitKind.Engineer || Stages.Now.No(Ban.Console);   // v178 '바깥 공사'에서는 모든 슈트
        public static void Toggle(ModuleSlot s)
        {
            if (Open != null) { Close(); return; }
            if (!Allowed) { Alerts.Push("원격 건설: 정비형 슈트 전용", new Color(1f, 0.6f, 0.4f), 1.8f); Sfx.Play("ui.deny"); return; }
            if (s == null) { Alerts.Push("원격 건설: 빈 자리나 모듈을 겨누세요", new Color(1f, 0.6f, 0.4f), 1.6f); Sfx.Play("ui.deny"); return; }
            Open = s;
            Sfx.Play("ui.open");
        }

        public static void Close() { if (Open == null) return; Open = null; Sfx.Play("ui.click"); }

        public static List<Option> Options(Station st)
        {
            var list = new List<Option>();
            ModuleSlot s = Open;
            if (s == null || st == null) return list;
            StationSection m = s.Module;
            if (m == null)
            {
                foreach (ModuleType t in s.BuildOptions)
                {
                    ModuleType t2 = t;
                    string why = st.BuildBlock(s, t);
                    list.Add(new Option { Label = ModuleDefs.Get(t).Name, Sub = why ?? $"He-3 {Station.BuildCost(t)}", Can = why == null, Act = () => st.BuildModule(s, t2) });
                }
            }
            else if (m.Node != null)
            {
                foreach (TechNode n in TechTree.Children(m.Node))
                {
                    TechNode n2 = n;
                    string why = st.NodeBlock(m, n);
                    list.Add(new Option { Label = "→ " + n.Name, Sub = why ?? $"He-3 {Station.NodeCost(n)}", Can = why == null, Act = () => st.UpgradeTo(m, n2) });
                }
            }
            else if (m.Level < m.MaxLevel)
            {
                string why = st.LevelBlock(m);
                list.Add(new Option { Label = $"{m.Def.Name} Lv{m.Level + 1}", Sub = why ?? $"He-3 {st.UpgradeCost(m)}", Can = why == null, Act = () => st.Upgrade(m) });
            }
            return list;
        }

        // TetherPlayer.Update에서 (선외 활동 중)
        public static void Tick(TetherPlayer p, Station st)
        {
            if (Open == null) return;
            if (p == null || !p.Eva || st == null || st.Dead || (Open.Module != null && Open.Module.State == SectionState.Lost)) { Close(); return; }
            if (GrayboxHUD.Paused) return;
            List<Option> opts = Options(st);
            for (int i = 0; i < opts.Count && i < 9; i++)
            {
                if (!GB.Pressed((Key)((int)Key.Digit1 + i))) continue;
                if (opts[i].Can && opts[i].Act()) { Sfx.Play("ui.click"); Close(); }
                else { Alerts.Push($"{opts[i].Label}: {opts[i].Sub}", new Color(1f, 0.6f, 0.4f), 1.8f); Sfx.Play("ui.deny"); }
                return;
            }
        }
    }
}
