"""Synthetic VCM-Scanner-style log generator (importable helper)."""
from __future__ import annotations

import numpy as np
import pandas as pd


def make_synthetic_log(
    n: int = 6000,
    ve_error_at: tuple[int, int] = (4000, 60),
    ve_error_pct: float = 8.0,
    bank_delta_pct: float = 0.0,
    inject_kr: bool = False,
    seed: int = 42,
) -> pd.DataFrame:
    """Produce a synthetic VCM Scanner-style log.

    The log starts cold (ECT 70F) and warms to 195F over ~60s, then runs
    steady. RPM and MAP wander through a handful of cells. In one cell
    (`ve_error_at`), the *true* VE is high by `ve_error_pct`%, so the
    closed-loop fuel trims should average ~`ve_error_pct` in that cell.
    """
    rng = np.random.default_rng(seed)
    t = np.arange(n) * 0.1

    ect = np.minimum(195.0, 70.0 + (195.0 - 70.0) * (t / 60.0))
    ect += rng.normal(0, 0.5, n)
    iat = np.full(n, 80.0) + rng.normal(0, 1, n)

    target_rpm, target_map = ve_error_at

    # Build synchronized (RPM, MAP) setpoint pairs so cells are densely populated.
    pairs = [
        (800, 35), (1600, 45), (2400, 60), (3200, 70), (4000, 60),
        (4800, 80), (target_rpm, target_map),
    ]
    block = max(50, n // (len(pairs) * 4))   # ~5s at 10Hz
    rpm_blocks = []
    map_blocks = []
    while len(rpm_blocks) * block < n:
        idx = rng.integers(0, len(pairs))
        rp, mp = pairs[idx]
        rpm_blocks.append(np.full(block, rp, dtype=float))
        map_blocks.append(np.full(block, mp, dtype=float))
    rpm = np.concatenate(rpm_blocks)[:n]
    map_kpa = np.concatenate(map_blocks)[:n]
    rpm += rng.normal(0, 30, n)
    map_kpa += rng.normal(0, 1.5, n)
    rpm[:50] = rng.normal(750, 15, 50)
    map_kpa[:50] = rng.normal(35, 1, 50)

    tps = np.clip((map_kpa - 30) * 1.2, 0, 100) + rng.normal(0, 1, n)
    tps[:50] = 0.0
    vs = np.clip((rpm - 800) / 40, 0, 100)
    vs[:50] = 0.0

    afr_cmd = np.where(map_kpa > 75, 12.8, 14.68) + rng.normal(0, 0.05, n)

    err_pct = np.zeros(n)
    target_rpm, target_map = ve_error_at
    in_cell = (np.abs(rpm - target_rpm) < 200) & (np.abs(map_kpa - target_map) < 5)
    err_pct[in_cell] = ve_error_pct

    base_trim = err_pct + rng.normal(0, 0.5, n)
    stft_b1 = base_trim * 0.4 + rng.normal(0, 0.3, n)
    ltft_b1 = base_trim * 0.6 + rng.normal(0, 0.2, n)
    stft_b2 = base_trim * 0.4 + rng.normal(0, 0.3, n) + bank_delta_pct * 0.4
    ltft_b2 = base_trim * 0.6 + rng.normal(0, 0.2, n) + bank_delta_pct * 0.6

    maf = (rpm * map_kpa) / 600.0
    maf += rng.normal(0, 30, n)

    kr = np.zeros(n)
    if inject_kr:
        kr_cell = (np.abs(rpm - 5000) < 200) & (np.abs(map_kpa - 80) < 5)
        kr[kr_cell] = 2.5 + rng.normal(0, 0.2, kr_cell.sum())

    return pd.DataFrame({
        "Time (s)": t,
        "Engine Speed (RPM)": rpm,
        "Manifold Pressure (kPa)": map_kpa,
        "Mass Air Flow (Hz)": maf,
        "Short Term FT B1 (%)": stft_b1,
        "Long Term FT B1 (%)": ltft_b1,
        "Short Term FT B2 (%)": stft_b2,
        "Long Term FT B2 (%)": ltft_b2,
        "Engine Coolant Temp (F)": ect,
        "Intake Air Temp (F)": iat,
        "Commanded AFR": afr_cmd,
        "Knock Retard (deg)": kr,
        "Throttle Position (%)": tps,
        "Vehicle Speed (mph)": vs,
    })
