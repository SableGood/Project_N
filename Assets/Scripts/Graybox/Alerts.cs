using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v052 알림 대기열 (알파 검토 Q07): 격추·부위 파괴·시험·1인칭 잠금·침투병 경고를 한 줄씩 쌓아 한곳에 그림
    //  (예전엔 화면 위 가운데 16~32% 높이에 각자 고정으로 그려 보스전에서 서로 겹침). 새 것이 위, 최대 5줄, 같은 글은 시간만 새로
    public static class Alerts
    {
        public struct Item { public string Text; public Color Color; public float Time, Dur; }
        public static readonly List<Item> Items = new List<Item>();
        public const int MaxLines = 5;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Items.Clear(); }

        public static void Clear() => Items.Clear();

        public static void Push(string text, Color c, float dur = 2.5f)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (NetWorld.Telling) NetWorld.SendPush(text, c, dur);   // v182
            float now = UnityEngine.Time.time;
            for (int i = 0; i < Items.Count; i++)
            {
                if (Items[i].Text != text) continue;
                Item it = Items[i];
                it.Time = now;
                it.Dur = Mathf.Max(it.Dur, dur);
                Items[i] = it;
                return;
            }
            Items.Insert(0, new Item { Text = text, Color = c, Time = now, Dur = dur });
            if (Items.Count > MaxLines) Items.RemoveAt(Items.Count - 1);
        }

        // 다 된 것 빼기 (HUD가 그리기 전에)
        public static void Prune()
        {
            float now = UnityEngine.Time.time;
            for (int i = Items.Count - 1; i >= 0; i--) if (now - Items[i].Time > Items[i].Dur) Items.RemoveAt(i);
        }
    }
}
