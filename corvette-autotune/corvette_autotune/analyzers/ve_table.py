"""VE table correction analyzer.

Per (RPM, MAP) cell:
  - If a wideband AFR is logged, correction_% = (cmd_AFR / wb_AFR - 1) * 100
  - Otherwise, correction_% = mean of STFT+LTFT across both banks.
Then weighted-mean per cell, reject if too few samples or too noisy, clamp.
"""
from __future__ import annotations

from dataclasses import dataclass, field
from typing import Dict, Tuple
import numpy as np
import pandas as pd

from ..config import Config, bin_index
from ..safety import clamp, cell_is_trustworthy


@dataclass
class CellResult:
    correction_pct: float
    samples: int
    sigma_pct: float
    clipped: bool
    accepted: bool


@dataclass
class VEResult:
    table: np.ndarray              # (16, 16) percent corrections
    samples: np.ndarray            # (16, 16) sample counts
    sigma: np.ndarray              # (16, 16) std dev per cell
    accepted: np.ndarray           # (16, 16) bool
    used_wideband: bool
    notes: list = field(default_factory=list)


def _row_correction(df: pd.DataFrame) -> Tuple[pd.Series, bool]:
    """Return (correction_pct_per_row, used_wideband)."""
    if "afr_wb" in df.columns and df["afr_wb"].notna().sum() > 0 and "afr_cmd" in df.columns:
        wb = df["afr_wb"].where(df["afr_wb"] > 5, np.nan)   # plausibility
        cmd = df["afr_cmd"].where(df["afr_cmd"] > 5, np.nan)
        return (cmd / wb - 1.0) * 100.0, True

    bank1 = []
    if "stft_b1" in df.columns: bank1.append(df["stft_b1"])
    if "ltft_b1" in df.columns: bank1.append(df["ltft_b1"])
    bank2 = []
    if "stft_b2" in df.columns: bank2.append(df["stft_b2"])
    if "ltft_b2" in df.columns: bank2.append(df["ltft_b2"])

    bank_totals = []
    if bank1:
        bank_totals.append(sum(bank1))
    if bank2:
        bank_totals.append(sum(bank2))
    if not bank_totals:
        return pd.Series(np.nan, index=df.index), False
    # Mean across whichever banks are present.
    total = sum(bank_totals) / len(bank_totals)
    return total, False


def recommend(df: pd.DataFrame, cfg: Config) -> VEResult:
    rpm_breaks = cfg.ve_rpm_breaks
    map_breaks = cfg.ve_map_breaks
    n_rpm, n_map = len(rpm_breaks), len(map_breaks)

    table = np.zeros((n_rpm, n_map), dtype=float)
    samples = np.zeros((n_rpm, n_map), dtype=int)
    sigma = np.zeros((n_rpm, n_map), dtype=float)
    accepted = np.zeros((n_rpm, n_map), dtype=bool)

    if df.empty:
        return VEResult(table, samples, sigma, accepted, False,
                        notes=["empty dataframe after filtering"])

    correction, used_wb = _row_correction(df)
    df = df.assign(_corr=correction).dropna(subset=["_corr"])

    if df.empty:
        return VEResult(table, samples, sigma, accepted, used_wb,
                        notes=["no rows had a usable AFR / fuel-trim signal"])

    rpm_idx = df["rpm"].apply(lambda v: bin_index(v, rpm_breaks)).to_numpy()
    map_idx = df["map_kpa"].apply(lambda v: bin_index(v, map_breaks)).to_numpy()

    grouped: Dict[Tuple[int, int], list] = {}
    for r, m, c in zip(rpm_idx, map_idx, df["_corr"].to_numpy()):
        grouped.setdefault((int(r), int(m)), []).append(float(c))

    for (r, m), vals in grouped.items():
        arr = np.array(vals, dtype=float)
        n = arr.size
        mu = float(arr.mean())
        sd = float(arr.std(ddof=0))
        samples[r, m] = n
        sigma[r, m] = sd
        if not cell_is_trustworthy(n, sd, cfg.filters):
            continue
        clamped = clamp(mu, cfg.clamps.ve_max)
        # Per-pass step limit (don't recommend a bigger move than this in one pass).
        step = clamp(clamped.value, cfg.clamps.ve_step)
        table[r, m] = step.value
        accepted[r, m] = True

    return VEResult(table, samples, sigma, accepted, used_wb)
