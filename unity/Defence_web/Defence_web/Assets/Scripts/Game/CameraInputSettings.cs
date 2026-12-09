using UnityEngine;

namespace DefenceWeb.Game
{
    /// <summary>Designer defaults; shared by camera and input, never written to a player save.</summary>
    [CreateAssetMenu(menuName = "DefenceWeb/Camera Input Settings")]
    public sealed class CameraInputSettings : ScriptableObject
    {
        [Header("Input / 입력 감도 (1 = 화면 이동량 그대로)")]
        [Range(.1f, 4)] public float PanSensitivity = 1.5f;
        [Range(.1f, 4)] public float PinchSensitivity = 1.5f;
        [Range(.01f, .6f)] public float WheelSensitivity = .2f;
        [Tooltip("짧은 화면 변 900px 기준 탭 허용 거리. 해상도에 비례합니다.")]
        [Range(1, 40)] public float TapSlop = 9;
        [Header("Camera / 줌 및 이동 범위")]
        [Range(.1f, 5)] public float MinZoom = .65f;
        [Range(.1f, 10)] public float MaxZoom = 2.5f;
        [Range(.1f, 10)] public float DefaultZoom = 1;
        [Range(1, 50)] public float FocusLimit = 15;
        [Range(5, 60)] public float Frustum = 25;
        [Range(5, 60)] public float WideFrustum = 23;
        [Range(.5f, 3)] public float WideAspect = 1.6f;
        [Range(.5f, .85f)] public float HeroFocusHeight = .68f;

        public void Validate()
        {
            PanSensitivity = Bound(PanSensitivity, .1f, 4, 1.5f);
            PinchSensitivity = Bound(PinchSensitivity, .1f, 4, 1.5f);
            WheelSensitivity = Bound(WheelSensitivity, .01f, .6f, .2f);
            TapSlop = Bound(TapSlop, 1, 40, 9);
            MinZoom = Bound(MinZoom, .1f, 5, .65f);
            MaxZoom = Bound(MaxZoom, MinZoom, 10, 2.5f);
            DefaultZoom = Bound(DefaultZoom, MinZoom, MaxZoom, 1);
            FocusLimit = Bound(FocusLimit, 1, 50, 15);
            Frustum = Bound(Frustum, 5, 60, 25);
            WideFrustum = Bound(WideFrustum, 5, 60, 23);
            WideAspect = Bound(WideAspect, .5f, 3, 1.6f);
            HeroFocusHeight = Bound(HeroFocusHeight, .5f, .85f, .68f);
        }
        internal static float Bound(float v, float min, float max, float fallback) =>
            Mathf.Clamp(float.IsNaN(v) || float.IsInfinity(v) ? fallback : v, min, max);
        private void OnValidate() => Validate();
        public float WheelRatio(float steps) => Mathf.Exp(Mathf.Clamp(steps * WheelSensitivity, -4, 4));
        public float PinchRatio(float ratio) => Mathf.Pow(Mathf.Clamp(ratio, .01f, 100), PinchSensitivity);
        public float TapPixels(int width, int height) => TapSlop * Mathf.Max(1, Mathf.Min(width, height)) / 900f;
    }
}
