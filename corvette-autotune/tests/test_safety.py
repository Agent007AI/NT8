import numpy as np
import pandas as pd

from corvette_autotune.config import Filters
from corvette_autotune import safety


def test_clamp_symmetric():
    assert safety.clamp(20.0, 15.0).value == 15.0
    assert safety.clamp(20.0, 15.0).clipped is True
    assert safety.clamp(-20.0, 15.0).value == -15.0
    assert safety.clamp(5.0, 15.0).value == 5.0
    assert safety.clamp(5.0, 15.0).clipped is False
    assert safety.clamp(float("nan"), 15.0).clipped is True


def test_warmup_filter_drops_cold_and_early(synthetic_log, tmp_path):
    csv_path = tmp_path / "log.csv"
    synthetic_log.to_csv(csv_path, index=False)
    from corvette_autotune import log_loader
    df = log_loader.load(csv_path)
    out = safety.warmup_filter(df, Filters())
    assert len(out) < len(df)
    assert (out["ect_f"] >= 170).all()


def test_transient_filter_keeps_steady_state(synthetic_log):
    df = synthetic_log
    # Inject a fast TPS spike and confirm those rows are dropped.
    df = df.copy()
    df.loc[100:105, "Throttle Position (%)"] = [0, 60, 65, 70, 60, 5]
    # Re-load via canonical-column path:
    canon = pd.DataFrame({
        "time_s": df["Time (s)"],
        "rpm": df["Engine Speed (RPM)"],
        "map_kpa": df["Manifold Pressure (kPa)"],
        "tps_pct": df["Throttle Position (%)"],
    })
    out = safety.transient_filter(canon, Filters())
    # Some rows should be dropped (those with steep dTPS/dt).
    assert len(out) < len(canon)


def test_bank_imbalance_flag():
    df = pd.DataFrame({"ltft_b1": [5, 5, 5], "ltft_b2": [-5, -5, -5]})
    delta, flagged = safety.bank_imbalance(df, Filters())
    assert delta == 10.0
    assert flagged is True

    df2 = pd.DataFrame({"ltft_b1": [1, 1, 1], "ltft_b2": [0, 0, 0]})
    delta2, flagged2 = safety.bank_imbalance(df2, Filters())
    assert flagged2 is False
