"""Idle airflow / IAC analyzer.

Looks at samples with TPS == 0 (or near zero) and VS ~ 0, grouped by ECT band.
Reports mean RPM error vs target (~775 LS7) and the mean MAF, so the user
can hand-correct commanded idle airflow.
"""
from __future__ import annotations

from dataclasses import dataclass, field
from typing import Dict
import numpy as np
import pandas as pd

from ..config import Config, bin_index


IDLE_TARGET_RPM = 775     # LS7 stock idle target (nominal)


@dataclass
class IdleBand:
    ect_low_f: float
    ect_high_f: float
    mean_rpm: float
    mean_maf: float
    samples: int
    rpm_error: float          # observed - target
    suggested_correction_pct: float


@dataclass
class IdleResult:
    bands: list                 # list of IdleBand
    notes: list = field(default_factory=list)


def recommend(df: pd.DataFrame, cfg: Config) -> IdleResult:
    notes = []
    bands = []

    if "tps_pct" not in df.columns:
        notes.append("no TPS channel; idle analysis skipped")
        return IdleResult(bands, notes=notes)

    idle_df = df[df["tps_pct"] <= 1.0]
    if "vs_mph" in idle_df.columns:
        idle_df = idle_df[idle_df["vs_mph"] <= 1.0]
    idle_df = idle_df[idle_df["rpm"].between(400, 1500)]

    if idle_df.empty:
        notes.append("no idle samples found (TPS<=1, VS<=1, 400<RPM<1500)")
        return IdleResult(bands, notes=notes)

    if "ect_f" not in idle_df.columns:
        # Single band, "unknown ECT".
        mean_rpm = float(idle_df["rpm"].mean())
        mean_maf = float(idle_df["maf"].mean()) if "maf" in idle_df.columns else float("nan")
        err = mean_rpm - IDLE_TARGET_RPM
        bands.append(IdleBand(
            ect_low_f=float("nan"), ect_high_f=float("nan"),
            mean_rpm=mean_rpm, mean_maf=mean_maf,
            samples=int(len(idle_df)), rpm_error=err,
            suggested_correction_pct=_correction_from_rpm_error(err, cfg),
        ))
        return IdleResult(bands, notes=notes)

    breaks = cfg.idle_ect_breaks
    grouped: Dict[int, list] = {}
    for ect, rpm, maf in zip(
        idle_df["ect_f"].to_numpy(),
        idle_df["rpm"].to_numpy(),
        idle_df["maf"].to_numpy() if "maf" in idle_df.columns else [np.nan] * len(idle_df),
    ):
        grouped.setdefault(bin_index(float(ect), breaks), []).append((rpm, maf, ect))

    for i, rows in sorted(grouped.items()):
        rpms = np.array([r[0] for r in rows])
        mafs = np.array([r[1] for r in rows])
        ect_low = breaks[i]
        ect_high = breaks[i + 1] if i + 1 < len(breaks) else 250
        mean_rpm = float(rpms.mean())
        mean_maf = float(np.nanmean(mafs)) if mafs.size else float("nan")
        err = mean_rpm - IDLE_TARGET_RPM
        bands.append(IdleBand(
            ect_low_f=float(ect_low), ect_high_f=float(ect_high),
            mean_rpm=mean_rpm, mean_maf=mean_maf,
            samples=int(rpms.size), rpm_error=err,
            suggested_correction_pct=_correction_from_rpm_error(err, cfg),
        ))

    return IdleResult(bands, notes=notes)


def _correction_from_rpm_error(err: float, cfg: Config) -> float:
    """Map RPM error to a tentative airflow correction percent.

    Heuristic: ~1% airflow ~ ~25 RPM at hot idle. Negative RPM error (low idle)
    means we need MORE airflow, so the correction is positive.
    """
    pct = -err / 25.0
    return max(-cfg.clamps.idle_max_pct, min(cfg.clamps.idle_max_pct, pct))
