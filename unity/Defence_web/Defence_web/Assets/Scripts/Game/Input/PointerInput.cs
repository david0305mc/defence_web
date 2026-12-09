using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using ETouch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;
#endif

namespace DefenceWeb.Game.Input
{
    /// <summary>
    /// 터치·마우스 입력을 읽어 카메라 이동·확대와 탭 명령으로 나눈다.
    /// 터치: 한 손가락 끌기=이동, 두 손가락=확대, 탭=명령. 마우스: 왼쪽 끌기·휠·클릭, 오른쪽 클릭=영웅 이동.
    /// UI 위에서 시작한 입력은 월드로 보내지 않는다.
    /// </summary>
    public sealed class PointerInput
    {
        private const int MouseId = -1;

        private readonly CameraRig _rig;
        private readonly GameController _controller;
        private readonly TouchGesture _gestures = new TouchGesture();
        private readonly HashSet<int> _overUi = new HashSet<int>();
        private readonly List<RaycastResult> _hits = new List<RaycastResult>();

        private bool _enabled = true;
        public bool Enabled
        {
            get => _enabled;
            set { if (_enabled && !value) { _gestures.Clear(); _overUi.Clear(); } _enabled=value; }
        }

        public PointerInput(CameraRig rig, GameController controller)
        {
            _rig = rig;
            _controller = controller;
#if ENABLE_INPUT_SYSTEM
            if (!EnhancedTouchSupport.enabled) EnhancedTouchSupport.Enable();
#endif
        }

        private bool OverUi(Vector2 screen)
        {
            var events = EventSystem.current;
            if (events == null) return false;
            _hits.Clear();
            events.RaycastAll(new PointerEventData(events) { position = screen }, _hits);
            return _hits.Count > 0;
        }

        private void Down(int id, Vector2 p)
        {
            if (OverUi(p))
            {
                _overUi.Add(id);
                return;
            }
            _gestures.Down(id, p);
        }

        private void Move(int id, Vector2 p)
        {
            if (_overUi.Contains(id)) return;
            var change = _gestures.Move(id, p);
            if (change.Type == TouchGesture.Kind.Pinch)
            {
                _rig.ZoomAt(change.From, _rig.Settings.PinchRatio(change.Ratio));
                _rig.PanInput(change.From, change.To);
            }
            else if (change.Type == TouchGesture.Kind.Pan) _rig.PanInput(change.From, change.To);
        }

        private void Up(int id, Vector2 p, bool cancel, bool touch)
        {
            if (_overUi.Remove(id)) return;
            if (_gestures.Up(id, p, cancel)) _controller.Tap(p, touch);
        }

        public void Update()
        {
            if (!Enabled) return;
            _gestures.Threshold = _rig.Settings.TapPixels(Screen.width, Screen.height);
#if ENABLE_INPUT_SYSTEM
            bool anyTouch = false;
            foreach (var t in ETouch.activeTouches)
            {
                anyTouch = true;
                int id = t.touchId;
                var p = t.screenPosition;
                switch (t.phase)
                {
                    case TouchPhase.Began: Down(id, p); break;
                    case TouchPhase.Moved: Move(id, p); break;
                    case TouchPhase.Ended: Up(id, p, false, true); break;
                    case TouchPhase.Canceled: Up(id, p, true, true); break;
                }
            }
            var mouse = Mouse.current;
            if (anyTouch || mouse == null) return;
            var position = mouse.position.ReadValue();
            if (mouse.leftButton.wasPressedThisFrame) Down(MouseId, position);
            else if (mouse.leftButton.isPressed) Move(MouseId, position);
            if (mouse.leftButton.wasReleasedThisFrame) Up(MouseId, position, false, false);
            if (!mouse.leftButton.isPressed && !OverUi(position)) _controller.Hover(position);
            float scroll = mouse.scroll.ReadValue().y;
            if (scroll != 0 && !OverUi(position)) _rig.ZoomAt(position, _rig.Settings.WheelRatio(scroll / 120f));
            if (mouse.rightButton.wasPressedThisFrame && !OverUi(position)) _controller.SecondaryTap(position);
            var keyboard = Keyboard.current;
            if (keyboard != null) _controller.Keys(keyboard);
#else
            for (int i = 0; i < UnityEngine.Input.touchCount; i++)
            {
                var t = UnityEngine.Input.GetTouch(i);
                switch (t.phase)
                {
                    case UnityEngine.TouchPhase.Began: Down(t.fingerId, t.position); break;
                    case UnityEngine.TouchPhase.Moved: Move(t.fingerId, t.position); break;
                    case UnityEngine.TouchPhase.Ended: Up(t.fingerId, t.position, false, true); break;
                    case UnityEngine.TouchPhase.Canceled: Up(t.fingerId, t.position, true, true); break;
                }
            }
            if (UnityEngine.Input.touchCount > 0) return;
            Vector2 position = UnityEngine.Input.mousePosition;
            if (UnityEngine.Input.GetMouseButtonDown(0)) Down(MouseId, position);
            else if (UnityEngine.Input.GetMouseButton(0)) Move(MouseId, position);
            if (UnityEngine.Input.GetMouseButtonUp(0)) Up(MouseId, position, false, false);
            if (!UnityEngine.Input.GetMouseButton(0) && !OverUi(position)) _controller.Hover(position);
            float scroll = UnityEngine.Input.mouseScrollDelta.y;
            if (scroll != 0 && !OverUi(position)) _rig.ZoomAt(position, _rig.Settings.WheelRatio(scroll));
            if (UnityEngine.Input.GetMouseButtonDown(1) && !OverUi(position)) _controller.SecondaryTap(position);
#endif
        }
    }
}
