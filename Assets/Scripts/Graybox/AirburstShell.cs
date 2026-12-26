using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v039 WP06 우클릭 공중 폭발탄: 총구에서 정한 자리까지 날아가(초속 140m) 터짐
    //  반경 안 데브리·적: 바로 맞은 것과 가운데(반경 35%) 안은 AltDamage, 나머지는 × AltEdge. 제압(감속)도 같이. 아군 모듈은 안 깎음 (스마트 신관)
    public class AirburstShell : MonoBehaviour
    {
        private const float Speed = 140f;
        private Vector3 a, b;
        private float t, dur, roll;
        private WeaponDef w;
        private Debris direct;
        private TetherPlayer owner;
        private static readonly List<Debris> tmp = new List<Debris>();

        public static void Launch(Vector3 from, Vector3 to, WeaponDef w, Debris direct, TetherPlayer owner)
        {
            GameObject go = InterceptorFx.NewBody("Airburst", from, 0.34f);   // v156 2D 그림 → 3D 탄
            var s = go.AddComponent<AirburstShell>();
            s.a = from; s.b = to; s.w = w; s.direct = direct; s.owner = owner;
            s.dur = Mathf.Max(0.05f, Vector3.Distance(from, to) / Speed);
        }

        void Update()
        {
            t += Time.deltaTime / dur;
            transform.position = Vector3.Lerp(a, b, Mathf.Min(1f, t));
            roll += 900f * Time.deltaTime;
            Vector3 d = b - a;
            if (d.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(d) * Quaternion.Euler(0f, 0f, roll);
            TurretFx.Begin(0.14f, 0.35f);
            TurretFx.MissileFlame(transform.position - d.normalized * 0.2f, 1f);
            TurretFx.End();
            if (t < 1f) return;
            using (NetWorld.Me()) Detonate(b, w, direct, owner);
            Destroy(gameObject);
        }

        public static void Detonate(Vector3 at, WeaponDef w, Debris direct, TetherPlayer owner)
        {
            float r = Mathf.Max(0.5f, w.AltRadius);
            WeaponFx.Explosion(at, r);
            float inner = r * 0.35f;
            bool any = false;
            tmp.Clear();
            tmp.AddRange(Debris.All);
            foreach (Debris d in tmp)
            {
                if (d == null || d.Hp01 <= 0f) continue;
                float dist = d.Hollow ? d.Gap(at) + d.Size * 0.5f : Vector3.Distance(d.transform.position, at);   // v217 큰 배 = 겉면까지
                if (dist > r + d.Size * 0.5f) continue;
                float dmg = d == direct || dist <= inner + d.Size * 0.5f ? w.AltDamage : w.AltDamage * w.AltEdge;
                any = true;
                if (d.HitFrom(dmg, at, null)) { if (owner != null) owner.AltHit(true); continue; }
                if (w.SuppressSlow > 0f) d.SlowFor(w.SuppressSlow, w.SuppressTime);
                if (w.KnockSpeed > 0f && dist > 0.01f) d.Knock((d.transform.position - at) / dist * w.KnockSpeed);
            }
            if (any && owner != null) owner.AltHit(false);
        }
    }
}
