"""Startup / after-start enrichment (ASE) analyzer.

Looks at the first ~60s after the engine first reaches running RPM, by ECT
band. Reports mean STFT (positive = lean = need more enrichment) and a
clamped suggested correction percent.
"""
from __future__ import annotations

from dataclasses import dataclass, field
import numpy as np
import pandas as pd

from ..config import Config


@dataclass
class StartupBand:
    ect_f: float
    duration_s: float
    mean_stft: float
    samples: int
    suggested_correction_pct: float


@dataclass
class StartupResult:
    bands: list
    notes: list = field(default_factory=list)


def recommend(df: pd.DataFrame, cfg: Config) -> StartupResult:
    notes = []
    bands = []

    if "time_s" not in df.columns or df.empty:
        notes.append("no time channel; startup analysis skipped")
        return StartupResult(bands, notes=notes)

    running = df[df["rpm"] > 400]
    if running.empty:
        notes.append("engine never reached running RPM")
        return StartupResult(bands, notes=notes)

    t0 = float(running["time_s"].iloc[0])
    window = df[(df["time_s"] >= t0) & (df["time_s"] <= t0 + 60.0)]
    if window.empty:
        notes.append("no rows in first 60s post-crank")
        return StartupResult(bands, notes=notes)

    stft_cols = [c for c in ("stft_b1", "stft_b2") if c in window.columns]
    if not stft_cols:
        notes.append("no STFT channels; startup correction not computed")
        return StartupResult(bands, notes=notes)

    stft = window[stft_cols].mean(axis=1)
    ect = window["ect_f"] if "ect_f" in window.columns else pd.Series(np.nan, index=window.index)

    # Bin by every ~20F starting at min ECT.
    if ect.notna().any():
        ect_min = float(ect.min())
        ect_max = float(ect.max())
        edges = np.arange(np.floor(ect_min / 20) * 20, np.ceil(ect_max / 20) * 20 + 20, 20)
        for lo, hi in zip(edges[:-1], edges[1:]):
            mask = (ect >= lo) & (ect < hi)
            if mask.sum() < 5:
                continue
            mean_stft = float(stft[mask].mean())
            duration = float(window.loc[mask, "time_s"].max() - window.loc[mask, "time_s"].min())
            corr = max(-cfg.clamps.startup_max_pct,
                      min(cfg.clamps.startup_max_pct, mean_stft))
            bands.append(StartupBand(
                ect_f=(lo + hi) / 2,
                duration_s=duration,
                mean_stft=mean_stft,
                samples=int(mask.sum()),
                suggested_correction_pct=corr,
            ))
    else:
        mean_stft = float(stft.mean())
        bands.append(StartupBand(
            ect_f=float("nan"),
            duration_s=float(window["time_s"].max() - window["time_s"].min()),
            mean_stft=mean_stft,
            samples=int(len(window)),
            suggested_correction_pct=max(
                -cfg.clamps.startup_max_pct,
                min(cfg.clamps.startup_max_pct, mean_stft),
            ),
        ))

    return StartupResult(bands, notes=notes)
