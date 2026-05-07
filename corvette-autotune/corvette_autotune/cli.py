"""Pipeline entry point: load CSV log, run analyzers, write report."""
from __future__ import annotations

import argparse
import sys
from pathlib import Path

from . import log_loader, safety, report
from .config import Config
from .analyzers import ve_table, maf_table, spark, idle, startup, transient


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(
        prog="corvette-autotune",
        description="Log-driven LS7 (E38) auto-tune analysis. Recommendation-only.",
    )
    parser.add_argument("--log", required=True, help="Path to VCM Scanner CSV log.")
    parser.add_argument("--out", required=True, help="Output directory.")
    parser.add_argument(
        "--aggressiveness",
        choices=["conservative", "default", "aggressive"],
        default="default",
        help="Scales correction clamps. Default 1.0x.",
    )
    args = parser.parse_args(argv)

    cfg = Config.for_aggressiveness(args.aggressiveness)

    print(f"loading {args.log} ...")
    df_raw = log_loader.load(args.log)
    rows_loaded = len(df_raw)
    print(f"  {rows_loaded} rows, columns: {sorted(df_raw.columns)}")

    df_warm = safety.warmup_filter(df_raw, cfg.filters)
    df_steady = safety.transient_filter(df_warm, cfg.filters)
    print(f"  warm-up: {len(df_warm)} rows; steady-state: {len(df_steady)} rows")

    bank_delta, bank_flagged = safety.bank_imbalance(df_warm, cfg.filters)

    ve_res = ve_table.recommend(df_steady, cfg)
    maf_res = maf_table.recommend(df_steady, cfg)
    spark_res = spark.recommend(df_warm, cfg)
    idle_res = idle.recommend(df_warm, cfg)
    startup_res = startup.recommend(df_raw, cfg)     # startup uses pre-warmup window
    transient_res = transient.recommend(df_warm, cfg)

    results = report.PipelineResults(
        ve=ve_res, maf=maf_res, spark=spark_res, idle=idle_res,
        startup=startup_res, transient=transient_res,
        bank_imbalance_pct=bank_delta, bank_imbalance_flagged=bank_flagged,
        rows_loaded=rows_loaded,
        rows_after_warmup=len(df_warm),
        rows_after_transient=len(df_steady),
    )

    out = Path(args.out)
    report.write(out, results, cfg)
    print(f"wrote report and CSVs to {out}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
