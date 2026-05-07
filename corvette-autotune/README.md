# corvette-autotune

Log-driven auto-tune analysis for a 2013 Corvette Z06 (LS7, 7.0L, E38 ECM)
using HP Tuners VCM Scanner CSV logs.

**Recommendation-only.** This script does not flash the PCM. It reads a log,
applies steady-state filters and safety clamps, and emits suggested correction
tables (CSV) plus a human-readable report (`report.md`). You apply the changes
in HP Tuners VCM Editor.

No emissions controls are touched, bypassed, or recommended for removal.

## What it analyzes

- **VE table** (16 RPM x 16 MAP) - closed-loop fuel correction from STFT+LTFT,
  or wideband AFR vs commanded AFR if a wideband column is present.
- **MAF table** - frequency to g/s correction, restricted to warmed-up
  cruise data (tune VE first, then MAF).
- **Spark advance** - retard suggestions where knock retain (KR) is logged.
  Never suggests adding advance.
- **Idle airflow** - commanded idle airflow / IAC step suggestions across
  ECT bands.
- **Startup enrichment (ASE)** - cranking and after-start enrichment from
  the first ~60s post-crank.
- **Transient fuel** - tip-in (and decel) corrections from rapid TPS
  transitions.

## Required log channels (VCM Scanner)

At minimum:

- `RPM`, `MAP` (kPa), `MAF` (Hz or g/s)
- `STFT B1`, `LTFT B1`, `STFT B2`, `LTFT B2` (%)
- `ECT` (degF), `IAT` (degF)
- `Commanded AFR`
- `KR` (knock retain, deg)
- `TPS` (%), `VS` (mph)

Optional but recommended:

- `Wideband AFR` (if you have a standalone wideband piped in) - takes priority
  over STFT/LTFT for VE math.

Column-name matching is case-insensitive and tolerates common variants
(see `corvette_autotune/log_loader.py`).

## Install

```
pip install -r requirements.txt
```

## Usage

```
python -m corvette_autotune.cli --log path/to/scanner_log.csv --out out/
```

Optional flags:

- `--aggressiveness {conservative,default,aggressive}` - scales correction
  clamps by 0.5x / 1.0x / 1.5x. Default is `default`.

Outputs in `out/`:

- `ve_correction.csv`, `maf_correction.csv`, `spark_retard.csv`,
  `idle_correction.csv`, `startup_correction.csv`, `transient_correction.csv`
- `report.md` - summary, warnings, KR hot spots, bank-imbalance flags.

## Recommended workflow

1. Datalog a mix of steady-state cruising (15-30 min) plus a few part-throttle
   accels. Avoid WOT for VE/MAF passes.
2. Run this script, review `report.md`.
3. Apply the VE correction in VCM Editor (multiply, do not just paste).
4. Re-flash, re-log, repeat. MAF after VE is dialed in.
5. Spark and transient last, only after fueling is stable.

## Tests

```
pytest -q
```

## Disclaimer

ECU calibration affects engine longevity, drivability, emissions compliance,
and warranty. Use at your own risk; verify every recommendation against your
own knowledge of the platform and the actual log data. This tool is a math
helper, not a tuner.
