using DefenceWeb.Presentation;
using DefenceWeb.Simulation;
using UnityEngine;
using UnityEngine.UI;
using static DefenceWeb.Game.UI.UiFactory;

namespace DefenceWeb.Game.UI
{
    /// <summary>
    /// 화면 위 전투 표시: 적 체력바(꼬리 포함)·피해 숫자·건물 체력바·보스/투석 예고 문구·폐허 복구 표식.
    /// 웹 combat-overlay.js 포팅. 고정 개수의 uGUI 요소를 재사용하고, 화면 칸 점유로 겹침을 줄인다.
    /// </summary>
    public sealed class CombatOverlay
    {
        private readonly PresentationSettings _settings;
        private float Scale => _settings.OverlayScale;
        private float _lastScale;
        private const int BuildingBarCapacity = 24;
        private const int WarningCapacity = 8;
        private const int BadgeCapacity = 32;

        private sealed class BarView
        {
            public RectTransform Root;
            public RectTransform Trail;
            public RectTransform Fill;
            public Image FillImage;
            public CanvasGroup Group;
        }

        private sealed class LabelView
        {
            public Text Text;
            public RectTransform Rect;
        }

        private sealed class BuildingBarView
        {
            public RectTransform Root;
            public RectTransform Fill;
            public Image FillImage;
            public Text Label;
        }

        public readonly DamageFeedback Model;
        private readonly RectTransform _root;
        private readonly Canvas _canvas;
        private readonly BarView[] _bars = new BarView[DamageFeedback.BarCapacity];
        private readonly LabelView[] _numbers = new LabelView[DamageFeedback.NumberCapacity];
        private readonly BuildingBarView[] _buildingBars = new BuildingBarView[BuildingBarCapacity];
        private readonly LabelView[] _warnings = new LabelView[WarningCapacity];
        private readonly RectTransform[] _badges = new RectTransform[BadgeCapacity];
        private readonly Vector2[] _buildingPositions = new Vector2[BuildingBarCapacity];
        private bool[] _numberCells = new bool[0];
        private bool[] _barCells = new bool[0];
        private int _columns, _rows, _barColumns, _barRows;
        private float _width, _height;

        public int DrawnBars { get; private set; }
        public int DrawnNumbers { get; private set; }

