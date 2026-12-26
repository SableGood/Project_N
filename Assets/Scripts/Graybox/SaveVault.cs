using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace ProjectN
{
    // ── v190 저장 파일 (사용자 12-26: 조작에 취약하지 않은 구조) ──
    //  저장소 하나 = 파일 하나: <저장 폴더>/Saves/save1.pns  (예전 = 레지스트리의 PlayerPrefs — 누구나 열어 고칠 수 있었음)
    //  지키는 것
    //   1) 고친 파일은 안 받음: 내용을 암호로 잠그고(AES-256) 파일 전체에 서명(HMAC-SHA256) → 한 글자만 바뀌어도 서명이 안 맞음 · 열쇠 = SaveKey
    //   2) 저장하다 꺼져도 안 깨짐: 옆에 새로 쓰고(.tmp) 다시 읽어 확인한 뒤 한 번에 바꿔치기 · 바로 앞 저장(.bak)과 이번에 켰을 때의 저장(.old)을 남김
    //   3) 깨졌으면 앞 저장으로 되살림 · 깨진 파일은 지우지 않고 옆으로 치워 둠 (.damaged-날짜)
    //   4) 두 창이 같은 저장소를 쓰면 서로 덮어씀 → 쓰는 동안 자물쇠 파일(.lock)을 쥐고 있음
    //   5) 게임이 켜진 동안의 숫자는 가려서 들고 있고 짝이 안 맞으면 마지막 저장으로 되돌림 (메모리 고치기)
    //  못 막는 것: 게임 프로그램 자체를 뜯어 열쇠를 꺼내는 사람 (혼자 하는 게임에서는 어느 게임도 못 막음 → 출시 빌드는 IL2CPP로 어렵게만) · 멀티는 방장이 따로 확인 (NetGuard)
    public enum VaultState { Empty, Ok, Restored, Damaged, OtherKey, Newer, Busy }

    // 저장소 하나의 내용 (이름 → 숫자나 글)
    public sealed class SaveData
    {
        private struct Cell { public int A, B; }
        private static readonly int k1, k2;
        static SaveData() { var b = new byte[8]; using (var r = RandomNumberGenerator.Create()) r.GetBytes(b); k1 = BitConverter.ToInt32(b, 0) | 1; k2 = BitConverter.ToInt32(b, 4); }
        private static int Seal(int v) => unchecked((v * 0x5BD1E995) ^ (int)((uint)v >> 13) ^ k2);

        public byte[] Id = new byte[16];     // 이 저장소만의 번호 (유저 하나)
        public uint Rev;                     // 저장한 횟수
        public long At;                      // 마지막 저장 (UTC ticks)
        private readonly Dictionary<string, Cell> num = new Dictionary<string, Cell>();
        private readonly Dictionary<string, string> text = new Dictionary<string, string>();
        public bool Bent { get; private set; }   // 켜진 동안 숫자가 밖에서 바뀜

        public static SaveData New() { var d = new SaveData(); using (var r = RandomNumberGenerator.Create()) r.GetBytes(d.Id); return d; }

        public int Get(string key, int none)
        {
            if (!num.TryGetValue(key, out Cell c)) return none;
            int v = c.A ^ k1;
            if (Seal(v) == c.B) return v;
            Bent = true;
            return none;
        }
        public string Get(string key, string none) => text.TryGetValue(key, out string s) ? s : none;
        public void Set(string key, int v) => num[key] = new Cell { A = v ^ k1, B = Seal(v) };
        public void Set(string key, string v) => text[key] = v ?? "";
        public void Remove(string key) { num.Remove(key); text.Remove(key); }
        public bool Has(string key) => num.ContainsKey(key) || text.ContainsKey(key);
        public IEnumerable<string> NumKeys => new List<string>(num.Keys);

        public byte[] ToBytes()
        {
            using (var m = new MemoryStream())
            using (var w = new BinaryWriter(m, Encoding.UTF8))
            {
                w.Write(Id, 0, 16); w.Write(Rev); w.Write(At);
                var a = new List<string>(num.Keys); a.Sort(StringComparer.Ordinal);
                w.Write((ushort)a.Count);
                foreach (string k in a) { w.Write(k); w.Write(Get(k, 0)); }
                var b = new List<string>(text.Keys); b.Sort(StringComparer.Ordinal);
                w.Write((ushort)b.Count);
                foreach (string k in b) { w.Write(k); w.Write(text[k]); }
                w.Flush();
                return m.ToArray();
            }
        }
        public static SaveData FromBytes(byte[] b)
        {
            using (var r = new BinaryReader(new MemoryStream(b), Encoding.UTF8))
            {
                var d = new SaveData { Id = r.ReadBytes(16), Rev = r.ReadUInt32(), At = r.ReadInt64() };
                int n = r.ReadUInt16();
                for (int i = 0; i < n; i++) { string k = r.ReadString(); d.Set(k, r.ReadInt32()); }
                n = r.ReadUInt16();
                for (int i = 0; i < n; i++) { string k = r.ReadString(); d.Set(k, r.ReadString()); }
                return d;
            }
        }
    }

    public static class SaveVault
    {
        private const byte Format = 1;            // 파일 모양이 바뀌면 올림 (새 판에서 만든 파일을 옛 판이 덮어쓰지 않게)
        private const int Head = 4 + 1 + 4 + 16, Mac = 32, MaxSize = 1 << 20;
        private static readonly byte[] Magic = { (byte)'P', (byte)'N', (byte)'S', (byte)'V' };

        public static string Dir => Path.Combine(Application.persistentDataPath, "Saves");
        public static string FileOf(int s) => Path.Combine(Dir, "save" + (s + 1) + ".pns");
        public static string LastError { get; private set; }   // 저장하지 못한 까닭 (화면에 알림)

        // ── 잠그기 · 서명 ──
        private static byte[] Derive(string what, byte[] salt)
        {
            byte[] w = Encoding.ASCII.GetBytes(what), m = new byte[w.Length + salt.Length];
            Buffer.BlockCopy(w, 0, m, 0, w.Length);
            Buffer.BlockCopy(salt, 0, m, w.Length, salt.Length);
            using (var h = new HMACSHA256(SaveKey.Get())) return h.ComputeHash(m);
        }
        private static byte[] KeyId() { var id = new byte[4]; Buffer.BlockCopy(Derive("id", new byte[0]), 0, id, 0, 4); return id; }

        public static byte[] Seal(SaveData d)
        {
            var iv = new byte[16];
            using (var r = RandomNumberGenerator.Create()) r.GetBytes(iv);
            byte[] body = d.ToBytes(), cipher;
            using (var aes = new RijndaelManaged { KeySize = 256, BlockSize = 128, Mode = CipherMode.CBC, Padding = PaddingMode.PKCS7, Key = Derive("lock", iv), IV = iv })
            using (ICryptoTransform t = aes.CreateEncryptor()) cipher = t.TransformFinalBlock(body, 0, body.Length);
            var f = new byte[Head + cipher.Length + Mac];
            Buffer.BlockCopy(Magic, 0, f, 0, 4);
            f[4] = Format;
            Buffer.BlockCopy(KeyId(), 0, f, 5, 4);
            Buffer.BlockCopy(iv, 0, f, 9, 16);
            Buffer.BlockCopy(cipher, 0, f, Head, cipher.Length);
            using (var h = new HMACSHA256(Derive("sign", iv))) Buffer.BlockCopy(h.ComputeHash(f, 0, Head + cipher.Length), 0, f, Head + cipher.Length, Mac);
            return f;
        }

        public static VaultState Open(byte[] f, out SaveData d)
        {
            d = null;
            if (f == null || f.Length < Head + 16 + Mac || f.Length > MaxSize) return VaultState.Damaged;
            for (int i = 0; i < 4; i++) if (f[i] != Magic[i]) return VaultState.Damaged;
            if (f[4] > Format) return VaultState.Newer;
            byte[] id = KeyId();
            for (int i = 0; i < 4; i++) if (f[5 + i] != id[i]) return VaultState.OtherKey;
            var iv = new byte[16];
            Buffer.BlockCopy(f, 9, iv, 0, 16);
            int n = f.Length - Head - Mac, diff = 0;
            using (var h = new HMACSHA256(Derive("sign", iv))) { byte[] want = h.ComputeHash(f, 0, Head + n); for (int i = 0; i < Mac; i++) diff |= want[i] ^ f[Head + n + i]; }
            if (diff != 0) return VaultState.Damaged;
            try
            {
                byte[] body;
                using (var aes = new RijndaelManaged { KeySize = 256, BlockSize = 128, Mode = CipherMode.CBC, Padding = PaddingMode.PKCS7, Key = Derive("lock", iv), IV = iv })
                using (ICryptoTransform t = aes.CreateDecryptor()) body = t.TransformFinalBlock(f, Head, n);
                d = SaveData.FromBytes(body);
                return VaultState.Ok;
            }
            catch (Exception e) when (e is CryptographicException || e is EndOfStreamException || e is IOException || e is ArgumentException) { d = null; return VaultState.Damaged; }
        }

        // ── 읽기 ── (repair = 깨졌으면 앞 저장으로 되살려 제자리에 돌려놓음 · 이 저장소를 쥐고 있을 때만)
        private static VaultState Try(string path, out SaveData d)
        {
            d = null;
            if (!File.Exists(path)) return VaultState.Empty;
            try { return Open(File.ReadAllBytes(path), out d); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return VaultState.Busy; }   // 다른 프로그램이 쥐고 있음: 깨진 것이 아님
        }
        public static VaultState Load(int s, out SaveData d, bool repair)
        {
            Wait();
            string main = FileOf(s);
            VaultState st = Try(main, out d);
            if (st == VaultState.Ok || st == VaultState.Busy || st == VaultState.Newer || st == VaultState.OtherKey) return st;
            foreach (string b in new[] { main + ".bak", main + ".old" })
            {
                if (Try(b, out d) != VaultState.Ok) continue;
                if (repair)
                    try
                    {
                        if (File.Exists(main)) Aside(main);
                        File.Copy(b, main, false);
                    }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { LastError = e.Message; }
                return VaultState.Restored;
            }
            d = null;
            return st;   // Empty 또는 Damaged
        }
        // 이번에 켰을 때의 저장을 하나 남겨 둠
        public static void KeepOld(int s) { try { string f = FileOf(s); if (File.Exists(f)) File.Copy(f, f + ".old", true); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } }
        private static void Aside(string f)
        {
            string to = f + ".damaged-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
            if (File.Exists(to)) File.Delete(to);
            File.Move(f, to);
        }
        public static DateTime Stamp(int s) { try { return File.GetLastWriteTimeUtc(FileOf(s)); } catch (Exception) { return default; } }

        // ── 쓰기 ── 내용은 바로 굳히고(다음 프레임에 바뀌어도 됨) 디스크에는 뒤에서 차례로 씀 (화면이 멈칫하지 않게)
        private static Task tail = Task.CompletedTask;
        public static void Write(int s, SaveData d)
        {
            d.Rev++;
            d.At = DateTime.UtcNow.Ticks;
            byte[] f = Seal(d);
            string main = FileOf(s);
            tail = tail.ContinueWith(_ => Put(main, f), TaskScheduler.Default);
        }
        public static void Wait() { try { tail.Wait(4000); } catch (AggregateException e) { LastError = e.InnerException != null ? e.InnerException.Message : e.Message; } }
        private static void Put(string main, byte[] f)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(main));
                string tmp = main + ".tmp";
                using (var o = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough)) { o.Write(f, 0, f.Length); o.Flush(true); }
                byte[] back = File.ReadAllBytes(tmp);
                bool same = back.Length == f.Length;
                for (int i = 0; same && i < f.Length; i++) same = back[i] == f[i];
                if (!same) throw new IOException("쓴 내용이 다름");
                if (!File.Exists(main)) File.Move(tmp, main);
                else
                    try { File.Replace(tmp, main, main + ".bak"); }
                    catch (Exception e) when (e is IOException || e is PlatformNotSupportedException || e is UnauthorizedAccessException)
                    {
                        File.Copy(main, main + ".bak", true);
                        File.Copy(tmp, main, true);
                        File.Delete(tmp);
                    }
                LastError = null;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { LastError = e.Message; }
        }

        // 지우기 (앞 저장까지 모두) · 깨진 파일은 옆으로 치워 둔 것만 남김
        public static bool Erase(int s)
        {
            Wait();
            string f = FileOf(s);
            try
            {
                if (File.Exists(f) && Try(f, out _) != VaultState.Ok) Aside(f);
                foreach (string x in new[] { f, f + ".bak", f + ".old", f + ".tmp" }) if (File.Exists(x)) File.Delete(x);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { LastError = e.Message; return false; }
        }

        // ── 자물쇠: 한 저장소는 한 창에서만 ── (창이 갑자기 죽어도 윈도우가 풀어 줌)
        private static FileStream held;
        private static int heldSlot = -1;
        private static FileStream Grab(int s)
        {
            Directory.CreateDirectory(Dir);
            return new FileStream(FileOf(s) + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
        }
        public static bool Hold(int s)
        {
            if (held != null && heldSlot == s) return true;
            FileStream n;
            try { n = Grab(s); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                GC.Collect(); GC.WaitForPendingFinalizers();   // 에디터: 앞 플레이가 못 놓은 것
                try { n = Grab(s); } catch (Exception e2) when (e2 is IOException || e2 is UnauthorizedAccessException) { return false; }
            }
            Release();
            held = n; heldSlot = s;
            return true;
        }
        public static void Release() { held?.Dispose(); held = null; heldSlot = -1; }
        public static bool HeldElsewhere(int s)
        {
            if (held != null && heldSlot == s) return false;
            if (!File.Exists(FileOf(s) + ".lock")) return false;
            try { Grab(s).Dispose(); return false; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return true; }
        }
    }
}
