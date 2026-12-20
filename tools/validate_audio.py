#!/usr/bin/env python3
"""Validate Ganvest's local WAV voice bank without modifying or redistributing audio."""
from pathlib import Path
import argparse
import wave

ROOT = Path(__file__).resolve().parents[1]
AUDIO = ROOT / "Audio"

# Each slot accepts the user's current filename first, followed by earlier project names.
# (candidate filenames, description, maximum duration in seconds)
REQUIRED = {
    "fa": (("fa.wav",), "короткая реплика «фа»", 8.0),
    "pepe": (("pepe.wav",), "короткая реплика «пепе»", 8.0),
    "sheine": (("shneine.wav", "sheine.wav", "shene.wav"), "короткая реплика «шейне»", 8.0),
    "watafa": (("watafa.wav",), "короткая реплика «ватафа»", 8.0),
    "tongue_twister": (("ehal-pepe-rmx.wav", "tongue_twister.wav", "ehali_pepe.wav"),
                       "скороговорка для особого призыва трёх Pepe", 300.0),
    # One complete ambient line, played intact without splitting.
    "ambient_voice": (("koko-shneine-pepe.wav", "random_phrases.wav"),
                      "цельная фоновая реплика Ganvest без разрезания на фразы", 180.0),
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
    valid_required = 0
    for slot, (candidates, description, maximum) in REQUIRED.items():
        selected = next((AUDIO / name for name in candidates if (AUDIO / name).is_file()), None)
        if selected is None:
            print(f"MISSING  {slot:<16} expected one of: {', '.join(candidates)} ({description})")
            failures += 1
            continue

        valid, detail = inspect(selected, maximum)
        print(f"{'OK' if valid else 'INVALID':<8} {selected.name:<24} {detail}")
        if valid:
            valid_required += 1
        else:
            failures += 1

    print(f"Audio check: {valid_required}/{len(REQUIRED)} required audio slots valid.")
    if failures:
        print("Place the six WAV recordings in Audio/ using one accepted filename per slot.")
    return 1 if args.strict and failures else 0


if __name__ == "__main__":
    raise SystemExit(main())