        public CombatOverlay(Transform parent, PresentationSettings settings = null)
        {
            _settings = settings != null ? settings : ScriptableObject.CreateInstance<PresentationSettings>();
            Model = new DamageFeedback(_settings.Feedback);
            var go = new GameObject("CombatOverlay", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 5;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.matchWidthOrHeight = .5f;
            _root = (RectTransform)go.transform;

            for (int i = 0; i < _bars.Length; i++)
            {
                var bg = MakeImage("Bar", _root, Palette(0x17231d));
                var bar = new BarView { Root = bg.rectTransform, Group = bg.gameObject.AddComponent<CanvasGroup>() };
                bar.Root.pivot = new Vector2(.5f, .5f);
                var trail = MakeImage("Trail", bar.Root, Palette(0xedbf68));
                bar.Trail = LeftAligned(trail.rectTransform);
                var fill = MakeImage("Fill", bar.Root, Palette(0x91d578));
                bar.Fill = LeftAligned(fill.rectTransform);
                bar.FillImage = fill;
                bg.raycastTarget = trail.raycastTarget = fill.raycastTarget = false;
                bg.gameObject.SetActive(false);
                _bars[i] = bar;
            }
            for (int i = 0; i < _buildingBars.Length; i++)
            {
                var bg = MakeImage("BuildingBar", _root, Palette(0x342b26));
                bg.raycastTarget = false;
                var view = new BuildingBarView { Root = bg.rectTransform };
                var fill = MakeImage("Fill", view.Root, Palette(0xe7a44b));
                fill.raycastTarget = false;
                view.Fill = LeftAligned(fill.rectTransform);
                view.FillImage = fill;
                view.Label = Outlined(MakeLabel("Label", view.Root, "", (int)(12 * Scale), TextAnchor.LowerCenter, Palette(0x672d20)), Palette(0xfff9e8));
                var lr = view.Label.rectTransform;
                lr.anchorMin = new Vector2(.5f, 1);
                lr.anchorMax = new Vector2(.5f, 1);
                lr.pivot = new Vector2(.5f, 0);
                lr.sizeDelta = new Vector2(160, 24);
                lr.anchoredPosition = new Vector2(0, 2);
                bg.gameObject.SetActive(false);
                _buildingBars[i] = view;
            }
            for (int i = 0; i < _warnings.Length; i++) _warnings[i] = MakeFloating("Warning", (int)(14 * Scale), Palette(0xa52013), Palette(0xfff5df));
            for (int i = 0; i < _numbers.Length; i++) _numbers[i] = MakeFloating("Number", (int)(16 * Scale), Palette(0xfff2be), Palette(0x253021));
            var badgeSprite = CircleSprite();
            for (int i = 0; i < _badges.Length; i++)
            {
                var badge = MakeImage("RuinBadge", _root, Palette(0xae5320));
                badge.sprite = badgeSprite;
                badge.raycastTarget = false;
                var plus = MakeLabel("Plus", badge.rectTransform, "+", 30, TextAnchor.MiddleCenter, Palette(0xffffee));
                plus.rectTransform.anchorMin = Vector2.zero;
                plus.rectTransform.anchorMax = Vector2.one;
                plus.rectTransform.offsetMin = plus.rectTransform.offsetMax = Vector2.zero;
                badge.rectTransform.sizeDelta = new Vector2(34, 34);
                badge.gameObject.SetActive(false);
                _badges[i] = badge.rectTransform;
            }
        }

        private static Color Palette(int hex) => Rendering.Palette.ToColor(hex);

        private static RectTransform LeftAligned(RectTransform rt)
        {
            rt.anchorMin = new Vector2(0, 0);
            rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, .5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = Vector2.zero;
            return rt;
        }

        private static Text Outlined(Text text, Color outline)
        {
            var o = text.gameObject.AddComponent<Outline>();
            o.effectColor = outline;
            o.effectDistance = new Vector2(1.5f, -1.5f);
            text.fontStyle = FontStyle.Bold;
            return text;
        }

        private LabelView MakeFloating(string name, int size, Color color, Color outline)
        {
            var text = Outlined(MakeLabel(name, _root, "", size, TextAnchor.MiddleCenter, color), outline);
            text.rectTransform.sizeDelta = new Vector2(180, 32);
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.gameObject.SetActive(false);
            return new LabelView { Text = text, Rect = text.rectTransform };
        }

        private static Sprite CircleSprite()
        {
            const int n = 32;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Circle" };
            var pixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x - 15.5f, dy = y - 15.5f;
                    pixels[y * n + x] = dx * dx + dy * dy < 225 ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
                }
            tex.SetPixels32(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(.5f, .5f));
        }

        private void Resize()
        {
            var size = _root.rect.size;
            if (Mathf.Approximately(size.x, _width) && Mathf.Approximately(size.y, _height) && Mathf.Approximately(Scale, _lastScale)) return;
            _lastScale = Scale;
            foreach (var b in _buildingBars) b.Label.fontSize = (int)(12 * Scale);
            foreach (var w in _warnings) w.Text.fontSize = (int)(14 * Scale);
            _width = size.x;
            _height = size.y;
            _columns = Mathf.CeilToInt(_width / (80 * Scale));
            _rows = Mathf.CeilToInt(_height / (32 * Scale));
            _numberCells = new bool[Mathf.Max(1, _columns * _rows)];
            _barColumns = Mathf.CeilToInt(_width / (48 * Scale));
            _barRows = Mathf.CeilToInt(_height / (14 * Scale));
            _barCells = new bool[Mathf.Max(1, _barColumns * _barRows)];
        }

        /// <summary>월드 점을 캔버스 좌표(왼쪽 아래 원점)로. 화면 밖이면 false.</summary>
        private bool Project(Camera camera, double x, double z, float y, out Vector2 p)
        {
            var screen = camera.WorldToScreenPoint(Coords.World(x, z, y));
            p = default;
            if (screen.z < 0 || screen.x < 0 || screen.y < 0 || screen.x > Screen.width || screen.y > Screen.height) return false;
            p = new Vector2(screen.x / Screen.width * _width, screen.y / Screen.height * _height);
            return true;
        }

