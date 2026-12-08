using System;
using System.Collections.Generic;
using DefenceWeb.Game.Rendering;
using DefenceWeb.Simulation;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace DefenceWeb.Game
{
    public enum CommandMode { None, Build, Move, Fusion, Meteor, Rally, HeroMove, HeroW, HeroE }

    /// <summary>
    /// 화면 입력과 버튼을 시뮬레이션 명령으로 바꾼다. 웹 game.js의 setMode·tap·placementError에 해당한다.
    /// 시뮬레이션 상태는 명령 메서드로만 바꾼다.
    /// </summary>
    public sealed class GameController
    {
        private readonly KingdomRunner _runner;

        public CommandMode Mode { get; private set; }
        public BuildingType BuildType { get; private set; }
        public int ModeBuildingId { get; private set; }
        public int SelectedId { get; private set; }
        public int Rotation { get; private set; }
        public bool HeroPanelOpen { get; private set; }

        /// <summary>터치에서 확정을 기다리는 위치(웹 모바일 미리보기).</summary>
        public (double x, double z, HeroSkillParams target)? Pending { get; private set; }
        public string PendingError { get; private set; }

        /// <summary>마지막 합성 재료 선택. 3등급이면 특화를 골라야 한다.</summary>
        public (int id, int materialId)? FusionChoice { get; private set; }

        public string Toast { get; private set; }
        public float ToastUntil { get; private set; }
        public int Revision { get; private set; }

        public GameController(KingdomRunner runner) { _runner = runner; }

        private Kingdom Sim => _runner.Sim;

        public void ShowToast(string message, float seconds = 2.6f)
        {
            Toast = message;
            ToastUntil = Time.unscaledTime + seconds;
            Revision++;
        }

        private bool Report(CommandResult r, string success = null)
        {
            if (!r.Ok)
            {
                ShowToast(r.Error);
                return false;
            }
            if (success != null) ShowToast(success);
            _runner.Save();
            Revision++;
            return true;
        }

        public void SetMode(CommandMode mode, BuildingType type = default, int buildingId = 0)
        {
            Mode = mode;
            BuildType = type;
            ModeBuildingId = buildingId;
            Pending = null;
            PendingError = null;
            Rotation = 0;
            FusionChoice = null;
            if (mode != CommandMode.None) SelectedId = 0;
            var world = _runner.World;
            world.HideGhost();
            world.HideRange();
            world.ShowEntrance(mode == CommandMode.Build || mode == CommandMode.Move);
            if (mode == CommandMode.Fusion) world.ShowFusionCandidates(Sim.FusionCandidates(buildingId));
            else world.HideFusionCandidates();
            Revision++;
        }

        public string ModeText()
        {
            if (Pending.HasValue) return PendingError ?? "선택한 위치를 확인하고 확정하세요";
            switch (Mode)
            {
                case CommandMode.Build: return $"{GameConfig.Buildings[BuildType].Name} · 지을 곳을 탭하세요 · 붉은 진입로는 건설 불가";
                case CommandMode.Move: return "이동할 빈 땅을 탭하세요 · 붉은 진입로는 건설 불가";
                case CommandMode.Fusion: return "남길 위치 선택 완료 · 금빛 원의 재료 타워를 탭하세요";
                case CommandMode.Meteor: return "메테오를 떨어뜨릴 곳을 탭하세요";
                case CommandMode.Rally: return "보병 집결지를 탭하세요";
                case CommandMode.HeroMove: return "영웅이 이동할 빈 땅을 선택하세요";
                case CommandMode.HeroW: return "W · 사거리 안의 적을 선택하세요";
                case CommandMode.HeroE: return Sim.Hero.SkillTarget(HeroSkill.E) == HeroSkillTarget.Enemy ? "E · 밀쳐낼 적을 선택하세요" : "E · 불꽃 장판을 펼칠 지점을 선택하세요";
                default: return null;
            }
        }

        public void Rotate()
        {
            Rotation = (Rotation + 1) % 4;
            ShowToast($"회전 {Rotation * 90}°");
        }

        public void Select(Building b)
        {
            if (Mode != CommandMode.None) SetMode(CommandMode.None);
            HeroPanelOpen = false;
            SelectedId = b?.Id ?? 0;
            if (b != null && b.Def.Range > 0 && b.Hp > 0)
            {
                var stats = Sim.CombatStats(b);
                var p = b.Type == BuildingType.Barracks ? (Sim.Rally.X, Sim.Rally.Z) : (Kingdom.CenterX(b), Kingdom.CenterZ(b));
                _runner.World.ShowRange(p.Item1, p.Item2, stats.Range);
            }
            else _runner.World.HideRange();
            Revision++;
        }

        public void SetHeroPanel(bool open)
        {
            HeroPanelOpen = open;
            if (open)
            {
                SelectedId = 0;
                _runner.World.HideRange();
                _runner.Rig.LookAtCell(Sim.Hero.X, Sim.Hero.Z, true);
            }
            Revision++;
        }

        private string PlacementError(double px, double pz, HeroSkillParams target)
        {
            int x = (int)JsMath.Round(px), z = (int)JsMath.Round(pz);
            switch (Mode)
            {
                case CommandMode.HeroMove: return Sim.Hero.MoveError(x, z);
                case CommandMode.HeroW: return Sim.Hero.SkillError(HeroSkill.W, target);
                case CommandMode.HeroE: return Sim.Hero.SkillError(HeroSkill.E, target);
                case CommandMode.Build: return Sim.BuildError(BuildType, x, z);
                case CommandMode.Move:
                    var b = Sim.ById(ModeBuildingId);
                    return b == null ? "건물이 없어요" : Sim.Validate(b.Type, x, z, b.Id);
                case CommandMode.Rally: return Sim.Infantry.RallyError(x, z);
                case CommandMode.Meteor:
                    return Sim.State != GameState.Battle ? "전투 중에 사용할 수 있어요" : Sim.Cooldowns[(int)KingdomSkill.Meteor] > 0 ? "메테오가 준비 중이에요" : null;
                default: return "명령을 다시 선택하세요";
            }
        }

        private HeroSkillParams TargetFor(Vector2 screen, double x, double z)
        {
            bool enemy = (Mode == CommandMode.HeroW && Sim.Hero.SkillTarget(HeroSkill.W) == HeroSkillTarget.Enemy)
                || (Mode == CommandMode.HeroE && Sim.Hero.SkillTarget(HeroSkill.E) == HeroSkillTarget.Enemy);
            if (!enemy) return HeroSkillParams.Point(x, z);
            int i = ScreenEnemyAt(screen);
            if (i >= 0) return HeroSkillParams.Enemy(i, Sim.Units.Generation[i]);
            return Sim.Hero.TargetAt(x, z);
        }

        /// <summary>화면에서 가장 가까운 적(24픽셀 안). 웹 screenEnemyAt.</summary>
        public int ScreenEnemyAt(Vector2 screen)
        {
            var u = Sim.Units;
            var camera = _runner.Rig.Camera;
            float best = 24 * 24;
            int target = -1;
            for (int i = 0; i < GameConfig.Capacity; i++)
            {
                if (u.Active[i] == 0) continue;
                var p = camera.WorldToScreenPoint(Coords.World(u.X[i], u.Z[i], u.Boss[i] != 0 ? 1.8f : .8f));
                float d = ((Vector2)p - screen).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    target = i;
                }
            }
            return target;
        }

        private bool ScreenHeroAt(Vector2 screen)
        {
            var hero = Sim.Hero;
            if (!hero.Enabled || hero.Hp <= 0) return false;
            var p = _runner.Rig.Camera.WorldToScreenPoint(Coords.World(hero.X, hero.Z, 1));
            return Vector2.Distance(p, screen) <= 32;
        }

        /// <summary>마우스 위치 미리보기(설치 상자).</summary>
        public void Hover(Vector2 screen)
        {
            if (Pending.HasValue || !(Mode == CommandMode.Build || Mode == CommandMode.Move)) return;
            if (!Coords.GroundPoint(_runner.Rig.Camera, screen, out double x, out double z)) return;
            ShowGhost(x, z, default);
        }

        private void ShowGhost(double x, double z, HeroSkillParams target)
        {
            int size = Mode == CommandMode.Build ? GameConfig.Buildings[BuildType].Size : Mode == CommandMode.Move ? (Sim.ById(ModeBuildingId)?.Size ?? 1) : 1;
            _runner.World.ShowGhost(JsMath.Round(x), JsMath.Round(z), size, PlacementError(x, z, target) == null);
        }

        public void SecondaryTap(Vector2 screen)
        {
            if (!HeroPanelOpen || !Coords.GroundPoint(_runner.Rig.Camera, screen, out double x, out double z)) return;
            var r = Sim.MoveHero(JsMath.Round(x), JsMath.Round(z));
            if (Report(r)) SetMode(CommandMode.None);
        }

        /// <summary>월드 탭. 터치는 설치형 명령을 미리보기 후 확정한다(웹 모바일과 같음).</summary>
        public void Tap(Vector2 screen, bool touch)
        {
            if (!_runner.Playing) return;
            if (!Coords.GroundPoint(_runner.Rig.Camera, screen, out double px, out double pz)) return;
            int x = (int)JsMath.Round(px), z = (int)JsMath.Round(pz);
            if (Mode == CommandMode.None && ScreenHeroAt(screen))
            {
                SetHeroPanel(true);
                return;
            }
            if (x < 0 || z < 0 || x >= GameConfig.Size || z >= GameConfig.Size)
            {
                if (Mode != CommandMode.None) ShowToast("지도 안의 빈 땅을 선택해 주세요");
                return;
            }
            var target = TargetFor(screen, px, pz);
            if (touch && (Mode == CommandMode.Build || Mode == CommandMode.Move || Mode == CommandMode.Rally || Mode == CommandMode.Meteor
                || Mode == CommandMode.HeroW || Mode == CommandMode.HeroE))
            {
                Pending = (px, pz, target);
                PendingError = PlacementError(px, pz, target);
                if (Mode == CommandMode.Build || Mode == CommandMode.Move) ShowGhost(px, pz, target);
                Revision++;
                return;
            }
            Execute(px, pz, target);
        }

        public void ConfirmPending()
        {
            if (!Pending.HasValue) return;
            var (x, z, target) = Pending.Value;
            PendingError = PlacementError(x, z, target);
            if (PendingError != null)
            {
                Revision++;
                return;
            }
            Pending = null;
            Execute(x, z, target);
        }

        private void Execute(double px, double pz, HeroSkillParams target)
        {
            int x = (int)JsMath.Round(px), z = (int)JsMath.Round(pz);
            switch (Mode)
            {
                case CommandMode.HeroMove:
                    if (Report(Sim.MoveHero(x, z))) SetMode(CommandMode.None);
                    return;
                case CommandMode.HeroW:
                case CommandMode.HeroE:
                    if (Report(Sim.CastHeroSkill(Mode == CommandMode.HeroW ? HeroSkill.W : HeroSkill.E, target))) SetMode(CommandMode.None);
                    return;
                case CommandMode.Build:
                {
                    var r = Sim.Build(BuildType, x, z, Rotation);
                    if (Report(new CommandResult(r.Error), $"{GameConfig.Buildings[BuildType].Name} 건설 완료")) { _runner.Audio.Play(3); ShowGhost(px, pz, target); }
                    return;
                }
                case CommandMode.Move:
                {
                    var r = Sim.Move(ModeBuildingId, x, z, Rotation);
                    if (Report(new CommandResult(r.Error), "건물을 이동했습니다")) Select(r.Building);
                    return;
                }
                case CommandMode.Fusion:
                {
                    int source = ModeBuildingId;
                    int id = Sim.Occupancy[z * GameConfig.Size + x];
                    if (!Sim.FusionCandidates(source).Exists(b => b.Id == id))
                    {
                        ShowToast("금빛 원이 표시된 다른 타워를 선택해 주세요");
                        return;
                    }
                    FusionChoice = (source, id);
                    Revision++;
                    return;
                }
                case CommandMode.Meteor:
                    if (Report(Sim.Skill(KingdomSkill.Meteor, px, pz))) SetMode(CommandMode.None);
                    return;
                case CommandMode.Rally:
                    if (Report(Sim.SetRally(x, z), "보병이 집결지까지 걸어갑니다")) SetMode(CommandMode.None);
                    return;
            }
            var building = WorldView.BuildingAt(Sim, x, z);
            if (building != null) Select(building);
            else if (HeroPanelOpen) Report(Sim.MoveHero(x, z));
            else Select(null);
        }

        // ---- 버튼 명령 ----

        public void StartWave()
        {
            if (!Sim.StartWave()) ShowToast(Sim.CampaignComplete ? "모든 웨이브를 막아냈습니다" : "지금은 웨이브를 시작할 수 없어요");
            else
            {
                SetMode(CommandMode.None);
                _runner.Save();
            }
        }

        public void ContinueAfterResult()
        {
            Sim.Continue();
            _runner.Save();
            Revision++;
        }

        public void ToggleAuto()
        {
            if (Sim.CampaignComplete) return;
            Sim.Auto = !Sim.Auto;
            _runner.Save();
            ShowToast(Sim.Auto ? "준비 시간이 끝나면 다음 웨이브가 자동으로 시작됩니다" : "다음 웨이브는 직접 시작합니다");
        }

        public void RepairSkill() => Report(Sim.Skill(KingdomSkill.Repair), "모든 건물을 수리했습니다");

        public void Expand() => Report(Sim.Expand(), "영토를 넓혔습니다");

        public void RecoverAll()
        {
            var r = Sim.RecoverAll();
            Report(new CommandResult(r.Error), r.Error == null ? $"폐허 {r.Count}곳을 복구했습니다" : null);
        }

        public void UpgradeSelected() => Report(Sim.Upgrade(SelectedId), "강화했습니다");
        public void SelectHero(HeroId id){if(Report(Sim.SelectHero(id),GameConfig.HeroRoster[id].Name+" 출전"))SetHeroPanel(true);}

        public void RepairSelected() => Report(Sim.Repair(SelectedId), "정비했습니다");

        public void DemolishSelected()
        {
            if (Report(Sim.Demolish(SelectedId), "철거했습니다")) Select(null);
        }

        public void MoveSelected()
        {
            var b = Sim.ById(SelectedId);
            if (b == null) return;
            if (Sim.State != GameState.Preparation)
            {
                ShowToast("준비 중에만 이동할 수 있어요");
                return;
            }
            SetMode(CommandMode.Move, b.Type, b.Id);
        }

        public void FuseSelected()
        {
            var b = Sim.ById(SelectedId);
            if (b == null) return;
            if (Sim.FusionCandidates(b.Id).Count == 0)
            {
                ShowToast("같은 종류·같은 등급의 살아 있는 타워가 필요해요 (준비 중)");
                return;
            }
            SetMode(CommandMode.Fusion, b.Type, b.Id);
        }

        public bool FusionNeedsBranch()
        {
            if (!FusionChoice.HasValue) return false;
            var b = Sim.ById(FusionChoice.Value.id);
            return b != null && b.Rank + 1 == GameConfig.Fusion.MaxRank;
        }

        public void ConfirmFusion(Specialization branch)
        {
            if (!FusionChoice.HasValue) return;
            var (id, materialId) = FusionChoice.Value;
            var r = Sim.Fuse(id, materialId, branch);
            if (r.Error != null)
            {
                ShowToast(r.Error);
                return;
            }
            ShowToast($"합성 완료 · 환급 골드 {r.Refund.Gold:0} · 목재 {r.Refund.Wood:0} · 석재 {r.Refund.Stone:0}");
            _runner.Save();
            SetMode(CommandMode.None);
            Select(r.Building);
        }

        public void CancelFusionChoice()
        {
            FusionChoice = null;
            Revision++;
        }

        public void CyclePriority()
        {
            var b = Sim.ById(SelectedId);
            if (b == null) return;
            var next = (TargetPriority)(((int)b.TargetPriority + 1) % 4);
            Report(Sim.SetTargetPriority(b.Id, next), "표적: " + GameConfig.TargetingNames[(int)next]);
        }

        public void HeroSkillButton(HeroSkill key)
        {
            var hero = Sim.Hero;
            if(hero.AutoSkills){ShowToast("자동 스킬을 끄면 직접 사용할 수 있어요");return;}
            var targetKind = hero.SkillTarget(key);
            if (targetKind == HeroSkillTarget.Self)
            {
                Report(Sim.CastHeroSkill(key));
                return;
            }
            string error = hero.SkillError(key, targetKind == HeroSkillTarget.Point
                ? HeroSkillParams.Point(hero.X, hero.Z)
                : default);
            if (error != null && targetKind == HeroSkillTarget.Point)
            {
                ShowToast(error);
                return;
            }
            if (Sim.State != GameState.Battle)
            {
                ShowToast("영웅 스킬은 전투 중에 사용할 수 있어요");
                return;
            }
            SetMode(key == HeroSkill.W ? CommandMode.HeroW : CommandMode.HeroE);
        }

        public void CycleHero()
        {
            var next = (HeroId)(((int)Sim.Hero.Id + 1) % GameConfig.HeroRosterOrder.Length);
            if (Report(Sim.SelectHero(next), GameConfig.HeroRoster[next].Name + " 출전 · 본부 옆에서 시작합니다"))
                _runner.Rig.LookAtCell(Sim.Hero.X, Sim.Hero.Z);
        }

        public void ToggleHeroAuto()
        {
            Report(Sim.SetHeroAutoSkills(!Sim.Hero.AutoSkills), Sim.Hero.AutoSkills ? "영웅 자동 스킬 켜짐" : "영웅 자동 스킬 꺼짐");
        }

        public void Cancel()
        {
            SetMode(CommandMode.None);
            Select(null);
        }

#if ENABLE_INPUT_SYSTEM
        public void Keys(Keyboard k)
        {
            if (!_runner.Playing) return;
            if (k.escapeKey.wasPressedThisFrame) Cancel();
            if (k.qKey.wasPressedThisFrame) HeroSkillButton(HeroSkill.Q);
            if (k.wKey.wasPressedThisFrame) HeroSkillButton(HeroSkill.W);
            if (k.eKey.wasPressedThisFrame) HeroSkillButton(HeroSkill.E);
            if (k.rKey.wasPressedThisFrame) HeroSkillButton(HeroSkill.R);
            if (k.mKey.wasPressedThisFrame) SetMode(CommandMode.Meteor);
            if (k.fKey.wasPressedThisFrame) RepairSkill();
            if (k.tKey.wasPressedThisFrame && (Mode == CommandMode.Build || Mode == CommandMode.Move)) Rotate();
            var digits = new[] { k.digit1Key, k.digit2Key, k.digit3Key, k.digit4Key, k.digit5Key, k.digit6Key, k.digit7Key, k.digit8Key };
            for (int i = 0; i < digits.Length; i++)
                if (digits[i].wasPressedThisFrame) SetMode(CommandMode.Build, GameConfig.BuildTypes[i]);
        }
#endif
    }
}
