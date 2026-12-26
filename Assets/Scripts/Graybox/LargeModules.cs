using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectN
{
    // ── v064 전술 무기고: 선외 활동 정비 거점 ──
    //  v066 개편: 보급 재사용 대기 없앰 → 20m 안에 있으면 탄약·절단기 자동 보충 · 겨누고 F = 상점 (Tab = 장비 / 강화 · 숫자 키 = 구매 · F = 닫기)
    //   장비 = 개인 화기 (카빈·절단기 말고는 여기서 삼) · 소모품 3종 (7·8·9로 씀) / 강화 = Upgrades.Armory 갈래 (무기고 레벨 필요)
    //   Lv2 생명선 +15m · 상점 -10% / Lv3 생명선 +30m · 상점 -20% · 과부하 탄창
    //  v130 대형 → 일반 모듈 (척추·곁가지 자리 · 여럿 · 5단계): 할인·생명선은 ModuleDefs 표 (가장 높은 무기고 기준) · 18m 안 요격·방어 모듈 연사 +6~12% (Station.RateMul)
    public class ArmoryModule : MonoBehaviour
    {
        public static ArmoryModule Open { get; private set; }
        public static int Tab;   // v142 0 무기 · 1 소모품 · 2 강화

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Open = null; Tab = 0; }

        public const float UseRange = 32f, CloseRange = 50f, RefillRange = 20f;
        private StationSection sec;
        private ModuleFactory.LargeRig rig;
        private float pulse, nextRefill;
        private MaterialPropertyBlock mpb;

        public StationSection Section => sec;
        public int Level => sec != null ? Mathf.Clamp(sec.Level, 1, ModuleDefs.MaxLevel) : 1;
        public bool Usable => sec != null && sec.Operational;
        public float ReadyIn => 0f;
        public bool Near { get; private set; }
        public string StatusText => !Usable ? "작동 불가" : Near ? "자동 보충 중 (20m 안)" : "상점 · 20m 안 자동 보충";

        public class Entry { public string Name, Info, Price, Why, Model; public bool Can; public System.Func<bool> Buy; }   // v069 Model = 무기 코드 (미리보기)

        public void Init(StationSection s, ModuleFactory.LargeRig r)
        {
            sec = s;
            rig = r;
            mpb = new MaterialPropertyBlock();
        }

        public void Use(TetherPlayer p)
        {
            if (p == null) return;
            if (!Usable) { Alerts.Push("무기고 작동 불가 (손상·동력)", new Color(1f, 0.45f, 0.35f), 2f); Sfx.Play("ui.deny"); return; }
            Open = this;
            Focus = -1;
            OrbitCamera.SetLock(false);   // v069 넓은 창 · 마우스로 고름 (그동안 캐릭터 조작 멈춤)
            Sfx.Play("ui.open");
        }

        public static void Close()
        {
            if (Open == null) return;
            Open = null;
            WeaponPreview.Hide();
            if (TetherPlayer.Main != null && TetherPlayer.Main.Eva && !GrayboxHUD.Paused) OrbitCamera.SetLock(true);
            Sfx.Play("ui.click");
        }

        public static int Focus = -1;   // v069 상점에서 고른 상품 (미리보기·설명)

        // 지금 탭의 상품 목록
        public static List<Entry> Entries(Station st)
        {
            var list = new List<Entry>();
            if (Tab == 0) return list;   // v142 무기 = 그림 칸 (GrayboxHUD.Field · PutWeapon)
            if (Tab == 1)
            {
                for (int i = 0; i < Upgrades.ConsName.Length; i++)
                {
                    int ci = i;
                    string why = Upgrades.ConsBlock(st, i);
                    list.Add(new Entry { Name = $"{Upgrades.ConsName[i]}  {Upgrades.ConsCount(i)}/{Upgrades.ConsMax[i]}", Info = $"[{3 + i}] {Upgrades.ConsDesc[i]}", Price = $"He-3 {Upgrades.ShopPrice(Upgrades.ConsCost[i])}", Why = why, Can = why == null, Buy = () => Upgrades.BuyCons(st, ci) });
                }
            }
            else
            {
                foreach (UpgradeDef u in Upgrades.ArmoryItems)
                {
                    UpgradeDef u2 = u;
                    int lv = Upgrades.Lv(u.Code);
                    bool max = lv >= u.Max;
                    bool can = Upgrades.CanBuy(st, u, out string why);
                    list.Add(new Entry { Name = $"{u.Name}  {lv}/{u.Max}", Info = max ? u.Effect[u.Max - 1] : "다음  " + u.Effect[lv] + (u.Effect[lv].Contains(u.Desc.Split(' ')[0]) ? "" : " · " + u.Desc), Price = max ? "최고" : $"He-3 {Upgrades.CostOf(u, lv)}", Why = max ? "최고" : why, Can = can, Buy = () => Upgrades.Buy(st, u2) });
                }
            }
            return list;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            pulse = Mathf.MoveTowards(pulse, 0f, dt * 1.5f);
            if (sec != null && sec.State != SectionState.Lost) Upgrades.ArmoryLv = Upgrades.ArmoryLevel(sec.Station);   // v130 여럿이면 가장 높은 것 (떨어져 나간 무기고는 손대지 않음)
            TetherPlayer p = TetherPlayer.Main;
            Near = Usable && p != null && p.Eva && (p.transform.position - sec.Center).sqrMagnitude < RefillRange * RefillRange;
            if (Near && Time.time >= nextRefill)
            {
                nextRefill = Time.time + 0.5f;
                if (p.RefillAmmo()) { pulse = Mathf.Max(pulse, 0.5f); if (rig.kiosk != null) GrayboxFx.Burst(rig.kiosk.position, 0.6f, ModuleFactory.ArmoryCol); }
            }
            if (rig.holo != null)
            {
                rig.holo.localRotation = Quaternion.Euler(0f, 0f, Time.time * (Near ? 60f : 25f));
                rig.holo.gameObject.SetActive(sec != null && sec.State != SectionState.Wrecked);
            }
            if (rig.lamps != null)
            {
                float k = Usable ? 1.6f + 0.6f * Mathf.Sin(Time.time * 3f) + pulse * 3f : 0.15f;
                mpb.SetColor("_EmissionColor", ModuleFactory.ArmoryCol * k);
                foreach (Renderer r in rig.lamps) if (r != null) r.SetPropertyBlock(mpb);
            }
            if (Open != this) return;
            if (p == null || !p.Eva || p.Reeling || !Usable || (p.transform.position - sec.Center).sqrMagnitude > CloseRange * CloseRange) { Close(); return; }
            if (GrayboxHUD.Paused) return;
            if (GB.Pressed(Key.Tab)) { Tab = (Tab + 1) % 3; Focus = -1; Sfx.Play("ui.click"); }
            if (Tab == 0)   // v142 1·2 = 고른 무기를 그 칸에
            {
                for (int i = 0; i < Loadout.Slots; i++)
                    if (Focus >= 0 && GB.Pressed((Key)((int)Key.Digit1 + i))) PutWeapon(i, Focus);
                return;
            }
            List<Entry> items = Entries(sec.Station);
            for (int i = 0; i < items.Count && i < 9; i++)
                if (GB.Pressed((Key)((int)Key.Digit1 + i))) { Focus = i; TryBuy(items[i]); }
        }

        // v142 무기 weapon을 slot 칸에 (안 가졌으면 사서) · 가진 것끼리는 공짜로 바꿈
        public static bool PutWeapon(int slot, int weapon)
        {
            ArmoryModule am = Open;
            if (am == null || Loadout.Now(slot) == weapon) return false;
            Station st = am.sec.Station;
            if (!Upgrades.Owns(weapon))
            {
                string why = Upgrades.WeaponBlock(st, weapon);
                if (why != null || !Upgrades.BuyWeapon(st, weapon)) { Alerts.Push($"{WeaponDefs.All[weapon].Name}: {why}", new Color(1f, 0.6f, 0.4f), 1.8f); Sfx.Play("ui.deny"); return false; }
                am.pulse = 1f;
                if (am.rig.kiosk != null) GrayboxFx.Burst(am.rig.kiosk.position, 1f, ModuleFactory.ArmoryCol);
            }
            Loadout.SetNow(slot, weapon);
            Sfx.Play("fp.draw");
            return true;
        }

        // v069 상점 창 버튼·숫자 키 공통
        public static bool TryBuy(Entry e)
        {
            ArmoryModule am = Open;
            if (e != null && e.Can && e.Buy())
            {
                TetherPlayer.Main?.Resupply(false);
                if (am != null)
                {
                    am.pulse = 1f;
                    if (am.rig.kiosk != null) GrayboxFx.Burst(am.rig.kiosk.position, 1f, ModuleFactory.ArmoryCol);
                }
                return true;
            }
            if (e != null) Alerts.Push($"{e.Name}: {e.Why}", new Color(1f, 0.6f, 0.4f), 1.8f);
            Sfx.Play("ui.deny");
            return false;
        }

        void OnDestroy()
        {
            if (Open == this) Open = null;
            Upgrades.ArmoryLv = 0;
        }
    }

    // ── v064 궤도 위상 방벽: 정거장 위쪽 반구 돔 실드 ──
    //  가운데 = 정거장 원점(사령부)보다 Drop m 아래 · 반지름 = 정거장 크기(Extent) + 5 (최소 40m). 가운데 높이보다 위로 들어오는 것만 막음 (아래쪽 코어·테더·추진기는 그대로)
    //  막는 것: 돔 밖에서 안으로 들어오는 데브리·적 탄(돔 면에서 터짐) · 적 레일·광선·절단 (PhaseBarrier 판정에 같이 걸림). 적 함선 몸체는 안 막음
    //  실드 용량 = Stat · 3초 안 맞으면 초당 Rate 회복 · 0이 되면 깨져 10초 뒤 30%로 다시 전개 · 동력이 끊기면 내려감 (남은 실드는 그대로)
    public class DomeShieldModule : MonoBehaviour
    {
        public static DomeShieldModule Up { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Up = null; domeMesh = null; bandMesh = null; }

        public const float Drop = 5.5f, MinR = 42f, RegenDelay = 3f, RaiseTime = 1.4f, Restart = 0.3f;   // v066 반지름 42m 고정 · 붕괴 뒤 재전개 = Def.Range (18/15/12초)
        public const float OverCd = 45f, OverTime = 5f, OverPower = 60f, OverAbsorb = 0.95f;   // v066 능동 과충전
        private static readonly Color Weak = new Color(1f, 0.55f, 0.3f);
        private StationSection sec;
        private ModuleFactory.LargeRig rig;
        private float hp, cap, lastHit = -99f, brokenUntil = -99f, raise01, flash, R = MinR, nextFx, nextSfx;
        private GameObject dome;
        private Material domeMat;
        private LineRenderer rim, beam;
        private MaterialPropertyBlock mpb;
        private static Mesh domeMesh, bandMesh;
        private Material bandMat;   // v069 가장자리 띠: 적도(반경 테두리)에서 진하고 꼭대기로 갈수록 옅게

        public float Shield01 => cap > 0f ? Mathf.Clamp01(hp / cap) : 0f;
        public float Hp => hp;
        public float Cap => cap;
        public float BrokenLeft => Mathf.Max(0f, brokenUntil - Time.time);
        public Vector3 Center => sec != null && sec.Station != null ? sec.Station.transform.position + Vector3.down * Drop : transform.position;
        public float Radius => R;
        public string StatusText => BrokenLeft > 0f ? $"방벽 붕괴 · 재전개 {BrokenLeft:0}초" : Overcharged ? $"과충전 {OverLeft:0.0}초 · 피해 95% 흡수" : Up == this ? $"전개 중 · 실드 {hp:0}/{cap:0}" : sec != null && !sec.Operational ? "꺼짐 (손상·동력)" : "전개 준비";
        private float overUntil = -99f, overReadyAt = -99f;
        public bool Overcharged => Time.time < overUntil;
        public float OverLeft => Mathf.Max(0f, overUntil - Time.time);
        public float OverReadyIn => Mathf.Max(0f, overReadyAt - Time.time);
        public string OverBlock => Up != this ? "방벽 꺼짐" : Overcharged ? "과충전 중" : OverReadyIn > 0f ? $"{OverReadyIn:0}초" : null;
        // v066 능동 과충전: 5초 동안 실드가 받는 피해 95% 흡수 + 작은 적 탄 소멸 · 동력 +60 · 재사용 45초
        public bool Overcharge()
        {
            if (OverBlock != null) return false;
            if (Net.Ask(NetCmd.Over, sec.Slot)) return true;   // v184
            overUntil = Time.time + OverTime;
            overReadyAt = Time.time + OverCd;
            flash = 1f;
            if (rig.emitter != null) Sfx.At("mt.charge", rig.emitter.position, 1f, 1.2f);
            Alerts.Push("위상 방벽 과충전 · 5초", ModuleFactory.DomeCol, 2f);
            return true;
        }

        public void Init(StationSection s, ModuleFactory.LargeRig r)
        {
            sec = s;
            rig = r;
            cap = hp = s.Def.Stat[0];
            mpb = new MaterialPropertyBlock();
        }

        // v183 방벽 세기 · 과충전 · 붕괴는 방장 것
        public void NetWrite(System.IO.BinaryWriter w) { w.Write((byte)Mathf.CeilToInt(Shield01 * 255f)); w.Write((byte)Mathf.CeilToInt(Mathf.Min(25f, OverLeft) * 10f)); w.Write((byte)Mathf.CeilToInt(Mathf.Min(250f, OverReadyIn))); w.Write((byte)Mathf.CeilToInt(Mathf.Min(25f, BrokenLeft) * 10f)); }
        public static Vector4 NetRead(System.IO.BinaryReader r) => new Vector4(r.ReadByte() / 255f, r.ReadByte() * 0.1f, r.ReadByte(), r.ReadByte() * 0.1f);
        public void NetApply(Vector4 v)
        {
            float now = Time.time;
            if (v.w > 0.3f && BrokenLeft <= 0f && Up == this) { Break(); }
            hp = cap * v.x;
            brokenUntil = v.w > 0f ? now + v.w : -99f;
            if (v.y > 0f && !Overcharged) { flash = 1f; if (rig.emitter != null) Sfx.At("mt.charge", rig.emitter.position, 1f, 1.2f); }
            overUntil = v.y > 0f ? now + v.y : -99f;
            overReadyAt = now + v.z;
        }

        void Update()
        {
            float dt = Time.deltaTime, now = Time.time;
            Station st = sec != null ? sec.Station : null;
            int lv = Mathf.Clamp(sec.Level, 1, ModuleDefs.MaxLevel) - 1;
            float want = sec.Def.Stat[lv];
            if (want > cap) hp += want - cap;   // 강화하면 늘어난 만큼 채움
            cap = want;
            hp = Mathf.Min(hp, cap);
            bool can = st != null && !st.Dead && sec.Operational && now >= brokenUntil && (Up == null || Up == this);
            if (can)
            {
                if (Up != this)
                {
                    Up = this;
                    if (hp <= 0f) hp = cap * Restart;
                    if (rig.emitter != null) Sfx.At("mt.charge", rig.emitter.position, 0.9f, 0.7f);
                }
                if (now - lastHit > RegenDelay) hp = Mathf.Min(cap, hp + sec.Def.Rate[lv] * dt);
            }
            else if (Up == this) Up = null;
            raise01 = Mathf.MoveTowards(raise01, Up == this ? 1f : 0f, dt / (Up == this ? RaiseTime : 0.35f));
            R = MinR;   // v066 고정
            sec.PowerExtra = Overcharged ? OverPower : 0f;
            if (Overcharged) flash = Mathf.Max(flash, 0.35f + 0.15f * Mathf.Sin(now * 20f));
            flash = Mathf.MoveTowards(flash, 0f, dt * 3f);
            Visual(now);
        }

        // 돔 밖에서 안으로 들어오는 데브리·적 탄: 돔 면에서 막음 (적 함선 몸체는 지나감)
        void FixedUpdate()
        {
            if (Up != this || raise01 < 0.6f) return;
            Vector3 c = Center;
            float r = R * Smooth(raise01);
            List<Debris> all = Debris.All;
            for (int i = all.Count - 1; i >= 0 && Up == this; i--)
            {
                Debris d = all[i];
                if (d == null || !d.Alive || d.Kind == TargetKind.Enemy) continue;
                Vector3 o = d.transform.position - c;
                if (o.y < -0.2f) continue;
                float dist = o.magnitude, rr = r + d.Size * 0.6f;
                if (dist > rr || dist < r - 10f || Vector3.Dot(d.Velocity, o) >= 0f) continue;
                Vector3 at = c + o / Mathf.Max(0.01f, dist) * r;
                if (d is EnemyShot es) { if (!(Overcharged && !es.Rocket)) Absorb(at, es.Rocket ? 60f : 15f); es.Fizzle(); }   // v066 과충전 중 작은 탄은 그냥 사라짐
                else { Absorb(at, (d.IsChunk ? ModuleDefs.ChunkImpact : 12f) * d.Power); d.Hit(1e6f); }   // v077 피해는 Power 기준
            }
        }

        // 선분 a → b가 돔 밖에서 안으로 들어가면 true (들어간 곳 at). 가운데 높이보다 아래로 들어가면 안 막음
        public bool Segment(Vector3 a, Vector3 b, out Vector3 at)
        {
            at = b;
            if (Up != this || raise01 < 0.6f) return false;
            Vector3 c = Center, d = b - a, f = a - c;
            float r = R * Smooth(raise01);
            float A = Vector3.Dot(d, d), C = Vector3.Dot(f, f) - r * r;
            if (A < 1e-6f || C <= 0f) return false;   // a가 이미 안
            float B = 2f * Vector3.Dot(f, d), disc = B * B - 4f * A * C;
            if (disc < 0f) return false;
            float t = (-B - Mathf.Sqrt(disc)) / (2f * A);
            if (t < 0f || t > 1f) return false;
            Vector3 p = a + d * t;
            if (p.y < c.y - 0.2f) return false;
            at = p;
            return true;
        }

        public void Absorb(Vector3 p, float dmg)
        {
            if (Up != this) return;
            if (Overcharged) dmg *= 1f - OverAbsorb;   // v066
            if (!NetWorld.Guest) hp -= dmg;
            lastHit = Time.time;
            flash = Mathf.Min(1f, flash + 0.35f + dmg * 0.004f);
            Color col = Color.Lerp(Weak, ModuleFactory.DomeCol, Shield01);
            if (Time.time >= nextFx)
            {
                nextFx = Time.time + 0.05f;
                GrayboxFx.Ring(p, (p - Center).normalized, Mathf.Clamp(2f + dmg * 0.04f, 2f, 7f), col, 0.25f, 0.4f);
                DotFx.Flash(p, Mathf.Clamp(1.2f + dmg * 0.02f, 1.2f, 4f), col);
            }
            if (Time.time >= nextSfx) { nextSfx = Time.time + 0.08f; Sfx.At("st.hit", p, 0.6f, 1.4f); }
            if (hp <= 0f) Break();
        }

        private void Break()
        {
            hp = 0f;
            float bt = sec.Def.Range[Mathf.Clamp(sec.Level, 1, ModuleDefs.LargeMaxLevel) - 1];   // v066 18/15/12초
            brokenUntil = Time.time + bt;
            Up = null;
            Vector3 c = Center;
            for (int i = 0; i < 10; i++)
            {
                Vector3 n = Random.onUnitSphere;
                n.y = Mathf.Abs(n.y);
                DotFx.Boom(c + n * R, 4f, ModuleFactory.DomeCol);
            }
            Sfx.At("exp.mid", rig.emitter != null ? rig.emitter.position : c, 1f, 0.7f);
            Alerts.Push($"위상 방벽 붕괴 · {bt:0}초 뒤 재전개", new Color(1f, 0.45f, 0.35f), 2.5f);
        }

        private static float Smooth(float x) => x * x * (3f - 2f * x);
        private static float rr0(Vector3 c, Camera cm) => Vector3.Distance(cm.transform.position, c);

        // v211 점 디더 없는 아주 옅은 더하기 막 (FxGlow _Raw)
        private static Material Thin()
        {
            Material m = DotFx.Film(null);
            m.SetFloat("_Raw", 1f);
            return m;
        }

        private void Visual(float now)
        {
            Vector3 c = Center;
            float e = Smooth(raise01);
            Color col = Color.Lerp(Weak, ModuleFactory.DomeCol, Shield01);
            // 발생기 코일·구슬·창: 전개 중엔 맥동 · 붕괴·꺼짐이면 어둡게
            if (rig.lamps != null)
            {
                float k = Up == this ? 1.8f + 0.5f * Mathf.Sin(now * 4f) + flash * 2f : BrokenLeft > 0f ? 0.4f + 0.4f * Mathf.Abs(Mathf.Sin(now * 9f)) : 0.3f;
                mpb.SetColor("_EmissionColor", col * k);
                foreach (Renderer r in rig.lamps) if (r != null) r.SetPropertyBlock(mpb);
            }
            bool show = e > 0.001f;
            if (!show)
            {
                if (dome != null) { dome.SetActive(false); rim.enabled = false; beam.enabled = false; }
                return;
            }
            if (dome == null) Build();
            dome.SetActive(true);
            dome.transform.position = c;
            dome.transform.localScale = Vector3.one * R * e;
            // v211 눈이 아프다는 의견 (사용자 12-26): 점 띠 → 가는 선 · 평소엔 겨우 보일 만큼 · 맞을 때만 잠깐 또렷하게 · 돔 안에서 볼 땐 더 옅게
            Camera cm = Camera.main;
            float inside = cm != null ? Mathf.Clamp01((rr0(c, cm) - R * 0.8f) / (R * 0.4f)) : 1f;   // 0 = 안 · 1 = 밖
            float a = (Mathf.Lerp(0.03f, 0.08f, inside) + flash * 0.22f) * e;
            domeMat.SetColor("_Color", new Color(col.r, col.g, col.b, a));
            bandMat.SetColor("_Color", new Color(col.r, col.g, col.b, (Mathf.Lerp(0.04f, 0.08f, inside) + flash * 0.12f) * e));
            rim.enabled = beam.enabled = true;
            const int N = 72;
            float rr = R * e;
            for (int i = 0; i < N; i++)
            {
                float ang = i * Mathf.PI * 2f / N;
                rim.SetPosition(i, c + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * rr);
            }
            Color rc = col * (Mathf.Lerp(0.16f, 0.28f, inside) + flash * 0.5f);
            rc.a = e;
            rim.startColor = rim.endColor = rc;
            if (rig.emitter != null)
            {
                Vector3 p = rig.emitter.position, o = p - c;
                float s = -o.y + Mathf.Sqrt(Mathf.Max(0f, o.y * o.y - (o.sqrMagnitude - rr * rr)));
                beam.SetPosition(0, p);
                beam.SetPosition(1, p + Vector3.up * Mathf.Max(0.5f, s));
                beam.startColor = beam.endColor = rc;
            }
        }

        private void Build()
        {
            if (domeMesh == null) domeMesh = GeoDome(2);
            dome = new GameObject("PhaseDome");
            dome.AddComponent<MeshFilter>().sharedMesh = domeMesh;
            domeMat = Thin();
            var mr = dome.AddComponent<MeshRenderer>();
            mr.sharedMaterial = domeMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            // v069 가장자리 (돔 자식: 같이 커짐)
            if (bandMesh == null) bandMesh = BandMesh();
            var band = new GameObject("PhaseDomeEdge");
            band.transform.SetParent(dome.transform, false);
            band.AddComponent<MeshFilter>().sharedMesh = bandMesh;
            bandMat = Thin();
            var br = band.AddComponent<MeshRenderer>();
            br.sharedMaterial = bandMat;
            br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            br.receiveShadows = false;
            rim = new GameObject("PhaseDomeRim").AddComponent<LineRenderer>();
            rim.useWorldSpace = true;
            rim.loop = true;
            rim.positionCount = 72;
            rim.startWidth = rim.endWidth = 0.35f;   // v211 1.1 → 0.35
            BeamTex.Apply(rim, BeamTex.Style.Soft, ModuleFactory.DomeCol);
            beam = new GameObject("PhaseDomeBeam").AddComponent<LineRenderer>();
            beam.useWorldSpace = true;
            beam.positionCount = 2;
            beam.startWidth = 0.22f;
            beam.endWidth = 0.12f;
            BeamTex.Apply(beam, BeamTex.Style.Beam, ModuleFactory.DomeCol, 2f, 3f);
            foreach (LineRenderer lr in new[] { rim, beam })
            {
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
            }
        }

        // v211 가장자리 막: 적도에서 위로 7°까지만 옅게 (예전 = 55°까지 점이 깔림)
        private static Mesh BandMesh()
        {
            const int Seg = 72, Rows = 4;
            const float MaxLat = 7f;
            var v = new List<Vector3>();
            var c = new List<Color>();
            var idx = new List<int>();
            for (int r = 0; r <= Rows; r++)
            {
                float t = r / (float)Rows, lat = MaxLat * t * Mathf.Deg2Rad, y = Mathf.Sin(lat), cr = Mathf.Cos(lat);
                for (int s = 0; s <= Seg; s++)
                {
                    float ang = s * Mathf.PI * 2f / Seg;
                    v.Add(new Vector3(Mathf.Cos(ang) * cr, y, Mathf.Sin(ang) * cr));
                    c.Add(new Color(1f, 1f, 1f, (1f - t) * (1f - t)));
                }
            }
            for (int r = 0; r < Rows; r++)
                for (int s = 0; s < Seg; s++)
                {
                    int a = r * (Seg + 1) + s, b = a + Seg + 1;
                    idx.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            var m = new Mesh { name = "PhaseDomeEdge" };
            m.SetVertices(v);
            m.SetColors(c);
            m.SetTriangles(idx, 0);
            m.RecalculateBounds();
            return m;
        }

        // 측지 돔 (정이십면체를 n번 쪼갠 위 반구, 반지름 1) · v211 면이 아니라 모서리만 한 점 굵기 선으로 (예전 = 모서리마다 굵은 점 띠). 적도 아래로 걸친 꼭짓점은 적도로 올림
        private static Mesh GeoDome(int n)
        {
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            Vector3[] p =
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            int[] f = { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
            var tris = new List<Vector3>();
            for (int i = 0; i < f.Length; i++) tris.Add(p[f[i]].normalized);
            for (int k = 0; k < n; k++)
            {
                var next = new List<Vector3>(tris.Count * 4);
                for (int i = 0; i < tris.Count; i += 3)
                {
                    Vector3 a = tris[i], b = tris[i + 1], c = tris[i + 2];
                    Vector3 ab = (a + b).normalized, bc = (b + c).normalized, ca = (c + a).normalized;
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                tris = next;
            }
            var v = new List<Vector3>();
            var idx = new List<int>();
            var done = new HashSet<Vector3>();   // 이웃한 두 삼각형이 같은 모서리를 두 번 그리지 않게 (가운데 자리로 구별)
            for (int i = 0; i < tris.Count; i += 3)
            {
                if (Mathf.Max(tris[i].y, Mathf.Max(tris[i + 1].y, tris[i + 2].y)) <= 0.001f) continue;
                for (int q = 0; q < 3; q++)
                {
                    Vector3 a = Up0(tris[i + q]), b = Up0(tris[i + (q + 1) % 3]), mid = (a + b) * 0.5f;
                    if (a.y + b.y < 0.002f) continue;   // 적도 = 테두리 선이 따로 있음
                    if (!done.Add(new Vector3(Mathf.Round(mid.x * 1000f), Mathf.Round(mid.y * 1000f), Mathf.Round(mid.z * 1000f)))) continue;
                    idx.Add(v.Count); v.Add(a);
                    idx.Add(v.Count); v.Add(b);
                }
            }
            var m = new Mesh { name = "PhaseDome" };
            m.SetVertices(v);
            m.SetIndices(idx, MeshTopology.Lines, 0);
            m.bounds = new Bounds(Vector3.up * 0.5f, new Vector3(2f, 1f, 2f));
            return m;
        }
        private static Vector3 Up0(Vector3 w) => w.y < 0f ? new Vector3(w.x, 0f, w.z).normalized : w;

        void OnDestroy()
        {
            if (Up == this) Up = null;
            if (dome != null) Destroy(dome);
            if (rim != null) Destroy(rim.gameObject);
            if (beam != null) Destroy(beam.gameObject);
        }
    }

    // ── v064 무인 드론 출격 베이: 자율 요격·수리 드론 ──
    //  지붕 받침에 쉬다가 할 일이 생기면 하나씩 사출 (떠올라 레일을 따라 앞으로) → 일 → 배터리가 닳거나 할 일이 없으면 돌아와 내려앉아 충전
    //  임무: 자동(위협이 있으면 방공, 없으면 수리) · 방공(적 탄 먼저 → 데브리 → 적, 레이저) · 수리(가장 많이 다친 모듈, 녹색 빔)
    //  드론은 가까이 온 데브리·적 탄을 몸으로 막아 다침 → 잃으면 RebuildTime초 뒤 받침에 새로 보충. 수 = 레벨별 2·3·3·4·5
    public class DroneBayModule : MonoBehaviour
    {
        public enum Task { Auto, Defense, Repair }
        public static readonly int[] DroneCount = { 2, 3, 5, 5, 5 };   // v066 3단계
        public const float Speed = 38f, Accel = 60f, BatteryTime = 45f, RechargeTime = 7f, RebuildTime = 14f, GunRange = 36f, ShotGap = 0.3f, IdleTime = 5f, DroneHp = 40f, LaunchTime = 0.9f, LandTime = 0.8f;
        private enum DS { Docked, Launch, Fly, Return, Land, Lost }
        private class Drone
        {
            public Transform t;
            public DS st;
            public int rack;
            public float energy = 1f, hp = DroneHp, timer, nextShot, nextScan, idle, rebuildAt, phase;
            public Vector3 vel, from;
            public Debris target;
            public StationSection fix;
            public LineRenderer beam;
        }

        private StationSection sec;
        private ModuleFactory.LargeRig rig;
        private readonly List<Drone> drones = new List<Drone>();
        private float nextScan, nextLaunch;
        private bool needDef, lost;
        private StationSection fixTarget;
        private static Material bodyM, darkM, glowM, eyeM, guideHot;
        private Material guideDim;
        private MaterialPropertyBlock mpb;

        public Task Duty { get; set; } = Task.Auto;
        public int Total => drones.Count;
        public int Alive { get { int n = 0; foreach (Drone d in drones) if (d.st != DS.Lost) n++; return n; } }
        public int Out { get { int n = 0; foreach (Drone d in drones) if (d.st != DS.Lost && d.st != DS.Docked) n++; return n; } }
        public static string DutyName(Task t) => t == Task.Defense ? "방공" : t == Task.Repair ? "수리" : "자동";
        public string StatusText
        {
            get
            {
                int lostN = Total - Alive;
                return $"드론 {Alive}/{Total} · 출격 {Out} · 임무 {DutyName(Duty)}" + (lostN > 0 ? $" · 보충 중 {lostN}" : "");
            }
        }

        public void Init(StationSection s, ModuleFactory.LargeRig r)
        {
            sec = s;
            rig = r;
            mpb = new MaterialPropertyBlock();
            guideDim = rig.guide != null && rig.guide.Length > 0 ? rig.guide[0].sharedMaterial : null;
            if (guideHot == null) guideHot = GB.Unlit(ModuleFactory.DroneCol);
        }

        public void CycleDuty() { Duty = Duty == Task.Auto ? Task.Defense : Duty == Task.Defense ? Task.Repair : Task.Auto; }

        private Vector3 RackPos(int i) => rig.root.TransformPoint(rig.racks[Mathf.Clamp(i, 0, rig.racks.Length - 1)]);
        // v070 세로 사출 벽: 기수 = 위, 등 = 바깥 (받침에 배를 댐)
        private Quaternion DockRot => rig.root.rotation * Quaternion.Euler(0f, 0f, 180f);

        void Update()
        {
            float dt = Time.deltaTime, now = Time.time;
            Station st = sec != null ? sec.Station : null;
            if (sec == null || st == null) return;
            if (sec.State == SectionState.Lost)
            {
                if (!lost) { lost = true; foreach (Drone d in drones) if (d.st != DS.Lost) Kill(d, false); }
                return;
            }
            bool live = !st.Dead && sec.Operational;
            int lv = Mathf.Clamp(sec.Level, 1, ModuleDefs.MaxLevel) - 1;
            while (drones.Count < DroneCount[lv] && drones.Count < rig.racks.Length) drones.Add(NewDrone(drones.Count));
            if (now >= nextScan)
            {
                nextScan = now + 0.4f;
                needDef = live && AnyThreat(st, sec.Def.Range[lv]);
                fixTarget = live ? FindRepair(st) : null;
            }
            bool wantDef = Duty != Task.Repair && needDef;
            bool wantFix = Duty != Task.Defense && fixTarget != null && (Duty == Task.Repair || !needDef);
            bool launching = false;
            foreach (Drone d in drones)
            {
                Tick(d, st, live, wantDef, wantFix, lv, dt, now);
                if (d.st == DS.Launch) launching = true;
            }
            Guide(launching);
            if (rig.lamps != null)
            {
                mpb.SetColor("_EmissionColor", new Color(1f, 0.3f, 0.25f) * (Mathf.Repeat(now, 1.4f) < 0.15f ? 3f : 0.2f));
                foreach (Renderer r in rig.lamps) if (r != null) r.SetPropertyBlock(mpb);
            }
        }

        private void Tick(Drone d, Station st, bool live, bool wantDef, bool wantFix, int lv, float dt, float now)
        {
            Transform root = rig.root;
            Vector3 rack = RackPos(d.rack), up = Vector3.up, fwd = root.forward;
            switch (d.st)
            {
                case DS.Lost:
                    if (live && now >= d.rebuildAt) Rebuild(d);
                    return;
                case DS.Docked:
                    d.t.SetPositionAndRotation(rack, DockRot);
                    d.energy = Mathf.Min(1f, d.energy + dt / RechargeTime);
                    if (live && (wantDef || wantFix) && d.energy >= 0.6f && now >= nextLaunch)
                    {
                        nextLaunch = now + 0.35f;
                        d.st = DS.Launch;
                        d.timer = 0f;
                        d.idle = 0f;
                        Sfx.At("fly.rcs", rack, 1.3f, 0.7f);
                    }
                    return;
                case DS.Launch:
                {
                    d.timer += dt;
                    float u = Mathf.Clamp01(d.timer / LaunchTime);
                    float run = rig.mouth.z - root.InverseTransformPoint(rack).z + 6f;
                    Vector3 p = u < 0.35f ? rack + up * (1.6f * u / 0.35f) : rack + up * 1.6f + fwd * (run * Mathf.Pow((u - 0.35f) / 0.65f, 2f));
                    d.t.SetPositionAndRotation(p, DockRot);
                    if (u > 0.35f) Exhaust(d, 0.06f);
                    if (u >= 1f) { d.st = DS.Fly; d.vel = fwd * Speed * 0.8f; }
                    return;
                }
                case DS.Land:
                {
                    d.timer += dt / LandTime;
                    float e = d.timer * d.timer * (3f - 2f * d.timer);
                    d.t.position = Vector3.Lerp(d.from, rack, Mathf.Clamp01(e));
                    d.t.rotation = Quaternion.Slerp(d.t.rotation, DockRot, 1f - Mathf.Exp(-8f * dt));
                    if (d.timer >= 1f) { d.st = DS.Docked; d.vel = Vector3.zero; }
                    return;
                }
            }
            // 날아다니는 중 (Fly · Return)
            if (Hurt(d)) return;
            Vector3 pos = d.t.position, face = d.vel;
            bool beamOn = false;
            if (d.st == DS.Fly)
            {
                d.energy -= dt / BatteryTime;
                if (d.energy <= 0.12f || !live) { d.st = DS.Return; d.target = null; d.fix = null; }
            }
            if (d.st == DS.Return)
            {
                Vector3 goal = rack + up * 5f;
                Steer(d, goal, dt, Speed);
                if ((d.t.position - goal).sqrMagnitude < 2.5f) { d.st = DS.Land; d.timer = 0f; d.from = d.t.position; }
            }
            else if (wantDef)
            {
                d.fix = null;
                if (now >= d.nextScan || d.target == null || !d.target.Alive)
                {
                    d.nextScan = now + 0.35f;
                    d.target = PickTarget(d, st, sec.Def.Range[lv]);
                }
                if (d.target != null)
                {
                    d.idle = 0f;
                    Vector3 tp = d.target.AimFrom(pos), away = pos - tp;
                    float stand = Mathf.Clamp(GunRange * 0.55f, 8f, 22f);
                    Vector3 orbit = Quaternion.AngleAxis(now * 40f + d.phase, Vector3.up) * Vector3.forward * 4f;
                    Steer(d, tp + (away.sqrMagnitude > 0.01f ? away.normalized : Vector3.up) * stand + orbit, dt, Speed);
                    face = tp - d.t.position;
                    if (face.magnitude < GunRange && now >= d.nextShot) Shoot(d, st, lv, now);
                }
                else Patrol(d, st, dt, now);
            }
            else if (wantFix)
            {
                d.target = null;
                d.fix = fixTarget;
                d.idle = 0f;
                Vector3 c = d.fix.Center, o = c - st.transform.position;
                o = o.sqrMagnitude > 1f ? o.normalized : Vector3.up;
                float ext = Mathf.Clamp(d.fix.WorldBounds.extents.magnitude * 0.6f, 3f, 14f);
                Vector3 goal = c + (o + Vector3.up * 0.5f).normalized * (ext + 4f) + Quaternion.AngleAxis(d.phase, Vector3.up) * Vector3.forward * 3f;
                Steer(d, goal, dt, Speed * 0.8f);
                face = c - d.t.position;
                if (face.magnitude < ext + 12f && d.fix.Repair(sec.Def.Rate[lv] * dt))
                {
                    beamOn = true;
                    Beam(d, c);
                }
            }
            else Patrol(d, st, dt, now);
            if (d.beam != null && !beamOn) d.beam.enabled = false;
            if (face.sqrMagnitude > 0.01f) d.t.rotation = Quaternion.Slerp(d.t.rotation, Quaternion.LookRotation(face, Vector3.up), 1f - Mathf.Exp(-6f * dt));
            if (d.vel.sqrMagnitude > 25f) Exhaust(d, 0.12f);
        }

        private void Patrol(Drone d, Station st, float dt, float now)
        {
            d.target = null;
            d.idle += dt;
            if (d.idle > IdleTime) { d.st = DS.Return; return; }
            Vector3 goal = st.transform.position + Quaternion.AngleAxis(now * 12f + d.phase, Vector3.up) * Vector3.forward * (st.Extent + 10f) + Vector3.up * 6f;
            Steer(d, goal, dt, Speed * 0.6f);
        }

        private void Steer(Drone d, Vector3 goal, float dt, float speed)
        {
            Vector3 p = d.t.position, to = goal - p;
            float dist = to.magnitude;
            Vector3 want = dist > 0.3f ? to / dist * Mathf.Min(speed, dist * 1.6f) : Vector3.zero;
            float sp = d.vel.magnitude;
            if (sp > 1f && Physics.Raycast(p, d.vel / sp, out RaycastHit h, sp * 0.7f + 2f, GB.StationMask, QueryTriggerInteraction.Ignore))
                want += h.normal * speed;   // 정거장 비켜 감
            d.vel = Vector3.MoveTowards(d.vel, want, Accel * dt);
            d.t.position = p + d.vel * dt;
        }

        private void Shoot(Drone d, Station st, int lv, float now)
        {
            d.nextShot = now + ShotGap;
            Vector3 from = d.t.TransformPoint(new Vector3(0f, 0f, 1.1f)), aim = d.target.AimFrom(d.t.position) + Random.insideUnitSphere * 0.3f;
            DotFx.Muzzle(from, aim - from, 0.6f, ModuleFactory.DroneCol);
            WeaponFx.Bullet(FireStyle.Smg, from, aim);   // v157 날아가는 탄 (예전 = 선 하나)
            WeaponFx.HitSpark(aim, aim - from, 0.6f, ModuleFactory.DroneCol);
            Sfx.At("tur.light", from, 0.35f, 1.5f);
            if (d.target.HitFrom(sec.Def.Stat[lv] * ShotGap, from, null)) { st.AddModuleKill(); d.target = null; }
        }

        private void Beam(Drone d, Vector3 to)
        {
            if (d.beam == null)
            {
                d.beam = new GameObject("DroneBeam").AddComponent<LineRenderer>();
                d.beam.useWorldSpace = true;
                d.beam.positionCount = 2;
                d.beam.startWidth = d.beam.endWidth = 0.1f;
                BeamTex.Apply(d.beam, BeamTex.Style.Beam, new Color(0.4f, 1f, 0.55f), 1.2f, 3f);
                d.beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                d.beam.receiveShadows = false;
            }
            d.beam.enabled = true;
            d.beam.SetPosition(0, d.t.TransformPoint(new Vector3(0f, -0.2f, 0.9f)));
            d.beam.SetPosition(1, to);
        }

        private float nextPuff;
        private void Exhaust(Drone d, float gap)
        {
            if (Time.time < nextPuff) return;
            nextPuff = Time.time + gap / Mathf.Max(1, drones.Count);
            GrayboxFx.Puff(d.t.TransformPoint(new Vector3(0f, 0f, -0.9f)), -d.t.forward * 3f, 0.25f, new Color(0.8f, 1f, 0.6f), 0.3f);
        }

        // 가까이 온 데브리·적 탄을 몸으로 받음 (막은 건 터짐). 잃으면 true
        private bool Hurt(Drone d)
        {
            Vector3 p = d.t.position;
            List<Debris> all = Debris.All;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                Debris o = all[i];
                if (o == null || !o.Alive || o.Kind == TargetKind.Enemy) continue;
                float rr = o.Size * 0.6f + 1.2f;
                if ((o.transform.position - p).sqrMagnitude > rr * rr) continue;
                if (o is EnemyShot es) { d.hp -= es.Rocket ? 30f : 10f; es.Fizzle(); }
                else { d.hp -= o.IsChunk ? 999f : 10f + 12f * o.Power; o.Hit(1e6f); }   // v077 피해는 Power 기준
                if (d.hp <= 0f) { Kill(d, true); return true; }
            }
            return false;
        }

        private void Kill(Drone d, bool refill)
        {
            Vector3 p = d.t.position;
            DotFx.Kill(p, 1.8f);
            Sfx.At("exp.small", p);
            d.st = DS.Lost;
            d.target = null;
            d.fix = null;
            if (d.beam != null) d.beam.enabled = false;
            d.t.gameObject.SetActive(false);
            d.rebuildAt = refill ? Time.time + RebuildTime : float.MaxValue;
        }

        private void Rebuild(Drone d)
        {
            d.st = DS.Docked;
            d.hp = DroneHp;
            d.energy = 0.4f;
            d.vel = Vector3.zero;
            d.t.SetPositionAndRotation(RackPos(d.rack), DockRot);
            d.t.gameObject.SetActive(true);
            GrayboxFx.Burst(d.t.position, 0.8f, ModuleFactory.DroneCol);
            Sfx.At("st.build", d.t.position, 0.5f, 1.4f);
        }

        private bool AnyThreat(Station st, float range)
        {
            Vector3 c = st.transform.position;
            foreach (Debris d in Debris.All)
                if (d != null && d.Alive && d.Threat && (d.transform.position - c).sqrMagnitude < range * range) return true;
            return false;
        }

        // 적 탄 먼저 → 데브리(덩어리 조금 뒤) → 적. 같은 표적에 이미 붙은 드론이 있으면 덜 고름
        private Debris PickTarget(Drone me, Station st, float range)
        {
            Vector3 c = st.transform.position, p = me.t.position;
            Debris best = null;
            float bestScore = float.MaxValue;
            foreach (Debris d in Debris.All)
            {
                if (d == null || !d.Alive || !d.Threat) continue;
                Vector3 dp = d.transform.position;
                if ((dp - c).sqrMagnitude > range * range) continue;
                float score = (dp - p).magnitude + (d.Kind == TargetKind.Projectile ? -60f : d.Kind == TargetKind.Enemy ? 30f : d.IsChunk ? 10f : 0f) - (TacticalLink.Is(d) ? 200f : 0f);   // v065 전술 표지
                if ((d is EnemyDrone || d is EnemyBoarder) && (dp - c).sqrMagnitude < (st.Extent + 15f) * (st.Extent + 15f)) score -= 120f;   // v069 정거장에 붙은(붙으려는) 교란 드론·침투병 먼저
                foreach (Drone o in drones) if (o != me && o.target == d) score += 35f;
                if (score < bestScore) { bestScore = score; best = d; }
            }
            return best;
        }

        private static StationSection FindRepair(Station st)
        {
            StationSection best = null;
            float low = 2f;
            foreach (StationSection s in st.Sections)
            {
                if (s == null || s.State == SectionState.Lost || !s.Damaged) continue;
                if (s.Hp01 < low) { low = s.Hp01; best = s; }
            }
            return best;
        }

        private void Guide(bool on)
        {
            if (rig.guide == null || guideDim == null) return;
            int per = ModuleFactory.DroneRacks, n = rig.guide.Length / per;   // v070 줄마다 DroneRacks개 (세로 사출 벽, 아래 → 위)
            for (int i = 0; i < rig.guide.Length; i++)
            {
                Renderer r = rig.guide[i];
                if (r == null) continue;
                float k = n > 1 ? (i / per) / (n - 1f) : 0f;
                bool hot = on && Mathf.Repeat(Time.time * 2.5f - k, 1f) < 0.3f;
                Material want = hot ? guideHot : guideDim;
                if (r.sharedMaterial != want) r.sharedMaterial = want;
            }
        }

        // 드론 모양: 납작한 몸통 + 코 + 양옆 추진 포드(뒤 라임 발광) + 앞 센서 눈 + 등 지느러미 (길이 약 2.6m)
        private Drone NewDrone(int i)
        {
            if (bodyM == null)
            {
                bodyM = GB.Lit(new Color(0.86f, 0.88f, 0.9f), 0.35f);
                darkM = GB.Lit(new Color(0.2f, 0.22f, 0.25f), 0.3f);
                glowM = GB.Glow(ModuleFactory.DroneCol, 2.4f);
                eyeM = GB.Glow(new Color(0.5f, 0.9f, 1f), 2.6f);
            }
            Transform t = new GameObject("BayDrone").transform;
            GB.Prim(PrimitiveType.Cube, "Body", t, Vector3.zero, new Vector3(1.0f, 0.36f, 1.5f), bodyM, default, false);
            GB.Prim(PrimitiveType.Cube, "Nose", t, new Vector3(0f, -0.02f, 0.92f), new Vector3(0.56f, 0.26f, 0.45f), darkM, default, false);
            GB.Prim(PrimitiveType.Cube, "Eye", t, new Vector3(0f, 0.01f, 1.15f), new Vector3(0.36f, 0.08f, 0.04f), eyeM, default, false);
            for (int s = -1; s <= 1; s += 2)
            {
                GB.Prim(PrimitiveType.Cube, "Pod", t, new Vector3(s * 0.74f, 0f, -0.15f), new Vector3(0.34f, 0.32f, 1.0f), darkM, default, false);
                GB.Prim(PrimitiveType.Cube, "PodGlow", t, new Vector3(s * 0.74f, 0f, -0.66f), new Vector3(0.24f, 0.2f, 0.04f), glowM, default, false);
            }
            GB.Prim(PrimitiveType.Cube, "Fin", t, new Vector3(0f, 0.32f, -0.45f), new Vector3(0.06f, 0.3f, 0.5f), bodyM, default, false);
            var d = new Drone { t = t, rack = i, st = DS.Docked, phase = i * 72f + Random.Range(0f, 30f) };
            t.SetPositionAndRotation(RackPos(i), DockRot);
            return d;
        }

        void OnDestroy()
        {
            foreach (Drone d in drones)
            {
                if (d.t != null) Destroy(d.t.gameObject);
                if (d.beam != null) Destroy(d.beam.gameObject);
            }
        }
    }
}