        /// <summary>화면 위쪽부터 칸을 센다(웹 캔버스 좌표와 같은 방향).</summary>
        private bool Claim(bool[] cells, int columns, int rows, Vector2 p, float cellW, float cellH)
        {
            float top = _height - p.y;
            int row = Mathf.FloorToInt(top / (cellH * Scale)), column = Mathf.Min(columns - 1, Mathf.FloorToInt(p.x / (cellW * Scale)));
            if (row < 0 || row >= rows || column < 0) return false;
            int cell = row * columns + column;
            if (cells[cell]) return false;
            cells[cell] = true;
            return true;
        }

        private static void Place(RectTransform rt, Vector2 p)
        {
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.anchoredPosition = p;
        }

        public void Render(Kingdom sim, Camera camera, double now, bool numbersEnabled)
        {
            if (Model.NumbersEnabled != numbersEnabled) Model.SetNumbersEnabled(numbersEnabled);
            Model.Update(sim, now);
            Resize();
            System.Array.Clear(_numberCells, 0, _numberCells.Length);
            System.Array.Clear(_barCells, 0, _barCells.Length);
            DrawnBars = 0;
            DrawnNumbers = 0;

            // 건물 체력바: 최근 피격 또는 위험한 건물만. 먼저 칸을 차지해 적 체력바에 가리지 않게 한다.
            int buildingBars = 0;
            foreach (var b in sim.Buildings)
            {
                double age = sim.Time - (b.LastHit ?? -1e6), ratio = b.Hp / b.MaxHp;
                if (b.Hp <= 0 || ratio >= 1 || (age > 3 && ratio >= .3) || buildingBars >= BuildingBarCapacity) continue;
                float height = b.Type == BuildingType.Keep ? 5 : b.Type == BuildingType.Wall ? 2.2f : 3.8f;
                if (!Project(camera, Kingdom.CenterX(b), Kingdom.CenterZ(b), height, out var p)) continue;
                if (!Claim(_barCells, _barColumns, _barRows, p, 48, 14)) continue;
                bool crowded = false;
                for (int j = 0; j < buildingBars; j++)
                    if (Mathf.Abs(p.x - _buildingPositions[j].x) < 76 * Scale && Mathf.Abs(p.y - _buildingPositions[j].y) < 28 * Scale) crowded = true;
                if (crowded) continue;
                _buildingPositions[buildingBars] = p;
                var view = _buildingBars[buildingBars++];
                float width = (b.Type == BuildingType.Keep ? 64 : 42) * Scale;
                view.Root.gameObject.SetActive(true);
                view.Root.sizeDelta = new Vector2(width + 4, 9 * Scale);
                Place(view.Root, p);
                view.Fill.sizeDelta = new Vector2(width * (float)ratio, -4);
                view.Fill.anchoredPosition = new Vector2(2, 0);
                view.FillImage.color = Palette(ratio < .3 ? 0xe34c36 : 0xe7a44b);
                view.Label.text = age < .3 ? "피격!" : b.Def.Name;
            }
            for (int i = buildingBars; i < _buildingBars.Length; i++) _buildingBars[i].Root.gameObject.SetActive(false);

            // 보스 경고가 투석 예고보다 먼저 자리를 차지한다.
            int warnings = 0;
            if (sim.State == GameState.Battle)
            {
                var u = sim.Units;
                for (int pass = 0; pass < 2; pass++)
                {
                    for (int i = 0; i < GameConfig.Capacity && warnings < WarningCapacity; i++)
                    {
                        bool boss = u.Boss[i] != 0;
                        if (u.Active[i] == 0 || u.Cast[i] <= 0 || (boss ? 0 : 1) != pass) continue;
                        if (!Project(camera, u.CastX[i], u.CastZ[i], 2.8f, out var p)) continue;
                        p.x = Mathf.Clamp(p.x, 54 * Scale, _width - 54 * Scale);
                        if (!Claim(_numberCells, _columns, _rows, p, 80, 32)) continue;
                        var w = _warnings[warnings++];
                        w.Text.gameObject.SetActive(true);
                        w.Text.text = boss ? $"강타 {u.Cast[i]:0.0}초" : u.Role[i] == 1 ? "회복 시전" : u.Role[i] == 2 ? "돌진 준비" : "투석 준비";
                        w.Text.color = Palette(boss ? 0xa52013 : 0x86460d);
                        Place(w.Rect, p);
                    }
                }
            }
            for (int i = warnings; i < _warnings.Length; i++) _warnings[i].Text.gameObject.SetActive(false);

            for (int i = 0; i < _bars.Length; i++)
            {
                var b = Model.Bars[i];
                var view = _bars[i];
                Vector2 p = default;
                bool on = b.Active && Project(camera, b.X, b.Z, b.Boss ? 3.3f : 1.65f, out p) && Claim(_barCells, _barColumns, _barRows, p, 48, 14);
                if (view.Root.gameObject.activeSelf != on) view.Root.gameObject.SetActive(on);
                if (!on) continue;
                float w = (b.Boss ? 56 : 32) * Scale, h = (b.Boss ? 6 : 4) * Scale;
                view.Root.sizeDelta = new Vector2(w + 2, h + 2);
                Place(view.Root, p);
                view.Group.alpha = Mathf.Min(1, (float)((Model.Settings.BarSeconds - (now - b.HitAt)) / .3));
                view.Trail.sizeDelta = new Vector2(w * (float)DamageFeedback.TrailRatio(b, now, Model.Settings.TrailSeconds), -2);
                view.Trail.anchoredPosition = new Vector2(1, 0);
                view.Fill.sizeDelta = new Vector2(w * (float)b.Ratio, -2);
                view.Fill.anchoredPosition = new Vector2(1, 0);
                view.FillImage.color = Palette(b.Ratio < .3 ? 0xf17861 : 0x91d578);
                DrawnBars++;
            }

            for (int i = 0; i < _numbers.Length; i++)
            {
                var n = Model.Numbers[i];
                var view = _numbers[i];
                bool placed = false;
                if (n.Active && Project(camera, n.X, n.Z, n.Boss ? 3.6f : 1.95f, out var p))
                {
                    double t = (now - n.Born) / Model.Settings.NumberSeconds;
                    p.x = Mathf.Clamp(p.x, 32 * Scale, _width - 32 * Scale);
                    p.y += (float)(_settings.DamageRise * t) * Scale;
                    for (int lane = 0; lane < 3; lane++, p.y += 28 * Scale)
                    {
                        if (p.y > _height - 12 * Scale) break;
                        if (Claim(_numberCells, _columns, _rows, p, 80, 32))
                        {
                            placed = true;
                            break;
                        }
                    }
                    if (placed)
                    {
                        view.Text.fontSize = (int)((n.Boss ? 20 : 16) * Scale);
                        view.Text.text = Mathf.Max(1, Mathf.RoundToInt((float)n.Amount)).ToString();
                        var c = view.Text.color;
                        c.a = Mathf.Min(1, (float)(1 - t) * 3);
                        view.Text.color = c;
                        Place(view.Rect, p);
                        DrawnNumbers++;
                    }
                }
                if (view.Text.gameObject.activeSelf != placed) view.Text.gameObject.SetActive(placed);
            }

            // 폐허 위 복구 표식(웹 ruin-view.js 스프라이트).
            int badges = 0;
            foreach (var b in sim.Buildings)
            {
                if (b.Hp > 0 || badges >= _badges.Length) continue;
                if (!Project(camera, Kingdom.CenterX(b), Kingdom.CenterZ(b), 1.55f, out var p)) continue;
                var badge = _badges[badges++];
                badge.gameObject.SetActive(true);
                Place(badge, p);
            }
            for (int i = badges; i < _badges.Length; i++) _badges[i].gameObject.SetActive(false);
        }

        public void Clear()
        {
            Model.Clear();
            foreach (var b in _bars) b.Root.gameObject.SetActive(false);
            foreach (var n in _numbers) n.Text.gameObject.SetActive(false);
        }
    }
}
