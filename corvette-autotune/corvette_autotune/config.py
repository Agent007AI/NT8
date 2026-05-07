"""LS7 (E38 ECM) base configuration. Starting points; verify against tune file."""
from dataclasses import dataclass, field
from typing import Tuple
import numpy as np


# VE table breakpoints (E38 standard 16x16)
VE_RPM_BREAKS: Tuple[int, ...] = (
    400, 800, 1200, 1600, 2000, 2400, 2800, 3200,
    3600, 4000, 4400, 4800, 5200, 5600, 6000, 6400,
)
VE_MAP_BREAKS: Tuple[int, ...] = (
    20, 25, 30, 35, 40, 45, 50, 55,
    60, 65, 70, 75, 80, 85, 95, 105,
)

# MAF frequency breakpoints (Hz). 32 cells.
MAF_FREQ_BREAKS: Tuple[int, ...] = tuple(range(1000, 12001, 355))[:32]

# Idle ECT bands (degF) for IAC / commanded airflow analysis.
IDLE_ECT_BREAKS: Tuple[int, ...] = (32, 50, 86, 122, 158, 194, 212)

# AFR targets (informational; commanded AFR comes from the log).
AFR_STOICH = 14.68
AFR_LIGHT_LOAD = 13.5
AFR_PE_TYPICAL = 12.8


@dataclass
class Clamps:
    """Symmetric per-cell limits and per-pass step limits."""
    ve_max: float = 15.0          # percent
    ve_step: float = 5.0
    maf_max: float = 10.0
    maf_step: float = 3.0
    spark_step_retard: float = 3.0   # degrees, retard only
    idle_max_pct: float = 10.0
    startup_max_pct: float = 15.0
    transient_max_pct: float = 20.0

    def scaled(self, factor: float) -> "Clamps":
        return Clamps(
            ve_max=self.ve_max * factor,
            ve_step=self.ve_step * factor,
            maf_max=self.maf_max * factor,
            maf_step=self.maf_step * factor,
            spark_step_retard=self.spark_step_retard * factor,
            idle_max_pct=self.idle_max_pct * factor,
            startup_max_pct=self.startup_max_pct * factor,
            transient_max_pct=self.transient_max_pct * factor,
        )


AGGRESSIVENESS_FACTORS = {
    "conservative": 0.5,
    "default": 1.0,
    "aggressive": 1.5,
}


@dataclass
class Filters:
    ect_min_f: float = 170.0
    iat_max_f: float = 120.0
    post_start_min_s: float = 60.0
    map_rate_max: float = 30.0    # kPa/s
    tps_rate_max: float = 50.0    # %/s
    bank_imbalance_pct: float = 5.0
    min_samples_per_cell: int = 10
    cell_sigma_max_pct: float = 4.0
    kr_warn_deg: float = 0.5
    kr_hard_deg: float = 2.0


@dataclass
class Config:
    clamps: Clamps = field(default_factory=Clamps)
    filters: Filters = field(default_factory=Filters)
    ve_rpm_breaks: Tuple[int, ...] = VE_RPM_BREAKS
    ve_map_breaks: Tuple[int, ...] = VE_MAP_BREAKS
    maf_freq_breaks: Tuple[int, ...] = MAF_FREQ_BREAKS
    idle_ect_breaks: Tuple[int, ...] = IDLE_ECT_BREAKS

    @classmethod
    def for_aggressiveness(cls, level: str) -> "Config":
        if level not in AGGRESSIVENESS_FACTORS:
            raise ValueError(
                f"unknown aggressiveness {level!r}; choose from "
                f"{sorted(AGGRESSIVENESS_FACTORS)}"
            )
        c = cls()
        c.clamps = c.clamps.scaled(AGGRESSIVENESS_FACTORS[level])
        return c


def bin_index(value: float, breaks: Tuple[int, ...]) -> int:
    """Return index of the largest break <= value, clipped to [0, len-1]."""
    idx = int(np.searchsorted(breaks, value, side="right")) - 1
    if idx < 0:
        return 0
    if idx >= len(breaks):
        return len(breaks) - 1
    return idx
