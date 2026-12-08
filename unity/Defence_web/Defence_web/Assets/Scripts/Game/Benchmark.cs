using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using DefenceWeb.Simulation;
using UnityEngine;

namespace DefenceWeb.Game
{
    /// <summary>
    /// 적 N마리 지속 부하 성능 측정. 웹 benchmark.js(BattleFixture·Measurements)와 같은 조건이다.
    /// 2초 예열 후 20초 동안 프레임 시간과 Tick 시간을 모은다. 저장은 하지 않는다.
    /// </summary>
    public sealed class Benchmark
    {
        public const float WarmupSeconds = 2;
        public const float MeasureSeconds = 20;

        public readonly BattleFixture Fixture;
        public readonly int Target;
        private readonly List<double> _frames = new List<double>(4096);
        private readonly List<double> _ticks = new List<double>(4096);
        private readonly Stopwatch _watch = new Stopwatch();
        private float _elapsed;
        private int _activeMin = int.MaxValue;
        private int _activeMax;
        private double _droppedSeconds;
        public void RecordDroppedTime(double seconds) { _droppedSeconds+=Math.Max(0,seconds); }

        public Benchmark(int target)
        {
            Target = target;
            Fixture = new BattleFixture(BattleFixture.Scenario.Splash, BattleFixture.DefaultSeed, target);
        }

        public bool Done => _elapsed >= WarmupSeconds + MeasureSeconds;

        public float Progress => Mathf.Clamp01(_elapsed / (WarmupSeconds + MeasureSeconds));

        public void Frame(float seconds, int active)
        {
            _elapsed += seconds;
            if (_elapsed < WarmupSeconds) return;
            _frames.Add(seconds * 1000);
            _activeMin = Math.Min(_activeMin, active);
            _activeMax = Math.Max(_activeMax, active);
        }

        public void Tick()
        {
            _watch.Restart();
            Fixture.Tick();
            _watch.Stop();
            if (_elapsed >= WarmupSeconds) _ticks.Add(_watch.Elapsed.TotalMilliseconds);
        }

        [Serializable]
        public sealed class Report
        {
            public int Target;
            public int Frames;
            public double AverageFps;
            public double FrameP50, FrameP95, FrameP99, FrameMax;
            public double TickP50, TickP95, TickMax;
            public double Over33;
            public int ActiveMin, ActiveMax;
            public string Device;
            public string Quality, UnityVersion, RecordedUtc;
            public double DroppedSeconds;
            public int VSync, TargetFrameRate;

            public string Summary =>
                $"적 {Target}마리 · 평균 {AverageFps:0.0}FPS · 프레임 p95 {FrameP95:0.0}ms · Tick p95 {TickP95:0.00}ms · 33ms 초과 {Over33 * 100:0.0}%";

            public override string ToString()
            {
                var sb = new StringBuilder();
                sb.AppendLine(Summary);
                sb.AppendLine($"frames={Frames} p50={FrameP50:0.00} p95={FrameP95:0.00} p99={FrameP99:0.00} max={FrameMax:0.00} ms");
                sb.AppendLine($"tick p50={TickP50:0.000} p95={TickP95:0.000} max={TickMax:0.000} ms · active {ActiveMin}..{ActiveMax}");
                sb.AppendLine($"quality={Quality} vsync={VSync} targetFPS={TargetFrameRate} dropped simulation time={DroppedSeconds:0.000}s · Unity {UnityVersion}");
                sb.Append(Device);
                return sb.ToString();
            }
        }

        private static double Percentile(List<double> sorted, double p) =>
            sorted.Count == 0 ? 0 : sorted[Math.Max(0, (int)Math.Ceiling(sorted.Count * p) - 1)];

        public Report Finish()
        {
            _frames.Sort();
            _ticks.Sort();
            double sum = 0;
            int over = 0;
            foreach (double f in _frames)
            {
                sum += f;
                if (f > 1000 / 30.0) over++;
            }
            return new Report
            {
                Target = Target,
                Frames = _frames.Count,
                AverageFps = _frames.Count > 0 ? 1000 / (sum / _frames.Count) : 0,
                FrameP50 = Percentile(_frames, .5),
                FrameP95 = Percentile(_frames, .95),
                FrameP99 = Percentile(_frames, .99),
                FrameMax = _frames.Count > 0 ? _frames[_frames.Count - 1] : 0,
                TickP50 = Percentile(_ticks, .5),
                TickP95 = Percentile(_ticks, .95),
                TickMax = _ticks.Count > 0 ? _ticks[_ticks.Count - 1] : 0,
                Over33 = _frames.Count > 0 ? over / (double)_frames.Count : 0,
                ActiveMin = _activeMin == int.MaxValue ? 0 : _activeMin,
                ActiveMax = _activeMax,
                Device = $"{SystemInfo.deviceModel} · {SystemInfo.processorType} · {SystemInfo.graphicsDeviceName} · {Screen.width}x{Screen.height} · {Application.platform}",
                Quality=QualitySettings.names[QualitySettings.GetQualityLevel()], VSync=QualitySettings.vSyncCount,
                TargetFrameRate=Application.targetFrameRate, UnityVersion=Application.unityVersion,
                RecordedUtc=DateTime.UtcNow.ToString("O"), DroppedSeconds=_droppedSeconds,
            };
        }

        public static string SaveReport(Report report)
        {
            string folder=Path.Combine(Application.persistentDataPath,"benchmarks");Directory.CreateDirectory(folder);
            string path=Path.Combine(folder,DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff")+"-"+report.Target+".json");
            File.WriteAllText(path,JsonUtility.ToJson(report,true));return path;
        }
    }
}
