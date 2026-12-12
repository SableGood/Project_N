using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectN
{
    // v076 우주 천체 조명: 정거장을 위한 은은한 삼색 주변광을 천체에는 쓰지 않음 → 해 쪽만 밝고 밤 쪽은 거의 검게,
    //  해왕성 쪽에서 오는 옅은 푸른 반사광만 (렌더러마다 SH를 직접 넣음: LightProbeUsage.CustomProvided)
    public static class SpaceLight
    {
        public static readonly Color Ambient = new Color(0.018f, 0.02f, 0.026f);
        public static readonly Color NeptuneShine = new Color(0.14f, 0.24f, 0.4f);
        private static MaterialPropertyBlock mpb;
        private static Transform neptune;
        private static readonly SphericalHarmonicsL2[] one = new SphericalHarmonicsL2[1];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { neptune = null; }

        public static void Apply(Renderer r)
        {
            if (r == null) return;
            if (neptune == null) { GameObject n = GameObject.Find("Neptune"); if (n != null) neptune = n.transform; }
            Vector3 np = neptune != null ? neptune.position : new Vector3(0f, -2510f, 300f);
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(Ambient);
            Vector3 toN = np - r.transform.position;
            if (toN.sqrMagnitude > 1f) sh.AddDirectionalLight(toN.normalized, NeptuneShine, 1f);   // 방향 = 빛이 오는 쪽
            r.lightProbeUsage = LightProbeUsage.CustomProvided;
            if (mpb == null) mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(mpb);
            one[0] = sh;
            mpb.CopySHCoefficientArraysFrom(one);
            r.SetPropertyBlock(mpb);
        }
    }
}
