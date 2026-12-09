using System.Collections.Generic;
using UnityEngine;

namespace DefenceWeb.Game.Input
{
    /// <summary>
    /// 입력 분류만 한다(탭·끌기·두 손가락 확대). 명령 실행은 GameController가 맡는다.
    /// 웹 touch-gesture.js 포팅. 9픽셀 이상 움직이면 탭이 아니다.
    /// </summary>
    public sealed class TouchGesture
    {
        public enum Kind { None, Pan, Pinch }

        public struct Change
        {
            public Kind Type;
            public Vector2 From;
            public Vector2 To;
            public float Ratio;
        }

        public const float TapSlop = 9;
        public float Threshold { get; set; } = TapSlop;

        private readonly Dictionary<int, Vector2> _points = new Dictionary<int, Vector2>();
        private Vector2? _start;
        private bool _consumed;

        public int Count => _points.Count;

        public void Clear() { _points.Clear(); _start=null; _consumed=false; }

        public void Down(int id, Vector2 p, bool consumed = false)
        {
            _points[id] = p;
            if (_points.Count == 1)
            {
                _start = p;
                _consumed = consumed;
            }
            else _consumed = true;
        }

        public Change Move(int id, Vector2 p)
        {
            if (!_points.TryGetValue(id, out var old)) return default;
            var before = new List<Vector2>(_points.Values);
            _points[id] = p;
            if (_points.Count == 2)
            {
                _consumed = true;
                var after = new List<Vector2>(_points.Values);
                float distanceBefore = Mathf.Max(1, Vector2.Distance(before[0], before[1]));
                return new Change
                {
                    Type = Kind.Pinch,
                    From = (before[0] + before[1]) / 2,
                    To = (after[0] + after[1]) / 2,
                    Ratio = Vector2.Distance(after[0], after[1]) / distanceBefore,
                };
            }
            if (_points.Count != 1 || !_start.HasValue) return default;
            if (Vector2.Distance(p, _start.Value) > Threshold) _consumed = true;
            return _consumed ? new Change { Type = Kind.Pan, From = old, To = p } : default;
        }

        /// <summary>손가락을 뗀다. 탭이었으면 true.</summary>
        public bool Up(int id, Vector2 p, bool cancel = false)
        {
            if (!_points.ContainsKey(id)) return false;
            bool tap = !cancel && !_consumed && _points.Count == 1 && _start.HasValue && Vector2.Distance(p, _start.Value) <= Threshold;
            _points.Remove(id);
            if (cancel) _consumed = true;
            if (_points.Count == 0) _start = null;
            return tap;
        }
    }
}
