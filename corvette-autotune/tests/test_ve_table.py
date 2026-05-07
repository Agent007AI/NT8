import io
import numpy as np

from corvette_autotune.config import Config, bin_index
from corvette_autotune import safety, log_loader
from corvette_autotune.analyzers import ve_table

from ._synthetic import make_synthetic_log


def test_ve_recovers_injected_error_in_cell(tmp_path):
    df_raw = make_synthetic_log(n=8000, ve_error_at=(4000, 60), ve_error_pct=8.0)
    csv_path = tmp_path / "log.csv"
    df_raw.to_csv(csv_path, index=False)

    df = log_loader.load(csv_path)
    cfg = Config()

    df_warm = safety.warmup_filter(df, cfg.filters)
    df_steady = safety.transient_filter(df_warm, cfg.filters)

    res = ve_table.recommend(df_steady, cfg)

    # Cells near the injection point should be flagged at the step clamp (+5%).
    r = bin_index(4000, cfg.ve_rpm_breaks)
    m = bin_index(60, cfg.ve_map_breaks)
    near_mask = np.zeros_like(res.accepted)
    near_mask[max(0, r - 1):r + 2, max(0, m - 1):m + 2] = True

    near_corrected = res.table[near_mask & res.accepted]
    assert near_corrected.size > 0, "no cells accepted near the injection point"
    assert near_corrected.max() >= cfg.clamps.ve_step - 0.5, (
        f"expected target area to saturate at +{cfg.clamps.ve_step}%; got {near_corrected.max():.2f}"
    )

    # Cells well away from the injection should be near zero (allow some bleed
    # at first-order neighbors, so use a 2-cell exclusion radius).
    far_mask = np.ones_like(res.accepted, dtype=bool)
    far_mask[max(0, r - 2):r + 3, max(0, m - 2):m + 3] = False
    far_vals = res.table[far_mask & res.accepted]
    if far_vals.size:
        assert np.abs(far_vals).max() <= 1.5, (
            f"unexpected correction far from injection: max {np.abs(far_vals).max():.2f}%"
        )


def test_ve_returns_empty_table_on_empty_input():
    cfg = Config()
    res = ve_table.recommend(__import__("pandas").DataFrame(), cfg)
    assert res.accepted.sum() == 0
    assert res.table.shape == (16, 16)
