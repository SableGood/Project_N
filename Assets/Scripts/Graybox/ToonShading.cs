using System.Collections.Generic;
using UnityEngine;

namespace ProjectN
{
    // v045 툰 셰이딩 (설정 '툰 셰이딩', 기본 켜기): 정거장 모듈 · 1인칭 무기·팔의 불투명 URP Lit 재질을 ProjectN/ToonLit로 바꿔 끼움
    //  v089 아트 통일: 함선·모함·트리톤·파편 재질도 만들 때 Toonify (ArtModel · TritonArt · DebrisArt)
    //  - 재질 자체의 셰이더만 바꿈 → 재질 캐시·단계 재질 표(Hull.Retier)·속성 블록(손상 색·발광)이 그대로 동작. 반투명·Unlit·스프라이트·선은 그대로
    //  - 새로 생기는 재질(건설·업그레이드·테크 단계)은 ToonSweep(정거장)이 0.5초마다 훑어 바꿈 · 1인칭 무기는 꺼낼 때(OrbitCamera.ShowWeapon)
    //  - 셰이더가 없거나 이 GPU에서 못 쓰면 아무것도 안 바꿈 (Lit 그대로). 끄면 바꿨던 재질을 모두 되돌림
    //  - 해왕성 반사광은 셰이더가 전역 값(_PN_FillDir·_PN_FillColor)으로 받음 (SetFill, GrayboxGame)
    public static class ToonShading
    {
        private static Shader lit, toon;
        private static bool tried;
        private static readonly HashSet<Material> converted = new HashSet<Material>();
        private static readonly List<Renderer> rbuf = new List<Renderer>();
        private static readonly List<Material> mbuf = new List<Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { converted.Clear(); tried = false; lit = toon = null; }

        public static bool Ready
        {
            get
            {
                if (!tried)
                {
                    tried = true;
                    lit = Shader.Find("Universal Render Pipeline/Lit");
                    toon = Shader.Find("ProjectN/ToonLit");
                    if (toon == null) Debug.LogWarning("[ToonShading] ProjectN/ToonLit 셰이더 없음 → 툰 셰이딩 안 함");
                }
                return lit != null && toon != null && toon.isSupported;
            }
        }

        // 해왕성 반사광 (그늘을 푸르게 한 단계 밝힘): 빛이 오는 방향 + 선형 색 × 세기
        public static void SetFill(Light shine)
        {
            if (shine == null) return;
            Shader.SetGlobalVector("_PN_FillDir", -shine.transform.forward);
            Color c = shine.color.linear * shine.intensity;
            Shader.SetGlobalVector("_PN_FillColor", new Vector4(c.r, c.g, c.b, 1f));
        }

        // root 아래 불투명 Lit 재질을 툰으로 (설정이 꺼져 있으면 그대로)
        public static void Apply(Transform root)
        {
            if (root == null || !GameSettings.Toon || !Ready) return;
            root.GetComponentsInChildren(true, rbuf);
            foreach (Renderer r in rbuf)
            {
                if (r == null || r is LineRenderer || r is TrailRenderer || r is SpriteRenderer || r is ParticleSystemRenderer) continue;
                r.GetSharedMaterials(mbuf);
                foreach (Material m in mbuf) Convert(m);
            }
            rbuf.Clear();
            mbuf.Clear();
        }

        // v089 아트 통일: 정거장 밖 재질(적 함선 · 모함 · 트리톤 · 파편 …)도 만들 때 하나씩 툰으로 (설정이 꺼져 있으면 그대로)
        public static Material Toonify(Material m)
        {
            if (m != null && GameSettings.Toon && Ready) Convert(m);
            return m;
        }

        private static void Convert(Material m)
        {
            if (m == null || m.shader != lit || converted.Contains(m)) return;
            if (m.renderQueue >= 2500 || (m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f)) return;   // 반투명은 그대로
            int q = m.renderQueue;
            m.shader = toon;
            m.renderQueue = q;
            converted.Add(m);
        }

        // 설정을 바꾸면: 바꿨던 재질을 모두 Lit으로 되돌리거나 다시 툰으로
        public static void SetEnabled(bool on)
        {
            if (!Ready) return;
            converted.RemoveWhere(m => m == null);
            foreach (Material m in converted)
            {
                int q = m.renderQueue;
                m.shader = on ? toon : lit;
                m.renderQueue = q;
            }
        }
    }

    // 정거장 루트에 붙어 0.5초마다 새 재질을 툰으로 (건설·업그레이드·테크 단계로 새로 생긴 것)
    public class ToonSweep : MonoBehaviour
    {
        public float every = 0.5f;
        private float next;

        void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + every;
            ToonShading.Apply(transform);
        }
    }
}
