"""Safety filters and clamps. Anything that decides whether a row/cell is
trustworthy lives here."""
from __future__ import annotations

from dataclasses import dataclass
from typing import Tuple
import numpy as np
import pandas as pd

from .config import Filters


@dataclass
class ClampResult:
    value: float
    clipped: bool


def clamp(value: float, limit: float) -> ClampResult:
    """Symmetric clamp to +/- limit."""
    if not np.isfinite(value):
        return ClampResult(0.0, True)
    if value > limit:
        return ClampResult(limit, True)
    if value < -limit:
        return ClampResult(-limit, True)
    return ClampResult(float(value), False)


def warmup_filter(df: pd.DataFrame, f: Filters) -> pd.DataFrame:
    """Keep rows where engine is warm and post-start time exceeded."""
    if df.empty:
        return df
    keep = pd.Series(True, index=df.index)
    if "ect_f" in df.columns:
        keep &= df["ect_f"] >= f.ect_min_f
    if "iat_f" in df.columns:
        keep &= df["iat_f"] <= f.iat_max_f
    if "time_s" in df.columns:
        # Find the first time the engine is actually running (RPM > 400).
        running = df["rpm"] > 400
        if running.any():
            t0 = df.loc[running, "time_s"].iloc[0]
            keep &= df["time_s"] >= t0 + f.post_start_min_s
    return df.loc[keep].reset_index(drop=True)


def transient_filter(df: pd.DataFrame, f: Filters) -> pd.DataFrame:
    """Drop rows mid-transient (steep MAP or TPS slope)."""
    if df.empty or "time_s" not in df.columns:
        return df
    dt = df["time_s"].diff().replace(0, np.nan)
    keep = pd.Series(True, index=df.index)
    if "map_kpa" in df.columns:
        dmap = df["map_kpa"].diff() / dt
        keep &= dmap.abs().fillna(0) <= f.map_rate_max
    if "tps_pct" in df.columns:
        dtps = df["tps_pct"].diff() / dt
        keep &= dtps.abs().fillna(0) <= f.tps_rate_max
    return df.loc[keep].reset_index(drop=True)


def bank_imbalance(df: pd.DataFrame, f: Filters) -> Tuple[float, bool]:
    """Return (mean LTFT B1 - B2, flagged?)."""
    if "ltft_b1" not in df.columns or "ltft_b2" not in df.columns:
        return 0.0, False
    delta = float((df["ltft_b1"] - df["ltft_b2"]).mean())
    return delta, abs(delta) > f.bank_imbalance_pct


def cell_is_trustworthy(samples: int, sigma_pct: float, f: Filters) -> bool:
    return samples >= f.min_samples_per_cell and sigma_pct <= f.cell_sigma_max_pct
