using System;
using System.Collections.Generic;
using DefenceWeb.Game.Input;
using DefenceWeb.Game.Rendering;
using DefenceWeb.Game.UI;
using DefenceWeb.Persistence;
using DefenceWeb.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DefenceWeb.Game
{
    /// <summary>
    /// 구성 루트. 시뮬레이션을 30Hz 고정 Tick으로 돌리고, 화면·입력·UI·저장을 연결한다.
    /// 씬에 따로 놓지 않아도 플레이를 시작하면 자동으로 만들어진다.
    /// </summary>
    public sealed class KingdomRunner : MonoBehaviour
    {
        private const float MaxFrameDelta = .15f;
        private const int MaxTicksPerFrame = 5;
        private const float AutosaveSeconds = 7;

        /// <summary>false로 두면 자동 생성하지 않는다(다른 씬·테스트용).</summary>
        public static bool AutoBoot = true;

        public Kingdom Sim { get; private set; }
        public WorldView World { get; private set; }
        public CameraRig Rig { get; private set; }
        public GameController Controller { get; private set; }
        public EnemyRenderer Enemies { get; private set; }
        public bool Paused { get; set; }
        public bool Playing => Sim != null && Sim.Running && !Paused && _benchmark == null;
        public string SaveStatus { get; private set; } = "";
        public Benchmark ActiveBenchmark => _benchmark;
        public Benchmark.Report LastBenchmark { get; private set; }

        private SaveStore _store;
        private FileStorage _storage;
        private bool _saveFailed;
        private ActorRenderer _actors;
        private EffectsView _effects;
        private PointerInput _input;
        private Hud _hud;
        private double _accumulator;
        private float _lastSave;
        private Benchmark _benchmark;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (!AutoBoot || FindAnyObjectByType<KingdomRunner>() != null) return;
            new GameObject("DefenceWeb").AddComponent<KingdomRunner>();
        }

        private static KingdomOptions Options() => new KingdomOptions
        {
            NowMs = () => (DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds,
        };

        private void Awake()
        {
            Application.targetFrameRate = 60;
            var camera = Camera.main;
            if (camera == null)
            {
                camera = new GameObject("Main Camera").AddComponent<Camera>();
                camera.tag = "MainCamera";
            }
            Rig = new CameraRig(camera);
            CameraRig.SetupLighting();
            EnsureEventSystem();

            World = new WorldView(transform);
            Enemies = new EnemyRenderer();
            _actors = new ActorRenderer(transform);
            _effects = new EffectsView(transform);

            _storage = new FileStorage();
            _store = new SaveStore(() => _storage, validate: save => new Kingdom(save.Clone(), Options()));
            LoadGame();

            Controller = new GameController(this);
            _input = new PointerInput(Rig, Controller);
            _hud = new Hud(this);
            Sim.Running = true;
            ShowArrivalMessages();
        }

        private void LoadGame()
        {
            LoadResult loaded;
            try { loaded = _store.Load(); }
            catch (Exception e)
            {
                loaded = new LoadResult { Warning = "저장을 읽지 못했습니다: " + e.Message };
            }
            try { Sim = new Kingdom(loaded.Saved?.Clone(), Options()); }
            catch (SaveFormatException)
            {
                Sim = new Kingdom(null, Options());
                loaded.Warning = "저장 형식이 맞지 않아 새 왕국으로 시작합니다.";
            }
            if (Sim.TowerMigration != null && loaded.Saved != null)
            {
                try { _store.PreserveMigration(SaveCodec.ToJson(loaded.Saved)); }
                catch (Exception) { }
            }
            _pendingWarning = loaded.Warning;
        }

        private string _pendingWarning;

        private void ShowArrivalMessages()
        {
            if (!string.IsNullOrEmpty(_pendingWarning)) Controller.ShowToast(_pendingWarning, 5);
            else if (Sim.OfflineReward.HasValue)
            {
                var r = Sim.OfflineReward.Value;
                Controller.ShowToast($"다시 오신 것을 환영합니다\n오프라인 생산: 골드 +{Math.Floor(r.Gold)} · 목재 +{Math.Floor(r.Wood)} · 석재 +{Math.Floor(r.Stone)}", 5);
            }
            else if (Sim.TowerMigration != null)
            {
                var m = Sim.TowerMigration;
                Controller.ShowToast($"타워 한도 정리: {m.Removed.Count}개 철거 · 골드 +{m.Refund.Gold} 환급", 5);
            }
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            go.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
            go.AddComponent<StandaloneInputModule>();
#endif
        }

        public void Save()
        {
            if (_benchmark != null || Sim == null) return;
            try
            {
                _store.Save(() => Sim.Serialize());
                SaveStatus = "이 기기에 저장됨";
                _saveFailed = false;
            }
            catch (Exception e)
            {
                SaveStatus = "저장 실패 · 저장 공간을 확인하세요";
                if (!_saveFailed) Controller?.ShowToast("진행 상황을 저장하지 못했어요: " + e.Message, 4);
                _saveFailed = true;
            }
            _lastSave = Time.unscaledTime;
        }

        /// <summary>새 왕국으로 초기화. 저장소에 초기화 기록을 남겨 이전 진행이 되살아나지 않게 한다.</summary>
        public void ResetKingdom()
        {
            var fresh = new Kingdom(null, Options());
            try { _store.Reset(() => fresh.Serialize()); }
            catch (Exception e)
            {
                Controller.ShowToast("초기화하지 못했습니다. 기존 진행은 유지됩니다. " + e.Message, 4);
                return;
            }
            ReplaceSimulation(fresh);
            Sim.Running = true;
            Controller.ShowToast("새 왕국을 시작합니다", 3);
        }

        private void ReplaceSimulation(Kingdom next)
        {
            Sim = next;
            _accumulator = 0;
            World.Clear();
            _effects.Clear();
            Controller.SetMode(CommandMode.None);
            Controller.Select(null);
            Rig.Recenter();
        }

        public void StartBenchmark(int target)
        {
            if (_benchmark != null) return;
            Save();
            _savedSim = Sim;
            _benchmark = new Benchmark(target);
            ReplaceSimulation(_benchmark.Fixture.Sim);
        }

        private Kingdom _savedSim;

        private void FinishBenchmark()
        {
            LastBenchmark = _benchmark.Finish();
            Debug.Log("[DefenceWeb] 성능 측정\n" + LastBenchmark);
            _benchmark = null;
            ReplaceSimulation(_savedSim);
            _savedSim = null;
            Controller.ShowToast(LastBenchmark.Summary, 8);
        }

        private void Update()
        {
            float dt = Mathf.Min(MaxFrameDelta, Time.unscaledDeltaTime);
            if (_benchmark != null)
            {
                _benchmark.Frame(Time.unscaledDeltaTime, Sim.Alive);
                _accumulator += dt;
                int ticks = 0;
                while (_accumulator >= GameConfig.Tick && ticks < MaxTicksPerFrame)
                {
                    _benchmark.Tick();
                    _accumulator -= GameConfig.Tick;
                    ticks++;
                }
                if (ticks >= MaxTicksPerFrame) _accumulator = 0;
                if (_benchmark.Done) FinishBenchmark();
            }
            else if (Playing)
            {
                _accumulator += dt;
                int ticks = 0;
                while (_accumulator >= GameConfig.Tick && ticks < MaxTicksPerFrame)
                {
                    Sim.Tick(GameConfig.Tick);
                    _accumulator -= GameConfig.Tick;
                    ticks++;
                }
                if (ticks >= MaxTicksPerFrame) _accumulator = 0;
            }

            _effects.Consume(Sim);
            Sim.Events.Clear();
            Sim.DamageFeed.Clear();
            World.SyncBuildings(Sim);
            World.UpdateRally(Sim);
            Enemies.Render(Sim);
            bool heroTargeting = Controller.Mode == CommandMode.HeroW || Controller.Mode == CommandMode.HeroE;
            double heroRange = heroTargeting ? Sim.Hero.Def.Skill(Controller.Mode == CommandMode.HeroW ? HeroSkill.W : HeroSkill.E).Range : 0;
            _actors.Render(Sim, heroTargeting, heroRange);
            _effects.Update(dt);
            _input.Enabled = _benchmark == null;
            _input.Update();
            _hud.Update();
            if (_benchmark == null && Sim.Running && Time.unscaledTime - _lastSave > AutosaveSeconds) Save();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) Save();
            else _accumulator = 0;
        }

        private void OnApplicationQuit() => Save();
    }
}
