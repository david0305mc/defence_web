using System;
using System.Collections.Generic;
using DefenceWeb.Simulation;
using UnityEngine;
using UnityEngine.UI;
using static DefenceWeb.Game.UI.UiFactory;

namespace DefenceWeb.Game.UI
{
    /// <summary>
    /// 2단계 임시 조작 UI(uGUI, 코드 생성). 상태 표시와 명령 버튼만 있다.
    /// 웹 index.html 수준의 디자인·대화상자는 3단계에서 옮긴다.
    /// </summary>
    public sealed class Hud
    {
        private const float RefreshSeconds = .15f;

        private readonly KingdomRunner _runner;
        private readonly Canvas _canvas;
        private readonly Text _status;
        private readonly Text _modeText;
        private readonly GameObject _modeBanner;
        private readonly Button _rotate;
        private readonly Button _confirm;
        private readonly GameObject _selected;
        private readonly Text _selectedText;
        private readonly Button _upgrade, _move, _demolish, _fuse, _priority, _repair;
        private readonly GameObject _heroPanel;
        private readonly Text _heroText;
        private readonly Button[] _heroSkills = new Button[4];
        private readonly Button _heroAuto;
        private readonly GameObject _fusionPanel;
        private readonly Text _fusionText;
        private readonly Button[] _branches = new Button[2];
        private readonly GameObject _resultPanel;
        private readonly Text _resultText;
        private readonly Text _toast;
        private readonly GameObject _toastBox;
        private readonly Button _start, _auto, _pause, _meteor, _repairAll, _recover, _reset;
        private readonly List<(Button button, BuildingType type)> _builds = new List<(Button, BuildingType)>();
        private readonly GameObject _benchmarkPanel;
        private readonly Text _benchmarkText;
        private float _nextRefresh;
        private float _resetArmedUntil;

        public Hud(KingdomRunner runner)
        {
            _runner = runner;
            var c = runner.Controller;
            var root = new GameObject("HUD", typeof(RectTransform));
            root.transform.SetParent(runner.transform, false);
            _canvas = root.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 10;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.matchWidthOrHeight = .5f;
            root.AddComponent<GraphicRaycaster>();
            var t = root.transform;

            // 왼쪽 위: 상태
            var statusBox = MakeImage("Status", t, Panel).rectTransform.Anchor(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -12), new Vector2(420, 210));
            _status = MakeLabel("Text", statusBox, "", 20, TextAnchor.UpperLeft);
            Fill(_status.rectTransform, 12);

            // 오른쪽 위: 진행 버튼
            var top = Rect("TopButtons", t).Anchor(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-12, -12), new Vector2(560, 64));
            Row(top);
            _start = MakeButton("Start", top, "웨이브 시작", c.StartWave, 20, Primary);
            _auto = MakeButton("Auto", top, "자동", c.ToggleAuto);
            _pause = MakeButton("Pause", top, "일시정지", () => _runner.Paused = !_runner.Paused);
            MakeButton("Recenter", top, "중앙", () => _runner.Rig.Recenter());

