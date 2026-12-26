using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v052 소리: Project_D 사운드 리소스(Resources/Sound/…)를 키 하나로 부름 (키 → 파일·크기·높이·최소 간격·동시 수)
    //  - 효과음은 AudioSource 풀(32개)에서 꺼내 씀. 같은 키가 최소 간격(Gap) 안이거나 동시 수(Max)를 넘으면 건너뜀 → 연사 포탑이 다른 소리를 덮지 않게
    //  - 3D 소리는 거리로 줄어듦(직선 20~180m, 그보다 멀면 아예 안 냄). 듣는 자리: 1인칭 = 카메라 / 전술 뷰 = 플레이어 자리 + 카메라 방향
    //    (전술 카메라는 정거장에서 200m까지 멀어지므로 카메라에 두면 정거장 소리가 거의 안 들림)
    //  - 음악: 평소 잔잔한 곡 · v056 보스·엘리트가 오거나 있을 때만 전투 곡 (2초 교차). 일시정지 중 40%, 게임 오버면 35%
    //  - 경보: 이벤트 경고가 켜질 때 한 번 · 코어·궤도 30% 아래면 5초마다
    //  - 크기: GameSettings 전체(AudioListener.volume)·효과음·음악 (Esc 설정 탭)
    [DefaultExecutionOrder(100)]   // 카메라(OrbitCamera -50)가 자리 잡은 뒤 듣는 자리를 옮김
    public class Sfx : MonoBehaviour
    {
        private class Def
        {
            public string[] Files;
            public float Vol = 1f, Pitch = 1f, Jitter = 0.04f, Gap, MaxDist = 180f;
            public int Max = 4;
            public bool Steal;   // v056 꽉 차도 건너뛰지 않고 같은 소리 중 가장 오래된 것을 끊음 (내 총소리가 들렸다 안 들렸다 하던 문제)
        }

        private static readonly Dictionary<string, Def> defs = new Dictionary<string, Def>();
        private static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        public static Sfx Main { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { clips.Clear(); Main = null; }

        private static void D(string key, float vol, float pitch, float gap, int max, params string[] files)
            => defs[key] = new Def { Files = files, Vol = vol, Pitch = pitch, Gap = gap, Max = max };

        static Sfx()
        {
            // v056 음량을 전체적으로 낮춤 (총·폭발·포탑·적 ≈ 60~65%) · 정거장 피격 = 금속 마찰음 → 둔탁한 타격음
            // 1인칭 무장 (2D) — 무기 코드별 (WeaponDefs). v056 내 총소리는 건너뛰지 않음 (Steal: 같은 소리가 꽉 차면 가장 오래된 것을 끊고 새로)
            D("fp.WP01", 0.26f, 1.12f, 0f, 4, "Gun/K2_Fire");
            D("fp.WP02", 0.40f, 1.00f, 0f, 2, "Gun/Mossberg_Fire_1");
            D("fp.WP02.drum", 0.20f, 1.35f, 0f, 1, "Gun/MAG_chain");
            D("fp.WP03", 0.45f, 0.72f, 0f, 2, "Gun/ALA_Fire");
            D("fp.WP03.thump", 0.30f, 0.60f, 0f, 2, "Gun/Garand_Fire_1");
            D("fp.WP04", 0.10f, 1.70f, 0.12f, 2, "Gun/Suppress_Light_Auto_1");
            D("fp.WP05", 0.36f, 1.10f, 0f, 2, "Gun/GL40_Fire");
            D("fp.WP06", 0.32f, 1.05f, 0f, 4, "Gun/MAG_Fire_1", "Gun/MAG_Fire_2");
            D("fp.WP06.alt", 0.36f, 0.85f, 0f, 2, "Gun/GL40_Fire");
            // v143 기획안 10종 (있는 소리를 음높이만 바꿔 씀)
            D("fp.WP07", 0.38f, 1.25f, 0f, 2, "Gun/Mossberg_Fire_1");
            D("fp.WP08", 0.30f, 1.55f, 0f, 3, "Gun/RPG_Fire");
            D("fp.WP09", 0.50f, 0.78f, 0f, 2, "Gun/Garand_Fire_1");
            D("fp.WP10", 0.20f, 1.65f, 0f, 4, "Gun/ALA_Fire");
            D("fp.WP11", 0.34f, 1.15f, 0f, 4, "MT/msl_launch_1", "MT/msl_launch_2");
            D("fp.WP11.lock", 0.30f, 1.2f, 0f, 2, "MT/lock");
            D("fp.WP12", 0.30f, 0.92f, 0f, 4, "Gun/MAG_Fire_1", "Gun/MAG_Fire_2");
            D("fp.WP13", 0.16f, 2.1f, 0.05f, 3, "Gun/Suppress_Light_Auto_1");
            D("fp.WP14", 0.26f, 1.2f, 0f, 4, "Gun/Thompson_Fire_1");
            D("fp.WP15", 0.30f, 1.4f, 0f, 3, "Gun/Suppress_1");
            D("fp.WP16", 0.42f, 1.15f, 0f, 2, "Gun/Garand_Fire_1");
            // v213 새 총 아홉 (따로 된 무기라 소리도 따로)
            D("fp.WP17", 0.11f, 1.45f, 0.12f, 2, "Gun/Suppress_Light_Auto_1");
            D("fp.WP18", 0.34f, 1.12f, 0f, 3, "Gun/Suppress_1");
            D("fp.WP19", 0.32f, 0.92f, 0f, 4, "Gun/K2_Fire");
            D("fp.WP20", 0.40f, 1.12f, 0f, 2, "Gun/Mossberg_Fire_1");
            D("fp.WP21", 0.33f, 0.82f, 0f, 4, "Gun/MAG_Fire_1", "Gun/MAG_Fire_2");
            D("fp.WP22", 0.44f, 0.98f, 0f, 2, "Gun/Garand_Fire_1");
            D("fp.WP23", 0.22f, 1.38f, 0f, 4, "Gun/ALA_Fire");
            D("fp.WP24", 0.34f, 1.32f, 0f, 4, "MT/msl_launch_1", "MT/msl_launch_2");
            D("fp.WP25", 0.20f, 2.0f, 0f, 3, "Gun/ALA_Fire");
            D("fp.WP26", 0.56f, 1.04f, 0f, 4, "Arm/lancer_fire_1", "Arm/lancer_fire_2");   // v234 랜서가 쓰던 묵직한 포성을 물려받음 (사용자 12-27)
            D("fp.WP26.ign", 0.34f, 1f, 0f, 3, "Arm/ignite");       // v226 튀어나온 로켓탄에 불이 붙음
            D("fp.WP26.seek", 0.26f, 1f, 0f, 2, "Arm/seek");
            D("fp.WP26.lock", 0.34f, 1f, 0f, 1, "Arm/locked");
            // v234 랜서: 대구경 실탄 저격 — 실제 소총 녹음처럼 높은 소리까지 고르게 꽉 찬 파열 + 가슴을 치는 저음 (합성 · ArtSource/Sound/gen_gun_sounds.py)
            D("fp.WP27", 0.92f, 1f, 0f, 2, "Arm/lancer_shot_1", "Arm/lancer_shot_2");
            D("fp.WP27.crack", 0.66f, 1f, 0f, 2, "Arm/lancer_pierce_1", "Arm/lancer_pierce_2");   // 명중음 위에 얹는 단단한 '퍽'
            D("fp.WP27.hit", 0.72f, 1f, 0f, 3, "Arm/lancer_hit_1", "Arm/lancer_hit_2");
            D("fp.WP28", 0.15f, 1.85f, 0f, 6, "Gun/ALA_Fire");      // v227 초당 18발 → 겹치는 수를 늘리고 한 발은 조금 작게
            D("hit.ember", 0.42f, 1f, 0.045f, 3, "Arm/ember_1", "Arm/ember_2", "Arm/ember_3");
            // v229 총 동작: 짧게 끊어지는 손동작 소리
            D("mv.swish", 0.30f, 1f, 0f, 2, "Arm/swish_1", "Arm/swish_2", "Arm/swish_3");
            D("mv.slap", 0.44f, 1f, 0f, 2, "Arm/slap_1", "Arm/slap_2");
            D("mv.tug", 0.40f, 1f, 0f, 2, "Arm/tug");
            D("mv.slam", 0.50f, 1f, 0f, 2, "Arm/slam");
            D("mv.case", 0.30f, 1f, 0f, 2, "Arm/case");
            D("mv.whirl", 0.30f, 1f, 0f, 1, "Arm/whirl");
            D("mv.power", 0.36f, 1f, 0f, 1, "Arm/power");
            D("mv.boltback", 0.62f, 1f, 0f, 1, "Arm/rack_back");   // v234 랜서 장전손잡이: 끝까지 당김
            D("mv.boltfwd", 0.74f, 1f, 0f, 1, "Arm/rack_fwd");     // 놓으면 용수철이 되밀어 쾅
            D("fp.toggle", 0.30f, 1.3f, 0f, 1, "Gun/Battle_boltpull");
            D("fp.magout", 0.34f, 1f, 0f, 1, "Gun/Colt_magout", "Gun/Battle_clipout");
            D("fp.magin", 0.38f, 1f, 0f, 1, "Gun/Colt_magin", "Gun/Battle_clipin");
            D("fp.bolt", 0.34f, 1f, 0f, 1, "Gun/Battle_boltpull", "Gun/K2_Reload_Pull");
            D("fp.shell", 0.45f, 1f, 0f, 2, "Gun/Mossberg_Shellinsert", "Gun/GL40_Insert");
            D("fp.pump", 0.38f, 1.1f, 0f, 1, "Gun/Mossberg_Pump", "Gun/SPA5_Pump");
            D("fp.cell", 0.34f, 0.8f, 0f, 1, "Gun/ALA_Magin");
            D("fp.draw", 0.24f, 1.1f, 0.05f, 1, "Gun/draw");
            // 1인칭 명중 확인 (2D, 작게)
            D("hit.armor", 0.50f, 1.0f, 0.04f, 3, "Hit/hull_1", "Hit/hull_2", "Hit/hull_3", "Hit/hull_4");   // v165 타격·피격 소리를 새로 (Project_D 철판 소리가 귀에 거슬림 → 짧고 둔한 충격 · 쇠 울림 없음 · ArtSource/Sound/gen_hit_flight_sounds.py)
            D("hit.weak", 0.45f, 1.0f, 0.05f, 3, "Hit/weak_1", "Hit/weak_2");
            D("hit.rock", 0.36f, 1.0f, 0.05f, 3, "Hit/rock_1", "Hit/rock_2", "Hit/rock_3");
            // v060 유인 포탑 명중 확인 (개틀링 연사 소리에 묻히지 않게 따로 · 더 크게)
            D("mt.hit", 0.55f, 0.95f, 0.06f, 3, "Hit/heavy_1", "Hit/heavy_2", "Hit/heavy_3");
            D("mt.hitweak", 0.50f, 0.92f, 0.06f, 3, "Hit/weak_1", "Hit/weak_2");
            D("mt.hitrock", 0.42f, 0.88f, 0.05f, 3, "Hit/rock_1", "Hit/rock_2", "Hit/rock_3");
            // 정거장 포탑 (3D) — FireStyle 묶음
            // v154 요격 모듈 (대형 포탑 소리와 한 식구 · 작고 짧게 · ArtSource/Sound/gen_interceptor_sounds.py)
            D("in.light", 0.20f, 1f, 0.045f, 5, "In/light_1", "In/light_2", "In/light_3");
            D("in.rifle", 0.24f, 1f, 0.06f, 4, "In/rifle_1", "In/rifle_2");
            D("in.heavy", 0.26f, 1f, 0.05f, 5, "In/heavy_1", "In/heavy_2", "In/heavy_3");
            D("in.shot", 0.30f, 1f, 0.08f, 3, "In/shot");
            D("in.beam", 0.26f, 1f, 0.08f, 4, "In/beam_1", "In/beam_2");
            D("in.beambig", 0.40f, 1f, 0.15f, 2, "In/beam_big");
            D("in.accel", 0.40f, 1f, 0.1f, 3, "In/accel");
            D("in.grenade", 0.32f, 1f, 0.08f, 3, "In/grenade");
            D("in.net", 0.34f, 1f, 0.1f, 2, "In/net");
            D("in.netwrap", 0.30f, 1f, 0.1f, 2, "In/net_wrap");
            D("in.missile", 0.32f, 1f, 0.06f, 4, "In/missile_1", "In/missile_2");
            D("in.plasma", 0.22f, 1f, 0.1f, 4, "In/plasma");
            D("in.exp", 0.38f, 1f, 0.05f, 5, "In/exp_1", "In/exp_2");
            D("in.crack", 0.30f, 1f, 0.06f, 3, "In/crack");
            D("tur.light", 0.16f, 1.05f, 0.05f, 4, "Gun/Suppress_Light_Auto_1");
            D("tur.rifle", 0.18f, 1.00f, 0.06f, 4, "Gun/Suppress_Light_1");
            D("tur.heavy", 0.22f, 0.95f, 0.06f, 4, "Gun/Suppress_1");
            D("tur.shotgun", 0.20f, 1.15f, 0.1f, 3, "Gun/Mossberg_Fire_1");
            D("tur.rail", 0.28f, 0.85f, 0.15f, 2, "Gun/ALA_Fire");
            D("tur.sniper", 0.28f, 0.90f, 0.15f, 2, "Gun/Garand_Fire_1");
            D("tur.grenade", 0.24f, 1.00f, 0.1f, 3, "Gun/GL40_Fire");
            // 폭발·파괴 (3D)
            D("exp.small", 0.25f, 1.10f, 0.05f, 4, "Gun/GL40_Explode");
            D("exp.mid", 0.32f, 1.00f, 0.1f, 3, "Gun/Frag_Explode");
            D("exp.big", 0.45f, 0.95f, 0.2f, 2, "Gun/HE_Explode");
            D("exp.boss", 0.60f, 1.00f, 0.5f, 1, "Talent/Nuke_Exp");
            D("debris.break", 0.32f, 1.0f, 0.07f, 3, "Hit/break_1", "Hit/break_2", "Hit/break_3");
            // 정거장 (3D)
            D("st.hit", 0.42f, 1.0f, 0.12f, 3, "Hit/station_1", "Hit/station_2", "Hit/station_3");
            D("craft.hit", 0.50f, 1.0f, 0.1f, 3, "Hit/craft_1", "Hit/craft_2");   // v165 기체 피격
            D("st.wreck", 0.45f, 0.85f, 0.2f, 2, "Gun/Frag_Explode");
            D("st.build", 0.40f, 1.00f, 0.2f, 2, "Tower/Turret_Assemble");
            D("st.upgrade", 0.45f, 1.00f, 0.2f, 2, "Tower/Turret_Deploy");
            D("st.dismantle", 0.35f, 1.20f, 0.2f, 1, "UI/Machine_1");
            // 적 무장·등장 (3D)
            D("en.bolt", 0.16f, 1.35f, 0.05f, 4, "Gun/Suppress_1");
            D("en.burst", 0.20f, 1.20f, 0.08f, 3, "Gun/Thompson_Fire_1");
            D("en.rocket", 0.30f, 1.00f, 0.1f, 3, "Gun/RPG_Fire");
            D("en.rail", 0.60f, 0.50f, 0.3f, 2, "Gun/ALA_Fire");
            D("en.plasma", 0.20f, 0.70f, 0.06f, 4, "Gun/Suppress_Light_Auto_1");
            D("en.warp", 0.42f, 1.0f, 0.1f, 3, "Ship/warp");   // v166
            D("en.warpbig", 0.62f, 1.0f, 0.5f, 1, "Ship/arrive");
            D("en.bomb", 0.55f, 1.0f, 0.08f, 3, "Hit/bomb");   // v165 융단폭격 투하
            D("en.lance", 0.5f, 1.0f, 0.07f, 4, "Ship/lance_1", "Ship/lance_2", "Ship/lance_3");   // v219 배 밑 빔포
            // v054 유인 포탑 · 주인공 기체 (3D)
            D("mt.missile", 0.22f, 1.15f, 0f, 6, "Gun/RPG_Fire");   // v069 일제 사격 18발(0.05초 간격)과 맞게: 간격 제한 없앰 · 꽉 차면 오래된 것을 끊음 (예전: 4발 뒤로 소리가 없어 발사와 어긋남)
            D("mt.charge", 0.35f, 0.75f, 0.5f, 1, "UI/Machine_1");
            D("mt.gatling", 0.22f, 1.25f, 0f, 6, "Gun/Suppress_Light_Auto_1");
            D("mt.hatch", 0.40f, 0.90f, 0.3f, 1, "Tower/Turret_Deploy");
            // v110 유인 포탑 새 소리 (Resources/Sound/MT · 합성한 임시 소리 — 같은 이름으로 바꿔 넣으면 됨) · 개틀링 연사 반복(gat_loop)은 MannedTurret이 직접 틂
            D("mt.gat.spin", 0.45f, 1f, 0.3f, 1, "MT/gat_spin");
            D("mt.gat.tail", 0.55f, 1f, 0.15f, 2, "MT/gat_tail");
            D("mt.msl.launch", 0.55f, 1f, 0f, 6, "MT/msl_launch_1", "MT/msl_launch_2");
            D("mt.exp", 0.65f, 1f, 0.04f, 5, "MT/exp_heavy_1", "MT/exp_heavy_2");
            D("mt.rail.charge", 0.85f, 1f, 0.3f, 1, "MT/rail_charge");
            D("mt.rail.fire", 0.9f, 1f, 0.1f, 2, "MT/rail_fire");
            D("mt.rail.hit", 0.6f, 1f, 0f, 4, "MT/rail_hit");
            D("mt.lock", 0.35f, 1f, 0.02f, 2, "MT/lock");
            D("mt.hit.metal", 0.52f, 0.92f, 0.04f, 4, "Hit/hull_1", "Hit/hull_2", "Hit/hull_3", "Hit/hull_4");   // v165 연사가 닿음 (예전 v112 철판 소리)
            D("mt.hit.heavy", 0.55f, 1f, 0.05f, 4, "Hit/heavy_1", "Hit/heavy_2", "Hit/heavy_3");   // v165 큰 한 발 (미사일 · 레일건 · 기체 무장)
            D("mt.kill", 0.62f, 1f, 0.07f, 3, "Hit/kill_1", "Hit/kill_2");
            D("craft.ab.ignite", 0.80f, 1f, 0.15f, 2, "Fly/ignite");   // v166 점화 (반복 굉음 Fly/burner는 Afterburner가 직접)
            D("hero.fire", 0.20f, 1.30f, 0.08f, 3, "Gun/Suppress_Light_Auto_1");
            D("hero.launch", 0.72f, 1.0f, 0.6f, 1, "Fly/launch");   // v166 사출 (0.5초 끌어당김 → 튕겨 나감)
            D("fly.departure", 0.42f, 1.0f, 0.5f, 1, "Fly/departure");   // v197 출격 첫 컷 '우우웅' → 쿵 (2.23초) · 음악 BGM_Launch와 같은 높이·박자
            D("fly.pass", 0.78f, 1.0f, 0.5f, 1, "Fly/pass");       // 곁을 스쳐 감 (0.4초에 가장 가까움)
            D("fly.warmup", 0.55f, 1.0f, 0.5f, 1, "Fly/warmup");   // 터빈 예열
            D("fly.rcs", 0.55f, 1.0f, 0.05f, 3, "Fly/rcs_1", "Fly/rcs_2");   // 자세 제어 분사
            // v166 모함·정거장 기계 (연출)
            D("hand.grab", 0.55f, 1f, 0.1f, 2, "Suit/grab");   // v201 왼손으로 붙잡음 · 당길 때 고정쇠가 버팀 (쇳소리 없이 둔하게)
            D("hand.pry", 0.5f, 1f, 0.1f, 2, "Suit/pry_1", "Suit/pry_2", "Suit/pry_3");
            D("ship.clamp", 0.75f, 1f, 0.05f, 3, "Ship/clamp");
            D("ship.harpoon", 0.8f, 1f, 0f, 4, "Ship/harpoon");   // v203 견인 강선 발사 · 박힘
            D("ship.bite", 0.85f, 1f, 0f, 4, "Ship/bite");
            D("ship.seal", 0.90f, 1f, 0.3f, 1, "Ship/seal");
            D("ship.rise", 0.60f, 1f, 0.5f, 1, "Ship/rise");
            D("ship.hatch", 0.70f, 1f, 0.5f, 1, "Ship/hatch");
            D("ship.winch", 0.60f, 1f, 0.5f, 1, "Ship/winch");
            D("ship.charge", 0.70f, 1f, 0.5f, 1, "Ship/charge");
            D("ship.ion", 0.70f, 1f, 0.5f, 1, "Ship/ion");
            D("ship.jump", 0.85f, 1f, 0.5f, 1, "Ship/jump");       // 도약 (0.42초에 터짐)
            // v149 모함 안 걷기 (Resources/Sound/Ship · 합성한 임시 소리)
            D("ship.step", 0.34f, 1f, 0.05f, 3, "Ship/step_deck_1", "Ship/step_deck_2", "Ship/step_deck_3");
            D("ship.step.grate", 0.30f, 1f, 0.05f, 3, "Ship/step_grate_1", "Ship/step_grate_2", "Ship/step_grate_3");
            D("ship.lift", 0.5f, 1f, 0.3f, 1, "Ship/lift");
            // UI·경보 (2D)
            D("ui.click", 0.45f, 1f, 0.03f, 2, "UI/UI_Click");
            D("end.win", 0.55f, 1f, 1f, 1, "End/win");    // v153 결과 화면
            D("end.lose", 0.55f, 1f, 1f, 1, "End/lose");
            D("end.tick", 0.30f, 1f, 0f, 3, "End/tick");
            D("ui.hover", 0.22f, 1f, 0.04f, 1, "UI/UI_Hover");
            D("ui.select", 0.42f, 1f, 0.05f, 1, "UI/UI_Select_1");
            D("ui.open", 0.42f, 1f, 0.1f, 1, "UI/UI_Open");
            D("ui.view", 0.50f, 1f, 0.05f, 1, "UI/UI_Main_On");
            D("ui.deny", 0.35f, 0.7f, 0.1f, 1, "UI/UI_Click");
            D("alarm", 0.22f, 1f, 1.5f, 1, "UI/Buzzers");
            defs["alarm"].Jitter = defs["fly.departure"].Jitter = 0f;
            foreach (KeyValuePair<string, Def> kv in defs) if (kv.Key.StartsWith("fp.") || kv.Key == "mt.gatling" || kv.Key == "mt.missile" || kv.Key.StartsWith("hit.") || kv.Key.StartsWith("mt.hit") || kv.Key == "craft.hit") kv.Value.Steal = true;   // v060 명중음도 빠지지 않게
            foreach (string k in new[] { "exp.boss", "en.warpbig", "exp.big", "st.wreck", "mt.exp", "mt.rail.fire", "mt.gat.tail", "hero.launch", "craft.ab.ignite", "en.lance", "en.bomb" }) defs[k].MaxDist = 400f;
            foreach (string k in new[] { "mt.msl.launch", "mt.exp", "mt.rail.hit", "mt.rail.fire", "mt.kill" }) defs[k].Steal = true;   // v110 일제 사격·관통에 소리가 빠지지 않게
        }

        private const int PoolSize = 32;
        private readonly AudioSource[] pool = new AudioSource[PoolSize];
        private readonly string[] poolKey = new string[PoolSize];
        private readonly float[] poolStart = new float[PoolSize];
        private readonly Dictionary<string, float> lastPlay = new Dictionary<string, float>();
        private Transform listener;
        private AudioSource calm, battle, launch;
        private OrbitCamera orbit;
        private TetherPlayer player;
        private Station station;
        private DebrisSpawner spawner;
        private bool battleMusic, warned;
        private float nextAlarm;

        public static Sfx Create(OrbitCamera o, TetherPlayer p, Station st, DebrisSpawner sp)
        {
            var go = new GameObject("Sfx");
            var s = go.AddComponent<Sfx>();
            s.orbit = o; s.player = p; s.station = st; s.spawner = sp;
            var fa = go.AddComponent<FlightAudio>();   // v166 엔진 · 배낭 분사
            fa.Orbit = o; fa.Player = p;
            return s;
        }

        void Awake()
        {
            Main = this;
            listener = new GameObject("Listener").transform;
            listener.SetParent(transform, false);
            listener.gameObject.AddComponent<AudioListener>();
            for (int i = 0; i < PoolSize; i++)
            {
                var go = new GameObject("Voice" + i);
                go.transform.SetParent(transform, false);
                AudioSource a = go.AddComponent<AudioSource>();
                a.playOnAwake = false;
                a.rolloffMode = AudioRolloffMode.Linear;
                a.minDistance = 20f;
                a.maxDistance = 180f;
                a.dopplerLevel = 0f;
                a.spread = 60f;
                a.priority = 128;
                pool[i] = a;
            }
            calm = MusicSource("BGM_Menu_Calm");
            battle = MusicSource("BGM_Game_Survival");
            launch = MusicSource("BGM_Launch");   // v197
            if (launch != null) launch.loop = false;
            if (calm != null) { calm.volume = 0f; calm.Play(); }
        }

        void OnDestroy() { if (Main == this) Main = null; }

        private AudioSource MusicSource(string name)
        {
            AudioClip c = Clip("Music/" + name);
            if (c == null) return null;
            AudioSource a = gameObject.AddComponent<AudioSource>();
            a.clip = c;
            a.loop = true;
            a.playOnAwake = false;
            a.spatialBlend = 0f;
            a.ignoreListenerPause = true;
            a.priority = 0;
            return a;
        }

        private static AudioClip Clip(string file)
        {
            if (clips.TryGetValue(file, out AudioClip c) && c != null) return c;
            c = Resources.Load<AudioClip>("Sound/" + file);
            if (c == null) Debug.LogWarning("[Sfx] 소리 없음: Sound/" + file);
            clips[file] = c;
            return c;
        }

        // 2D (화면 소리: 1인칭 무장·UI·경보)
        // v176 작전 첫머리에는 경보(버저)를 울리지 않음 (사용자 12-26: 시작할 때 비상벨 소리 없애기) — 적 모함 출현 · 첫 교신이 늘 이때라 매 판 울렸음. 글과 교신은 그대로
        private const float CalmStart = 15f;
        public static bool NoAlarm => Main != null && Main.spawner != null && Main.spawner.Elapsed < CalmStart;

        public static void Play(string key, float volMul = 1f, float pitchMul = 1f)
        {
            if (key == "alarm" && NoAlarm) return;
            if (NetWorld.Telling) NetWorld.SendSound(key, volMul, pitchMul);   // v182
            if (Main != null) Main.Emit(key, Vector3.zero, false, volMul, pitchMul);
        }

        // 3D (월드 자리)
        public static void At(string key, Vector3 pos, float volMul = 1f, float pitchMul = 1f)
        {
            if (Main != null) Main.Emit(key, pos, true, volMul, pitchMul);
        }

        // 잠깐 뒤에 (재장전 단계·산탄총 드럼 등)
        public static void Later(string key, float delay, float volMul = 1f)
        {
            if (Main != null) Main.StartCoroutine(Main.Delay(key, delay, volMul));
        }

        private System.Collections.IEnumerator Delay(string key, float delay, float volMul)
        {
            if (Cine.Active)   // v166 연출은 실제 시간으로 흐름 · 건너뛰었으면 내지 않음
            {
                yield return new WaitForSecondsRealtime(delay);
                if (!Cine.Active) yield break;
            }
            else yield return new WaitForSeconds(delay);
            Emit(key, Vector3.zero, false, volMul, 1f);
        }

        // 1인칭 발사 (무기 코드 → 키, 문자열은 한 번만 만듦)
        private static readonly Dictionary<string, string> fireKeys = new Dictionary<string, string>();
        public static void Fire(WeaponDef w, bool alt = false)
        {
            if (Main == null || w == null) return;
            if (!fireKeys.TryGetValue(w.Code, out string key)) fireKeys[w.Code] = key = "fp." + w.Code;
            if (alt) { Play(key + ".alt"); return; }
            Play(key);
            if (w.Kind == WeaponKind.Rail) Play("fp.WP03.thump");
            else if (w.Code == "WP02") Later("fp.WP02.drum", 0.28f);
            else if (w.Code == "WP09") Later("fp.bolt", 0.45f);   // v143 볼트를 당김
        }

        // 포탑 사격 (FireStyle → 소리 묶음)
        public static void Turret(FireStyle s, Vector3 pos)
        {
            switch (s)
            {
                case FireStyle.Smg:
                case FireStyle.Minigun: At("tur.light", pos); break;
                case FireStyle.MG:
                case FireStyle.Gatling:
                case FireStyle.Precision: At("tur.heavy", pos); break;
                case FireStyle.Shotgun: At("tur.shotgun", pos); break;
                case FireStyle.Rail: At("tur.rail", pos); break;
                case FireStyle.Sniper: At("tur.sniper", pos); break;
                case FireStyle.Grenade:
                case FireStyle.Mortar: At("tur.grenade", pos); break;
                case FireStyle.Flamer: break;
                default: At("tur.rifle", pos); break;
            }
        }

        // 적·큰 물체가 터짐 (크기에 따라)
        public static void Explode(Vector3 pos, float size)
        {
            if (size >= 40f) At("exp.boss", pos);
            else if (size >= 10f) At("exp.big", pos);
            else if (size >= 3f) At("exp.mid", pos, 0.8f);
            else At("exp.small", pos, Mathf.Lerp(0.6f, 1f, size / 3f));
        }

        // v229 총 동작의 박자 하나 (GunMoves의 박자표 → 소리). 있던 녹음(탄창·노리쇠)에 짧은 손동작 소리를 겹쳐 딱딱 끊어지게
        public static void Cue(WeaponDef w, GunAct act, GunCue c, float vol)
        {
            bool energy = w.Kind == WeaponKind.Arc || w.Code == "WP28" || w.Code == "WP13";
            switch (c)
            {
                case GunCue.Lift: Play("mv.swish", vol); break;
                case GunCue.Down: Play("mv.swish", vol * 0.7f); break;
                case GunCue.Out:
                    Play("mv.tug", vol);
                    if (act == GunAct.Cell || energy) Play("fp.cell", 0.6f * vol, 1.2f); else Play("fp.magout", 0.8f * vol);
                    break;
                case GunCue.In:
                    Play("mv.slam", vol);
                    if (act == GunAct.Cell || energy) Play("fp.cell", 0.7f * vol); else if (act == GunAct.Drum || act == GunAct.Wheel) Play("fp.shell", 0.8f * vol); else Play("fp.magin", 0.8f * vol);
                    break;
                case GunCue.Push: Play("fp.shell", 0.8f * vol); Play("mv.slap", 0.7f * vol); break;
                case GunCue.Open: Play("mv.tug", vol, 0.9f); break;
                case GunCue.Dump: Play("mv.case", vol); Play("mv.slap", 0.6f * vol); break;
                case GunCue.Close: Play("mv.slam", vol, 1.08f); break;
                case GunCue.Whirl: Play("mv.whirl", vol); break;
                case GunCue.Slap: Play("mv.slap", vol); if (energy) Play("mv.power", 0.7f * vol, 1.3f); else Play("fp.bolt", 0.7f * vol); break;
                case GunCue.Pull: if (act == GunAct.Sniper) Play("mv.boltback", vol); else Play("fp.bolt", vol); break;
                case GunCue.Release: if (act == GunAct.Sniper) Play("mv.boltfwd", vol); else if (act == GunAct.Drum) Play("fp.pump", vol); else Play("mv.slam", 0.8f * vol, 1.15f); break;
                case GunCue.Grab: Play("mv.slap", 0.42f * vol, 1.3f); break;   // v234 손이 탄창(장전손잡이)을 잡음
                case GunCue.Touch: Play("mv.tug", 0.42f * vol, 1.35f); break;   // 새 탄창이 입구에 닿음
                case GunCue.Charge: Play("mv.power", vol); break;
            }
        }

        // 1인칭 재장전 단계: 0 시작(탄창 빼기) · 1 넣기 · 2 끝(노리쇠)
        public static void Reload(WeaponDef w, int phase)
        {
            switch (w.Kind)
            {
                case WeaponKind.Swarm: case WeaponKind.Arc: if (phase == 0) Play("fp.cell", 0.8f); else if (phase == 2) Play("fp.cell"); break;   // v143
                case WeaponKind.Pellets: if (phase == 0) Play("fp.shell"); else if (phase == 1) Play("fp.shell", 0.9f); else Play("fp.pump"); break;
                case WeaponKind.Rail: if (phase == 0) Play("fp.cell", 0.8f); else if (phase == 2) Play("fp.cell"); break;
                case WeaponKind.Flare: if (phase == 1) Play("fp.shell"); break;
                default: if (phase == 0) Play("fp.magout"); else if (phase == 1) Play("fp.magin"); else Play("fp.bolt"); break;
            }
        }

        private void Emit(string key, Vector3 pos, bool spatial, float volMul, float pitchMul)
        {
            if (!defs.TryGetValue(key, out Def d)) return;
            float now = Time.unscaledTime;
            if (d.Gap > 0f && lastPlay.TryGetValue(key, out float lt) && now - lt < d.Gap) return;
            if (spatial && listener != null && (pos - listener.position).sqrMagnitude > d.MaxDist * d.MaxDist) return;
            int same = 0, free = -1, oldest = 0, oldestSame = -1;
            for (int i = 0; i < PoolSize; i++)
            {
                AudioSource s = pool[i];
                if (s == null) continue;
                if (s.isPlaying)
                {
                    if (poolKey[i] == key) { same++; if (oldestSame < 0 || poolStart[i] < poolStart[oldestSame]) oldestSame = i; }
                    if (poolStart[i] < poolStart[oldest]) oldest = i;
                }
                else if (free < 0) free = i;
            }
            if (same >= d.Max && !d.Steal) return;
            int k = same >= d.Max ? oldestSame : free >= 0 ? free : oldest;
            AudioClip c = Clip(d.Files[d.Files.Length == 1 ? 0 : Random.Range(0, d.Files.Length)]);
            if (c == null || pool[k] == null) return;
            AudioSource a = pool[k];
            a.Stop();
            a.transform.position = spatial ? pos : (listener != null ? listener.position : Vector3.zero);
            a.spatialBlend = spatial ? 1f : 0f;
            a.maxDistance = d.MaxDist;
            a.clip = c;
            a.volume = d.Vol * volMul * GameSettings.SfxVol;
            a.pitch = d.Pitch * pitchMul * (1f + Random.Range(-d.Jitter, d.Jitter));
            a.priority = d.Steal ? 16 : spatial ? 160 : 96;   // v056 내 총소리 > UI > 월드 소리 (가상 음성으로 밀려 끊기지 않게)
            a.Play();
            poolKey[k] = key;
            poolStart[k] = now;
            lastPlay[key] = now;
        }

        void LateUpdate()
        {
            AudioListener.volume = GameSettings.MasterVol;
            if (orbit != null && orbit.Cam != null)
            {
                Transform c = orbit.Cam.transform;
                // v055 탑승: 정거장 중심에서 카메라 쪽 40m (멀리 빼도 정거장 소리가 들리게) · 3인칭: 플레이어 · 1인칭·사수: 카메라
                Vector3 bc = orbit.BoardCenter;
                Vector3 at = orbit.Boarded ? bc + (c.position - bc).normalized * Mathf.Min(40f, orbit.Distance)
                    : orbit.Mode == OrbitCamera.View.Tp && player != null ? player.transform.position
                    : orbit.Piloting && HangarModule.Piloted != null && HangarModule.Piloted.Ship != null ? HangarModule.Piloted.Ship.transform.position : c.position;   // v061 기체 조종: 기체 자리
                listener.SetPositionAndRotation(at, c.rotation);
            }
            Music();
            Alarms();
        }

        // ── v197 전투기 출격 음악 (사용자 12-26: 첫 컷 '우우웅'으로 시작하는 배경음악) ──
        //  한 마디 2.18초에 맞춰 만듦: 쿵 2.23 → 모함 도약 4.41 → 기체가 지나감 6.59 → 게임 8.78 → 25초에 사그라짐 (평소 곡은 끝나기 5초 전부터 들어옴)
        //  연출 동안 크게 · 게임이 시작되면 뒤로 물러남 · 건너뛰기·보스면 거둠. 바꿔 넣기: Resources/Sound/Music/BGM_Launch
        public const float ThemeHit = 2.23f;
        private bool themeCut, themeOwn;
        private static float ThemeLoud => Mathf.Min(1f, 1.3f * GameSettings.MusicVol);   // 음악 기본값이 절반(50%)이라 그때 효과음과 어울리는 크기
        public static float ThemeTime => Main != null && Main.launch != null && Main.launch.isPlaying && !Main.themeCut ? Main.launch.time : -1f;
        public static void Theme()
        {
            Play("fly.departure");
            if (Main == null || Main.launch == null) return;
            Main.themeCut = false;
            Main.launch.Stop();
            Main.launch.time = 0f;
            Main.launch.volume = ThemeLoud;
            Main.launch.Play();
        }
        public static void ThemeStop() { if (Main != null) Main.themeCut = true; }
        // 첫 컷을 넘겼을 때: 음악과 '우우웅'을 함께 타격 바로 앞으로
        public static void ThemeSkipTo(float t)
        {
            if (Main == null) return;
            if (Main.launch != null && Main.launch.isPlaying) Main.launch.time = t;
            for (int i = 0; i < PoolSize; i++) if (Main.poolKey[i] == "fly.departure" && Main.pool[i] != null && Main.pool[i].isPlaying) Main.pool[i].time = t;
        }
        private void ThemeStep(float quiet)
        {
            if (launch == null || !launch.isPlaying) { themeOwn = false; return; }
            if (battleMusic || station != null && station.Dead) themeCut = true;
            launch.volume = Mathf.MoveTowards(launch.volume, themeCut ? 0f : (Cine.Active ? ThemeLoud : 0.5f * GameSettings.MusicVol) * quiet, Time.unscaledDeltaTime * (themeCut ? 0.6f : 0.25f) * Mathf.Max(0.2f, GameSettings.MusicVol));
            if (themeCut && launch.volume <= 0.001f) launch.Stop();
            bool own = !themeCut && launch.isPlaying && launch.clip.length - launch.time > 5f;
            if (themeOwn && !own && calm != null) { calm.Stop(); calm.volume = 0f; calm.Play(); }   // 평소 곡은 처음부터
            themeOwn = own;
        }

        // v056 평소엔 잔잔한 곡만. 보스·엘리트(포격함·배틀크루저)가 오거나(예고 포함) 있는 동안만 전투 곡 → 사라지고 8초 뒤 다시 잔잔한 곡
        private float fightUntil = -99f, nextFightScan;
        private void Music()
        {
            float now = Time.time;
            if (spawner != null && now >= nextFightScan)
            {
                nextFightScan = now + 0.5f;
                bool fight = spawner.StormWarning && (spawner.NextEvent == DebrisSpawner.Ev.Gunship || spawner.NextEvent == DebrisSpawner.Ev.Battlecruiser);
                if (!fight && spawner.BossIn > 0f && spawner.BossIn < 6f) fight = true;
                if (!fight) foreach (Debris d in Debris.All) if (d != null && d.Alive && (d.Elite || d is IBoss)) { fight = true; break; }
                if (fight) fightUntil = now + 8f;
            }
            battleMusic = now < fightUntil;
            if (battleMusic && battle != null && !battle.isPlaying) battle.Play();
            bool dead = station != null && station.Dead;
            float quiet = GrayboxHUD.Paused && !GameFlow.InMenu ? 0.4f : RocheCinematic.Active ? 0.3f : 1f;   // v222 트리톤 연출 동안 음악은 물러남
            float target = 0.5f * GameSettings.MusicVol * quiet * (dead ? 0.35f : 1f);
            ThemeStep(quiet);
            float step = Time.unscaledDeltaTime * 0.5f;   // 2초 교차
            if (calm != null) calm.volume = Mathf.MoveTowards(calm.volume, battleMusic || themeOwn ? 0f : target, step);
            if (battle != null) battle.volume = Mathf.MoveTowards(battle.volume, battleMusic ? target : 0f, step);
            if (battle != null && !battleMusic && battle.isPlaying && battle.volume <= 0f) battle.Stop();
        }

        private void Alarms()
        {
            if (station == null || station.Dead || GrayboxHUD.Paused) return;
            bool warn = spawner != null && spawner.StormWarning;
            if (warn && !warned) Play("alarm", spawner.EventIsEnemy ? 1f : 0.7f, spawner.EventIsEnemy ? 1f : 1.15f);
            warned = warn;
            bool critical = (station.Core != null && station.Core.Hp01 < 0.3f) || station.Orbit < Station.ReentryFrom;
            if (critical && Time.time >= nextAlarm)
            {
                nextAlarm = Time.time + 5f;
                Play("alarm", 0.8f, 0.8f);
            }
        }
    }
}
