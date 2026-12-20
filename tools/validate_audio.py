#!/usr/bin/env python3
"""Validate local Ganvest WAV files without modifying or redistributing them."""
from pathlib import Path
import argparse
import wave

ROOT = Path(__file__).resolve().parents[1]
AUDIO = ROOT / "Audio"
REQUIRED = {
    "pepe.wav": "Пепе",
    "shneine.wav": "Шнейне",
    "fa.wav": "Фа",
}
OPTIONAL = {
    "ehali_pepe.wav": "«Ехал Пепе через Шнене» — редкий тройной призыв",
}


def inspect(path: Path) -> tuple[bool, str]:
    try:
        with wave.open(str(path), "rb") as wav:
            channels = wav.getnchannels()
            sample_width = wav.getsampwidth()
            sample_rate = wav.getframerate()
            frames = wav.getnframes()
            duration = frames / float(sample_rate) if sample_rate else 0.0
            compression = wav.getcomptype()
    except (wave.Error, OSError) as exc:
        return False, f"invalid WAV: {exc}"

    problems = []
    if compression != "NONE":
        problems.append(f"compression={compression} (expected PCM)")
    if sample_width != 2:
        problems.append(f"sample_width={sample_width * 8} bit (expected 16 bit)")
    if sample_rate != 44100:
        problems.append(f"sample_rate={sample_rate} Hz (recommended 44100 Hz)")
    if channels not in (1, 2):
        problems.append(f"channels={channels} (expected mono or stereo)")
    if frames <= 0 or duration <= 0:
        problems.append("empty audio")
    if duration > 8:
        problems.append(f"duration={duration:.2f}s (expected short phrase, <= 8s)")

    summary = f"{duration:.2f}s, {sample_rate} Hz, {sample_width * 8}-bit, {channels} channel(s)"
    return not problems, summary if not problems else summary + "; " + ", ".join(problems)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--strict", action="store_true", help="exit non-zero when any required clip is missing or invalid")
    args = parser.parse_args()

    failures = 0
    for filename, phrase in REQUIRED.items():
        path = AUDIO / filename
        if not path.exists():
            print(f"MISSING  {filename:<12} ({phrase})")
            failures += 1
            continue
        valid, detail = inspect(path)
        print(f"{'OK' if valid else 'INVALID':<8} {filename:<12} {detail}")
        if not valid:
            failures += 1

    optional_invalid = 0
    for filename, phrase in OPTIONAL.items():
        path = AUDIO / filename
        if not path.exists():
            print(f"OPTIONAL  {filename:<16} ({phrase})")
            continue
        valid, detail = inspect(path)
        print(f"{'OK' if valid else 'INVALID':<8} {filename:<16} {detail}")
        if not valid:
            optional_invalid += 1

    print(f"Audio check: {len(REQUIRED) - failures}/{len(REQUIRED)} required clips valid; {optional_invalid} invalid optional clips.")
    return 1 if args.strict and (failures or optional_invalid) else 0


if __name__ == "__main__":
    raise SystemExit(main())
