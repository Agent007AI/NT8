"""Write CSV correction tables and a markdown summary."""
from __future__ import annotations

from dataclasses import dataclass
from pathlib import Path
from typing import Any
import numpy as np
import pandas as pd

from .config import Config


@dataclass
class PipelineResults:
    ve: Any
    maf: Any
    spark: Any
    idle: Any
    startup: Any
    transient: Any
    bank_imbalance_pct: float
    bank_imbalance_flagged: bool
    rows_loaded: int
    rows_after_warmup: int
    rows_after_transient: int


def write(out_dir: Path, results: PipelineResults, cfg: Config) -> None:
    out_dir = Path(out_dir)
    out_dir.mkdir(parents=True, exist_ok=True)

    _write_ve(out_dir, results.ve, cfg)
    _write_maf(out_dir, results.maf, cfg)
    _write_spark(out_dir, results.spark, cfg)
    _write_idle(out_dir, results.idle)
    _write_startup(out_dir, results.startup)
    _write_transient(out_dir, results.transient)
    _write_markdown(out_dir, results, cfg)


def _write_ve(out_dir: Path, ve, cfg: Config) -> None:
    df = pd.DataFrame(
        ve.table,
        index=[f"{r}rpm" for r in cfg.ve_rpm_breaks],
        columns=[f"{m}kPa" for m in cfg.ve_map_breaks],
    )
    df.to_csv(out_dir / "ve_correction.csv", float_format="%.2f")


def _write_maf(out_dir: Path, maf, cfg: Config) -> None:
    df = pd.DataFrame({
        "freq_hz": cfg.maf_freq_breaks,
        "correction_pct": maf.table,
        "samples": maf.samples,
        "sigma_pct": maf.sigma,
        "accepted": maf.accepted,
    })
    df.to_csv(out_dir / "maf_correction.csv", index=False, float_format="%.3f")


def _write_spark(out_dir: Path, spark, cfg: Config) -> None:
    df = pd.DataFrame(
        spark.table,
        index=[f"{r}rpm" for r in cfg.ve_rpm_breaks],
        columns=[f"{m}kPa" for m in cfg.ve_map_breaks],
    )
    df.to_csv(out_dir / "spark_retard.csv", float_format="%.2f")


def _write_idle(out_dir: Path, idle) -> None:
    rows = [
        {
            "ect_low_f": b.ect_low_f, "ect_high_f": b.ect_high_f,
            "mean_rpm": b.mean_rpm, "mean_maf": b.mean_maf,
            "samples": b.samples, "rpm_error": b.rpm_error,
            "suggested_correction_pct": b.suggested_correction_pct,
        }
        for b in idle.bands
    ]
    pd.DataFrame(rows).to_csv(out_dir / "idle_correction.csv", index=False, float_format="%.2f")


def _write_startup(out_dir: Path, startup) -> None:
    rows = [
        {
            "ect_f": b.ect_f, "duration_s": b.duration_s,
            "mean_stft": b.mean_stft, "samples": b.samples,
            "suggested_correction_pct": b.suggested_correction_pct,
        }
        for b in startup.bands
    ]
    pd.DataFrame(rows).to_csv(out_dir / "startup_correction.csv", index=False, float_format="%.2f")


def _write_transient(out_dir: Path, t) -> None:
    df = pd.DataFrame([{
        "kind": "tip_in",
        "count": t.tip_in_count,
        "mean_stft": t.tip_in_mean_stft,
        "suggested_correction_pct": t.tip_in_correction_pct,
    }, {
        "kind": "decel",
        "count": t.decel_count,
        "mean_stft": t.decel_mean_stft,
        "suggested_correction_pct": t.decel_correction_pct,
    }])
    df.to_csv(out_dir / "transient_correction.csv", index=False, float_format="%.2f")


