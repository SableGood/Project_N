using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectN
{
    // 그레이박스 공용 도구: 재질·도형 만들기, 입력 읽기
    //  - 이 프로젝트는 Input System 전용(Active Input Handling = Input System Package) → UnityEngine.Input 쓰면 예외
    //  - URP 셰이더 이름: "Universal Render Pipeline/Lit" · "/Unlit", 색은 _BaseColor
    public static class GB
    {
        // 그레이박스 임시 레이어 (사용자 레이어를 아직 안 만듦)
        public const int StationLayer = 0;   // Default
        public const int DebrisLayer = 1;    // TransparentFX
        public const int PlayerLayer = 2;    // Ignore Raycast → 카메라·조준 레이에 안 걸림, 충돌은 함
        public const int StationMask = 1 << StationLayer;
        public const int ShootMask = (1 << StationLayer) | (1 << DebrisLayer);

        private static Shader lit, unlit;
        private static readonly Dictionary<Color, Material> unlitCache = new Dictionary<Color, Material>();
        private static readonly Dictionary<PrimitiveType, Mesh> meshCache = new Dictionary<PrimitiveType, Mesh>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { unlitCache.Clear(); meshCache.Clear(); }

        // 기본 도형 메시만 꺼내옴 (임시 오브젝트는 비활성 후 지연 삭제)
        private static Mesh PrimMesh(PrimitiveType t)
        {
            if (meshCache.TryGetValue(t, out Mesh m) && m != null) return m;
            GameObject tmp = GameObject.CreatePrimitive(t);
            tmp.SetActive(false);
            m = tmp.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(tmp);
            meshCache[t] = m;
            return m;
        }

        public static Material Lit(Color c, float smooth = 0.15f)
        {
            if (lit == null) lit = Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(lit);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            return m;
        }

        public static Material Glow(Color c, float intensity)
        {
            Material m = Lit(c * 0.25f, 0.3f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * intensity);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            return m;
        }

        public static Material Unlit(Color c)
        {
            if (unlitCache.TryGetValue(c, out Material cached) && cached != null) return cached;
            if (unlit == null) unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var m = new Material(unlit);
            m.SetColor("_BaseColor", c);
            unlitCache[c] = m;
            return m;
        }

        public static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, Vector3 euler = default, bool collider = true)
        {
            // 콜라이더가 필요 없으면 처음부터 안 만듦 (충돌 콜백 안에서 DestroyImmediate 금지)
            GameObject go;
            if (collider) go = GameObject.CreatePrimitive(type);
            else
            {
                go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                go.GetComponent<MeshFilter>().sharedMesh = PrimMesh(type);
            }
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        public static void SetLayer(GameObject root, int layer)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        // ── 입력 (Input System) ──
        public static bool Held(Key k) => Keyboard.current != null && Keyboard.current[k].isPressed;
        public static bool Pressed(Key k) => Keyboard.current != null && Keyboard.current[k].wasPressedThisFrame;
        public static Vector2 MouseDelta => Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
        public static float Scroll => Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
        public static bool LMB => Mouse.current != null && Mouse.current.leftButton.isPressed;
        public static bool LMBDown => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        public static bool RMBDown => Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;
        public static bool Locked => Cursor.lockState == CursorLockMode.Locked;
    }
}
