using System;
using System.Collections.Generic;

namespace DefenceWeb.Simulation
{
    public sealed class SpawnEntry
    {
        public int Group;
        public int Member;
        public int Size;
        public Front Front;
        public double Lane;
        public bool Boss;
        public bool Siege;
        public bool Ranged;
        public byte Role;
        public double Delay;
    }

    /// <summary>웨이브 시작 시 한 번만 만드는 출현 계획. 웹 wave-spawns.js.</summary>
    public static class WaveSpawns
    {
        public static List<SpawnEntry> Plan(WaveDef wave, RandomSource random)
        {
            int groups = (int)Math.Ceiling(wave.Count / (double)GameConfig.SpawnGroup.MaxSize);
            int baseSize = wave.Count / groups;
            int extra = wave.Count % groups;
            var plan = new List<SpawnEntry>();
            var starts = new List<int>();
            for (int group = 0; group < groups; group++)
            {
                int size = baseSize + (group < extra ? 1 : 0);
                double lane = 7 + random() * 10;
                starts.Add(plan.Count);
                for (int member = 0; member < size; member++)
                {
                    plan.Add(new SpawnEntry
                    {
                        Group = group,
                        Member = member,
                        Size = size,
                        Front = wave.Fronts[group % wave.Fronts.Length],
                        Lane = lane + (member - (size - 1) / 2d) * GameConfig.SpawnGroup.LaneSpacing,
                        Delay = member == size - 1 ? wave.GroupGap : GameConfig.SpawnGroup.MemberInterval,
                    });
                }
            }

            // 공성병은 그룹마다 고르게, 각 그룹 선두 뒤에 둔다.
            for (int k = 0; k < wave.SiegeCount; k++)
            {
                int group = (int)Math.Floor((k + .5) * groups / wave.SiegeCount);
                plan[starts[group] + 1].Siege = true;
            }

            // 원거리 할당은 공성 자리와 겹치지 않고, 그룹 선두는 일반 병사로 남긴다.
            var rangedSlots = plan.FindAll(p => !p.Siege && (wave.StaggerRanged ? p.Member == p.Size - 1 : p.Member > 0));
            for (int k = 0; k < wave.RangedCount; k++)
                rangedSlots[(int)Math.Floor((k + .5) * rangedSlots.Count / wave.RangedCount)].Ranged = true;

            // Replace ordinary spawns; keep existing quotas and wave size.
            for(byte role=1;role<=4;role++)
            {
                var slots=plan.FindAll(p=>!p.Siege&&!p.Ranged&&p.Role==0&&(role!=1||p.Member>0));
                int count=Math.Min(wave.Roles[role],slots.Count);
                for(int k=0;k<count;k++) slots[(int)Math.Floor((k+.5)*slots.Count/count)].Role=role;
            }
            if (wave.StaggerRanged)
            {
                for (int i = 1; i < plan.Count; i++)
                    if (plan[i].Ranged) plan[i - 1].Delay = GameConfig.SpawnGroup.RangedDelay;
            }

            if (wave.Boss)
            {
                plan.Add(new SpawnEntry
                {
                    Group = groups,
                    Member = 0,
                    Size = 1,
                    Front = wave.Fronts[0],
                    Lane = 12,
                    Boss = true,
                    Delay = wave.GroupGap,
                });
            }
            return plan;
        }
    }
}
