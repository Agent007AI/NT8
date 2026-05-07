"""VCM Scanner CSV loader. Normalizes column names to a canonical schema."""
from __future__ import annotations

import re
from pathlib import Path
import pandas as pd


CANONICAL_COLUMNS = {
    "time_s",
    "rpm",
    "map_kpa",
    "maf",
    "stft_b1",
    "ltft_b1",
    "stft_b2",
    "ltft_b2",
    "ect_f",
    "iat_f",
    "afr_cmd",
    "afr_wb",
    "kr_deg",
    "tps_pct",
    "vs_mph",
}

# Maps regex pattern -> canonical name. First match wins.
_ALIASES = [
    (r"^time(\s|$|\(s\))", "time_s"),
    (r"^rpm$|engine\s*speed", "rpm"),
    (r"^map($|\s)|manifold.*pressure", "map_kpa"),
    (r"^maf($|\s)|mass\s*air\s*flow", "maf"),
    (r"short.*term.*(b1|bank\s*1)|stft.*b1|st\s*ft\s*1", "stft_b1"),
    (r"long.*term.*(b1|bank\s*1)|ltft.*b1|lt\s*ft\s*1", "ltft_b1"),
    (r"short.*term.*(b2|bank\s*2)|stft.*b2|st\s*ft\s*2", "stft_b2"),
    (r"long.*term.*(b2|bank\s*2)|ltft.*b2|lt\s*ft\s*2", "ltft_b2"),
    (r"engine\s*coolant|^ect", "ect_f"),
    (r"intake\s*air\s*temp|^iat", "iat_f"),
    (r"command(ed)?\s*afr|afr.*command|target\s*afr", "afr_cmd"),
    (r"wide\s*band|wb\s*afr|wbo2|afr\s*wide", "afr_wb"),
    (r"knock\s*retard|^kr$|spark\s*retard.*knock", "kr_deg"),
    (r"throttle.*position|^tps", "tps_pct"),
    (r"vehicle\s*speed|^vss?$|^speed$|mph", "vs_mph"),
]


def _normalize_header(raw: str) -> str | None:
    s = raw.strip().lower()
    s = re.sub(r"\s+", " ", s)
    for pat, canon in _ALIASES:
        if re.search(pat, s):
            return canon
    return None


def load(path: str | Path) -> pd.DataFrame:
    """Load a VCM Scanner CSV and return a DataFrame with canonical columns.

    - Skips the metadata/units rows VCM Scanner sometimes prepends by trying
      header rows 0 and 1.
    - Coerces numeric columns; non-numeric becomes NaN.
    - Adds `time_s` from row index at 10 Hz if no time column was found.
    """
    path = Path(path)
    df = _read_with_best_header(path)

    rename = {}
    for col in df.columns:
        canon = _normalize_header(str(col))
        if canon and canon not in rename.values():
            rename[col] = canon
    df = df.rename(columns=rename)

    # Drop any columns we don't recognize (keep memory tight).
    keep = [c for c in df.columns if c in CANONICAL_COLUMNS]
    df = df[keep].copy()

    for c in df.columns:
        df[c] = pd.to_numeric(df[c], errors="coerce")

    if "time_s" not in df.columns:
        df["time_s"] = df.index * 0.1   # assume 10 Hz

    df = df.dropna(subset=["rpm", "map_kpa"]).reset_index(drop=True)
    return df


def _read_with_best_header(path: Path) -> pd.DataFrame:
    """VCM Scanner sometimes has a units row under the header. Try row 0 then 1
    and keep whichever yields more recognized columns."""
    best: pd.DataFrame | None = None
    best_hits = -1
    for header_row in (0, 1):
        try:
            df = pd.read_csv(path, header=header_row, low_memory=False)
        except Exception:
            continue
        hits = sum(1 for c in df.columns if _normalize_header(str(c)))
        if hits > best_hits:
            best_hits = hits
            best = df
    if best is None or best_hits == 0:
        raise ValueError(f"could not parse any known columns from {path}")
    return best
