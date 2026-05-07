"""MAF correction analyzer.

Operates on warmed-up cruise data (low MAP, light TPS) where VE error is
assumed to have already been zeroed out. Correction per frequency bin uses
the same row-correction logic as VE: wideband if available, else combined
fuel trims.
"""
from __future__ import annotations

from dataclasses import dataclass, field
from typing import Dict
import numpy as np
import pandas as pd

from ..config import Config, bin_index
from ..safety import clamp, cell_is_trustworthy
from .ve_table import _row_correction


@dataclass
class MAFResult:
    table: np.ndarray              # (n_freq,) percent corrections
    samples: np.ndarray
    sigma: np.ndarray
    accepted: np.ndarray
    used_wideband: bool
    notes: list = field(default_factory=list)


def recommend(df: pd.DataFrame, cfg: Config) -> MAFResult:
    breaks = cfg.maf_freq_breaks
    n = len(breaks)
    table = np.zeros(n, dtype=float)
    samples = np.zeros(n, dtype=int)
    sigma = np.zeros(n, dtype=float)
    accepted = np.zeros(n, dtype=bool)

    notes = []
    if "maf" not in df.columns:
        return MAFResult(table, samples, sigma, accepted, False,
                         notes=["no MAF channel in log"])

    # Cruise-only filter: MAP <= 70 kPa, TPS <= 25%.
    cruise = df.copy()
    if "tps_pct" in cruise.columns:
        cruise = cruise[cruise["tps_pct"] <= 25]
    cruise = cruise[cruise["map_kpa"] <= 70]

    if cruise.empty:
        notes.append("no cruise samples (MAP <= 70 kPa and TPS <= 25%) found")
        return MAFResult(table, samples, sigma, accepted, False, notes=notes)

    correction, used_wb = _row_correction(cruise)
    cruise = cruise.assign(_corr=correction).dropna(subset=["_corr"])
    if cruise.empty:
        notes.append("cruise rows had no usable AFR / fuel-trim signal")
        return MAFResult(table, samples, sigma, accepted, used_wb, notes=notes)

    # MAF column may be Hz or g/s; if max < 100 we assume g/s and skip
    # frequency-binning since the MAF table in HPT is freq-axed.
    maf_max = cruise["maf"].max()
    if maf_max < 100:
        notes.append(
            "MAF column appears to be g/s, not Hz; cannot bin against "
            "frequency table. Re-log with MAF Frequency."
        )
        return MAFResult(table, samples, sigma, accepted, used_wb, notes=notes)

    idx = cruise["maf"].apply(lambda v: bin_index(v, breaks)).to_numpy()
    grouped: Dict[int, list] = {}
    for i, c in zip(idx, cruise["_corr"].to_numpy()):
        grouped.setdefault(int(i), []).append(float(c))

    for i, vals in grouped.items():
        arr = np.array(vals, dtype=float)
        sz = arr.size
        mu = float(arr.mean())
        sd = float(arr.std(ddof=0))
        samples[i] = sz
        sigma[i] = sd
        if not cell_is_trustworthy(sz, sd, cfg.filters):
            continue
        clamped = clamp(mu, cfg.clamps.maf_max)
        step = clamp(clamped.value, cfg.clamps.maf_step)
        table[i] = step.value
        accepted[i] = True

    return MAFResult(table, samples, sigma, accepted, used_wb, notes=notes)
