"""Tip-in / decel transient fuel analyzer.

Detects rapid TPS positive transitions (>15%/s) and rapid releases
(<-15%/s), then averages STFT in the 1.0s window following each event.
Positive STFT after a tip-in => lean => add transient fuel.
"""
from __future__ import annotations

from dataclasses import dataclass, field
import numpy as np
import pandas as pd

from ..config import Config


@dataclass
class TransientResult:
    tip_in_count: int
    tip_in_mean_stft: float
    tip_in_correction_pct: float
    decel_count: int
    decel_mean_stft: float
    decel_correction_pct: float
    notes: list = field(default_factory=list)


def recommend(df: pd.DataFrame, cfg: Config) -> TransientResult:
    notes = []
    if "tps_pct" not in df.columns or "time_s" not in df.columns:
        notes.append("no TPS or time channel; transient analysis skipped")
        return TransientResult(0, 0.0, 0.0, 0, 0.0, 0.0, notes=notes)

    stft_cols = [c for c in ("stft_b1", "stft_b2") if c in df.columns]
    if not stft_cols:
        notes.append("no STFT channels; transient analysis skipped")
        return TransientResult(0, 0.0, 0.0, 0, 0.0, 0.0, notes=notes)

    df = df.reset_index(drop=True)
    dt = df["time_s"].diff().replace(0, np.nan)
    dtps = df["tps_pct"].diff() / dt
    stft_mean = df[stft_cols].mean(axis=1)

    tip_events = df.index[dtps > 15].tolist()
    decel_events = df.index[dtps < -15].tolist()

    def _mean_stft_after(events):
        vals = []
        for i in events:
            t_event = df.loc[i, "time_s"]
            mask = (df["time_s"] >= t_event) & (df["time_s"] <= t_event + 1.0)
            if mask.any():
                vals.append(stft_mean[mask].mean())
        return float(np.nanmean(vals)) if vals else 0.0

    tip_mean = _mean_stft_after(tip_events)
    decel_mean = _mean_stft_after(decel_events)

    cap = cfg.clamps.transient_max_pct
    tip_corr = max(-cap, min(cap, tip_mean))
    # On decel, negative STFT (rich) => reduce decel fuel by that magnitude.
    decel_corr = max(-cap, min(cap, decel_mean))

    return TransientResult(
        tip_in_count=len(tip_events),
        tip_in_mean_stft=tip_mean,
        tip_in_correction_pct=tip_corr,
        decel_count=len(decel_events),
        decel_mean_stft=decel_mean,
        decel_correction_pct=decel_corr,
        notes=notes,
    )
