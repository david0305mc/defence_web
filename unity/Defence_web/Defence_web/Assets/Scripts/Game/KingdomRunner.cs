using System;
using System.Collections.Generic;
using DefenceWeb.Game.Input;
using DefenceWeb.Game.Rendering;
using DefenceWeb.Game.UI;
using DefenceWeb.Persistence;
using DefenceWeb.Presentation;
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

        [SerializeField] private CameraInputSettings _cameraSettings;
        [SerializeField] private PresentationSettings _presentationSettings;
        public PresentationSettings Presentation => _presentationSettings;

        /// <summary>false로 두면 자동 생성하지 않는다(다른 씬·테스트용).</summary>
        public static bool AutoBoot = true;

        public Kingdom Sim { get; private set; }
        public WorldView World { get; private set; }
        public CameraRig Rig { get; private set; }
        public GameController Controller { get; private set; }
        public EnemyRenderer Enemies { get; private set; }
        public bool Paused { get; set; }
        public readonly SessionFlow Flow = new SessionFlow();
        public GameAudio Audio {get;private set;}
        /// <summary>피해 숫자 표시(웹 설정과 같음, 기본 켬).</summary>
        private bool _damageNumbers;
        public bool DamageNumbers { get=>_damageNumbers; set { _damageNumbers=value;PlayerPrefs.SetInt("DefenceWeb.damageNumbers",value?1:0);PlayerPrefs.Save(); } }
        public bool Playing => Sim != null && Sim.Running && Flow.CanPlay(Paused) && _benchmark == null;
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
        private CombatOverlay _overlay;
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
            _cameraSettings = _cameraSettings != null ? _cameraSettings : Resources.Load<CameraInputSettings>("DefenceWeb/CameraInputSettings");
            _presentationSettings = _presentationSettings != null ? _presentationSettings : Resources.Load<PresentationSettings>("DefenceWeb/PresentationSettings");
            if (_cameraSettings == null) _cameraSettings = ScriptableObject.CreateInstance<CameraInputSettings>();
            if (_presentationSettings == null) _presentationSettings = ScriptableObject.CreateInstance<PresentationSettings>();
            _cameraSettings.Validate(); _presentationSettings.Validate();
            Flow.IntroSeconds = _presentationSettings.IntroSeconds;
            Application.targetFrameRate = 60;
            _damageNumbers=PlayerPrefs.GetInt("DefenceWeb.damageNumbers",1)==1;
            var camera = Camera.main;
            if (camera == null)
            {
                camera = new GameObject("Main Camera").AddComponent<Camera>();
                camera.tag = "MainCamera";
            }
            Rig = new CameraRig(camera, _cameraSettings);
            CameraRig.SetupLighting();
            EnsureEventSystem();
            if(camera.GetComponent<AudioListener>()==null)camera.gameObject.AddComponent<AudioListener>();
            Audio = new GameAudio(transform, _presentationSettings);

            World = new WorldView(transform);
            Enemies = new EnemyRenderer();
            _actors = new ActorRenderer(transform, _presentationSettings.Hero);
            _effects = new EffectsView(World, _presentationSettings);

            _storage = new FileStorage(ValidationSaveDirectory());
            _store = new SaveStore(() => _storage, validate: save => new Kingdom(save.Clone(), Options()));
            LoadGame();

            Controller = new GameController(this);
            _input = new PointerInput(Rig, Controller);
            _overlay = new CombatOverlay(transform, _presentationSettings);
            _hud = new Hud(this);
            Sim.Running = false;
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
        /// <summary>Editor/development builds can isolate automated validation from real saves.</summary>
        public static string ValidationSaveDirectory()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var args=Environment.GetCommandLineArgs();
            for(int i=0;i+1<args.Length;i++)if(args[i]=="-defence-save-dir")return args[i+1];
