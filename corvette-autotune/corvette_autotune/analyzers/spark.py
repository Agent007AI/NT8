"""Spark-advance trim analyzer. Retard only - never recommends adding advance.

Per (RPM, MAP) cell: if mean KR > kr_warn, recommend retarding by mean(KR)
clamped to spark_step_retard. Cells with no KR get 0.
"""
from __future__ import annotations

from dataclasses import dataclass, field
from typing import Dict, Tuple
import numpy as np
import pandas as pd

from ..config import Config, bin_index
from ..safety import clamp


@dataclass
class SparkResult:
    table: np.ndarray              # (n_rpm, n_map) degrees, <= 0
    mean_kr: np.ndarray            # mean KR observed per cell
    samples: np.ndarray
    hot_cells: list                # [(rpm_bin, map_bin, mean_kr)] for KR >= kr_hard
    notes: list = field(default_factory=list)


def recommend(df: pd.DataFrame, cfg: Config) -> SparkResult:
    rpm_breaks = cfg.ve_rpm_breaks
    map_breaks = cfg.ve_map_breaks
    n_rpm, n_map = len(rpm_breaks), len(map_breaks)
    table = np.zeros((n_rpm, n_map), dtype=float)
    mean_kr = np.zeros((n_rpm, n_map), dtype=float)
    samples = np.zeros((n_rpm, n_map), dtype=int)
    hot = []
    notes = []

    if "kr_deg" not in df.columns or df["kr_deg"].notna().sum() == 0:
        notes.append("no KR channel; no spark recommendations made")
        return SparkResult(table, mean_kr, samples, hot, notes=notes)

    rpm_idx = df["rpm"].apply(lambda v: bin_index(v, rpm_breaks)).to_numpy()
    map_idx = df["map_kpa"].apply(lambda v: bin_index(v, map_breaks)).to_numpy()
    kr = df["kr_deg"].fillna(0).to_numpy()

    grouped: Dict[Tuple[int, int], list] = {}
    for r, m, k in zip(rpm_idx, map_idx, kr):
        grouped.setdefault((int(r), int(m)), []).append(float(k))

    f = cfg.filters
    for (r, m), vals in grouped.items():
        arr = np.array(vals)
        samples[r, m] = arr.size
        mean = float(arr.mean())
        mean_kr[r, m] = mean
        if mean < f.kr_warn_deg:
            continue
        # Negative degrees = retard. Use mean KR as retard amount.
        retard = -clamp(mean, cfg.clamps.spark_step_retard).value
        table[r, m] = retard
        if mean >= f.kr_hard_deg:
            hot.append((int(r), int(m), mean))

    return SparkResult(table, mean_kr, samples, hot, notes=notes)
