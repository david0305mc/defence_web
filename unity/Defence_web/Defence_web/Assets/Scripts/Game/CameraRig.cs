using DefenceWeb.Game.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace DefenceWeb.Game
{
    /// <summary>
    /// 웹과 같은 고정 시점 직교 카메라. 초점에서 (30, 37, 34) 떨어진 곳에서 내려다본다(Z 반전).
    /// 줌 0.65~2.5, 초점 이동 ±15 제한.
    /// </summary>
    public sealed class CameraRig
    {
        public readonly CameraInputSettings Settings;
        public float MinZoom => Settings.MinZoom;
        public float MaxZoom => Settings.MaxZoom;
        public float FocusLimit => Settings.FocusLimit;
        private static readonly Vector3 Offset = new Vector3(30, 37, -34);

        public readonly Camera Camera;
        public Vector3 Focus;
        public float Zoom = 1;
        private int _width,_height;
        private float _frustum, _limit;

        public CameraRig(Camera camera, CameraInputSettings settings = null)
        {
            Settings = settings != null ? settings : ScriptableObject.CreateInstance<CameraInputSettings>();
            Settings.Validate();
            Zoom = Settings.DefaultZoom;
            Camera = camera;
            camera.orthographic = true;
            camera.nearClipPlane = .1f;
            camera.farClipPlane = 250;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Palette.ToColor(0xc8d9bd);
            Apply();
        }

        /// <summary>화면 비율에 따라 웹과 같은 시야 크기를 쓴다.</summary>
        public void Apply()
        {
            _width=Screen.width;_height=Screen.height;
            float aspect = Screen.width / (float)Mathf.Max(1, Screen.height);
            float frustum = aspect > Settings.WideAspect ? Settings.WideFrustum : Settings.Frustum;
            Zoom = Mathf.Clamp(Zoom, MinZoom, MaxZoom);
            Focus.x = Mathf.Clamp(Focus.x, -FocusLimit, FocusLimit);
            Focus.z = Mathf.Clamp(Focus.z, -FocusLimit, FocusLimit);
            _frustum = frustum; _limit = FocusLimit;
            Camera.orthographicSize = frustum / Zoom;
            Camera.transform.position = Focus + Offset;
            Camera.transform.LookAt(Focus);
        }
        public void ApplyIfResized()
        {
            float frustum = Screen.width / (float)Mathf.Max(1, Screen.height) > Settings.WideAspect ? Settings.WideFrustum : Settings.Frustum;
            if (_width != Screen.width || _height != Screen.height || _frustum != frustum || _limit != FocusLimit || Zoom < MinZoom || Zoom > MaxZoom) Apply();
        }
        public void Intro(float progress){float t=progress*progress*(3-2*progress),angle=Mathf.Lerp(.96f,.723f,t),distance=Mathf.Lerp(59,45.34f,t);Camera.orthographicSize=Mathf.Lerp(21,(Screen.width/(float)Mathf.Max(1,Screen.height)>Settings.WideAspect?Settings.WideFrustum:Settings.Frustum)/Settings.DefaultZoom,t);var focus=Vector3.Lerp(new Vector3(-4,0,3),Vector3.zero,t);Camera.transform.position=focus+new Vector3(Mathf.Sin(angle)*distance,Mathf.Lerp(30,37,t),-Mathf.Cos(angle)*distance);Camera.transform.LookAt(focus);}

        public void SetZoom(float zoom)
        {
            Zoom = Mathf.Clamp(zoom, MinZoom, MaxZoom);
            Apply();
        }

        /// <summary>화면 점 anchor 아래의 땅이 그대로 남도록 줌한다.</summary>
        public void ZoomAt(Vector2 anchor, float ratio)
        {
            bool before = Coords.GroundPoint(Camera, anchor, out double bx, out double bz);
            SetZoom(Zoom * ratio);
            bool after = Coords.GroundPoint(Camera, anchor, out double ax, out double az);
            if (before && after) MoveFocus(bx - ax, bz - az);
        }

        /// <summary>두 화면 점 사이만큼 땅을 끈다.</summary>
        public void PanInput(Vector2 from, Vector2 to) => Pan(from, from + (to - from) * Settings.PanSensitivity);

        public void Pan(Vector2 from, Vector2 to)
        {
            if (Coords.GroundPoint(Camera, from, out double fx, out double fz) && Coords.GroundPoint(Camera, to, out double tx, out double tz))
                MoveFocus(fx - tx, fz - tz);
        }

        /// <summary>시뮬레이션 칸 단위 이동량으로 초점을 옮긴다.</summary>
        private void MoveFocus(double dx, double dz)
        {
            Focus.x = Mathf.Clamp(Focus.x + (float)(dx * Coords.Cell), -FocusLimit, FocusLimit);
            Focus.z = Mathf.Clamp(Focus.z - (float)(dz * Coords.Cell), -FocusLimit, FocusLimit);
            Apply();
        }

        public void LookAtCell(double x, double z, bool abovePanel = false)
        {
            Focus = Coords.World(x, z);
            Focus.x = Mathf.Clamp(Focus.x, -FocusLimit, FocusLimit);
            Focus.z = Mathf.Clamp(Focus.z, -FocusLimit, FocusLimit);
            Apply();
            if (abovePanel)
            {
                // Leave the hero in the visible ground above the bottom command panel.
                Pan(new Vector2(Screen.width*.5f,Screen.height*.5f),new Vector2(Screen.width*.5f,Screen.height*Settings.HeroFocusHeight));
            }
        }

        public void Recenter()
        {
            Focus = Vector3.zero;
            Zoom = Settings.DefaultZoom;
            Apply();
        }

        /// <summary>웹의 반구광·태양광·안개 설정을 옮긴다.</summary>
        public static Light SetupLighting()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Palette.ToColor(0xf8f4d9) * .75f;
            RenderSettings.ambientEquatorColor = Palette.ToColor(0xb7c09a) * .7f;
            RenderSettings.ambientGroundColor = Palette.ToColor(0x617b56) * .7f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Palette.ToColor(0xc8d9bd);
            RenderSettings.fogStartDistance = 65;
            RenderSettings.fogEndDistance = 145;

            Light sun = null;
            foreach (var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (light.type == LightType.Directional)
                {
                    sun = light;
                    break;
                }
            }
            if (sun == null)
            {
                sun = new GameObject("Sun").AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            sun.color = Palette.ToColor(0xfff1ce);
            sun.intensity = 1.35f;
            sun.shadows = LightShadows.Soft;
            sun.shadowNormalBias = .4f;
            sun.transform.rotation = Quaternion.LookRotation(-new Vector3(-18, 35, -17));
            return sun;
        }
    }
}
