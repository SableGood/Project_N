using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // ── v139 작전 지역 전용 적 (이오 궤도 포대·주포대 · 토성 얼음 위성 조각 · 미란다 쌍둥이 포격함) ──
    public static class StageEnemyDefs
    {
        public static readonly EnemyDef Battery = new EnemyDef { Id = 8, Code = "EN07", Name = "궤도 포대", WeakName = "냉각 코어", Hp = 2200f, Speed = 3f, Reward = 60f, WeakMul = 2.5f, Size = 15f, Color = new Color(1f, 0.62f, 0.4f) };
        public static readonly EnemyDef MainBattery = new EnemyDef { Id = 8, Code = "EN07", Name = "이오 주포대", WeakName = "냉각 코어", Hp = 4200f, Speed = 5f, Reward = 260f, WeakMul = 2.5f, Elite = true, Size = 32f, Color = new Color(1f, 0.62f, 0.4f) };
        public static readonly EnemyDef Iceberg = new EnemyDef { Id = 9, Code = "EN08", Name = "얼음 위성 조각", WeakName = "", Hp = 5200f, Speed = 1.9f, Reward = 260f, Elite = true, Size = 34f, Color = new Color(0.82f, 0.92f, 1f) };
        public static readonly EnemyDef Twin = new EnemyDef { Id = 5, Code = "EN05", Name = "쌍둥이 포격함", WeakName = "부위", Hp = 2200f, Speed = 3.5f, Reward = 200f, PartHp = 220f, Elite = true, Size = 20f, Color = new Color(1f, 0.38f, 0.35f) };
        public static readonly EnemyDef Siege = new EnemyDef { Id = 10, Code = "EN09", Name = "공성함", WeakName = "충전 코어", Hp = 4800f, Speed = 5f, Reward = 260f, WeakMul = 2.5f, Elite = true, Size = 40f, Color = new Color(1f, 0.55f, 0.3f) };   // v148 명왕성
        public static readonly EnemyDef Freighter = new EnemyDef { Id = 4, Code = "EN04", Name = "보급선", WeakName = "엔진", Hp = 300f, Speed = 7.5f, Reward = 26f, WeakMul = 2f, Size = 5f, Color = new Color(1f, 0.72f, 0.45f) };   // v178
        public const float BatteryDist = 215f, BatteryShot = 24f, BatteryAim = 2.4f, OverCreep = 70f;   // 정거장까지 거리 · 한 발 피해 · 조준 예고 · 시간이 지나면 이 거리까지 다가옴
        public const float IceImpactCore = 0.45f, IceImpactMod = 160f, IceShed = 8f, TwinGuard = 0.45f, TwinLink = 400f;
    }

    // 궤도 포대: 제자리에서 정거장을 겨눔 · 조준선 2.4초 → 큰 플라즈마 · 제한 시간이 지나면 다가오며 훨씬 자주 쏨
    //  주포대(보스) = 2.2배 · 다섯 발 일제 사격 · 처음부터 다가옴
    public class EnemyBattery : Enemy
    {
        protected virtual bool Main => false;
        private LineRenderer aimLine;
        private Transform tipL, tipR;
        private float nextFire, aimEnd = -1f, nextBurst;
        private int burst;
        private Vector3 aimAt;
        protected override float KeepRange => 400f;
        public override void NetEvent(byte code, float[] a) { if (code == EvAim && a.Length > 2) { aimAt = new Vector3(a[0], a[1], a[2]); aimEnd = Time.time + StageEnemyDefs.BatteryAim - 0.08f; } }
        public override string Status => aimEnd > 0f ? "조준 중" : "";

        protected override void Build()
        {
            SBlk("Core", Vector3.zero, new Vector3(4f, 9f, 4f), Hull.Skin.ExtArmor, SkinHull, null, true);
            SBlk("CollarTop", new Vector3(0f, 3.2f, 0f), new Vector3(5.6f, 1.1f, 5.6f), Hull.Skin.Bolted, SkinStripe, null, true);
            SBlk("CollarLow", new Vector3(0f, -3.2f, 0f), new Vector3(5.6f, 1.1f, 5.6f), Hull.Skin.Bolted, SkinStripe, null, true);
            for (int i = 0; i < 4; i++)
            {
                Vector3 d = i == 0 ? Vector3.right : i == 1 ? Vector3.left : i == 2 ? Vector3.forward : Vector3.back;
                bool x = i < 2;
                SBlk("Strut", d * 2.8f, x ? new Vector3(1.8f, 0.5f, 0.5f) : new Vector3(0.5f, 0.5f, 1.8f), Hull.Skin.Manifold, SkinMid);
                SBlk("Fin", d * 5.2f, x ? new Vector3(3.2f, 5.2f, 0.25f) : new Vector3(0.25f, 5.2f, 3.2f), Hull.Skin.ExtRadiator, SkinDark, null, true);
            }
            SBlk("Head", new Vector3(0f, 6f, 0.4f), new Vector3(4.6f, 2.8f, 5.6f), Hull.Skin.ExtArmor, SkinHull, null, true);
            SBlk("HeadTop", new Vector3(0f, 7.6f, -0.4f), new Vector3(2.8f, 0.5f, 3.2f), Hull.Skin.PanelHatch, SkinMid);
            for (int s = -1; s <= 1; s += 2)
            {
                SBlk("Barrel", new Vector3(s * 1.1f, 6f, 6.2f), new Vector3(0.8f, 0.8f, 6.4f), Hull.Skin.Manifold, SkinMid);
                SBlk("Brake", new Vector3(s * 1.1f, 6f, 9f), new Vector3(1.2f, 1.2f, 1f), Hull.Skin.Bolted, SkinStripe);
                var t = new GameObject("Tip").transform;
                t.SetParent(transform, false);
                t.localPosition = new Vector3(s * 1.1f, 6f, 9.8f);
                if (s < 0) tipL = t; else tipR = t;
            }
            // 약점: 아래에 드러난 냉각 코어 (주황 빛)
            GameObject cool = Group("Cooler", new Vector3(0f, -5.9f, 0f), new Vector3(2.8f, 2.6f, 2.8f));
            NozzleGlow("CoolGlow", new Vector3(0f, -5.9f, 0f), new Vector3(2.4f, 2.4f, 2.4f), Hull.Skin.NozzleGlowOrange, null);
            MakeWeak(cool);
            if (Main) transform.localScale = Vector3.one * 2.2f;
            aimLine = NewLine("BatteryAim", new Color(1f, 0.3f, 0.2f), Main ? 0.5f : 0.3f, true);
            nextFire = Time.time + Random.Range(9f, 15f);
        }

        protected override Vector3 Think(float dt)
        {
            Vector3 c = station.transform.position, to = c - Pos;
            float now = Time.time;
            bool over = Main || DebrisSpawner.StrikeOver;
            // 조준: 머리째 천천히 돌아봄 (수평)
            Vector3 flat = new Vector3(to.x, 0f, to.z);
            if (flat.sqrMagnitude > 1f) rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, Quaternion.LookRotation(flat.normalized, Vector3.up), 25f * dt));
            if (aimEnd > 0f)
            {
                aimLine.enabled = true;
                aimLine.SetPosition(0, tipL.position);
                aimLine.SetPosition(1, aimAt);
                float u = 1f - (aimEnd - now) / StageEnemyDefs.BatteryAim;
                aimLine.startColor = aimLine.endColor = new Color(1f, 0.35f, 0.25f, Mathf.Lerp(0.15f, 0.8f, u));
                if (now >= aimEnd) { aimEnd = -1f; aimLine.enabled = false; burst = Main ? 5 : 2; nextBurst = now; }
            }
            else if (burst > 0)
            {
                if (now >= nextBurst)
                {
                    nextBurst = now + 0.28f;
                    Transform t = burst % 2 == 0 ? tipL : tipR;
                    EnemyShot s = EnemyShot.Plasma(station, t.position, (aimAt + Random.insideUnitSphere * (Main ? 5f : 2f)) - t.position, StageEnemyDefs.BatteryShot * DmgMul, 6f);
                    if (s != null) s.transform.localScale *= Main ? 4f : 2.8f;   // 멀리서도 보이는 큰 탄 (쏘아 떨어뜨릴 수 있음)
                    DotFx.Muzzle(t.position, transform.forward, Main ? 14f : 7f, new Color(1f, 0.5f, 0.45f));   // v157 큰 포구 화염 + 연기
                    DotFx.Smoke(t.position, transform.forward * 5f, Main ? 9f : 5f, new Color(0.5f, 0.47f, 0.46f), 0.8f, 1.3f);
                    burst--;
                }
            }
            else if (now >= nextFire && !Puppet)
            {
                nextFire = now + (Main ? Random.Range(7f, 9f) : over ? Random.Range(4f, 6f) : Random.Range(13f, 18f));
                StationSection q = station.Sections.Count > 0 ? station.Sections[Random.Range(0, station.Sections.Count)] : station.Core;
                if (q == null || q.State == SectionState.Lost) q = station.Core;
                aimAt = q.Center;
                aimEnd = now + StageEnemyDefs.BatteryAim;
                NetWorld.SendEvent(this, EvAim, aimAt.x, aimAt.y, aimAt.z);   // v182
            }
            float stop = Main ? 105f : StageEnemyDefs.OverCreep;
            return over && to.magnitude > stop ? to.normalized * Def.Speed : Vector3.up * Mathf.Sin(now * 0.5f + Size) * 0.25f;
        }
    }

    public class EnemyMainBattery : EnemyBattery, IBoss
    {
        protected override bool Main => true;
        public int PartCount => 0;
        public string PartName(int i) => "";
        public float PartHp01(int i) => 0f;
        public string Warning => "";
        public int[] PartRows => System.Array.Empty<int>();
    }

    // 토성 보스: 얼음 위성 조각 — 정거장으로 곧장 천천히 · 8초마다 파편을 흘림 · 2/3 · 1/3에서 크게 쪼개짐 · 닿으면 사령부 45% + 둘레 모듈
    public class EnemyIceberg : Enemy, IBoss
    {
        public int PartCount => 0;
        public string PartName(int i) => "";
        public float PartHp01(int i) => 0f;
        public string Warning => "";
        public int[] PartRows => System.Array.Empty<int>();
        public float Eta => station != null ? Mathf.Max(0f, (Vector3.Distance(transform.position, station.transform.position) - Reach) / Mathf.Max(0.1f, Def.Speed)) : 0f;
        private float Reach => station.Extent + Size * 0.45f;
        private Transform body;
        private float nextShed;
        private int cracks;
        protected override float KeepRange => 500f;

        protected override void Build()
        {
            body = new GameObject("Ice").transform;
            body.SetParent(transform, false);
            body.localScale = new Vector3(Size, Size * 0.82f, Size * 0.92f);
            body.gameObject.layer = GB.DebrisLayer;
            Mesh m = DebrisArt.RandomMesh(true);
            body.gameObject.AddComponent<MeshFilter>().sharedMesh = m;
            body.gameObject.AddComponent<MeshRenderer>().sharedMaterial = DebrisArt.Ice();
            var mc = body.gameObject.AddComponent<MeshCollider>();
            mc.convex = true;
            mc.sharedMesh = m;
            nextShed = Time.time + 5f;
        }

        protected override Vector3 Think(float dt)
        {
            Vector3 to = station.transform.position - Pos;
            rb.MoveRotation(Quaternion.AngleAxis(4f * dt, new Vector3(0.3f, 1f, 0.2f).normalized) * rb.rotation);
            float now = Time.time;
            if (now >= nextShed) { nextShed = now + StageEnemyDefs.IceShed; DebrisSpawner.Shed(Pos + to.normalized * Size * 0.5f, 3, false); }
            int want = Hp01 < 0.34f ? 2 : Hp01 < 0.67f ? 1 : 0;
            if (want > cracks)
            {
                cracks = want;
                body.localScale *= 0.84f;
                DotFx.Rock(Pos, Size * 0.6f, DustColor, Vector3.zero);
                Sfx.Explode(Pos, Size);
                DebrisSpawner.Shed(Pos + to.normalized * Size * 0.4f, 6, true);
                Alerts.Push("얼음 위성 조각이 쪼개짐", new Color(0.82f, 0.92f, 1f));
            }
            if (!Puppet && to.magnitude <= Reach) { Impact(to.normalized); return Vector3.zero; }
            return to.normalized * Def.Speed;
        }

        // v157 얼음은 불 대신 얼음 조각과 흰 김으로 부서짐
        protected override void KillFx()
        {
            DotFx.Rock(Pos, Size, DustColor, Vector3.zero);
            DotFx.Boom(Pos, Size * 0.6f, new Color(0.6f, 0.88f, 1f));
        }

        protected override void NetBurst(byte by) => Impact((station.transform.position - transform.position).normalized);
        private void Impact(Vector3 dir)
        {
            Vector3 p = Pos + dir * Size * 0.45f;
            foreach (StationSection s in new List<StationSection>(station.Sections))
            {
                if (s == null || s.State == SectionState.Lost) continue;
                if (s.IsCore) s.Damage(s.MaxHp * StageEnemyDefs.IceImpactCore, s.Center, dir, 6f);
                else if (Vector3.Distance(s.Center, p) < Size + 14f) s.Damage(StageEnemyDefs.IceImpactMod, s.Center, dir, 6f);
            }
            Sfx.Explode(Pos, Size);
            DotFx.Rock(Pos, Size, DustColor, Vector3.zero);
            DotFx.Boom(Pos + dir * Size * 0.4f, Size * 0.6f, new Color(0.6f, 0.88f, 1f));
            DebrisSpawner.IceHit();
            GoneBy = 2;
            hp = 0f;
            Shatter();
            Destroy(gameObject);
        }
    }

    // 미란다 보스: 쌍둥이 포격함 — 둘 다 살아 있으면 서로 지켜 줌 (받는 피해 45%) · 하나가 부서지면 남은 쪽은 보통
    public class EnemyTwin : EnemyGunship
    {
        public EnemyTwin Mate;
        public override void NetWrite(System.IO.BinaryWriter w, bool late) { base.NetWrite(w, late); w.Write(Mate != null ? Mate.NetId : (ushort)0); }
        public override void NetRead(System.IO.BinaryReader r) { base.NetRead(r); Mate = NetWorld.Find(r.ReadUInt16()) as EnemyTwin; if (Mate != null) Mate.Mate = this; }
        private LineRenderer link;
        public bool Linked => Mate != null && Mate.Alive;
        public override string Status => Linked ? "방어막 연결" : base.Status;
        protected override float BodyMul => base.BodyMul * (Linked ? StageEnemyDefs.TwinGuard : 1f);
        protected override bool HitPart(int part, float dmg) => base.HitPart(part, dmg * (Linked ? StageEnemyDefs.TwinGuard : 1f));

        protected override void Build()
        {
            base.Build();
            link = NewLine("TwinLink", new Color(1f, 0.5f, 0.35f, 0.8f), 0.6f);
        }

        void LateUpdate()
        {
            if (link == null) return;
            bool on = Linked && GetInstanceID() < Mate.GetInstanceID();   // 선은 한쪽만 그림
            link.enabled = on;
            if (!on) return;
            link.SetPosition(0, transform.position);
            link.SetPosition(1, Mate.transform.position);
        }
    }
}
