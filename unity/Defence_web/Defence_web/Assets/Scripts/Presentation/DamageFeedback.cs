using System;
using DefenceWeb.Simulation;

namespace DefenceWeb.Presentation
{
    /// <summary>
    /// 피격 체력바·피해 숫자 표시 모델(고정 크기 풀). 웹 damage-feedback.js의 DamageFeedback.
    /// 시뮬레이션의 DamageFeed를 읽어 비우기만 하며, 전투 결과를 바꾸지 않는다.
    /// </summary>
    public sealed class DamageFeedback
    {
        public const int BarCapacity = 64;
        public const int NumberCapacity = 32;
        public const double BarSeconds = 2.5;
        public const double TrailSeconds = .3;
        public const double MergeSeconds = .16;
        public const double NumberSeconds = .85;

        public sealed class Bar
        {
            public bool Active;
            public int Id;
            public uint Generation;
            public double Ratio = 1;
            public double TrailFrom = 1;
            public double HitAt;
            public double X;
            public double Z;
            public bool Boss;
        }

        public sealed class Number
        {
            public bool Active;
            public int Id;
            public uint Generation;
            public double Born;
            public double EventStart;
            public double Amount;
            public double X;
            public double Z;
            public bool Boss;
        }

        public readonly Bar[] Bars = new Bar[BarCapacity];
        public readonly Number[] Numbers = new Number[NumberCapacity];
        public bool NumbersEnabled { get; private set; } = true;
        public int OmittedNumbers;
        public int PeakBars;
        public int PeakNumbers;

        public readonly FeedbackTuning Settings;

        public DamageFeedback(FeedbackTuning settings = null)
        {
            Settings = settings ?? new FeedbackTuning(); Settings.Validate();
            for (int i = 0; i < Bars.Length; i++) Bars[i] = new Bar();
            for (int i = 0; i < Numbers.Length; i++) Numbers[i] = new Number();
        }

        /// <summary>남은 체력 앞을 따라가는 노란 꼬리 비율. 0.3초 동안 따라잡는다.</summary>
        public static double TrailRatio(Bar bar, double now, double seconds = TrailSeconds)
        {
            double t = Math.Max(0, Math.Min(1, (now - bar.HitAt) / seconds));
            return bar.Ratio + (bar.TrailFrom - bar.Ratio) * (1 - t);
        }

        public void SetNumbersEnabled(bool enabled)
        {
            NumbersEnabled = enabled;
            if (!enabled)
                foreach (var n in Numbers) n.Active = false;
        }

        public void Update(Kingdom sim, double now)
        {
            var u = sim.Units;
            foreach (var b in Bars)
                if (b.Active && (u.Active[b.Id] == 0 || u.Generation[b.Id] != b.Generation || now - b.HitAt > Settings.BarSeconds)) b.Active = false;
            foreach (var n in Numbers)
                if (n.Active && now - n.Born >= Settings.NumberSeconds) n.Active = false;

            var feed = sim.DamageFeed;
            while (feed.TryDequeue(out var e))
            {
                if (e.Hp > 0 && u.Active[e.Id] != 0 && u.Generation[e.Id] == e.Generation)
                {
                    Bar bar = null, free = null, oldest = Bars[0];
                    foreach (var b in Bars)
                    {
                        if (b.Active && b.Id == e.Id && b.Generation == e.Generation)
                        {
                            bar = b;
                            break;
                        }
                        if (!b.Active) free = b;
                        if (b.HitAt < oldest.HitAt) oldest = b;
                    }
                    if (bar != null) bar.TrailFrom = TrailRatio(bar, now, Settings.TrailSeconds);
                    else
                    {
                        bar = free ?? oldest;
                        bar.TrailFrom = Math.Min(1, (e.Hp + e.Amount) / e.MaxHp);
                    }
                    bar.Active = true;
                    bar.Id = e.Id;
                    bar.Generation = e.Generation;
                    bar.Ratio = Math.Max(0, e.Hp / e.MaxHp);
                    bar.HitAt = now;
                    bar.Boss = e.Boss;
                }
                if (NumbersEnabled)
                {
                    Number number = null, free = null;
                    foreach (var n in Numbers)
                    {
                        if (n.Active && n.Id == e.Id && n.Generation == e.Generation && e.Time - n.EventStart <= Settings.MergeSeconds && e.Time >= n.EventStart)
                        {
                            number = n;
                            break;
                        }
                        if (!n.Active) free = n;
                    }
                    if (number != null) number.Amount += e.Amount;
                    else if (free != null)
                    {
                        number = free;
                        number.Active = true;
                        number.Id = e.Id;
                        number.Generation = e.Generation;
                        number.Born = now;
                        number.EventStart = e.Time;
                        number.Amount = e.Amount;
                        number.X = e.X;
                        number.Z = e.Z;
                        number.Boss = e.Boss;
                    }
                    else OmittedNumbers++;
                }
            }

            int bars = 0, numbers = 0;
            foreach (var b in Bars)
            {
                if (!b.Active) continue;
                if (u.Active[b.Id] == 0 || u.Generation[b.Id] != b.Generation)
                {
                    b.Active = false;
                    continue;
                }
                b.X = u.X[b.Id];
                b.Z = u.Z[b.Id];
                b.Ratio = Math.Max(0, Math.Min(1, u.Hp[b.Id] / u.MaxHp[b.Id]));
                bars++;
            }
            foreach (var n in Numbers)
                if (n.Active) numbers++;
            PeakBars = Math.Max(PeakBars, bars);
            PeakNumbers = Math.Max(PeakNumbers, numbers);
        }

        public void Clear()
        {
            foreach (var b in Bars) b.Active = false;
            foreach (var n in Numbers) n.Active = false;
        }

        public int ActiveBars
        {
            get
            {
                int count = 0;
                foreach (var b in Bars)
                    if (b.Active) count++;
                return count;
            }
        }

        public int ActiveNumbers
        {
            get
            {
                int count = 0;
                foreach (var n in Numbers)
                    if (n.Active) count++;
                return count;
            }
        }
    }

    /// <summary>웹 combat-effects.js의 연출 시간 함수(전투 결과와 무관).</summary>
    public static class CombatTiming
    {
        public const double HitSeconds = .18;
        public const double RecoilSeconds = .26;

        /// <summary>피격 직후 1에서 0으로 줄어드는 반짝임 세기.</summary>
        public static double HitStrength(double time, double lastHit) => Math.Max(0, Math.Min(1, 1 - (time - lastHit) / HitSeconds));

        /// <summary>대포 포신 반동 거리.</summary>
        public static double RecoilDistance(double elapsed) =>
            elapsed >= 0 && elapsed < RecoilSeconds
                ? .22 * Math.Sin(Math.PI * Math.Min(1, elapsed / .045) / 2) * Math.Max(0, 1 - elapsed / RecoilSeconds)
                : 0;
    }
}