def _write_markdown(out_dir: Path, r: PipelineResults, cfg: Config) -> None:
    lines = []
    lines.append("# Corvette LS7 Auto-Tune Report")
    lines.append("")
    lines.append("**Recommendation-only**. Apply corrections in HP Tuners VCM Editor.")
    lines.append("")

    lines.append("## Log summary")
    lines.append(f"- Rows loaded: {r.rows_loaded}")
    lines.append(f"- After warm-up filter: {r.rows_after_warmup}")
    lines.append(f"- After transient filter: {r.rows_after_transient}")
    lines.append(f"- Bank imbalance (LTFT B1 - B2): {r.bank_imbalance_pct:+.2f}%"
                 f"{' [FLAGGED]' if r.bank_imbalance_flagged else ''}")
    if r.bank_imbalance_flagged:
        lines.append(
            "  > A persistent bank-to-bank LTFT delta this large is usually a "
            "physical issue (exhaust leak ahead of an O2, dirty injector, "
            "vacuum leak), not a fueling-table issue. Investigate before "
            "applying VE/MAF corrections.")
    lines.append("")

    lines.append("## VE table")
    n_accepted = int(r.ve.accepted.sum())
    n_total = r.ve.accepted.size
    lines.append(f"- Source: {'wideband AFR' if r.ve.used_wideband else 'STFT+LTFT'}")
    lines.append(f"- Cells accepted for correction: {n_accepted} / {n_total}")
    if n_accepted:
        max_abs = float(np.abs(r.ve.table).max())
        clipped = int(np.sum(np.abs(r.ve.table) >= cfg.clamps.ve_step - 1e-6))
        lines.append(f"- Max |correction|: {max_abs:.2f}%")
        lines.append(f"- Cells at step clamp ({cfg.clamps.ve_step:.1f}%): {clipped}")
    for n in r.ve.notes:
        lines.append(f"- note: {n}")
    lines.append("")

    lines.append("## MAF table")
    lines.append(f"- Source: {'wideband AFR' if r.maf.used_wideband else 'STFT+LTFT'}")
    lines.append(f"- Bins accepted: {int(r.maf.accepted.sum())} / {r.maf.accepted.size}")
    for n in r.maf.notes:
        lines.append(f"- note: {n}")
    lines.append("")

    lines.append("## Spark / KR")
    if r.spark.hot_cells:
        lines.append("**Hot KR cells (mean KR >= "
                     f"{cfg.filters.kr_hard_deg:.1f} deg):**")
        for rpm_i, map_i, kr in r.spark.hot_cells:
            rpm = cfg.ve_rpm_breaks[rpm_i]
            mp = cfg.ve_map_breaks[map_i]
            lines.append(f"- {rpm} RPM x {mp} kPa: mean KR {kr:.2f} deg")
    else:
        lines.append("- no cells exceeded the hard KR threshold")
    for n in r.spark.notes:
        lines.append(f"- note: {n}")
    lines.append("")

    lines.append("## Idle")
    for b in r.idle.bands:
        ect = "?" if not (b.ect_low_f == b.ect_low_f) else f"{b.ect_low_f:.0f}-{b.ect_high_f:.0f}F"
        lines.append(
            f"- ECT {ect}: mean RPM {b.mean_rpm:.0f}, "
            f"err {b.rpm_error:+.0f}, suggested airflow {b.suggested_correction_pct:+.1f}% "
            f"(n={b.samples})"
        )
    for n in r.idle.notes:
        lines.append(f"- note: {n}")
    lines.append("")

    lines.append("## Startup enrichment")
    for b in r.startup.bands:
        ect = "?" if not (b.ect_f == b.ect_f) else f"{b.ect_f:.0f}F"
        lines.append(
            f"- ECT {ect}: mean STFT {b.mean_stft:+.1f}%, "
            f"suggested {b.suggested_correction_pct:+.1f}% (n={b.samples})"
        )
    for n in r.startup.notes:
        lines.append(f"- note: {n}")
    lines.append("")

    lines.append("## Transient fuel")
    lines.append(f"- Tip-in events: {r.transient.tip_in_count}, "
                 f"mean STFT {r.transient.tip_in_mean_stft:+.1f}%, "
                 f"suggested {r.transient.tip_in_correction_pct:+.1f}%")
    lines.append(f"- Decel events: {r.transient.decel_count}, "
                 f"mean STFT {r.transient.decel_mean_stft:+.1f}%, "
                 f"suggested {r.transient.decel_correction_pct:+.1f}%")
    for n in r.transient.notes:
        lines.append(f"- note: {n}")
    lines.append("")

    lines.append("## Files")
    lines.append("- `ve_correction.csv` (16x16 percent)")
    lines.append("- `maf_correction.csv`")
    lines.append("- `spark_retard.csv` (degrees, retard only)")
    lines.append("- `idle_correction.csv`")
    lines.append("- `startup_correction.csv`")
    lines.append("- `transient_correction.csv`")
    lines.append("")

    (out_dir / "report.md").write_text("\n".join(lines))
