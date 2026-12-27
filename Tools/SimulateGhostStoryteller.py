"""离线推演幽灵的据点刷新频率。无游戏依赖，参数见 docs/design/ghost-storyteller.md。"""

import argparse
from bisect import bisect_right
from collections import Counter
from functools import lru_cache
from math import isfinite
from random import Random
from statistics import mean

GROUPS = (
    ("relay", "transfer", "archives"),
    ("dispatch",),
    ("refit",),
    ("array",),
    ("range",),
    ("compute", "blueprint"),
)
VAULT = "vault"
TOP = (*GROUPS[-1], VAULT)
ARCHIVES = (*GROUPS[0], *GROUPS[1])
# 家园威胁点数 → 各档百分比，前六列与 GROUPS 对齐，最后一列单独判定。
CURVE = {
    500:   (80, 20,  0,  0,  0,  0, 0),
    1500:  (45, 25, 30,  0,  0,  0, 0),
    3000:  (30, 20, 30, 20,  0,  0, 0),
    4500:  (20, 15, 25, 25, 15,  0, 0),
    6000:  (15, 15, 20, 20, 15, 15, 0),
    8000:  (10, 10, 15, 20, 20, 22, 3),
    10000: (10, 10, 15, 15, 15, 30, 5),
}
KNOTS = tuple(sorted(CURVE))
assert all(len(row) == len(GROUPS) + 1 and sum(row) == 100 for row in CURVE.values())
YEAR = 60
YEARS = 12
SCENARIOS = ("ghost", "ghost-skip", "ordinary", "ordinary-skip", "left-behind")


@lru_cache(maxsize=2048)
def probabilities(points, vault_percent=5):
    """完整候选百分比。改变封存库峰值时，只在同级常规档和封存库间转移概率。"""
    if not isfinite(points) or points < 0:
        raise ValueError("威胁点数必须是非负有限数值")
    if vault_percent not in (3, 5, 8):
        raise ValueError("封存库峰值应为 3、5 或 8")
    p = min(max(points, KNOTS[0]), KNOTS[-1])
    i = min(bisect_right(KNOTS, p), len(KNOTS) - 1)
    low, high = KNOTS[i - 1:i + 1]
    f = (p - low) / (high - low)
    row = [a + (b - a) * f for a, b in zip(CURVE[low], CURVE[high])]
    rare = row[-1] * vault_percent / 5
    return (*row[:-2], row[-2] + row[-1] - rare, rare)


def choose(rng, day, placed, previous, active, dry, ready, refit_seen,
           left_behind, vault_after, points, vault_percent=5, vault_available=True):
    if not ready and not placed:
        return rng.choice(GROUPS[0])
    if ready and not left_behind and not refit_seen:
        return "refit"

    row = probabilities(points, vault_percent)
    if not ready and (placed < 3 or dry >= 2):
        row = CURVE[500]
    if (row[-1] and vault_available and VAULT not in active and previous not in TOP
            and day >= vault_after and rng.random() < row[-1] / 100):
        return VAULT

    pools, chances = [], []
    for group, weight in zip(GROUPS, row[:-1]):
        if not weight or (previous in TOP and group == GROUPS[-1]):
            continue
        pool = [site for site in group if site not in active and site != previous]
        if pool:
            pools.append(pool)
            chances.append(weight)
    if not pools:
        return None
    return rng.choice(rng.choices(pools, weights=chances)[0])


def example_points(profile, day):
    """仅用于压力测试的合成输入，实机应直接传入家园的实时数值。"""
    if profile == "slow":
        return min(3000, 500 + 2500 * day / 180)
    if profile == "fast":
        return min(8000, 500 + 7500 * day / 60)
    if profile == "loss":
        return 8000 if day <= 120 else 1500
    raise ValueError(profile)


def simulate(scenario, runs, vault_percent=5, points=None, profile=None):
    if profile is None and points is None:
        points = 6000
    rng = Random(20261226 + SCENARIOS.index(scenario))
    skip = scenario.endswith("-skip")
    left_behind = scenario == "left-behind"
    if scenario.startswith("ordinary"):
        first, gap, lifetime, limit = 10, (12, 18), (12, 20), 2
    else:
        first, gap, lifetime, limit = 5, (5, 8), (15, 25), 4
    hist = [Counter() for _ in range(4)]
    by_three = by_five = 0
    third, fourth = [], []

    for _ in range(runs):
        active = {}
        day = first
        previous = None
        placed = dry = 0
        ready_day = 0 if left_behind else YEARS * YEAR + 1
        refit_seen = False
        vault_after = 0
        first_vault = YEARS * YEAR + 1
        while day <= YEARS * YEAR:
            active = {k: v for k, v in active.items() if v > day}
            if len(active) >= limit:
                day += 1
                continue
            current = example_points(profile, day) if profile else points
            site = choose(rng, day, placed, previous, active, dry, day >= ready_day,
                          refit_seen, left_behind, vault_after, current, vault_percent)
            if site is None:
                day += 1
                continue
            assert site not in active and site != previous
            assert not (site in TOP and previous in TOP)
            assert left_behind or placed >= 3 or site in ARCHIVES
            assert site not in TOP or current > 4500
            if site == VAULT:
                assert day >= vault_after and current > 6000
                vault_after = day + 90
                first_vault = min(first_vault, day)
            refit_seen |= site == "refit"
            hist[min((day - 1) // YEAR, 3)][site] += 1
            placed += 1
            dry = 0 if site in ARCHIVES else dry + 1
            previous = site
            if placed == 3:
                third.append(day)
                if not skip and not left_behind:
                    # 仅用于模拟积极探索的普通开局。实际资格须读取游戏状态。
                    ready_day = day + 3
            if placed == 4:
                fourth.append(day)
                assert skip or left_behind or site == "refit"
            active[site] = day + (rng.randint(*lifetime) if skip else 3)
            day += rng.randint(*gap)
        by_three += first_vault <= YEAR * 3
        by_five += first_vault <= YEAR * 5

    print(f"{scenario}  每组 {runs} 局  威胁 {profile or points}  封存库峰值 {vault_percent}%")
    print("年  总量  2k  4k  7k  11k  15k  常规20k  封存库  20k合计")
    for idx, counts in enumerate(hist):
        periods = runs * (YEARS - 3 if idx == 3 else 1)
        rates = [sum(counts[k] for k in group) / periods for group in (*GROUPS, (VAULT,))]
        values = (sum(rates), *rates, sum(rates[-2:]))
        print(("1", "2", "3", "4–12")[idx], *[f"{x:.4f}" for x in values])
    print(f"第三、第五年末已见封存库 {by_three / runs:.2%} {by_five / runs:.2%}")
    for k, days in enumerate((third, fourth), 3):
        print(f"第 {k} 条情报出现日 {min(days)}～{max(days)}，平均 {mean(days):.2f}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--runs", type=int, default=10_000)
    parser.add_argument("--vault", type=int, choices=(3, 5, 8), default=5)
    parser.add_argument("--scenario", choices=SCENARIOS)
    source = parser.add_mutually_exclusive_group()
    source.add_argument("--points", type=float, help="固定家园威胁点数，默认 6000")
    source.add_argument("--profile", choices=("slow", "fast", "loss"), help="模拟发展或战损")
    args = parser.parse_args()
    if args.runs < 1:
        parser.error("--runs 必须大于零")
    if args.points is not None and (not isfinite(args.points) or args.points < 0):
        parser.error("--points 必须是非负有限数值")
    for case in ([args.scenario] if args.scenario else SCENARIOS):
        simulate(case, args.runs, args.vault, args.points, args.profile)
