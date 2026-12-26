using UnityEngine;

namespace ProjectN
{
    // v166 계속 나는 비행 소리 셋 (사용자 12-25: 출격·탑승 중 애프터버너·이동 소리가 허접하고 안 어울림)
    //  - 기체 엔진: 조종 중 = 대기에서 낮게 · 속도만큼 커지고 높아짐 (부스트 굉음은 Afterburner가 위에 얹음) · 은신 중엔 거의 꺼짐
    //  - 배낭 분사: 선외에서 가속하는 만큼 · 자세 제어 분사(칙) = 기체 옆·위로 밀기 시작·멈출 때
    //  - 적 모함이 머리 위를 지날 때 낮은 울림
    //  상태만 읽어 소리를 냄 (입력을 읽지 않음)
    public class FlightAudio : MonoBehaviour
    {
        public OrbitCamera Orbit;
        public TetherPlayer Player;
        private AudioSource engine, suit, hull;
        private float ev, sv, hv, nextRcs;
        private Vector3 lastVel, lastSide;
        private bool hasVel;

        private AudioSource Loop(string file)
        {
            AudioClip c = Resources.Load<AudioClip>("Sound/" + file);
            if (c == null) return null;
            AudioSource a = gameObject.AddComponent<AudioSource>();
            a.clip = c;
            a.loop = true;
            a.playOnAwake = false;
            a.spatialBlend = 0f;
            a.priority = 24;
            a.volume = 0f;
            a.time = Random.Range(0f, c.length * 0.9f);
            return a;
        }

        void Start() { engine = Loop("Fly/engine"); suit = Loop("Fly/suitjet"); hull = Loop("Fly/burner"); }

        private static void Drive(AudioSource a, ref float v, float want, float up, float down, float pitch, float vol)
        {
            if (a == null) return;
            v = Mathf.MoveTowards(v, want, Time.unscaledDeltaTime * (want > v ? up : down));
            a.volume = v * vol * GameSettings.SfxVol;
            a.pitch = Mathf.Lerp(a.pitch, pitch, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 5f));
            if (v > 0.004f && !a.isPlaying) a.Play();
            else if (v <= 0.004f && a.isPlaying) a.Stop();
        }

        void LateUpdate()
        {
            bool quiet = GrayboxHUD.Paused || Cine.Active || GameFlow.InMenu;
            // 기체 엔진
            HangarModule h = !quiet && Orbit != null && Orbit.Piloting ? HangarModule.Piloted : null;
            float want = 0f, pitch = 0.78f;
            if (h != null && h.Ship != null)
            {
                float s = Mathf.Clamp01(h.Velocity.magnitude / Mathf.Max(1f, h.CruiseNow));
                want = h.Stealthed ? 0.1f : 0.42f + 0.58f * s;
                pitch = 0.76f + 0.34f * s + (h.Boosting ? 0.16f : 0f);
                // 옆·위아래로 밀기 시작하거나 멈출 때
                Vector3 side = h.SidePush;
                if ((side - lastSide).sqrMagnitude > 0.2f && Time.time >= nextRcs) { nextRcs = Time.time + 0.09f; Sfx.Play("fly.rcs", side.sqrMagnitude > lastSide.sqrMagnitude ? 1f : 0.6f, Random.Range(0.92f, 1.08f)); }
                lastSide = side;
            }
            else lastSide = Vector3.zero;
            Drive(engine, ref ev, want, 1.6f, 1.1f, pitch, 0.42f);

            // 배낭 분사 (가속 = 속도 변화)
            float sw = 0f;
            if (!quiet && Player != null && Orbit != null && Orbit.Eva && !Player.Reeling)
            {
                Vector3 v = Player.Velocity;
                float acc = hasVel && Time.deltaTime > 1e-4f ? (v - lastVel).magnitude / Time.deltaTime : 0f;
                lastVel = v; hasVel = true;
                sw = Mathf.Clamp01((acc - 0.8f) / 9f) * 0.85f + Mathf.Clamp01(v.magnitude / 14f) * 0.15f;
            }
            else hasVel = false;
            Drive(suit, ref sv, sw, 7f, 3.5f, 0.9f + 0.25f * sv, 0.5f);

            // 머리 위 적 모함
            float over = quiet ? 0f : EnemyBattlecruiser.Overhead;
            Drive(hull, ref hv, over, 0.6f, 0.5f, 0.42f, 0.6f);
        }
    }
}
