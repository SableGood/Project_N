using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v057 OR-10N 교신 (스타크래프트 2 초상화처럼): 경고·알림을 OR-10N이 화면 왼쪽 초상화 창에서 말해 줌
    //  - 한 번에 하나씩, 글자가 차례로 찍힘 (초당 CharsPerSec자) → 다 찍히고 1.6초 또는 Dur 중 긴 만큼 보임 → 다음 것
    //  - 급한 것(Alert > Warn > Info)은 끼어듦 (하던 말이 절반도 안 됐으면 대기열 맨 앞으로 돌려놓음) · 같은 글은 한 번만
    //  - 대기열은 4개까지 (넘치면 가장 덜 급한 마지막 것을 버림)
    //  - 그리기: GrayboxHUD.Comms (창·글자·파형) + CommsPortrait (움직이는 3D 초상화)
    //  - 격추·부위 파괴·시험 같은 짧은 전투 기록은 예전처럼 위 가운데 팝업 (Alerts)
    public enum CommsKind { Info, Warn, Alert }

    public static class Comms
    {
        public class Msg
        {
            public string Text;
            public CommsKind Kind;
            public float Dur, Start = -1f;
        }

        public const float CharsPerSec = 38f;
        public const int MaxQueue = 4;
        public static Msg Current { get; private set; }
        public static float LastEnd { get; private set; } = -99f;
        public static int Pending => queue.Count;
        public static bool Talking => Current != null && Typed01(Current) < 1f;
        private static readonly List<Msg> queue = new List<Msg>();
        private static float lastAlarm = -99f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { queue.Clear(); Current = null; LastEnd = -99f; lastAlarm = -99f; }

        public static void Clear() { queue.Clear(); Current = null; }

        public static void Say(string text, CommsKind kind = CommsKind.Info, float dur = 4.5f)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (NetWorld.Telling) { NetWorld.SendSay(text, (byte)kind, dur); using (NetWorld.Hush()) Say(text, kind, dur); return; }   // v182
            if (Current != null && Current.Text == text) { Current.Dur = Mathf.Max(Current.Dur, Time.time - Current.Start + 1.5f); return; }
            foreach (Msg q in queue) if (q.Text == text) return;
            var m = new Msg { Text = text, Kind = kind, Dur = dur };
            if (Current == null) { Begin(m); return; }
            if (kind > Current.Kind)
            {
                // 더 급한 것: 끼어듦
                if (Time.time - Current.Start < ShowTime(Current) * 0.5f) { Current.Start = -1f; queue.Insert(0, Current); }
                Begin(m);
                Trim();
                return;
            }
            int i = queue.FindIndex(q => q.Kind < kind);
            if (i < 0) queue.Add(m); else queue.Insert(i, m);
            Trim();
        }

        private static void Trim()
        {
            while (queue.Count > MaxQueue) queue.RemoveAt(queue.Count - 1);
        }

        private static void Begin(Msg m)
        {
            m.Start = Time.time;
            Current = m;
            if (m.Kind == CommsKind.Alert && !Sfx.NoAlarm && Time.time - lastAlarm > 4f) { lastAlarm = Time.time; Sfx.Play("alarm"); }
            else Sfx.Play("ui.open");
        }

        public static float ShowTime(Msg m) => Mathf.Max(m.Dur, m.Text.Length / CharsPerSec + 1.6f);
        public static float Typed01(Msg m) => m == null || m.Text.Length == 0 ? 1f : Mathf.Clamp01((Time.time - m.Start) * CharsPerSec / m.Text.Length);

        // HUD Update에서 매 프레임
        public static void Tick()
        {
            float now = Time.time;
            if (Current != null && now - Current.Start >= ShowTime(Current)) { Current = null; LastEnd = now; }
            if (Current == null && queue.Count > 0 && now - LastEnd > 0.2f)
            {
                Msg m = queue[0];
                queue.RemoveAt(0);
                Begin(m);
            }
        }
    }
}
