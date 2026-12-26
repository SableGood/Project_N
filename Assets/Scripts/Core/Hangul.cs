using System.Collections.Generic;
using System.Text;

namespace ProjectN
{
    // ── v232 한글 조합 (두벌식) ── 윈도우 입력기에 맡기지 않고 게임이 직접 조합함
    //  까닭 (사용자 12-26: 저장소 이름이 한글로 안 써짐): 새 입력 방식은 조합이 끝났다는 신호가 안 올 때가 있고(ISXB-628), 창·에디터·전체 화면에 따라 입력기가 안 켜지기도 함
    //  글쇠 자리(QWERTY)로 받으므로 윈도우가 한글 상태든 영문 상태든 똑같이 써짐 · 셈만 함 (GrayboxHUD.Multi의 글 넣기가 씀)
    public static class Hangul
    {
        private const string Cho = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ", Jung = "ㅏㅐㅑㅒㅓㅔㅕㅖㅗㅘㅙㅚㅛㅜㅝㅞㅟㅠㅡㅢㅣ";
        private const string Jong = "\0ㄱㄲㄳㄴㄵㄶㄷㄹㄺㄻㄼㄽㄾㄿㅀㅁㅂㅄㅅㅆㅇㅈㅊㅋㅌㅍㅎ";
        private const string Plain = "ㅁㅠㅊㅇㄷㄹㅎㅗㅑㅓㅏㅣㅡㅜㅐㅔㅂㄱㄴㅅㅕㅍㅈㅌㅛㅋ";   // A~Z 자리
        private const string Shift = "ㅁㅠㅊㅇㄸㄹㅎㅗㅑㅓㅏㅣㅡㅜㅒㅖㅃㄲㄴㅆㅕㅍㅉㅌㅛㅋ";
        private static readonly string[] JungPair = { "ㅗㅏㅘ", "ㅗㅐㅙ", "ㅗㅣㅚ", "ㅜㅓㅝ", "ㅜㅔㅞ", "ㅜㅣㅟ", "ㅡㅣㅢ" };
        private static readonly string[] JongPair = { "ㄱㅅㄳ", "ㄴㅈㄵ", "ㄴㅎㄶ", "ㄹㄱㄺ", "ㄹㅁㄻ", "ㄹㅂㄼ", "ㄹㅅㄽ", "ㄹㅌㄾ", "ㄹㅍㄿ", "ㄹㅎㅀ", "ㅂㅅㅄ" };

        // 글쇠 (0 = A … 25 = Z) → 자모
        public static char Jamo(int key, bool shift) => key < 0 || key > 25 ? '\0' : (shift ? Shift : Plain)[key];
        public static bool Is(char c) => c >= 0xAC00 && c <= 0xD7A3 || c >= 0x3131 && c <= 0x318E || c >= 0x1100 && c <= 0x11FF;

        private static char Pair(string[] t, char a, char b) { foreach (string s in t) if (s[0] == a && s[1] == b) return s[2]; return '\0'; }
        private static bool Vowel(char c) => Jung.IndexOf(c) >= 0;

        // 친 자모 줄 → 글자들. last = 마지막 글자가 시작한 자리 (그 앞은 다 끝난 글자) · 받침은 뒤에 모음이 오면 다음 글자로 넘어감 (도깨비불)
        public static string Build(IList<char> k, out int last)
        {
            var o = new StringBuilder();
            last = 0;
            int i = 0, n = k.Count;
            while (i < n)
            {
                last = i;
                char c = k[i];
                if (Vowel(c))   // 모음만
                {
                    i++;
                    if (i < n && Vowel(k[i])) { char p = Pair(JungPair, c, k[i]); if (p != '\0') { c = p; i++; } }
                    o.Append(c);
                    continue;
                }
                i++;
                if (i >= n || !Vowel(k[i])) { o.Append(c); continue; }   // 자음만
                char v = k[i++];
                if (i < n && Vowel(k[i])) { char p = Pair(JungPair, v, k[i]); if (p != '\0') { v = p; i++; } }
                int t = 0;
                if (i < n && !Vowel(k[i]) && Jong.IndexOf(k[i]) > 0 && !(i + 1 < n && Vowel(k[i + 1])))
                {
                    char j = k[i++];
                    t = Jong.IndexOf(j);
                    if (i < n && !Vowel(k[i]) && !(i + 1 < n && Vowel(k[i + 1]))) { char p = Pair(JongPair, j, k[i]); if (p != '\0') { t = Jong.IndexOf(p); i++; } }
                }
                o.Append((char)(0xAC00 + (Cho.IndexOf(c) * 21 + Jung.IndexOf(v)) * 28 + t));
            }
            return o.ToString();
        }
    }
}
