using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    public enum SectionState { Intact, Wrecked, Lost }

    // 정거장 모듈 하나 (코어·테더·추진기·요격·방어·로봇팔). 데브리에 맞으면 이 모듈만 깎임
    //  - 다친 정도는 색과 연출로: 내구도가 줄수록 노랑 → 주황 → 빨강으로 물듦 (재질은 그대로, 색만 덧칠)
    //    균열(80%↓) → 연기(60%↓) → 불꽃(40%↓) → 화재(20%↓) → 파괴
    //  - 동력이 끊기거나 꺼 두면 어둡게
    //  - 1번 파괴: 잔해 (그을림·찌그러짐·화재, 기능 멈춤, 내구도 절반). 수리로 가득 채우면 원래대로
    //  - 잔해에서 또 파괴: 떨어져 나가 우주로 흘러감 → 자리가 비어 다시 지을 수 있음
    //  - 코어는 잔해 단계 없이 0이 되면 정거장 끝
    public class StationSection : MonoBehaviour
    {
        public ModuleType Type { get; private set; }
        public ModuleDef Def { get; private set; }
        public ModuleSlot Slot { get; private set; }
        public Station Station { get; private set; }
        public int Level { get; private set; } = 1;
        public string DisplayName => Def != null ? Def.Name : name;
        public float MaxHp { get; private set; }
        public float Hp { get; private set; }
        public bool IsCore => Type == ModuleType.Command;   // v066 사령부가 코어 역할 (동력 공급 · 0이 되면 패배)
        public bool IsHub => Type == ModuleType.Command;   // v054 사령부: 탑승·해금
        public bool IsBuilder => Type == ModuleType.Core;   // v066 건설 모듈 (예전 융합로 코어 자리): 부서지면 잔해로만
        // v066 공사 중: 지는 중(Building)이면 작동 안 함 · 강화 중(Upgrading)이면 다시 강화·해체 못 함
        public bool Building { get; set; }
        public bool Upgrading { get; set; }
        public SectionState State { get; private set; } = SectionState.Intact;
        public float LastHitTime { get; private set; } = -99f;
        public float ThrustMul => Time.time < chillUntil ? 1f - chillCut : 1f;   // 냉각 제압정 빔: 추력 감소
        public bool Chilled => Time.time < chillUntil;
        private float chillCut, chillUntil;

        public void Chill(float cut, float time)
        {
            chillCut = Mathf.Clamp01(cut);
            chillUntil = Mathf.Max(chillUntil, Time.time + time);
        }
        public bool Damaged => !Building && (State == SectionState.Wrecked || Hp < MaxHp - 0.5f);   // v066 공사 중은 수리 대상 아님
        public float Hp01 => MaxHp > 0f ? Mathf.Clamp01(Hp / MaxHp) : 0f;
        public TechNode Node { get; private set; }   // 요격·방어: 테크 트리 단계 (수치는 여기서). 나머지는 null → Def 레벨 수치
        public float PowerNeed => Type == ModuleType.AuxPower || IsCore ? 0f : (Node != null ? Node.Power : Def.Power[Level - 1]) + PowerExtra;
        public float PowerExtra { get; set; }   // v066 위상 방벽 과충전 +60 (사령부·보조 발전은 공급만이라 0)

        public bool Powered { get; set; }      // Station이 매 프레임 정함
        private float fedUntil = -1f;          // v143 E-5 비상 급전: 이때까지 정거장 동력이 모자라도 돌아감
        public bool Fed => Time.time < fedUntil;
        public void Feed(float sec)
        {
            if (NetWorld.Guest && NetWorld.Mine && Time.time + sec - fedUntil > 0.25f) Net.Ask(NetCmd.Feed, Slot, NetWorld.Num(sec));   // v183
            fedUntil = Time.time + sec;
        }
        // v183 손님: 방장이 보낸 상태 그대로
        public void NetApply(SectionState s, float hp01, bool building, bool upgrading, bool off, bool powered)
        {
            if (State == SectionState.Lost) return;
            Upgrading = upgrading; ManualOff = off; Powered = powered;
            if (Building != building) { Building = building; tintDirty = true; }
            float h = MaxHp * hp01;
            if (h < Hp - 0.5f) LastHitTime = Time.time;
            if (Mathf.Abs(h - Hp) > 0.01f) { Hp = h; tintDirty = true; }
            if (IsCore && Hp <= 0f) { DotFx.Boom(Center, 9f, new Color(0.4f, 0.95f, 1f)); Station.Notify(this); return; }
            if (s == State) return;
            if (s == SectionState.Wrecked) { State = s; Sfx.At("st.wreck", Center); Wreck(); }
            else { State = s; Restore(); }
            Station.Notify(this);
        }
        public void NetLost()
        {
            if (State == SectionState.Lost) return;
            State = SectionState.Lost;
            NodeStars.ModuleLost();
            Hp = 0f;
            Detach();
            Station.Notify(this);
        }
        public bool ManualOff { get; set; }    // 플레이어가 꺼 둠
        public int Invested { get; set; }      // 쓴 He-3 (해체 환급 계산)
        public bool Operational => State == SectionState.Intact && !Building && (IsCore || Type == ModuleType.AuxPower || Powered);

        private Renderer[] renderers;
        private Color[] baseColors;
        private bool lastOperational = true;
        private Transform[] parts;
        private Vector3[] origPos;
        private Quaternion[] origRot;
        private Collider[] colliders, targets;
        private Transform crackRoot;
        private int crackCount;
        private float nextSmoke, nextSpark, nextFire;
        private bool tintDirty = true;
        private MaterialPropertyBlock mpb;
        private static Material crackMat;
        private static readonly Color Scorch = new Color(0.22f, 0.17f, 0.14f);
        private static readonly Color SmokeTint = new Color(0.42f, 0.4f, 0.4f);   // v042 도트 연기 그림에 곱하는 색 (그을린 회색)
        private static readonly Color FireB = new Color(1f, 0.85f, 0.3f);
        public static readonly Color HoloCol = new Color(0.4f, 0.9f, 1f);   // v066 공사 중

        public void Init(Station s, ModuleSlot slot, ModuleType type)
        {
            Station = s;
            Slot = slot;
            Type = type;
            Def = ModuleDefs.Get(type);
            Level = 1;
            Node = TechTree.Root(type);
            MaxHp = Hp = Node != null ? Node.Hp : Def.Hp[0];
            mpb = new MaterialPropertyBlock();
            if (crackMat == null) crackMat = GB.Unlit(new Color(0.04f, 0.04f, 0.05f));
            RefreshParts();
        }

        // 부품 목록 다시 읽기 (처음, 장치를 새로 만든 뒤)
        public void RefreshParts()
        {
            var rs = new List<Renderer>();
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                if (crackRoot != null && r.transform.IsChildOf(crackRoot)) continue;
                if (r.GetComponent<NoTint>() != null) continue;   // 화염처럼 색 덧칠하면 안 되는 것
                rs.Add(r);
            }
            renderers = rs.ToArray();
            baseColors = new Color[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                Material m = renderers[i].sharedMaterial;   // 여러 재질(팔각 몸체)은 모두 흰색 바탕 + 텍스처
                baseColors[i] = m != null && m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
            }
            var ps = new List<Transform>();
            foreach (Transform c in transform) if (c != crackRoot) ps.Add(c);
            parts = ps.ToArray();
            origPos = new Vector3[parts.Length];
            origRot = new Quaternion[parts.Length];
            for (int i = 0; i < parts.Length; i++) { origPos[i] = parts[i].localPosition; origRot[i] = parts[i].localRotation; }
            colliders = GetComponentsInChildren<Collider>();
            Physics.SyncTransforms();   // 방금 만든 콜라이더의 bounds가 옛 위치(원점)로 남지 않게
            // 데브리가 노리는 곳: 정거장 가까운 부분만 (아래로 긴 채집관 제외)
            Vector3 c0 = Station.transform.position;
            targets = System.Array.FindAll(colliders, c => (c.bounds.center - c0).sqrMagnitude < 45f * 45f);   // v054 세로로 길어지고 격납고가 멀리 뻗어 25 → 45m
            tintDirty = true;
        }

        public Bounds WorldBounds
        {
            get
            {
                if (targets == null || targets.Length == 0) return new Bounds(transform.position, Vector3.one * 4f);
                Bounds b = targets[0].bounds;
                for (int i = 1; i < targets.Length; i++) b.Encapsulate(targets[i].bounds);
                return b;
            }
        }

        public Vector3 Center => WorldBounds.center;
        public Collider[] Targets => targets;   // v060 선택 테두리 (돌아간 상자는 꼭짓점으로 — 대각 격납고 AABB가 너무 큼)

        public Vector3 RandomPoint()
        {
            if (targets == null || targets.Length == 0) return transform.position;
            Bounds b = targets[Random.Range(0, targets.Length)].bounds;
            return b.center + Vector3.Scale(b.extents, Random.insideUnitSphere) * 0.8f;
        }

        // v027 맞은 자리에 Project_D 피격 도트 이펙트 (Fx_player_hit, 붉은 파편). 모듈마다 0.12초에 한 번만 (지속 피해가 줄줄이 안 덮게)
        //  dir = 날아든 방향 (zero면 모듈 중심 → 맞은 자리)
        private float lastHitFx = -9f;
        private static readonly Color HurtCol = new Color(1f, 0.5f, 0.28f);
        public void Damage(float d, Vector3 at, Vector3 dir = default, float fxScale = 1f)
        {
            // v059 위상 방벽: 2m 넘게 떨어진 곳에서 날아든 피해(레일·빔·냉각 광선·드론 절단)가 방벽 원판을 앞에서 지나면 막음
            if (dir.sqrMagnitude > 4f && PhaseBarrier.Any && PhaseBarrier.Cross(at - dir, at, out _, d)) return;
            if (State != SectionState.Lost && !Station.Dead && Time.time - lastHitFx >= 0.12f)
            {
                lastHitFx = Time.time;
                DotFx.Spark(at, dir.sqrMagnitude < 1e-6f ? at - Center : Vector3.Lerp(-dir.normalized, (at - Center).normalized, 0.5f), fxScale * 1.1f, HurtCol, 5);   // v156 불티는 겉면 바깥으로 튐
                Sfx.At("st.hit", at, Mathf.Clamp(fxScale, 0.6f, 1.4f));   // v052
            }
            Damage(d);
        }

        public void Damage(float d)
        {
            if (State == SectionState.Lost || Station.Dead || NetWorld.Guest) return;   // v183 정거장 피해는 방장이 셈함
            Hp -= d * Station.DamageTakenMul(this);   // 방어막 안이면 덜 깎임
            LastHitTime = Time.time;
            tintDirty = true;
            if (Hp > 0f) return;

            if (IsCore)
            {
                Hp = 0f;
                DotFx.Boom(Center, 9f, new Color(0.4f, 0.95f, 1f));   // v157 코어 붕괴 = 청록 빛 폭발
                Station.Notify(this);
                return;
            }
            if (Building) { Hp = 0f; Station.Construction?.BuildDestroyed(this); return; }   // v066 짓던 모듈이 부서짐 → 일부 환급하고 사라짐
            if (IsBuilder && State == SectionState.Wrecked) { Hp = 0f; return; }   // v066 건설 모듈은 잔해에서 더 안 부서짐 (예전 사령부 규칙)
            if (State == SectionState.Intact)
            {
                State = SectionState.Wrecked;
                Hp = MaxHp * 0.5f;
                Sfx.At("st.wreck", Center);   // v052
                Wreck();
            }
            else
            {
                State = SectionState.Lost;
                NodeStars.ModuleLost();   // v181
                Hp = 0f;
                Detach();
            }
            Station.Notify(this);
        }

        // v066 공사 진행: 내구도 20% → 100%
        public void BuildHp(float frac)
        {
            Hp = Mathf.Max(Hp, MaxHp * Mathf.Lerp(0.2f, 1f, Mathf.Clamp01(frac)));
            tintDirty = true;
        }
        public void StartBuilding() { Building = true; Hp = MaxHp * 0.2f; tintDirty = true; }
        public void FinishBuilding() { Building = false; Hp = MaxHp; tintDirty = true; }

        // 수리할 게 있으면 true
        public bool Repair(float amount)
        {
            if (State == SectionState.Lost || Station.Dead || Building) return false;   // v066 공사 중엔 수리 대신 공사 가속 (Construction.Boost)
            if (State == SectionState.Intact && Hp >= MaxHp) return false;
            if (NetWorld.Guest) { if (NetWorld.Mine) NetWorld.Mend(this, amount); return true; }   // v183 모아서 방장에게
            Hp = Mathf.Min(MaxHp, Hp + amount * Stages.Now.RepairMul);   // v178 반파 초소 = 2배
            tintDirty = true;
            if (State == SectionState.Wrecked && Hp >= MaxHp)
            {
                State = SectionState.Intact;
                Restore();
                Station.Notify(this);
            }
            return true;
        }

        // 업그레이드 (코어·테더·추진기·로봇팔): 최대 내구도가 늘어난 만큼 내구도도 늘어남
        //  (업그레이드 표시는 나중에 다른 방법으로. 주황 고리는 잔해에서 어색해 뺌)
        public int MaxLevel => ModuleDefs.MaxLevelOf(Type);   // v060 유인 포탑 3단계
        public void SetLevel(int lv)
        {
            lv = Mathf.Clamp(lv, 1, MaxLevel);
            if (lv <= Level || Node != null) return;
            float oldMax = MaxHp;
            Level = lv;
            MaxHp = Def.Hp[lv - 1];
            Hp += MaxHp - oldMax;
            ApplyTier();
        }

        // 업그레이드 단계 텍스처 (v017): 1 주황 · 2 노랑 · 3 파랑 (진행도 StationWire.Tier01 → Hull.TierOf)
        public int TexTier => Hull.TierOf(StationWire.Tier01(this));

        public void ApplyTier()
        {
            int t = TexTier;
            RobotArmModule arm = GetComponent<RobotArmModule>();
            if (arm != null) arm.Restyle(t);   // v042 로봇팔: 2단계 레일 산업용 · 3단계 유압 중장비 (모양을 통째로 바꿈)
            MannedTurret mt = GetComponent<MannedTurret>();
            if (mt != null) mt.Restyle();   // v057 유인 포탑: Lv3부터 강화판 모델 (A·B)
            Hull.Retier(transform, t);
            if (Slot != null)
            {
                Transform j = Slot.transform.Find("Joint");
                if (j != null) Hull.Retier(j, t);
            }
        }

        // 테크 트리 다음 단계 (요격·방어): 수치는 노드에서, 장치 모양도 갈래에 맞게 다시 만듦
        public void SetNode(TechNode n)
        {
            if (n == null || Node == null || n.Parent != Node.Code) return;
            float oldMax = MaxHp;
            Node = n;
            Level = n.Tier;
            MaxHp = n.Hp;
            Hp += MaxHp - oldMax;
            TurretModule dev = GetComponent<TurretModule>();
            if (dev != null) dev.Rebuild();
            RefreshParts();
            ApplyTier();
        }

        // 해체: 바로 안 보이게 하고 지움 (목록에서는 Station이 뺌)
        public void Remove()
        {
            State = SectionState.Lost;
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        // v178 처음부터 다친 채 (반파형 정거장 · 폭발 없이)
        public void StartHurt(float hp01, bool wreck)
        {
            Hp = MaxHp * Mathf.Clamp01(hp01) * (wreck ? 0.5f : 1f);
            tintDirty = true;
            if (!wreck) return;
            State = SectionState.Wrecked;
            Wreck(false);
        }

        private void Wreck(bool fx = true)
        {
            if (fx) DotFx.Kill(Center, 3.4f);   // v157 모듈이 잔해가 되는 폭발 (예전 = 네모 조각만)
            tintDirty = true;   // 그을린 색
            for (int i = 0; i < parts.Length; i++)
            {
                if (origPos[i].sqrMagnitude > 30f * 30f) continue;   // 멀리 뻗은 부품(채집관)은 그대로 (조금만 돌아도 크게 휘어 보임)
                parts[i].localPosition = origPos[i] + Random.insideUnitSphere * 0.4f;
                parts[i].localRotation = origRot[i] * Quaternion.Euler(Random.Range(-12f, 12f), Random.Range(-12f, 12f), Random.Range(-12f, 12f));
            }
            MannedTurret mt = GetComponent<MannedTurret>();
            if (mt != null) mt.OnWreck();   // v058 유인 포탑: 포드·포신·캐노피가 뒤틀림
        }

        private void Restore()
        {
            GrayboxFx.Burst(Center, 2f, new Color(0.4f, 1f, 0.55f));
            for (int i = 0; i < parts.Length; i++)
            {
                parts[i].localPosition = origPos[i];
                parts[i].localRotation = origRot[i];
            }
            MannedTurret mt = GetComponent<MannedTurret>();
            if (mt != null) mt.OnRestore();
            ClearCracks();
            tintDirty = true;
        }

        private void Detach()
        {
            Vector3 c = Center;
            ModuleSlot slot = Slot;
            NetWorld.SectionLost(slot);   // v183
            DotFx.Kill(c, 6.5f);
            Station.Unregister(this);
            foreach (Collider col in colliders) if (col != null) col.enabled = false;
            if (Type == ModuleType.Tether) ShatterPipe();
            transform.SetParent(null, true);
            var drift = gameObject.AddComponent<SectionDrift>();
            Vector3 outward = c - Station.transform.position;
            drift.velocity = (outward.sqrMagnitude > 0.01f ? outward.normalized : Random.onUnitSphere) * Random.Range(2f, 4f) + Random.insideUnitSphere;
            drift.spin = Random.insideUnitSphere * 25f;
            MannedTurret mt = GetComponent<MannedTurret>();
            if (mt != null) mt.OnDetach(drift.velocity);   // v058 유인 포탑: 포드·포신·캐노피가 따로 날아감
            Station.BreakChildren(slot);   // 가장자리에 지은 모듈도 같이 떨어져 나감 (v016 확장)
        }

        // 다른 모듈을 잃어 같이 떨어져 나감
        public void BreakOff()
        {
            if (State == SectionState.Lost) return;
            State = SectionState.Lost;
            NodeStars.ModuleLost();
            Hp = 0f;
            Detach();
            Station.Notify(this);
        }

        // 궤도 테더를 잃으면 480m 채집관이 통째로 떠다니지 않게 토막 내 흩어짐 (원래 관·흡입구는 숨김: 렌더러 참조는 그대로 둠)
        private void ShatterPipe()
        {
            Transform pipe = transform.Find("CollectorPipe"), scoop = transform.Find("Scoop");
            MeshRenderer pr = pipe != null ? pipe.GetComponent<MeshRenderer>() : null;
            if (pr == null || !pr.enabled) return;
            Bounds b = pr.bounds;
            Material[] mats = pr.sharedMaterials;
            pr.enabled = false;
            float top = b.max.y, len = b.size.y, y = top;
            Vector3 axisPos = new Vector3(b.center.x, 0f, b.center.z);
            int n = 0;
            while (y > top - len + 0.5f && n < 48)
            {
                float seg = Mathf.Min(Random.Range(8f, 16f) * (n < 4 ? 0.7f : 1f + n * 0.03f), y - (top - len));
                Vector3 pos = axisPos + Vector3.up * (y - seg * 0.5f);
                GameObject shard = Hull.Body("PipeShard", null, pos, Quaternion.Euler(Random.Range(-6f, 6f), Random.Range(0f, 360f), Random.Range(-6f, 6f)), Hull.Pipe(seg), mats, false);
                var d = shard.AddComponent<SectionDrift>();
                float near = Mathf.Clamp01(1f - (top - y) / 120f);   // 정거장에 가까운 토막일수록 세게 튐
                Vector3 side = Random.insideUnitSphere; side.y = 0f;
                d.velocity = side.normalized * Random.Range(0.6f, 1.5f + 3f * near) + Vector3.down * Random.Range(0.3f, 1.5f);
                d.spin = Random.insideUnitSphere * Random.Range(10f, 30f + 40f * near);
                if (n < 4) GrayboxFx.Burst(pos + Vector3.up * seg * 0.5f, 1.5f, new Color(1f, 0.6f, 0.25f));
                y -= seg;
                n++;
            }
            MeshFilter sf = scoop != null ? scoop.GetComponent<MeshFilter>() : null;
            MeshRenderer sr = scoop != null ? scoop.GetComponent<MeshRenderer>() : null;
            if (sf != null && sr != null && sr.enabled)
            {
                var go = new GameObject("ScoopShard");
                go.transform.SetPositionAndRotation(scoop.position, scoop.rotation);
                go.AddComponent<MeshFilter>().sharedMesh = sf.sharedMesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = sr.sharedMaterials;
                sr.enabled = false;
                var d = go.AddComponent<SectionDrift>();
                d.velocity = Random.insideUnitSphere * 0.8f + Vector3.down * 0.6f;
                d.spin = Random.insideUnitSphere * 15f;
            }
        }

        // 다친 정도 색: 노랑(75%) → 주황(50%) → 빨강(25%)
        public static Color DamageColor(float h)
        {
            Color y = new Color(1f, 0.85f, 0.2f), o = new Color(1f, 0.5f, 0.1f), r = new Color(1f, 0.15f, 0.1f);
            if (h >= 0.75f) return y;
            if (h >= 0.5f) return Color.Lerp(o, y, (h - 0.5f) / 0.25f);
            if (h >= 0.25f) return Color.Lerp(r, o, (h - 0.25f) / 0.25f);
            return r;
        }

        // 색 덧칠: 잔해는 그을림, 다치면 노랑~빨강, 동력이 없으면 어둡게
        private void ApplyTint()
        {
            tintDirty = false;
            if (State == SectionState.Lost) return;
            bool wrecked = State == SectionState.Wrecked;
            float h = Hp01;
            float amt = wrecked ? 0f : Mathf.Clamp01((0.95f - h) / 0.7f) * 0.6f;   // 95%부터 물들기 시작, 25%에서 가장 진함
            Color tc = DamageColor(h);
            float dim = !wrecked && !IsCore && !Operational ? 0.45f : 1f;
            if (Building)   // v066 공사 중: 청록 홀로그램 빛 (맥동)
            {
                tintDirty = true;
                float pu = 0.55f + 0.2f * Mathf.Sin(Time.time * 4f);
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] == null) continue;
                    Color c = Color.Lerp(baseColors[i], HoloCol, 0.65f) * pu;
                    c.a = 1f;
                    mpb.SetColor("_BaseColor", c);
                    renderers[i].SetPropertyBlock(mpb);
                }
                return;
            }
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                if (!wrecked && amt <= 0.001f && dim >= 1f) { r.SetPropertyBlock(null); continue; }
                Color c = wrecked ? Color.Lerp(baseColors[i], Scorch, 0.8f) : Color.Lerp(baseColors[i], tc, amt);
                c = new Color(c.r * dim, c.g * dim, c.b * dim, 1f);
                mpb.SetColor("_BaseColor", c);
                r.SetPropertyBlock(mpb);
            }
        }

        void Update()
        {
            if (State == SectionState.Lost || Station == null) return;
            if (Operational != lastOperational) { lastOperational = Operational; tintDirty = true; }
            if (tintDirty) ApplyTint();

            float h = State == SectionState.Wrecked ? 0f : Building ? 1f : Hp01;   // v066 공사 중엔 손상 연출 없음
            int stage = h >= 0.8f ? 0 : h >= 0.6f ? 1 : h >= 0.4f ? 2 : h >= 0.2f ? 3 : 4;
            if (State == SectionState.Wrecked) stage = 5;

            int wantCracks = stage == 0 ? 0 : stage == 1 ? 2 : stage <= 3 ? 4 : 6;
            if (wantCracks == 0 && crackCount > 0) ClearCracks();
            while (crackCount < wantCracks && AddCrack()) { }

            float now = Time.time;
            if (stage >= 2 && now >= nextSmoke)
            {
                nextSmoke = now + (stage >= 4 ? 0.18f : stage == 3 ? 0.3f : 0.5f) * Random.Range(0.7f, 1.3f);
                // v042 연기: 상자 조각 → 도트 연기 뭉치(Fx_puff, 몽글몽글 커지며 흩어짐)가 겉면에서 바깥으로 흘러감
                if (SurfacePoint(out Vector3 p, out Vector3 n))
                {
                    float sz = Random.Range(0.8f, 1.4f) * (stage >= 4 ? 1.5f : 1f);
                    PixelFx.Play(PixelFx.Puff, p + n * 0.2f, Vector3.zero, sz / 36f, null, Random.Range(0.5f, 0.7f), stage >= 4 ? 0.9f : 0.75f,
                                 SmokeTint * Random.Range(0.85f, 1.1f), n * Random.Range(0.8f, 1.6f) + Random.insideUnitSphere * 0.3f);
                }
            }
            if (stage >= 3 && now >= nextSpark)
            {
                nextSpark = now + Random.Range(0.15f, 0.45f);
                if (SurfacePoint(out Vector3 p, out Vector3 n))
                    DotFx.Spark(p, n, 0.9f, new Color(1f, 0.75f, 0.3f), 2);
            }
            if (stage >= 4 && now >= nextFire)
            {
                nextFire = now + Random.Range(0.06f, 0.14f);
                // v042 불: 상자 조각 → 도트 불꽃(Fx_flame)이 겉면에서 바깥(법선) 쪽으로 타오름 + 가끔 불티
                if (SurfacePoint(out Vector3 p, out Vector3 n))
                {
                    float sz = Random.Range(0.5f, 0.95f) * (State == SectionState.Wrecked ? 1.3f : 1f);
                    PixelFx.Play(PixelFx.Flame, p + n * 0.05f, n, sz / 26f, null, Random.Range(0.85f, 1.25f), 1f,
                                 Random.value < 0.5f ? Color.white : new Color(1f, 0.85f, 0.7f), n * Random.Range(0.2f, 0.6f));
                    if (Random.value < 0.15f)
                        PixelFx.Play(PixelFx.Hit, p + n * 0.3f, n + Random.insideUnitSphere * 0.6f, 0.012f * Random.Range(0.8f, 1.3f), null, 1.3f, 1f, FireB);
                }
            }
        }

        // 모듈 겉면의 한 점 (바깥에서 안으로 쏴서 이 모듈에 맞은 곳)
        private bool SurfacePoint(out Vector3 p, out Vector3 n)
        {
            Vector3 c = Center;
            Vector3 dir = Random.onUnitSphere;
            if (Physics.Raycast(c + dir * 12f, -dir, out RaycastHit hit, 12f, GB.StationMask, QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponentInParent<StationSection>() == this)
            {
                p = hit.point;
                n = hit.normal;
                return true;
            }
            p = RandomPoint();
            n = (p - Station.transform.position).normalized;
            return targets != null && targets.Length > 0;
        }

        private bool AddCrack()
        {
            if (!SurfacePoint(out Vector3 p, out Vector3 n)) return false;
            if (crackRoot == null)
            {
                crackRoot = new GameObject("Cracks").transform;
                crackRoot.SetParent(transform, false);
            }
            GameObject c = GB.Prim(PrimitiveType.Cube, "Crack", crackRoot, Vector3.zero, new Vector3(0.09f, Random.Range(0.6f, 1.5f), 0.04f), crackMat, default, false);
            c.transform.SetPositionAndRotation(p + n * 0.02f, Quaternion.LookRotation(n) * Quaternion.Euler(0f, 0f, Random.Range(0f, 180f)));
            crackCount++;
            return true;
        }

        private void ClearCracks()
        {
            if (crackRoot != null)
            {
                crackRoot.SetParent(null, true);   // 지워지기 전(프레임 끝)까지 부품 목록에 안 잡히게
                Destroy(crackRoot.gameObject);
            }
            crackRoot = null;
            crackCount = 0;
        }
    }

    // 표시용: 모듈 색 덧칠(다침·꺼짐·잔해)에서 빠짐 (추진기 화염 등)
    public class NoTint : MonoBehaviour { }

    // 떨어져 나간 모듈: 천천히 돌며 멀어지다 사라짐
    // 정거장 잔해 (떨어져 나간 모듈·채집관 토막·연결관): v027 적 함선 파편과 같은 잔해 수명 (WreckBurn)
    public class SectionDrift : WreckBurn { }

    // v029 잔해 공통 (v028 크기별 → 낙하·연소 순서를 바꿈):
    //  - 부스러기(작은 조각): 생기고 4~9초 떠돌다 작아져 사라짐 (10초 안)
    //  - 큰 잔해 (가운데 치수 0.6m 이상 · 가장 긴 치수 1m 이상, 또는 모듈 통째): 물리 몸체 (Rigidbody + 상자 충돌체, 데브리 레이어)
    //      · 생긴 직후부터 운동에너지를 천천히 잃고(감속), 해왕성 중력이 시간에 따라 점점 세게 아래로 끌어내림
    //      · v047 정거장보다 HeatFrom(70m) 넘게 아래로(해왕성 대기 쪽) 내려가면 달아오르기 시작 → HeatFull(170m 아래)에서 불이 붙음
    //        (몸이 청백·파랑으로, 뒤로 열 꼬리) → 작아져 사라짐. 예전엔 정거장에서 '거리'로 재서 정거장 위·옆으로 멀어진 잔해도 파랗게 타올랐음
    //  - v043 maxAge: 이 나이가 되면 사라짐 — v047 대기 쪽(아래)에 있으면 불붙어 타고, 아니면(정거장 위·옆) 불 없이 작아져 사라짐
    //      · 정거장·플레이어·적·데브리·다른 잔해와 부딪혀 튕김. 빠르게(2m/s 이상) 박으면 피해 (정거장 모듈은 떨어져 나온 지 3초 뒤부터). 불이 붙으면 더 안 부딪힘
    //  - v043 판재 잔해(plateHp > 0, 큰 함선 조각 대신 ShardFx.Plates): 1인칭으로 쏘면 깎여 부서짐 · 정거장 모듈에 박으면 피해를 주고 부서짐
    public class WreckBurn : MonoBehaviour
    {
        public const float BurnTime = 6f, CollideDelay = 1.2f, MinImpact = 2f, HeatFrom = 70f, HeatFull = 170f, MaxAge = 240f, FadeTime = 1.5f;   // v047 Heat = 정거장보다 몇 m 아래
        public const float PlateBaseHp = 40f, PlateHpPerM2 = 3f;   // v043 판재: 40 + 넓이(m²) × 3
        public float plateHp;            // v043 > 0 이면 판재 (쏘면 부서짐)
        public float maxAge = MaxAge;    // v043
        public Mesh ownMesh;             // v043 판재 메시 (없어질 때 같이 지움)
        public bool IsPlate => plateHp > 0f;
        public const float PullRamp = 0.02f, PullMax = 12f;   // 아래로 끄는 가속 = 나이 × 0.02 (m/s², 최대 12): 30초 ≈ 90m, 40초 ≈ 210m 내려감
        public const int Max = 300;
        public static int Count;
        public Vector3 velocity, spin;   // spin: 도/초
        public float drag = 0.04f;       // 초당 감속 (멀리 흩어지지 않게)
        public bool IsBig => big;

        private bool big, counted, solid = true, trailMade;
        private float age, burn, life, size = 1f, mass = 1f, nextHit, pullBoost = 1f;
        private bool burning, fading;
        private float heatFrom = HeatFrom, fade;   // v047 이미 아래에서 생긴 잔해는 생긴 깊이보다 40m 더 내려가야 달아오름 (터지자마자 불붙지 않게)
        private Vector3 s0;
        private Renderer[] rs;
        private Color[] baseCols;
        private MaterialPropertyBlock mpb;
        private Rigidbody rb;
        private BoxCollider box;
        private TrailRenderer trail;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Count = 0; }

        void Start()
        {
            s0 = transform.localScale;
            rs = GetComponentsInChildren<Renderer>(false);
            mpb = new MaterialPropertyBlock();
            big = Measure(out size, out float vol);
            if (!big) { life = Random.Range(4f, 9f); return; }
            Count++;
            counted = true;
            pullBoost = (Count > Max ? 4f : 1f) * Random.Range(0.85f, 1.15f);   // 너무 많으면 빨리 떨어짐
            heatFrom = Mathf.Max(HeatFrom, -transform.position.y + 40f);
            baseCols = new Color[rs.Length];
            for (int i = 0; i < rs.Length; i++)
            {
                Renderer r = rs[i];
                if (r == null) continue;
                Color c = Color.white;
                if (r.HasPropertyBlock()) { r.GetPropertyBlock(mpb); c = mpb.GetColor("_BaseColor"); if (c.maxColorComponent <= 0f) c = Color.white; }
                else if (r.sharedMaterial != null && r.sharedMaterial.HasProperty("_BaseColor")) c = r.sharedMaterial.GetColor("_BaseColor");
                baseCols[i] = c;
            }
            mass = Mathf.Clamp(vol * 0.4f, 0.5f, 80f);
            Solidify();
        }

        void OnDestroy()
        {
            if (counted) Count--;
            if (ownMesh != null) Destroy(ownMesh);
        }

        // v043 판재 잔해 맞음: 깎이다 0이면 부스러기로 부서짐 (불티 + 작은 폭발)
        public void HitPlate(float dmg, Vector3 at, Vector3 dir)
        {
            if (plateHp <= 0f || burning) return;
            plateHp -= dmg;
            if (rb != null && !rb.isKinematic) rb.AddForceAtPosition(dir.normalized * Mathf.Clamp(dmg * 0.04f, 0.1f, 4f), at, ForceMode.Impulse);
            if (plateHp > 0f) return;
            Break(at);
        }

        private void Break(Vector3 at)
        {
            plateHp = 0f;
            Renderer r = GetComponent<Renderer>();
            MeshFilter mf = GetComponent<MeshFilter>();
            Vector3 v = rb != null ? rb.linearVelocity : velocity;
            Vector3 c = rb != null ? rb.worldCenterOfMass : transform.position;
            if (r != null && mf != null && mf.sharedMesh != null)
                ShardFx.Chips(r.sharedMaterial, c, Vector3.Scale(mf.sharedMesh.bounds.size, transform.lossyScale), v, (c - at).sqrMagnitude > 1e-4f ? (c - at).normalized : Random.onUnitSphere, 6);
            DotFx.Boom(at, 1.7f);
            Destroy(gameObject);
        }

        // 크기 재기: 상자 하나짜리 조각은 메시 크기 × 배율로 큰지 판단, 여럿 묶음(모듈 통째)은 늘 큼
        private bool Measure(out float sz, out float vol)
        {
            int n = 0;
            foreach (Renderer r in rs) if (r != null && r.enabled) n++;
            MeshFilter mf = GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null && n <= 1)
            {
                Vector3 d = Vector3.Scale(mf.sharedMesh.bounds.size, transform.lossyScale);
                d = new Vector3(Mathf.Abs(d.x), Mathf.Abs(d.y), Mathf.Abs(d.z));
                float a = Mathf.Max(d.x, Mathf.Max(d.y, d.z)), c = Mathf.Min(d.x, Mathf.Min(d.y, d.z)), b = d.x + d.y + d.z - a - c;
                sz = d.magnitude * 0.5f;
                vol = d.x * d.y * d.z;
                return b >= 0.6f && a >= 1f;
            }
            Bounds lb = LocalBounds();
            sz = Mathf.Max(0.5f, lb.extents.magnitude);
            vol = lb.size.x * lb.size.y * lb.size.z;
            return true;
        }

        // 보이는 메시들의 범위 (이 오브젝트 기준)
        private Bounds LocalBounds()
        {
            bool any = false;
            Bounds lb = new Bounds(Vector3.zero, Vector3.one);
            foreach (MeshFilter f in GetComponentsInChildren<MeshFilter>(false))
            {
                Renderer r = f.GetComponent<Renderer>();
                if (f.sharedMesh == null || r == null || !r.enabled || r is TrailRenderer) continue;
                Bounds mb = f.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 k = new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f);
                    Vector3 p = transform.InverseTransformPoint(f.transform.TransformPoint(mb.center + Vector3.Scale(mb.extents, k)));
                    if (!any) { lb = new Bounds(p, Vector3.zero); any = true; }
                    else lb.Encapsulate(p);
                }
            }
            return lb;
        }

        // 물리 몸체: 원래 충돌체는 끄고 상자 하나 (조금 작게 → 처음에 붙어 있던 것끼리 덜 밀침). 충돌체는 잠깐 뒤에 켬 (떨어져 나오며 바로 부딪히지 않게)
        private void Solidify()
        {
            foreach (Collider c in GetComponentsInChildren<Collider>(true)) c.enabled = false;
            gameObject.layer = GB.DebrisLayer;
            Bounds lb = LocalBounds();
            box = gameObject.AddComponent<BoxCollider>();
            box.center = lb.center;
            box.size = Vector3.Max(lb.size * 0.9f, Vector3.one * 0.05f);
            box.enabled = false;
            rb = GetComponent<Rigidbody>();
            if (rb == null) rb = gameObject.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.isKinematic = false;
            rb.mass = mass;
            rb.linearDamping = drag;
            rb.angularDamping = 0.05f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.maxDepenetrationVelocity = 1.5f;
            rb.centerOfMass = lb.center;
            rb.linearVelocity = velocity;
            rb.angularVelocity = spin * Mathf.Deg2Rad;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            age += dt;
            if (!big)
            {
                transform.position += velocity * dt;
                transform.Rotate(spin * dt, Space.World);
                float left = life - age;
                if (left < 1.5f) transform.localScale = s0 * Mathf.Max(0f, left / 1.5f);
                if (left <= 0f) Destroy(gameObject);
                return;
            }
            if (solid && box != null && !box.enabled && age >= CollideDelay) box.enabled = true;

            // v047 정거장보다 아래(해왕성 대기 쪽)로 내려간 만큼 붉게 (red 0→1), 완전히 붉어지면 불이 붙음 (burn 0→BurnTime). 정거장 = 원점, 아래 = -y
            float depth = -(rb != null ? rb.worldCenterOfMass.y : transform.position.y);
            float red = Mathf.InverseLerp(heatFrom, heatFrom + (HeatFull - HeatFrom), depth);
            if (!burning && !fading && age >= maxAge)
            {
                if (depth > heatFrom * 0.6f) red = 1f;                                   // 대기 쪽: 그 자리에서 불붙음
                else { fading = true; solid = false; if (box != null) box.enabled = false; }   // 정거장 위·옆: 불 없이 작아져 사라짐
            }
            if (fading)
            {
                fade += dt;
                transform.localScale = s0 * Mathf.Max(0f, 1f - fade / FadeTime);
                if (fade >= FadeTime) Destroy(gameObject);
                return;
            }
            if (!burning && red >= 1f) { burning = true; solid = false; if (box != null) box.enabled = false; }
            float ign = 0f, shrink = 0f;
            if (burning)
            {
                burn += dt;
                ign = Mathf.Clamp01(burn / (BurnTime * 0.35f));
                shrink = Mathf.Clamp01((burn - BurnTime * 0.45f) / (BurnTime * 0.55f));
            }
            if (red > 0f || burning)
            {
                Color glowRed = new Color(1.1f, 0.12f, 0.04f);
                Color hot = Color.Lerp(new Color(0.9f, 1.25f, 1.8f), new Color(0.35f, 0.6f, 1.8f), ign);   // v030 불: 푸른 청백색 → 진한 파랑 (붉은 계열 아님)
                Color want = burning ? Color.Lerp(glowRed, hot, ign) : glowRed;
                float k = burning ? 1f : red * red;   // 처음엔 은은하게, 멀어질수록 진하게
                for (int i = 0; i < rs.Length; i++)
                {
                    if (rs[i] == null || rs[i] is TrailRenderer) continue;
                    mpb.Clear();
                    mpb.SetColor("_BaseColor", Color.Lerp(baseCols[i], want, k));
                    rs[i].SetPropertyBlock(mpb);
                }
            }
            if (!burning) return;
            Trail(ign, shrink);
            transform.localScale = s0 * (1f - shrink);
            if (burn >= BurnTime) { DropTrail(); Destroy(gameObject); }
        }

        void FixedUpdate()
        {
            if (rb == null) return;
            rb.AddForce(Vector3.down * Mathf.Min(PullMax, age * PullRamp * pullBoost), ForceMode.Acceleration);   // 해왕성 쪽으로 점점 세게
        }

        // 대기 마찰열 꼬리: 무게 중심에서 뒤로 (흰빛 → 주황 → 붉게 사라짐). 굵기는 달아오른 만큼, 다 타 갈수록 가늘게
        private void Trail(float heat, float shrink)
        {
            if (heat <= 0.02f) return;
            if (!trailMade)
            {
                trailMade = true;
                var go = new GameObject("ReentryTrail");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = box != null ? box.center : Vector3.zero;
                trail = go.AddComponent<TrailRenderer>();
                trail.sharedMaterial = FxKit.AddLine;   // v157 점 디더 꼬리 (예전 = 매끈한 띠)
                trail.time = 0.9f;
                trail.minVertexDistance = Mathf.Max(0.2f, size * 0.15f);
                trail.numCapVertices = 2;
                trail.alignment = LineAlignment.View;
                trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                trail.receiveShadows = false;
                trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.3f, 0.65f), new Keyframe(1f, 0f));
                var g = new Gradient();
                g.SetKeys(
                    new[] { new GradientColorKey(new Color(0.88f, 0.96f, 1f), 0f), new GradientColorKey(new Color(0.55f, 0.78f, 1f), 0.25f),
                            new GradientColorKey(new Color(0.2f, 0.4f, 1f), 0.6f), new GradientColorKey(new Color(0.06f, 0.12f, 0.6f), 1f) },   // v030 청백 → 진한 파랑
                    new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.7f, 0.3f), new GradientAlphaKey(0f, 1f) });
                trail.colorGradient = g;
            }
            if (trail != null) trail.widthMultiplier = Mathf.Min(size, 2.5f) * 1.1f * heat * (1f - shrink * 0.7f);   // v048 큰 잔해도 꼬리 굵기는 2.75m까지 (긴 판재에 거대한 불꽃이 붙지 않게)
        }

        // 다 타면 꼬리만 떼어 남겨 자연스럽게 사라지게
        private void DropTrail()
        {
            if (trail == null) return;
            trail.transform.SetParent(null, true);
            trail.emitting = false;
            Destroy(trail.gameObject, trail.time + 0.2f);
            trail = null;
        }

        // 부딪힘: 잔해끼리는 튕기기만. 정거장 모듈 · 플레이어 · 적·데브리는 빠르게 박으면 피해
        void OnCollisionEnter(Collision c)
        {
            if (!big || rb == null || Time.time < nextHit) return;
            Collider o = c.collider;
            if (o == null || o.GetComponentInParent<WreckBurn>() != null) return;
            Vector3 com = rb.worldCenterOfMass;
            Vector3 p = c.contactCount > 0 ? c.GetContact(0).point : com;
            Vector3 dir = p - com;
            float k = 2f + size * 2.5f;   // 4m 잔해(반지름 2)가 4m/s로 박으면 ≈ 28

            TetherPlayer pl = o.GetComponentInParent<TetherPlayer>();
            if (pl != null)
            {
                // 플레이어가 밀고 들어온 건 빼고, 잔해가 다가온 속도만
                float approach = Vector3.Dot(rb.linearVelocity, (pl.transform.position - com).normalized);
                if (approach < MinImpact) return;
                nextHit = Time.time + 0.4f;
                pl.TakeHit(approach * k * 0.4f, com);
                return;
            }
            float rel = c.relativeVelocity.magnitude;
            if (rel < MinImpact) return;

            StationSection sec = o.GetComponentInParent<StationSection>();
            if (sec == null)
            {
                ModuleSlot slot = o.GetComponentInParent<ModuleSlot>();
                if (slot != null) sec = slot.Module != null ? slot.Module : slot.Station.Core;
            }
            if (sec != null)
            {
                if (age < 3f || sec.State == SectionState.Lost) return;   // 막 떨어져 나온 잔해는 옆 모듈을 안 깎음
                nextHit = Time.time + 0.4f;
                sec.Damage(rel * k, p, dir, Mathf.Clamp(size * 0.6f, 0.6f, 2f));
                if (IsPlate) Break(p);   // v043 판재는 박으면 부서짐
                return;
            }
            Debris d = o.GetComponentInParent<Debris>();
            if (d != null && d.Alive)
            {
                nextHit = Time.time + 0.4f;
                WeaponFx.HitSpark(p, dir, d.Size);
                d.Hit(rel * k);
            }
        }
    }
}
