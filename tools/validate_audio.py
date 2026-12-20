#!/usr/bin/env python3
"""Validate Ganvest's local WAV voice bank without modifying or redistributing audio."""
from pathlib import Path
import argparse
import wave

ROOT = Path(__file__).resolve().parents[1]
AUDIO = ROOT / "Audio"

# (description, maximum duration in seconds)
REQUIRED = {
    "fa.wav": ("короткая реплика «фа»", 8.0),
    "pepe.wav": ("короткая реплика «пепе»", 8.0),
    "sheine.wav": ("короткая реплика «шейне»", 8.0),
    "watafa.wav": ("короткая реплика «ватафа»", 8.0),
    "tongue_twister.wav": ("скороговорка для особого призыва трёх Pepe", 30.0),
    "random_phrases.wav": ("сборник случайных фраз; будет разбит по тишине", 180.0),
}

# The runtime loader accepts these older names as fallbacks for two clips.
LEGACY_OPTIONAL = {
    "shene.wav": ("старое имя файла для sheine", 8.0),
    "shneine.wav": ("старое имя файла для sheine", 8.0),
    "ehali_pepe.wav": ("старое имя файла для скороговорки", 30.0),
}


def inspect(path: Path, max_duration: float) -> tuple[bool, str]:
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
        problems.append(f"sample_width={sample_width * 8} bit (expected signed 16-bit PCM)")
    if sample_rate != 44100:
        problems.append(f"sample_rate={sample_rate} Hz (expected 44100 Hz)")
    if channels not in (1, 2):
        problems.append(f"channels={channels} (expected mono or stereo)")
    if frames <= 0 or duration <= 0:
        problems.append("empty audio")
    if duration > max_duration:
        problems.append(f"duration={duration:.2f}s (maximum {max_duration:.0f}s)")

    summary = f"{duration:.2f}s, {sample_rate} Hz, {sample_width * 8}-bit, {channels} channel(s)"
    return not problems, summary if not problems else summary + "; " + ", ".join(problems)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--strict", action="store_true", help="exit non-zero when any required clip is missing or invalid")
    args = parser.parse_args()

    failures = 0
    for filename, (description, maximum) in REQUIRED.items():
        path = AUDIO / filename
        if not path.exists():
            print(f"MISSING  {filename:<20} ({description})")
            failures += 1
            continue
        valid, detail = inspect(path, maximum)
        print(f"{'OK' if valid else 'INVALID':<8} {filename:<20} {detail}")
        if not valid:
            failures += 1

    optional_invalid = 0
    for filename, (description, maximum) in LEGACY_OPTIONAL.items():
        path = AUDIO / filename
        if not path.exists():
            continue
        valid, detail = inspect(path, maximum)
        print(f"{'OK' if valid else 'INVALID':<8} {filename:<20} {detail} (legacy fallback)")
        if not valid:
            optional_invalid += 1

    valid_required = len(REQUIRED) - failures
    print(f"Audio check: {valid_required}/{len(REQUIRED)} required clips valid; {optional_invalid} invalid legacy fallback clips.")
    if failures:
        print("Place the six named WAV files in the repository's Audio/ folder before packaging.")
    return 1 if args.strict and (failures or optional_invalid) else 0


if __name__ == "__main__":
    raise SystemExit(main())
