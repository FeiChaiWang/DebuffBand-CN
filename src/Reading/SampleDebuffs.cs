using System;
using System.Collections.Generic;
using System.Linq;

namespace DebuffBand.Reading;

/// <summary>デバフが付いていなくても見た目を確かめられるように、決まった順番で付けて消す見本。</summary>
internal sealed class SampleDebuffs
{
    private const uint Nobody = 0xE0000000;
    private const double Never = double.MaxValue;

    /// <summary>ゲーム画面に出す見本。</summary>
    public static readonly SampleDebuffs Field = new(
        20,
        (18, 0.5, 13f, 0, Never, 8.0),
        (202, 2.0, 12f, 2, 6.5, Never),
        (14, 3.7, 5.6f, 0, Never, Never),
        (1769, 5.4, 9f, 0, Never, Never),
        (17, 10.6, 5f, 0, Never, Never),
        (9, 11.5, 6f, 0, Never, Never));

    /// <summary>設定画面の上に出す見本。</summary>
    public static readonly SampleDebuffs Stage = new(
        9.8,
        (18, 0.4, 7.4f, 0, Never, Never),
        (1769, 1.7, 5.2f, 0, Never, Never));

    /// <summary>2つでは入りきらない大きさのときに、設定画面の上に出す見本。</summary>
    public static readonly SampleDebuffs StageOne = new(Stage.LoopSeconds, (1769, 0.4, 6.5f, 0, Never, Never));

    /// <summary>
    /// 压力测试见本（v1.3.3，v1.5.0 起随机化）: 每次从游戏数据里随机抽负面 5 个 + 正面 3 个，
    /// 长短文字都有，错峰入场、带堆叠与刷新。/dband test 每开一次换一批。
    /// </summary>
    public static SampleDebuffs Stress(DebuffBook book)
    {
        var rng = new Random(Environment.TickCount);

        (uint Id, int MaxStacks)[] Pick(bool isBuff, int count)
        {
            var pool = book.All
                .Where(i => i.IsBuff == isBuff && !i.IsWithheld && i.Icon != 0 && !string.IsNullOrEmpty(i.Effect))
                .Select(i => (i.Id, i.MaxStacks))
                .ToArray();
            // Fisher-Yates 洗牌后取前 count 个。
            for (var i = pool.Length - 1; i > 0; i--)
            {
                var j = rng.Next(i + 1);
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }

            return pool[..Math.Min(count, pool.Length)];
        }

        var picks = Pick(false, 5).Concat(Pick(true, 3)).ToArray();

        var script = new List<(uint Id, double Born, float Seconds, int Stacks, double StackAt, double AgainAt)>();
        double last = 0;
        for (var i = 0; i < picks.Length; i++)
        {
            var born = 0.8 + (i * 1.6);
            var seconds = 6f + ((float)rng.NextDouble() * 8f);
            var stacks = picks[i].MaxStacks > 1 ? 2 : 0;
            var stackAt = stacks > 0 && (i % 2 == 0) ? born + (seconds * 0.4) : Never;
            var againAt = (i % 3 == 1) ? born + (seconds * 0.55) : Never;
            script.Add((picks[i].Id, born, seconds, stacks, stackAt, againAt));
            last = Math.Max(last, born + seconds);
        }

        return new SampleDebuffs(last + 2.5, [.. script]);
    }

    // 番号、付く時刻、秒数、スタック数、スタックが1つ増える時刻、付け直される時刻。
    private readonly (uint Id, double Born, float Seconds, int Stacks, double StackAt, double AgainAt)[] script;

    private SampleDebuffs(double loopSeconds, params (uint Id, double Born, float Seconds, int Stacks, double StackAt, double AgainAt)[] script)
    {
        LoopSeconds = loopSeconds;
        this.script = script;
    }

    /// <summary>この秒数でくり返す。</summary>
    public double LoopSeconds { get; }

    /// <summary>始めてから seconds 秒の時点で付いているもの。</summary>
    public ReadOnlySpan<SeenDebuff> At(double seconds, SeenDebuff[] buffer)
    {
        var t = seconds % LoopSeconds;
        var count = 0;
        foreach (var (id, born, length, stacks, stackAt, againAt) in script)
        {
            var from = t >= againAt && againAt < born + length ? againAt : born;
            var left = length - (t - from);
            if (t < born || left <= 0) continue;
            var now = stacks + (t >= stackAt ? 1 : 0);
            buffer[count++] = new SeenDebuff(id, Nobody, (float)left, now, now);
        }

        return buffer.AsSpan(0, count);
    }

    /// <summary>位置を決めるときに出す、動かない見本。</summary>
    public static void FillStill(DebuffTracker tracker, double nowMs)
    {
        tracker.Clear();
        tracker.Update([new(18, Nobody, 13f, 0, 0), new(202, Nobody, 12f, 2, 2), new(1769, Nobody, 9f, 0, 0)], nowMs - 60_000);
        tracker.Update(Still, nowMs);
    }

    /// <summary>上の見本の、今の様子。いつまでも変わらない。</summary>
    public static readonly SeenDebuff[] Still = [new(18, Nobody, 8f, 0, 0), new(202, Nobody, 6f, 2, 2), new(1769, Nobody, 7f, 0, 0)];
}
