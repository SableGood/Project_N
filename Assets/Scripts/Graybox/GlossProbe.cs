using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectN
{
    // v071 유인 포탑 캐노피가 그냥 무광 노랑으로 보이던 것: 하늘상자가 없어 기본 반사가 밋밋한 한 가지 색
    //       → 금속 재질이 비출 게 없어 바탕색만 고르게 나옴. 포탑 둘레(상자 Size m)에 반사 프로브를 두고
    //         해왕성·트리톤·별·정거장을 Every초마다 찍어 비추게 함 (가까운 포탑 자신은 Near m 안이라 안 찍힘)
    public class GlossProbe : MonoBehaviour
    {
        public const float Every = 3f, Size = 7f, Near = 1.8f, Intensity = 1.3f;
        private ReflectionProbe probe;
        private float next;

        public static GlossProbe Attach(Transform host, Vector3 worldCenter)
        {
            var go = new GameObject("GlossProbe");
            go.transform.SetParent(host, false);
            go.transform.position = worldCenter;
            var p = go.AddComponent<ReflectionProbe>();
            p.mode = ReflectionProbeMode.Realtime;
            p.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            p.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            p.resolution = 128;
            p.hdr = true;
            p.size = Vector3.one * Size;
            p.center = Vector3.zero;
            p.boxProjection = false;
            p.blendDistance = 0f;
            p.importance = 10;
            p.intensity = Intensity;
            p.nearClipPlane = Near;
            p.farClipPlane = 9000f;
            p.shadowDistance = 0f;
            p.clearFlags = ReflectionProbeClearFlags.SolidColor;
            p.backgroundColor = Color.black;
            p.cullingMask = (1 << GB.BackdropLayer) | (1 << GB.StationLayer);
            var g = go.AddComponent<GlossProbe>();
            g.probe = p;
            return g;
        }

        void Update()
        {
            float now = Time.unscaledTime;
            if (probe == null || now < next) return;
            next = now + Every;
            probe.RenderProbe();
        }
    }
}
