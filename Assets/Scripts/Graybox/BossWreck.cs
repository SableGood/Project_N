using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // ── v162 거대한 폭발 (사용자 12-25: 배틀크루저 격파 모션·폭발이 허접함) ──
    //  TurretFx.Explosion은 0.5초에 끝나는 포탄용 → 수십 m짜리는 같은 모양을 느리고 여러 겹으로: 흰 심 → 노랑 → 주황 → 검붉은 덩이 → 오래 남는 연기 + 느린 충격파 고리 + 멀리 날아가는 불줄기
    public static class HugeFx
    {
        private static Vector3 V(float s) => new Vector3(s, s, s);

        public static void Blast(Vector3 p, float r, float secs, bool ring = false)
        {
            // v172 (사용자 12-26: 범위가 너무 큰 것은 시야를 가림) 큰 덩이 몇 개 → 작은 덩이 여럿 · 식은 덩이와 연기가 오래 깔리지 않게 · 고리는 가늘게
            FxPiece.Spawn(FxKit.Ico, FxKit.AddSoft, p, Random.rotation, V(r * 0.45f), V(r * 1.15f), Color.white, new Color(1f, 0.8f, 0.4f, 0f), secs * 0.13f)?.Hold(0.4f).Ease(3f);
            FxPiece.Spawn(FxKit.Star, FxKit.AddFlat, p, Random.rotation, V(r * 2.4f), V(r), Color.white, new Color(1f, 0.6f, 0.2f, 0f), secs * 0.12f)?.Hold(0.4f);
            int lobes = FxPiece.Crowded ? 9 : 22;
            for (int i = 0; i < lobes; i++)
            {
                Vector3 o = Random.onUnitSphere * r * Random.Range(0.1f, 0.95f);
                float life = secs * Random.Range(0.5f, 0.95f);
                FxPiece.Spawn(FxKit.Ico, FxKit.AddSoft, p + o * 0.6f, Random.rotation, V(r * 0.26f), V(r * Random.Range(0.5f, 0.95f)), new Color(1f, 0.92f, 0.62f), new Color(0.75f, 0.16f, 0.03f, 0f), life)
                    ?.Mid(new Color(1f, 0.44f, 0.1f, 0.95f), 0.4f).Move(o * (1.3f / secs), 1.2f / secs).Ease(2.6f).Spin(Random.insideUnitSphere * 30f).Delay(i * secs * 0.011f);
            }
            for (int i = 0, n = FxPiece.Crowded ? 3 : 8; i < n; i++)
            {
                Vector3 o = Random.onUnitSphere * r * Random.Range(0.5f, 1f);
                FxPiece.Spawn(FxKit.Ico, FxKit.AlphaSoft, p + o * 0.6f, Random.rotation, V(r * 0.28f), V(r * Random.Range(0.5f, 0.8f)), new Color(0.27f, 0.26f, 0.26f, 0.95f), new Color(0.4f, 0.39f, 0.38f, 0f), secs * Random.Range(0.9f, 1.5f))
                    ?.Move(o * (0.7f / secs), 0.6f / secs).Ease(2.4f).Spin(Random.insideUnitSphere * 14f).Delay(secs * 0.22f);
            }
            for (int i = 0, n = FxPiece.Crowded ? 8 : 20; i < n; i++)
            {
                Vector3 d = Random.onUnitSphere;
                float w = Mathf.Max(r * 0.03f, 1.4f * FxKit.Px(p)), l = r * Random.Range(0.35f, 0.8f);
                FxPiece.Spawn(FxKit.Spike, FxKit.AddFlat, p + d * r * 0.4f, Quaternion.LookRotation(d), new Vector3(w, w, l), new Vector3(w * 0.5f, w * 0.5f, l * 0.6f), new Color(1f, 0.9f, 0.55f), new Color(1f, 0.25f, 0.05f, 0f), secs * Random.Range(0.6f, 1.1f))
                    ?.Move(d * r * Random.Range(2.2f, 4.5f) / secs, 0.9f / secs).Stretch();
            }
            if (ring) FxPiece.Spawn(FxKit.RingThin, FxKit.AddFlat, p, Quaternion.identity, V(r * 0.8f), V(r * 3.6f), new Color(1f, 0.93f, 0.75f, 1f), new Color(1f, 0.55f, 0.25f, 0f), secs * 0.4f)?.Face(Random.Range(0f, 360f)).Ease(2.4f);   // 하나만 (여럿이면 과녁처럼 보임)
            FxLight.Pulse(p, new Color(1f, 0.64f, 0.3f), 9f, r * 7f, secs * 0.8f);
        }
    }

    // ── v162 무너지는 배틀크루저: 진짜 모델이 남아 약 13초에 걸쳐 부서짐 (연출 카메라가 없어도 — 무한 모드 · 건너뛰기 — 그대로 진행) ──
    //  0~3.4   꼬리에서 뱃머리로 번지는 연쇄 폭발 · 불빛이 깜빡이다 꺼짐 · 서서히 기울며 뱃머리가 처짐 · 뒤로 갈수록 가운데에서 빛줄기가 새어 나옴
    //  3.4     반응로 폭발 → 가운데(z = 4.4)에서 두 동강 · 둘레 부품이 떨어져 나감 · 끊긴 자리가 붉게 탐
    //  ~6.6    뒤쪽 토막은 엔진이 터지며 판재로 흩어짐
    //  ~13     앞쪽 토막은 아래로 떨어지며 대기에 타오르다 사라짐
    public class BossWreck : MonoBehaviour
    {
        public const float BreakAt = 3.4f, SternAt = 6.6f, EndAt = 13.5f, SplitZ = 4.4f;
        public static BossWreck Last { get; private set; }
        public float T { get; private set; }
        public Transform Bow { get; private set; }
        public Transform Stern { get; private set; }
        public Vector3 Mid => transform.TransformPoint(new Vector3(0f, -5f, SplitZ));

        private class Loose { public Transform t; public Vector3 v, w; }
        private readonly List<Loose> loose = new List<Loose>();
        private readonly List<Renderer> lights = new List<Renderer>();
        private readonly List<ShipFlame> jets = new List<ShipFlame>();
        private readonly List<Vector3> bowBurn = new List<Vector3>(), sternBurn = new List<Vector3>();
        private Vector3 vel, bowV, sternV, bowW, sternW;
        private float next, nextFire, nextRay, scale, roll, pitch, rollDir;
        private Quaternion rot0;
        private bool broke, sternGone;
        private float K => scale / 1.5f;   // v220 아래 크기·속도는 배가 1.5배일 때 맞춘 값

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Last = null; }

        private EnemyBattlecruiser.Hurts hurts;   // v218 죽을 때 이미 잃은 부위 (다시 멀쩡해지지 않게)
        public static BossWreck Play(Vector3 at, Quaternion rot, Vector3 v, float scale, EnemyBattlecruiser.Hurts hurts = null)
        {
            var go = new GameObject("BossWreck");
            go.transform.SetPositionAndRotation(at, rot);
            var w = go.AddComponent<BossWreck>();
            w.vel = Vector3.ClampMagnitude(v, 9f);
            w.scale = scale;
            w.rot0 = rot;
            w.hurts = hurts;
            w.Build();
            go.transform.localScale = Vector3.one * scale;
            Last = w;
            return w;
        }

        private void Build()
        {
            rollDir = Random.value < 0.5f ? -1f : 1f;
            Bow = new GameObject("Bow").transform;
            Stern = new GameObject("Stern").transform;
            Bow.SetParent(transform, false);
            Stern.SetParent(transform, false);
            Bow.localPosition = new Vector3(0f, -5f, 30f);      // 토막마다 제 가운데로 돎
            Stern.localPosition = new Vector3(0f, -4f, -26f);
            List<GameObject> ps = ShipModel.Build(EnemyDefs.Battlecruiser.Code, transform);
            if (ps == null) return;
            var near = new List<Transform>();
            foreach (GameObject p in ps)
            {
                Bounds b = p.GetComponent<MeshFilter>().sharedMesh.bounds;
                Vector3 c = p.transform.localPosition + b.center;
                if (p.name.StartsWith("Catapult_Track")) { Destroy(p); continue; }   // 두 토막에 걸친 긴 레일
                if (hurts != null && hurts.Strip(p, c)) { Destroy(p); continue; }   // v218
                if (p.name.Contains("Glow") && !p.name.StartsWith("Ventral") && !p.name.StartsWith("Stern_Nozzle")) lights.Add(p.GetComponent<Renderer>());
                bool bow = p.name == "Catapult_Runway_Floor_1" || p.name != "Catapult_Runway_Floor_2" && c.z > SplitZ;
                p.transform.SetParent(bow ? Bow : Stern, true);
                if (Mathf.Abs(c.z - SplitZ) < 9f && b.size.z < 7f && near.Count < 26) near.Add(p.transform);
            }
            foreach (Transform t in near) loose.Add(new Loose { t = t });
            if (hurts != null && (hurts.Dead(EnemyBattlecruiser.HullR) || hurts.Dead(EnemyBattlecruiser.HullL)))   // v218 찢긴 단면 · 뼈대
            {
                List<GameObject> torn = ShipModel.Build("EN06T", transform);
                if (torn != null)
                    foreach (GameObject p in torn)
                    {
                        bool keel = p.name.StartsWith("Keel_");
                        if (p.name.StartsWith("Chunk_") || !hurts.Dead(p.name.Contains("_R_") ? EnemyBattlecruiser.HullR : EnemyBattlecruiser.HullL)) { Destroy(p); continue; }
                        if (p.name.EndsWith("_P")) EnemyBattlecruiser.Soot(p.transform, keel ? 0.24f : 0.32f);
                        p.transform.SetParent(keel ? Bow : Stern, true);
                    }
            }
            for (int s = -1; s <= 1; s += 2)
                for (int u = 0; u < 2; u++) jets.Add(ShipFlame.Create(transform, new Vector3(s * 15.5f, u == 0 ? -2.8f : -8.2f, -56.6f), Vector3.back, 2.3f, 5f, 24f, new Color(1f, 0.62f, 0.3f)));
            for (int i = 0; i < 5; i++)
            {
                bowBurn.Add(new Vector3(Random.Range(-15f, 15f), Random.Range(-10f, 0f), SplitZ + Random.Range(0f, 4f)));
                sternBurn.Add(new Vector3(Random.Range(-15f, 15f), Random.Range(-10f, 0f), SplitZ - Random.Range(0f, 4f)));
            }
            Sfx.Play("exp.big", 0.9f, 0.7f);
        }

        // 선체 겉 한 점 (배 기준): u = 0 꼬리 ~ 1 뱃머리
        private static Vector3 Skin(float u)
        {
            float z = Mathf.Lerp(-52f, 53f, u), a = Random.value;
            if (a < 0.4f) return new Vector3((Random.value < 0.5f ? -1f : 1f) * 22f, Random.Range(-11f, 0f), z);
            if (a < 0.75f) return new Vector3(Random.Range(-20f, 20f), 1.5f, z);
            return new Vector3(Random.Range(-20f, 20f), -13f, z);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            T += dt;
            if (T < BreakAt) Dying(dt); else { if (!broke) Break(); Apart(dt); }
            if (T >= EndAt) Destroy(gameObject);
        }

        private void Dying(float dt)
        {
            float u = T / BreakAt;
            roll += dt * Mathf.Lerp(0.5f, 5.5f, u) * rollDir;
            pitch += dt * Mathf.Lerp(0.3f, 3.4f, u);
            transform.rotation = rot0 * Quaternion.Euler(pitch, 0f, roll);
            transform.position += (vel * (1f - 0.6f * u) + Vector3.down * 3f * u) * dt;
            // 엔진: 헐떡이다 꺼짐 · 창문: 깜빡이다 꺼짐
            if (hurts == null || !hurts.Dead(EnemyBattlecruiser.Engine)) foreach (ShipFlame j in jets) j.Set(T < 1.6f && Random.value < 0.75f ? Mathf.Lerp(0.8f, 0.1f, T / 1.6f) * Random.Range(0.4f, 1f) : 0f);
            foreach (Renderer r in lights) if (r != null && Random.value < 0.3f) r.enabled = Random.value > u * 1.15f;
            if (T >= next)
            {
                next = T + Mathf.Lerp(0.3f, 0.09f, u);
                float along = Mathf.Clamp01(u * 1.05f + Random.Range(-0.16f, 0.1f));
                Vector3 p = transform.TransformPoint(Skin(along));
                float r = Random.Range(6f, 11f) * (1f + 0.5f * u) * K;
                if (Random.value < 0.75f) HugeFx.Blast(p, r * 1.35f, 1.2f); else TurretFx.Explosion(p, r, 1f);
                if (Random.value < 0.6f) Sfx.Explode(p, r * 1.2f);
            }
            Burn(sternBurn, transform, 0.10f + 0.1f * u);
            // 가운데에서 새어 나오는 빛줄기 (점점 많고 길게)
            if (u > 0.45f && T >= nextRay)
            {
                nextRay = T + Mathf.Lerp(0.16f, 0.035f, (u - 0.45f) / 0.55f);
                Vector3 m = Mid, d = Vector3.ProjectOnPlane(Random.onUnitSphere, transform.forward * 0.6f).normalized;
                DotFx.Beam(m + d * 8f * K, m + d * Mathf.Lerp(40f, 150f, u) * Random.Range(0.6f, 1.1f) * K, Mathf.Lerp(0.8f, 2.6f, u) * K, new Color(1f, 0.72f, 0.4f), 0.22f);
            }
        }

        private void Break()
        {
            broke = true;
            foreach (ShipFlame j in jets) j.Set(0f);
            foreach (Renderer r in lights) if (r != null) r.enabled = false;
            Vector3 m = Mid, f = transform.forward, up = transform.up;
            ShipFlame.Flash(m, 170f * K, new Color(1f, 0.78f, 0.5f), 0.6f);
            HugeFx.Blast(m, 58f * K, 3.8f, true);
            for (int i = 0; i < 10; i++)
            {
                FxPiece.BaseDelay = 0.12f + i * 0.17f;
                HugeFx.Blast(m + (f * Random.Range(-34f, 34f) + Random.insideUnitSphere * 16f) * K, Random.Range(15f, 26f) * K, 2.4f);
            }
            FxPiece.BaseDelay = 0f;
            Sfx.Play("exp.boss", 1f, 0.8f);
            OrbitCamera.Main?.Rumble(1f);
            bowV = vel * 0.4f + (f * 5.5f - up * 1.5f) * K;
            sternV = vel * 0.4f + (up * 2.5f - f * 6.5f) * K;
            bowW = new Vector3(7.5f, 1.5f, 5f * rollDir);
            sternW = new Vector3(-6f, -2f, -8f * rollDir);
            foreach (Loose l in loose)
            {
                if (l.t == null) continue;
                Vector3 c = l.t.GetComponent<Renderer>().bounds.center, o = c - m;
                l.t.SetParent(null, true);
                l.v = vel * 0.4f + (o.normalized + Random.insideUnitSphere * 0.7f) * Random.Range(9f, 26f) * K;
                l.w = Random.insideUnitSphere * 90f;
                l.t.gameObject.name = "HullChunk";
            }
        }

        private void Apart(float dt)
        {
            float s = T - BreakAt;
            // 앞 토막: 갈수록 아래로
            bowV += Vector3.down * Mathf.Lerp(0.4f, 7f, Mathf.Clamp01(s / 6f)) * K * dt;
            Bow.position += bowV * dt;
            Bow.rotation = Quaternion.AngleAxis(bowW.magnitude * dt, transform.TransformDirection(bowW.normalized)) * Bow.rotation;
            if (!sternGone)
            {
                Stern.position += sternV * dt;
                Stern.rotation = Quaternion.AngleAxis(sternW.magnitude * dt, transform.TransformDirection(sternW.normalized)) * Stern.rotation;
            }
            for (int i = loose.Count - 1; i >= 0; i--)
            {
                Loose l = loose[i];
                if (l.t == null) { loose.RemoveAt(i); continue; }
                l.v *= 1f - 0.15f * dt;
                l.t.position += l.v * dt;
                l.t.Rotate(l.w * dt, Space.World);
                if (Random.value < dt * 2.5f) DotFx.Puff(l.t.position, Vector3.zero, 1.6f * K, new Color(1f, 0.5f, 0.2f), 0.7f);
                if (s > 5f) l.t.localScale *= 1f - 0.9f * dt;
            }
            // 끊긴 자리: 계속 타오름 + 작은 폭발
            Burn(bowBurn, Bow, 0.05f, new Vector3(0f, 5f, -30f));
            if (!sternGone) Burn(sternBurn, Stern, 0.05f, new Vector3(0f, 4f, 26f));
            if (T >= next && T < EndAt - 2f)
            {
                next = T + Random.Range(0.28f, 0.55f);
                bool b = sternGone || Random.value < 0.5f;
                Transform h = b ? Bow : Stern;
                Vector3 p = h.TransformPoint(new Vector3(Random.Range(-18f, 18f), Random.Range(-6f, 6f), Random.Range(-24f, 24f)));
                float r = Random.Range(7f, 13f) * K;
                HugeFx.Blast(p, r * 1.2f, 1.5f);
                Sfx.Explode(p, r);
            }
            if (!sternGone && T >= SternAt)
            {
                sternGone = true;
                Vector3 p = Stern.position;
                ShipFlame.Flash(p, 120f * K, new Color(1f, 0.74f, 0.46f), 0.5f);
                HugeFx.Blast(p, 50f * K, 3.3f, true);
                for (int i = 0; i < 5; i++)
                {
                    FxPiece.BaseDelay = 0.1f + i * 0.12f;
                    HugeFx.Blast(p + (Stern.forward * Random.Range(-24f, 24f) + Random.insideUnitSphere * 12f) * K, Random.Range(14f, 23f) * K, 2.2f);
                }
                FxPiece.BaseDelay = 0f;
                Sfx.Play("exp.boss", 1f, 1f);
                ShardFx.Plates(Stern, sternV, p, 16, 5f, 24f);
                Destroy(Stern.gameObject);
            }
            // 앞 토막이 대기에 닿아 타오름: 떨어지는 반대쪽으로 불길
            float k = Mathf.Clamp01((s - 3.2f) / 3f);
            if (k > 0f && T < EndAt - 0.6f)
            {
                Vector3 back = -bowV.normalized;
                for (int i = 0; i < 3; i++)
                {
                    Vector3 q = Bow.TransformPoint(new Vector3(Random.Range(-20f, 20f), Random.Range(-10f, 6f), Random.Range(-26f, 26f)));
                    float r = Random.Range(5f, 11f) * (0.4f + k) * K;
                    FxPiece.Spawn(FxKit.Ico, FxKit.AddSoft, q, Random.rotation, Vector3.one * r * 0.5f, Vector3.one * r, new Color(1f, 0.9f, 0.62f), new Color(0.4f, 0.07f, 0.02f, 0f), Random.Range(0.6f, 1.1f))
                        ?.Mid(new Color(1f, 0.46f, 0.12f, 0.9f), 0.4f).Move(bowV * 0.7f + back * (14f + 30f * k), 0.4f);
                }
            }
            if (T > EndAt - 2.4f) Bow.localScale = Vector3.one * Mathf.Clamp01((EndAt - T) / 2.4f);   // 불길 속에서 타 없어짐
        }

        // 불타는 자리: 불길과 검은 연기 (at = 그 토막 기준으로 옮길 값)
        private void Burn(List<Vector3> at, Transform host, float gap, Vector3 shift = default)
        {
            if (T < nextFire || at.Count == 0) return;
            nextFire = T + gap;
            Vector3 p = host.TransformPoint(at[Random.Range(0, at.Count)] + shift);
            Vector3 up = Vector3.up * 3f + Random.insideUnitSphere * 2f;
            float r = Random.Range(3.5f, 7f) * K;
            FxPiece.Spawn(FxKit.Ico, FxKit.AddSoft, p, Random.rotation, Vector3.one * r, Vector3.one * r * 0.4f, new Color(1f, 0.86f, 0.5f), new Color(0.4f, 0.07f, 0.02f, 0f), Random.Range(0.5f, 0.9f))?.Mid(new Color(1f, 0.42f, 0.1f, 0.95f), 0.4f).Move(up * 1.6f, 0.4f);
            if (Random.value < 0.5f) DotFx.Smoke(p, up, r * 2.6f, new Color(0.2f, 0.19f, 0.19f), 0.95f, Random.Range(2.2f, 3.6f));
        }

        void OnDestroy()
        {
            foreach (Loose l in loose) if (l.t != null) Destroy(l.t.gameObject);
            if (Last == this) Last = null;
        }
    }
}
