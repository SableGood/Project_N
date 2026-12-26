using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v146 저장소 셋 · v190 PlayerPrefs → 서명된 파일(SaveVault) · v191 저장소 하나 = 유저 하나 (v200 첫 화면 → 저장소 → 메인 메뉴)
    //  - 저장소마다 따로: 이름 · 모함 He-3 · 모듈 해금 · 우주복과 부품·도장 · 함재기와 무장 · 화기 두 정 · 모함 강화 · 별과 기록 · 업적 · (앞으로) 캠페인 진행
    //  - 싱글·멀티·캠페인이 이 유저 하나를 같이 씀. 설정(감도·화면·소리)은 저장소와 상관없이 PlayerPrefs
    //  - 진행을 저장할 땐 PlayerPrefs 대신 Save.* 를 쓸 것. Get은 저장소를 고르기 전이면 기본값, Set은 아무 일도 안 함
    //  - Set은 메모리에만 → Flush가 0.4초 안의 것을 모아 파일로 (끌 때 · 저장소를 바꿀 때는 바로)
    public static class Save
    {
        public const int Count = 3, NameMax = 12;
        private static int slot = -1;
        private static SaveData cur;
        private static bool booted, dirty;
        private static float due = -1f;
        private static float sec;      // 아직 안 적은 플레이 시간

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            SaveVault.Release();
            slot = -1; cur = null; booted = dirty = false; due = -1f; sec = 0f; Notice = null;
            Application.quitting -= Quit;
            Application.quitting += Quit;
        }
        private static void Quit() { WriteTime(); FlushNow(); SaveVault.Wait(); SaveVault.Release(); }

        // ── 지금 유저 ──
        public static bool Ready { get { Boot(); return cur != null; } }
        public static int Slot { get { Boot(); return Mathf.Max(0, slot); } }
        public static int Last { get { Boot(); return slot >= 0 ? slot : Mathf.Clamp(PlayerPrefs.GetInt("pn.slot", 0), 0, Count - 1); } }   // v200 고르는 화면에서 먼저 골라 둘 줄
        public static string Name => GetString("User.Name", "소유주");
        public static string Notice;      // 저장소 화면 · 메인 메뉴에 한 번 알릴 일 (앞 저장으로 되살림 등)

        // 게임을 켬: 예전 기록만 옮겨 둠. v200 저장소는 저절로 열지 않음 → 첫 화면의 '게임 시작'에서 고름 (사용자 12-26 · 예전 = 마지막에 쓴 저장소로 바로)
        private static void Boot()
        {
            if (booted) return;
            booted = true;
            for (int s = 0; s < Count; s++) Adopt(s);
        }

        public static int GetInt(string key, int d)
        {
            Boot();
            if (cur == null) return d;
            int v = cur.Get(key, d);
            if (cur.Bent) { Revert(); return cur != null ? cur.Get(key, d) : d; }
            return v;
        }
        public static string GetString(string key, string d) { Boot(); return cur != null ? cur.Get(key, d) : d; }
        public static void SetInt(string key, int v) { Boot(); if (cur == null) return; cur.Set(key, v); dirty = true; }
        public static void SetString(string key, string v) { Boot(); if (cur == null) return; cur.Set(key, v); dirty = true; }
        public static void DeleteKey(string key) { if (cur == null) return; cur.Remove(key); dirty = true; }
        public static void AddInt(string key, int n) { if (n != 0) SetInt(key, (int)Mathf.Clamp((long)GetInt(key, 0) + n, 0, 999999999)); }
        public static void Flush() { if (dirty && due < 0f) due = Time.unscaledTime + 0.4f; }
        public static void Pump() { if (due >= 0f && Time.unscaledTime >= due) FlushNow(); }   // ScreenCover가 매 프레임
        private static void FlushNow()
        {
            due = -1f;
            if (!dirty || cur == null || slot < 0) return;
            foreach (string k in cur.NumKeys) cur.Get(k, 0);
            if (cur.Bent) { Revert(); return; }
            dirty = false;
            SaveVault.Write(slot, cur);
        }
        // 켜진 동안 숫자가 밖에서 바뀜 → 마지막 저장으로
        private static void Revert()
        {
            dirty = false; due = -1f;
            if (SaveVault.Load(slot, out SaveData d, true) is VaultState.Ok or VaultState.Restored) { cur = d; Sane(d); Notice = "저장 값이 밖에서 바뀌어 마지막 저장으로 되돌림"; Reload(); }
            else { cur = null; slot = -1; }
        }

        // ── 저장소 정보 (고르는 화면) ──
        public struct Info { public VaultState State; public bool Used; public int He3, Runs, Wins, Modules, Sec, Stars, Team, TeamWins; public string Name, Node, Date; }
        private static readonly Info[] seen = new Info[Count];
        private static readonly System.DateTime[] seenAt = new System.DateTime[Count];
        private static readonly bool[] seenOk = new bool[Count];

        public static Info Read(int s)
        {
            Boot();   // v200 예전 기록 옮기기가 먼저 (이제 고르는 화면이 처음으로 저장을 읽을 수 있음)
            if (cur != null && s == slot) return Describe(cur, VaultState.Ok);
            System.DateTime at = SaveVault.Stamp(s);
            if (!seenOk[s] || seenAt[s] != at)
            {
                VaultState st = SaveVault.Load(s, out SaveData d, false);
                seen[s] = Describe(d, st);
                seenAt[s] = at;
                seenOk[s] = st != VaultState.Busy;
            }
            Info i = seen[s];
            if (i.State != VaultState.Empty && SaveVault.HeldElsewhere(s)) i.State = VaultState.Busy;
            return i;
        }
        private static void Forget(int s) { if (s >= 0) seenOk[s] = false; }

        private static Info Describe(SaveData d, VaultState st)
        {
            var i = new Info { State = st, Used = st != VaultState.Empty, Name = "", Node = "", Date = "" };
            if (d == null) return i;
            i.Name = d.Get("User.Name", "소유주"); i.He3 = d.Get("ShipHe3", 0); i.Runs = d.Get("Slot.Runs", 0); i.Wins = d.Get("Slot.Wins", 0); i.Sec = d.Get("Slot.Sec", 0);
            i.Node = d.Get("Slot.Node", ""); i.Date = d.Get("Slot.Date", ""); i.Team = d.Get("Team.Runs", 0); i.TeamWins = d.Get("Team.Wins", 0);
            i.Modules = GameFlow.StartModules.Length;
            foreach (ModuleType t in System.Enum.GetValues(typeof(ModuleType))) if (!GameFlow.IsStart(t) && d.Get("ModUnlock_" + t, 0) == 1) i.Modules++;
            foreach (StageDef n in Stages.All) i.Stars += NodeStars.Count(NodeStars.Bits(d.Get(NodeStars.Key(n.Id), 0), d.Get(BestKey(n.Id), 0), n.Id));
            return i;
        }

        // 이 저장소로 (비어 있으면 먼저 Create) → 안 되면 까닭
        public static string Use(int s)
        {
            Boot();
            s = Mathf.Clamp(s, 0, Count - 1);
            if (cur != null && slot == s) return null;
            if (NetSession.Now != null) return "방에서 나온 뒤에 바꿀 수 있음";
            WriteTime(); FlushNow(); SaveVault.Wait();
            if (!SaveVault.Hold(s)) return "다른 창에서 쓰는 중";
            VaultState st = SaveVault.Load(s, out SaveData d, true);
            if (d == null) { SaveVault.Release(); slot = -1; cur = null; Forget(s); return Why(st); }
            Forget(slot); Forget(s);
            cur = d; slot = s; sec = 0f; dirty = false; due = -1f;
            if (st == VaultState.Restored) Notice = "저장 파일이 손상되어 바로 앞 저장으로 되살림";
            Sane(d);
            SaveVault.KeepOld(s);
            PlayerPrefs.SetInt("pn.slot", s);
            PlayerPrefs.Save();
            Reload();
            return null;
        }
        public static string Why(VaultState st) => st == VaultState.Damaged ? "파일이 깨졌거나 고쳐져서 읽을 수 없음" : st == VaultState.OtherKey ? "다른 열쇠로 만든 저장" : st == VaultState.Newer ? "더 새 버전에서 만든 저장" : st == VaultState.Busy ? "다른 창에서 쓰는 중" : null;

        // 빈 저장소에 새 유저
        public static string Create(int s, string name)
        {
            if (NetSession.Now != null) return "방에서 나온 뒤에 바꿀 수 있음";
            if (SaveVault.Load(s, out _, false) != VaultState.Empty) return "이미 쓰는 저장소";
            SaveData d = SaveData.New();
            d.Set("User.Name", Trim(name));
            d.Set("Slot.Date", Today);
            SaveVault.Write(s, d);
            SaveVault.Wait();
            Forget(s);
            return SaveVault.LastError != null ? "저장하지 못함 · " + SaveVault.LastError : Use(s);
        }
        // 이름 바꾸기 (고르는 화면: 지금 쓰는 저장소가 아니어도 됨)
        public static string Rename(int s, string name)
        {
            if (cur != null && s == slot) { SetString("User.Name", Trim(name)); Flush(); return null; }
            if (SaveVault.HeldElsewhere(s)) return Why(VaultState.Busy);
            if (SaveVault.Load(s, out SaveData d, false) != VaultState.Ok) return "이름을 바꿀 수 없음";
            d.Set("User.Name", Trim(name));
            SaveVault.Write(s, d); SaveVault.Wait(); Forget(s);
            return SaveVault.LastError;
        }
        private static string Trim(string n)
        {
            var b = new System.Text.StringBuilder();
            foreach (char c in n ?? "") if (!char.IsControl(c) && b.Length < NameMax) b.Append(c);
            n = b.ToString().Trim();
            return n.Length > 0 ? n : "소유주";
        }
        private static string Today => System.DateTime.Now.ToString("yyyy-MM-dd HH:mm");

        // 말이 안 되는 값은 범위 안으로 (파일은 서명으로 지키지만, 우리 쪽 오류로 잘못 적힌 것도 여기서 거름)
        private static void Sane(SaveData d)
        {
            foreach (string k in d.NumKeys)
            {
                int v = d.Get(k, 0), hi = k.StartsWith("ModUnlock_") || k.StartsWith("pn.suitUnlock.") ? 1 : k.StartsWith("Stars.") ? 7 : k.StartsWith("Threat.") ? ThreatLevel.Max : 999999999;
                if (v < 0 || v > hi) d.Set(k, Mathf.Clamp(v, 0, hi));
            }
            if (d.Get("Slot.Wins", 0) > d.Get("Slot.Runs", 0)) d.Set("Slot.Wins", d.Get("Slot.Runs", 0));
        }

        private static void Reload() { Upgrades.ReloadSave(); SuitParts.ReloadSave(); Loadout.ReloadSave(); ShipUps.ReloadSave(); Paints.ReloadSave(); GameFlow.ClearHaul(); }

        // 작전 하나 끝
        public static void Record(string node, bool success)
        {
            AddInt("Slot.Runs", 1);
            if (success) AddInt("Slot.Wins", 1);
            if (Net.Online) { AddInt("Team.Runs", 1); if (success) AddInt("Team.Wins", 1); }   // v191 함께한 작전
            SetString("Slot.Node", node ?? "");
            WriteTime();
            SetString("Slot.Date", Today);
            FlushNow();
        }

        // v153 작전 지역마다 최고 기록 (초): 해왕성 = 가장 오래 버틴 시간 · 다른 지역 = 가장 빠른 성공
        public static string BestKey(string node) => "Best." + node;

        // 모함·작전 동안의 시간 (30초마다 적음)
        public static void Tick(float dt)
        {
            sec += Mathf.Min(dt, 0.5f);
            if (sec >= 30f) WriteTime();
        }
        public static void WriteTime()
        {
            int n = Mathf.FloorToInt(sec);
            if (n <= 0) return;
            sec -= n;
            AddInt("Slot.Sec", n);
            Flush();
        }

        public static bool Erase(int s)
        {
            if (SaveVault.HeldElsewhere(s)) return false;
            if (s == slot) { cur = null; slot = -1; sec = 0f; dirty = false; due = -1f; SaveVault.Release(); Reload(); }
            bool ok = SaveVault.Erase(s);
            Forget(s);
            return ok;
        }

        // ── 예전 기록(v189까지 = PlayerPrefs) 옮기기: 한 번만 · 예전 값은 지우지 않고 둠 ──
        //  레지스트리는 누구나 고칠 수 있으므로 에디터와 시험 빌드에서만 (출시 빌드에는 옮길 기록이 없음)
        private static string Old(int s, string key) => s == 0 ? key : "s" + (s + 1) + "." + key;
        private static void Adopt(int s)
        {
            if (!NodeStars.CanOpenAll || PlayerPrefs.GetInt("pn.moved." + s, 0) == 1 || SaveVault.Load(s, out _, false) != VaultState.Empty) return;
            SaveData d = SaveData.New();
            int n = 0;
            foreach (string k in OldKeys())
            {
                string o = Old(s, k);
                if (k == "Slot.Used" || !PlayerPrefs.HasKey(o)) continue;
                n++;
                if (k == "Slot.Node" || k == "Slot.Date" || k == "pn.fighter" || k.StartsWith("pn.gun.") || k.StartsWith("pn.load.")) d.Set(k, PlayerPrefs.GetString(o, ""));
                else d.Set(k, PlayerPrefs.GetInt(o, 0));
            }
            if (n == 0) return;
            d.Set("User.Name", Trim(PlayerPrefs.GetString("pn.callsign", "")));
            Sane(d);
            SaveVault.Write(s, d);
            SaveVault.Wait();
            if (SaveVault.LastError != null) return;
            PlayerPrefs.SetInt("pn.moved." + s, 1);
            PlayerPrefs.Save();
        }
        private static IEnumerable<string> OldKeys()
        {
            foreach (string k in new[] { "Slot.Runs", "Slot.Wins", "Slot.Sec", "Slot.Node", "Slot.Date", "ShipHe3", "pn.suitKind", "pn.fighter" }) yield return k;
            foreach (ModuleType t in System.Enum.GetValues(typeof(ModuleType))) yield return "ModUnlock_" + t;
            foreach (StageDef d in Stages.All) { yield return BestKey(d.Id); yield return NodeStars.Key(d.Id); }
            for (int i = 0; i < 8; i++) yield return "pn.suitUnlock." + i;
            for (int i = 0; i < 3; i++) yield return SuitParts.SaveKey(i);
            foreach (UpgradeDef u in Upgrades.All) yield return "pn.suitUp." + u.Code;
            foreach (ShipUp u in ShipUps.All) yield return ShipUps.Key + u.Code;
            for (int i = 0; i < Loadout.Slots; i++) yield return "pn.gun." + i;
            foreach (FighterDef f in Fighters.All) for (int i = 0; i < f.Slots.Length; i++) yield return Fighters.SaveKey(f, i);
        }
    }

    // v146 모함 강화 (사용자 12-25: 모함을 따로 쓸 곳) — 모함 He-3로 사고, 저장소마다 남아 모든 작전에 적용 · 수치는 추정
    public class ShipUp { public string Code, Name, Desc; public int[] Cost; public float[] Val; public string[] Effect; public int Max => Cost.Length; }

    public static class ShipUps
    {
        public const string Key = "pn.shipUp.";
        public static readonly ShipUp[] All =
        {
            new ShipUp { Code = "SUPPLY", Name = "보급 창고", Desc = "작전을 시작할 때 정거장이 더 받는 He-3", Cost = new[] { 600, 1400, 2800 }, Val = new[] { 30f, 60f, 90f },
                Effect = new[] { "시작 He-3 +30", "시작 He-3 +60", "시작 He-3 +90" } },
            new ShipUp { Code = "ENGINEER", Name = "공병대", Desc = "건설 모듈의 건설·강화 속도", Cost = new[] { 800, 1800, 3600 }, Val = new[] { 0.06f, 0.12f, 0.18f },
                Effect = new[] { "건설 속도 +6%", "건설 속도 +12%", "건설 속도 +18%" } },
            new ShipUp { Code = "RECOVER", Name = "회수대", Desc = "작전에 실패했을 때 모함으로 가져오는 He-3", Cost = new[] { 400, 1000, 2000 }, Val = new[] { 0.1f, 0.2f, 0.3f },
                Effect = new[] { "실패해도 60%", "실패해도 70%", "실패해도 80%" } },
            // v147 작전 중 모함 지원 (Support)
            new ShipUp { Code = "CANNON", Name = "함포", Desc = "지원 '궤도 포격' 한 발의 피해", Cost = new[] { 900, 2000, 4000 }, Val = new[] { 0.25f, 0.5f, 0.8f },
                Effect = new[] { "포격 피해 +25%", "포격 피해 +50%", "포격 피해 +80%" } },
            new ShipUp { Code = "DROPPOD", Name = "보급정", Desc = "지원 '보급 투하'의 He-3와 수리량", Cost = new[] { 700, 1600, 3200 }, Val = new[] { 0.3f, 0.6f, 1f },
                Effect = new[] { "보급량 +30%", "보급량 +60%", "보급량 +100%" } },
        };
        private static Dictionary<string, int> lv;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { lv = null; }
        public static void ReloadSave() { lv = null; }

        public static ShipUp Of(string code) => System.Array.Find(All, u => u.Code == code);
        public static int Lv(string code)
        {
            if (lv == null)
            {
                var m = new Dictionary<string, int>();   // v200 다 읽은 뒤에 넣음
                foreach (ShipUp u in All) m[u.Code] = Mathf.Clamp(Save.GetInt(Key + u.Code, 0), 0, u.Max);
                lv = m;
            }
            return lv.TryGetValue(code, out int v) ? v : 0;
        }
        public static float Val(string code) { int n = Lv(code); return n > 0 ? Of(code).Val[n - 1] : 0f; }

        public static string Block(ShipUp u)
        {
            int n = Lv(u.Code);
            return n >= u.Max ? "최고 단계" : GameFlow.Bank < u.Cost[n] ? $"모함 He-3 {u.Cost[n]:N0} 필요" : null;
        }

        public static bool Buy(ShipUp u)
        {
            if (u == null || Block(u) != null) return false;
            int n = Lv(u.Code);
            if (!GameFlow.Spend(u.Cost[n])) return false;
            lv[u.Code] = n + 1;
            Save.SetInt(Key + u.Code, n + 1);
            Save.Flush();
            Sfx.Play("st.upgrade");
            return true;
        }
    }
}