#endif
            return null;
        }
        public void BeginGame(){Flow.Begin();Sim.Running=Flow.Started;Rig.Recenter();ShowArrivalMessages();}
        public void SkipIntro(){Flow.Skip();Rig.Recenter();}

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
            if (_benchmark != null || Sim == null || !Flow.Started) return;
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
            _overlay?.Clear();
            Controller.SetMode(CommandMode.None);
            Controller.Select(null);
            Rig.Recenter();
        }

        public void StartBenchmark(int target)
        {
            if (_benchmark != null) return;
            Flow.Skip();Flow.Begin();Sim.Running=true;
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
            try { Debug.Log("[DefenceWeb] 측정 파일: "+Benchmark.SaveReport(LastBenchmark)); }
            catch(Exception e) { Debug.LogWarning("측정 파일 저장 실패: "+e.Message); }
            _benchmark = null;
            ReplaceSimulation(_savedSim);
            _savedSim = null;
            Controller.ShowToast(LastBenchmark.Summary, 8);
        }

        private void Update()
        {
            float dt = Mathf.Min(MaxFrameDelta, Time.unscaledDeltaTime);
            Flow.IntroSeconds = _presentationSettings.IntroSeconds;
            Flow.Advance(Time.unscaledDeltaTime);
            if(!Flow.IntroComplete)Rig.Intro((float)Flow.IntroProgress);
            else Rig.ApplyIfResized();
            if (_benchmark != null && Flow.Available)
            {
                _benchmark.Frame(Time.unscaledDeltaTime, Sim.Alive);
                _benchmark.RecordDroppedTime(Time.unscaledDeltaTime-dt);
                _accumulator += dt;
                int ticks = 0;
                while (_accumulator >= GameConfig.Tick && ticks < MaxTicksPerFrame)
                {
                    _benchmark.Tick();
                    _accumulator -= GameConfig.Tick;
                    ticks++;
                }
                if (ticks >= MaxTicksPerFrame) { _benchmark.RecordDroppedTime(_accumulator); _accumulator = 0; }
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

            Audio.Consume(Sim);
            _effects.Consume(Sim);
            Sim.Events.Clear();
            _overlay.Render(Sim, Rig.Camera, _effects.VisualTime, DamageNumbers);
            Sim.DamageFeed.Clear();
            World.SyncBuildings(Sim);
            World.UpdateRally(Sim);
            Enemies.Render(Sim);
            bool heroTargeting = Controller.Mode == CommandMode.HeroW || Controller.Mode == CommandMode.HeroE;
            double heroRange = heroTargeting ? Sim.Hero.Def.Skill(Controller.Mode == CommandMode.HeroW ? HeroSkill.W : HeroSkill.E).Range : 0;
            _actors.Render(Sim, Rig.Camera, Playing || _benchmark!=null&&Flow.Available ? dt : 0, heroTargeting, heroRange);
            _effects.Update(Sim, Playing || _benchmark!=null&&Flow.Available ? dt : 0);
            World.Animate(Sim, _effects.VisualTime, Time.unscaledTime);
            _input.Enabled = _benchmark == null && Flow.CanPlay(Paused) && !_hud.ModalOpen;
            _input.Update();
            _hud.Update();
            if (_benchmark == null && Sim.Running && Time.unscaledTime - _lastSave > AutosaveSeconds) Save();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) Save();
            Flow.SetBackground(paused);
            _accumulator = 0;
            Audio?.Suspend(!Flow.Available);
            if(paused&&_benchmark!=null)CancelBenchmark("앱이 백그라운드로 이동해 측정을 취소했습니다");
        }

        private void OnApplicationFocus(bool focus){Flow.SetFocus(focus);_accumulator=0;Audio?.Suspend(!Flow.Available);if(!focus){Save();if(_benchmark!=null)CancelBenchmark("포커스를 잃어 측정을 취소했습니다");}}
        public void CancelBenchmark(string message="측정을 중단했습니다"){if(_benchmark==null)return;_benchmark=null;ReplaceSimulation(_savedSim);_savedSim=null;Controller.ShowToast(message,4);}
        private void OnDestroy(){Audio?.Dispose();}

        private void OnApplicationQuit() => Save();
    }
}