            var top2 = Rect("TopButtons2", t).Anchor(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-12, -80), new Vector2(560, 56));
            Row(top2);
            foreach (int n in new[] { 500, 1000, 2000 }) MakeButton($"Bench{n}", top2, $"성능 {n}", () => _runner.StartBenchmark(n), 17);
            _reset = MakeButton("Reset", top2, "초기화", ResetPressed, 17);

            // 왼쪽 가운데: 왕국 명령
            var left = Rect("KingdomCommands", t).Anchor(new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(12, 30), new Vector2(170, 300));
            Column(left);
            _meteor = MakeButton("Meteor", left, "메테오", () => c.SetMode(CommandMode.Meteor));
            _repairAll = MakeButton("Repair", left, "긴급 수리", c.RepairSkill);
            MakeButton("Rally", left, "집결지", () => c.SetMode(CommandMode.Rally));
            MakeButton("Expand", left, "영토 확장", c.Expand);
            _recover = MakeButton("Recover", left, "전체 복구", c.RecoverAll);
            foreach (Transform child in left) child.GetComponent<Image>().Height(50);

            // 아래: 건설
            var bar = MakeImage("BuildBar", t, Panel).rectTransform.Anchor(new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), new Vector2(0, 8), new Vector2(-24, 92));
            Row(bar, 6);
            foreach (var type in GameConfig.BuildTypes)
            {
                var captured = type;
                var button = MakeButton($"Build {type}", bar, "", () => c.SetMode(CommandMode.Build, captured), 17);
                _builds.Add((button, type));
            }

            // 오른쪽 가운데: 영웅
            _heroPanel = MakeImage("Hero", t, Panel).gameObject;
            var hero = ((RectTransform)_heroPanel.transform).Anchor(new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-12, 10), new Vector2(250, 330));
            Column(hero, 5);
            _heroText = MakeLabel("HeroText", hero, "", 18, TextAnchor.UpperLeft);
            _heroText.Height(70);
            var heroRow = Rect("HeroRow", hero);
            Row(heroRow, 4).padding = new RectOffset(0, 0, 0, 0);
            heroRow.Height(48);
            MakeButton("HeroMove", heroRow, "이동", () => c.SetMode(CommandMode.HeroMove));
            MakeButton("HeroChange", heroRow, "교체", c.CycleHero);
            var skills = Rect("Skills", hero);
            Row(skills, 4).padding = new RectOffset(0, 0, 0, 0);
            skills.Height(56);
            var keys = new[] { HeroSkill.Q, HeroSkill.W, HeroSkill.E, HeroSkill.R };
            for (int i = 0; i < keys.Length; i++)
            {
                var key = keys[i];
                _heroSkills[i] = MakeButton($"Skill {key}", skills, key.ToString(), () => c.HeroSkillButton(key), 20);
            }
            _heroAuto = MakeButton("HeroAuto", hero, "자동 스킬", c.ToggleHeroAuto, 17);
            _heroAuto.GetComponent<Image>().Height(44);
            MakeButton("HeroFocus", hero, "영웅 보기", () => c.SetHeroPanel(true), 17).GetComponent<Image>().Height(44);

            // 선택한 건물
            _selected = MakeImage("Selected", t, Panel).gameObject;
            var sel = ((RectTransform)_selected.transform).Anchor(new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(196, 110), new Vector2(430, 200));
            Column(sel, 5);
            _selectedText = MakeLabel("Info", sel, "", 18, TextAnchor.UpperLeft);
            _selectedText.Height(84);
            var selRow1 = Rect("Row1", sel);
            Row(selRow1, 4).padding = new RectOffset(0, 0, 0, 0);
            selRow1.Height(44);
            _upgrade = MakeButton("Upgrade", selRow1, "강화", c.UpgradeSelected, 17);
            _move = MakeButton("Move", selRow1, "이동", c.MoveSelected, 17);
            _repair = MakeButton("RepairOne", selRow1, "정비", c.RepairSelected, 17);
            var selRow2 = Rect("Row2", sel);
            Row(selRow2, 4).padding = new RectOffset(0, 0, 0, 0);
            selRow2.Height(44);
            _fuse = MakeButton("Fuse", selRow2, "합성", c.FuseSelected, 17);
            _priority = MakeButton("Priority", selRow2, "표적", c.CyclePriority, 17);
            _demolish = MakeButton("Demolish", selRow2, "철거", c.DemolishSelected, 17);

            // 위 가운데: 명령 모드 안내
            _modeBanner = MakeImage("Mode", t, Panel).gameObject;
            var banner = ((RectTransform)_modeBanner.transform).Anchor(new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -12), new Vector2(620, 110));
            Column(banner, 4);
            _modeText = MakeLabel("Text", banner, "", 18, TextAnchor.MiddleCenter);
            _modeText.Height(44);
            var modeRow = Rect("Buttons", banner);
            Row(modeRow, 6).padding = new RectOffset(0, 0, 0, 0);
            modeRow.Height(44);
            _rotate = MakeButton("Rotate", modeRow, "회전", c.Rotate, 17);
            _confirm = MakeButton("Confirm", modeRow, "확정", c.ConfirmPending, 17, Primary);
            MakeButton("Cancel", modeRow, "취소", c.Cancel, 17);

            // 합성 특화 선택
            _fusionPanel = MakeImage("Fusion", t, Panel).gameObject;
            var fusion = ((RectTransform)_fusionPanel.transform).Anchor(new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(560, 230));
            Column(fusion, 6);
            _fusionText = MakeLabel("Text", fusion, "", 18, TextAnchor.UpperLeft);
            _fusionText.Height(70);
            for (int i = 0; i < 2; i++)
            {
                int index = i;
                _branches[i] = MakeButton($"Branch {i}", fusion, "", () => ChooseBranch(index), 17);
                _branches[i].GetComponent<Image>().Height(44);
            }
            MakeButton("FusionCancel", fusion, "취소", c.CancelFusionChoice, 17).GetComponent<Image>().Height(40);

            // 전투 결과
            _resultPanel = MakeImage("Result", t, Panel).gameObject;
            var result = ((RectTransform)_resultPanel.transform).Anchor(new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(460, 200));
            Column(result, 8);
            _resultText = MakeLabel("Text", result, "", 22, TextAnchor.MiddleCenter);
            _resultText.Height(110);
            MakeButton("Continue", result, "계속", c.ContinueAfterResult, 20, Primary).GetComponent<Image>().Height(52);

            // 성능 측정 진행
            _benchmarkPanel = MakeImage("Benchmark", t, Panel).gameObject;
            ((RectTransform)_benchmarkPanel.transform).Anchor(new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -12), new Vector2(520, 70));
            _benchmarkText = MakeLabel("Text", _benchmarkPanel.transform, "", 18, TextAnchor.MiddleCenter);
            Fill(_benchmarkText.rectTransform, 8);

            // 알림
            _toastBox = MakeImage("Toast", t, new Color(.17f, .22f, .16f, .9f)).gameObject;
            ((RectTransform)_toastBox.transform).Anchor(new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 120), new Vector2(640, 76));
            _toast = MakeLabel("Text", _toastBox.transform, "", 19, TextAnchor.MiddleCenter, Color.white);
            Fill(_toast.rectTransform, 10);
            _toastBox.GetComponent<Image>().raycastTarget = false;

            Refresh();
        }

        private static void Fill(RectTransform rt, float padding)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padding, padding);
            rt.offsetMax = new Vector2(-padding, -padding);
        }

        private void ResetPressed()
        {
            if (Time.unscaledTime > _resetArmedUntil)
            {
                _resetArmedUntil = Time.unscaledTime + 4;
                _runner.Controller.ShowToast("한 번 더 누르면 모든 진행을 지우고 새 왕국을 시작합니다", 4);
                return;
            }
            _resetArmedUntil = 0;
            _runner.ResetKingdom();
        }

        private Specialization[] BranchOptions()
        {
            var choice = _runner.Controller.FusionChoice;
            if (!choice.HasValue) return Array.Empty<Specialization>();
            var b = _runner.Sim.ById(choice.Value.id);
            if (b == null || !GameConfig.Branches.TryGetValue(b.Type, out var branches)) return Array.Empty<Specialization>();
            return new List<Specialization>(branches.Keys).ToArray();
        }

        private void ChooseBranch(int index)
        {
            var c = _runner.Controller;
            if (!c.FusionNeedsBranch())
            {
                c.ConfirmFusion(Specialization.None);
                return;
            }
            var options = BranchOptions();
            if (index < options.Length) c.ConfirmFusion(options[index]);
        }

        private static string Cost(ResourceSet cost)
        {
            var parts = new List<string>();
            if (cost.Gold > 0) parts.Add($"금{cost.Gold:0}");
            if (cost.Wood > 0) parts.Add($"목{cost.Wood:0}");
            if (cost.Stone > 0) parts.Add($"석{cost.Stone:0}");
            return parts.Count == 0 ? "무료" : string.Join(" ", parts);
        }

        public void Update()
        {
            var c = _runner.Controller;
            bool toast = c.Toast != null && Time.unscaledTime < c.ToastUntil;
            if (_toastBox.activeSelf != toast) _toastBox.SetActive(toast);
            if (toast && _toast.text != c.Toast) _toast.text = c.Toast;
            if (Time.unscaledTime < _nextRefresh) return;
            _nextRefresh = Time.unscaledTime + RefreshSeconds;
            Refresh();
        }

        private void Refresh()
        {
            var s = _runner.Sim;
            var c = _runner.Controller;
            var bench = _runner.ActiveBenchmark;
            _benchmarkPanel.SetActive(bench != null);
            if (bench != null)
            {
                _benchmarkText.text = $"성능 측정 중 · 적 {bench.Target}마리 · {bench.Progress * 100:0}% · 현재 {s.Alive}마리";
                _modeBanner.SetActive(false);
                _resultPanel.SetActive(false);
                return;
            }

            var keep = s.Keep;
            var wave = s.WaveConfig;
            string phase = s.State == GameState.Preparation
                ? (s.CampaignComplete ? "모든 웨이브 완료" : !wave.Boss && s.Auto ? $"준비 {Math.Ceiling(s.Preparation)}초" : "준비 · 직접 시작")
                : s.State == GameState.Battle ? $"전투 · 남은 적 {s.Alive + Math.Max(0, s.WaveSpawns?.Count ?? 0) - s.Spawned}"
                : "결과 확인";
            _status.text =
                $"웨이브 {s.Wave}/{GameConfig.MaxWaves} · {s.Direction}{(wave.Boss ? " · 보스" : "")}\n" +
                $"{phase}{(_runner.Paused ? " · 일시정지" : "")}\n" +
                $"골드 {Math.Floor(s.Resources.Gold):N0}  목재 {Math.Floor(s.Resources.Wood):N0}  석재 {Math.Floor(s.Resources.Stone):N0}\n" +
                $"본부 Lv.{keep?.Level} {Math.Ceiling(keep?.Hp ?? 0):N0}/{keep?.MaxHp:N0} · 영토 {s.Territory}\n" +
                $"적 {s.Alive} · 처치 {s.Kills} · 보병 {s.Infantry.Status().Alive}/{s.Infantry.Status().Total}\n" +
                $"메테오 {Ready(s.Cooldowns[(int)KingdomSkill.Meteor])} · 수리 {Ready(s.Cooldowns[(int)KingdomSkill.Repair])} · {_runner.SaveStatus}";

            bool prep = s.State == GameState.Preparation;
            _start.interactable = prep && !s.CampaignComplete;
            _start.SetText(wave.Boss ? "보스 웨이브 시작" : "웨이브 시작");
            _auto.SetText(s.Auto ? "자동 켜짐" : "자동 꺼짐");
            _auto.interactable = !s.CampaignComplete;
            _pause.SetText(_runner.Paused ? "계속" : "일시정지");
            _meteor.interactable = s.State == GameState.Battle && s.Cooldowns[(int)KingdomSkill.Meteor] <= 0;
            _repairAll.interactable = s.State == GameState.Battle && s.Cooldowns[(int)KingdomSkill.Repair] <= 0;
            int ruins = s.Buildings.FindAll(b => b.Hp <= 0 && b.Type != BuildingType.Keep).Count;
            _recover.gameObject.SetActive(ruins > 0);
            _recover.SetText($"폐허 {ruins} 복구");
            _reset.SetText(Time.unscaledTime < _resetArmedUntil ? "정말 초기화" : "초기화");

            foreach (var (button, type) in _builds)
            {
                var d = GameConfig.Buildings[type];
                string limit = s.LimitError(type);
                button.SetText($"{d.Name}\n{Cost(d.Cost)}");
                button.interactable = prep && limit == null && s.Affordable(d.Cost);
                var image = button.GetComponent<Image>();
                image.color = c.Mode == CommandMode.Build && c.BuildType == type ? new Color(.95f, .86f, .55f) : ButtonColor;
            }

            // 명령 모드
            string modeText = c.ModeText();
            bool showBanner = modeText != null || c.Mode != CommandMode.None;
            _modeBanner.SetActive(showBanner && !c.FusionChoice.HasValue);
            if (showBanner)
            {
                _modeText.text = modeText ?? "";
                _modeText.color = c.PendingError != null && c.Pending.HasValue ? new Color(.7f, .2f, .15f) : Ink;
                _rotate.gameObject.SetActive(c.Mode == CommandMode.Build || c.Mode == CommandMode.Move);
                _confirm.gameObject.SetActive(c.Pending.HasValue);
                _confirm.interactable = c.Pending.HasValue && c.PendingError == null;
            }

            // 선택한 건물
            var selected = s.ById(c.SelectedId);
            _selected.SetActive(selected != null && c.Mode == CommandMode.None);
            if (selected != null)
            {
                var d = selected.Def;
                bool fusion = TowerRules.IsFusionTower(selected.Type);
                string rank = fusion ? $" · {selected.Rank}등급{(selected.Specialization != Specialization.None ? " " + GameConfig.Branches[selected.Type][selected.Specialization].Name : "")}" : "";
                string stats = "";
                if (d.Range > 0)
                {
                    var st = s.CombatStats(selected);
                    stats = $"\n피해 {st.Damage:0.#} · 사거리 {st.Range:0.#} · 간격 {st.Interval:0.##}초";
                }
                string priority = fusion ? $" · 표적 {GameConfig.TargetingNames[(int)selected.TargetPriority]}" : "";
                _selectedText.text = $"{d.Name} Lv.{selected.Level}{rank}\n체력 {Math.Ceiling(selected.Hp):N0}/{selected.MaxHp:N0}{priority}{stats}";
                _upgrade.SetText(selected.Level >= 5 || (selected.Type == BuildingType.Keep && selected.Level >= 2) ? "최대" : $"강화 {Cost(s.UpgradeCost(selected))}");
                _upgrade.interactable = prep && selected.Hp > 0;
                _move.interactable = prep && selected.Type != BuildingType.Keep && selected.Hp > 0;
                _demolish.interactable = prep && selected.Type != BuildingType.Keep;
                _fuse.gameObject.SetActive(fusion);
                _priority.gameObject.SetActive(fusion);
                _fuse.interactable = s.FusionCandidates(selected.Id).Count > 0;
                _priority.SetText("표적 변경");
                string repairError = s.RepairError(selected);
                _repair.interactable = repairError == null;
                _repair.SetText(selected.Hp >= selected.MaxHp ? "정비" : $"정비 {Cost(TowerRules.RepairCost(selected))}");
            }

            // 영웅
            var hero = s.Hero;
            _heroPanel.SetActive(hero.Enabled);
            if (hero.Enabled)
            {
                var def = hero.Def;
                string hp = hero.Hp <= 0 ? (hero.Revive > 0 ? $"부활 {Math.Ceiling(hero.Revive)}초" : "본부 출구가 막혔어요") : $"{Math.Ceiling(hero.Hp)}/{hero.MaxHp}";
                string extra = hero.Id == HeroId.Guardian ? $" · 영혼 {hero.Stacks}" : "";
                _heroText.text = $"{def.Name} · {def.Title}{extra}\n체력 {hp}";
                var keys = new[] { HeroSkill.Q, HeroSkill.W, HeroSkill.E, HeroSkill.R };
                for (int i = 0; i < 4; i++)
                {
                    double cd = hero.Cooldowns[(int)keys[i]];
                    _heroSkills[i].SetText(cd > 0 ? $"{keys[i]} {Math.Ceiling(cd)}" : keys[i].ToString());
                    _heroSkills[i].interactable = s.State == GameState.Battle && hero.Hp > 0 && cd <= 1e-6;
                }
                _heroAuto.SetText(hero.AutoSkills ? "자동 스킬 켜짐" : "자동 스킬 꺼짐");
            }

            // 합성 선택
            bool fusing = c.FusionChoice.HasValue;
            _fusionPanel.SetActive(fusing);
            if (fusing)
            {
                var (id, materialId) = c.FusionChoice.Value;
                var b = s.ById(id);
                var preview = s.GetFusionPreview(id, materialId, c.FusionNeedsBranch() ? (BranchOptions().Length > 0 ? BranchOptions()[0] : Specialization.None) : Specialization.None);
                string head = b == null ? "" : $"{b.Def.Name} · {b.Rank + 1}등급 합성";
                string refund = preview.Error == null ? $"\n환급 {Cost(preview.Refund)} · 체력 비율 유지" : "\n" + preview.Error;
                _fusionText.text = head + refund;
                if (c.FusionNeedsBranch())
                {
                    var options = BranchOptions();
                    for (int i = 0; i < 2; i++)
                    {
                        bool on = i < options.Length;
                        _branches[i].gameObject.SetActive(on);
                        if (on)
                        {
                            var branch = GameConfig.Branches[b.Type][options[i]];
                            _branches[i].SetText($"{branch.Name} · {branch.Desc}");
                        }
                    }
                }
                else
                {
                    _branches[0].gameObject.SetActive(true);
                    _branches[0].SetText("합성");
                    _branches[1].gameObject.SetActive(false);
                }
            }

            // 결과
            bool showResult = s.State == GameState.Result && s.Result != null;
            _resultPanel.SetActive(showResult);
            if (showResult)
            {
                var r = s.Result;
                _resultText.text = r.Win
                    ? (r.Complete ? "모든 웨이브를 막아냈습니다!" : $"웨이브 {r.Wave} 방어 성공") + $"\n보상 골드 {r.Reward:0} · 처치 {r.Kills}"
                    : $"웨이브 {r.Wave} 방어 실패\n왕국은 유지되고 본부가 복구됩니다";
            }
        }

        private static string Ready(double cooldown) => cooldown > 0 ? $"{Math.Ceiling(cooldown)}초" : "준비";
    }
}
