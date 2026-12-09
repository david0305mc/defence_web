using DefenceWeb.Game;
using DefenceWeb.Game.Input;
using NUnit.Framework;
using UnityEngine;

namespace DefenceWeb.Tests
{
    public class CameraTuningTests
    {
        private CameraInputSettings _settings;
        private GameObject _go;
        private CameraRig _rig;
        [SetUp] public void SetUp()
        {
            _settings = ScriptableObject.CreateInstance<CameraInputSettings>();
            _go = new GameObject("Tuning camera");
            _rig = new CameraRig(_go.AddComponent<Camera>(), _settings);
        }
        [TearDown] public void TearDown()
        {
            Object.DestroyImmediate(_go); Object.DestroyImmediate(_settings);
        }
        [Test] public void ShippedAssetsLoadWithTunedInputAndOriginalPresentationDefaults()
        {
            var input = Resources.Load<CameraInputSettings>("DefenceWeb/CameraInputSettings");
            var view = Resources.Load<PresentationSettings>("DefenceWeb/PresentationSettings");
            Assert.That(input, Is.Not.Null); Assert.That(view, Is.Not.Null);
            Assert.That(input.PanSensitivity, Is.EqualTo(1.5f)); Assert.That(input.WheelSensitivity, Is.EqualTo(.2f));
            Assert.That(view.Hero.RecoverySeconds, Is.EqualTo(.18).Within(1e-8));
            Assert.That(view.Feedback.NumberSeconds, Is.EqualTo(.85).Within(1e-8));
        }
        [Test] public void InputPanScalesButProgrammaticHeroFramingDoesNot()
        {
            var from = new Vector2(Screen.width * .5f, Screen.height * .5f); var to = from + new Vector2(10, 0);
            _settings.PanSensitivity = 1; _rig.PanInput(from, to); var normal = _rig.Focus;
            _rig.Recenter(); _settings.PanSensitivity = 2; _rig.PanInput(from, to);
            Assert.That(Vector3.Distance(_rig.Focus, normal * 2), Is.LessThan(.001f));
            _settings.PanSensitivity = 1; _rig.LookAtCell(12, 12, true); var framed = _rig.Focus;
            _settings.PanSensitivity = 3; _rig.LookAtCell(12, 12, true);
            Assert.That(Vector3.Distance(_rig.Focus, framed), Is.LessThan(.001f));
        }
        [Test] public void ZoomKeepsAnchorAndIsReversibleUntilClamped()
        {
            var anchor = new Vector2(Screen.width * .55f, Screen.height * .55f);
            Assert.That(Coords.GroundPoint(_rig.Camera, anchor, out double x, out double z), Is.True);
            _rig.ZoomAt(anchor, _settings.WheelRatio(1));
            Coords.GroundPoint(_rig.Camera, anchor, out double nextX, out double nextZ);
            Assert.That(nextX, Is.EqualTo(x).Within(.001)); Assert.That(nextZ, Is.EqualTo(z).Within(.001));
            _rig.ZoomAt(anchor, _settings.WheelRatio(-1)); Assert.That(_rig.Zoom, Is.EqualTo(1).Within(.0001));
            _rig.ZoomAt(anchor, 100); Assert.That(_rig.Zoom, Is.EqualTo(_settings.MaxZoom));
            Assert.That(_settings.PinchRatio(1.2f) * _settings.PinchRatio(1 / 1.2f), Is.EqualTo(1).Within(.0001));
        }
        [Test] public void LiveLimitsAndFrustumApplyAndInvalidValuesAreClamped()
        {
            _settings.MaxZoom = 1.2f; _rig.SetZoom(2); Assert.That(_rig.Zoom, Is.EqualTo(1.2f));
            _settings.Frustum = _settings.WideFrustum = 30; _rig.ApplyIfResized();
            Assert.That(_rig.Camera.orthographicSize, Is.EqualTo(25).Within(.001));
            _settings.MinZoom = 3; _settings.MaxZoom = -1; _settings.PanSensitivity = float.NaN;
            _settings.Validate(); Assert.That(_settings.MaxZoom, Is.GreaterThanOrEqualTo(_settings.MinZoom));
            Assert.That(float.IsNaN(_settings.PanSensitivity), Is.False);
        }
        [Test] public void TapThresholdTracksScreenResolutionAndDraggingDoesNotTap()
        {
            Assert.That(_settings.TapPixels(1800, 3200), Is.EqualTo(_settings.TapPixels(900, 1600) * 2));
            var gesture = new TouchGesture { Threshold = 18 };
            gesture.Down(1, Vector2.zero); Assert.That(gesture.Move(1, new Vector2(15, 0)).Type, Is.EqualTo(TouchGesture.Kind.None));
            Assert.That(gesture.Move(1, new Vector2(20, 0)).Type, Is.EqualTo(TouchGesture.Kind.Pan));
            Assert.That(gesture.Up(1, new Vector2(20, 0), false), Is.False);
        }
    }
}
