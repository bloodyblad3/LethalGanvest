# Ganvest voice bank

Place the six WAV files in this folder. The release build copies the recordings into the mod's `BepInEx/plugins/GanvestCompany/Audio` directory.

| Your filename | Role in game |
|---|---|
| `fa.wav` | Ganvest's short call when the hunt begins |
| `pepe.wav` | Regular Pepe summon line |
| `shneine.wav` | Observation / return-to-wandering line |
| `watafa.wav` | Stun / close-range taunt |
| `ehal-pepe-rmx.wav` | Special rare triple-Pepe summon track with the tongue twister |
| `koko-shneine-pepe.wav` | Bank of random Ganvest phrases; automatically split into separate clips at quiet gaps and selected randomly |

The runtime and validator also accept the previous project names: `sheine.wav` / `shene.wav` for the observation line, `tongue_twister.wav` / `ehali_pepe.wav` for the special summon, and `random_phrases.wav` for the random phrase bank. Your current filenames do not need to be renamed.

## Audio format

Use:
- WAV container, uncompressed PCM.
- Signed 16-bit samples.
- 44,100 Hz sample rate.
- Mono preferred; stereo is accepted.
- Keep the four short callouts under 8 seconds.
- Keep the special-summon tongue-twister track under 5 minutes.
- Keep the random-phrase compilation under 180 seconds.
- Leave a small amount of headroom (peak at or below -1 dBFS) and avoid clicks at the start/end of each recording.

The random phrase bank is split at silence automatically. Leave a clear pause of about 0.2 seconds or longer between phrases. The splitter detects pauses using a low-level RMS threshold and keeps a short bit of padding around each phrase. If the file contains no clear pauses, it will be treated as one long random line.

## Prepare / convert audio

Audacity: import the source, trim the phrase, use Effect → Volume and Compression → Normalize (peak about -1 dB), then File → Export Audio → WAV (Microsoft) → Signed 16-bit PCM. Convert to mono when practical.

FFmpeg example for a recording you own or have permission to edit:

```bash
ffmpeg -i source-file -vn -ac 1 -ar 44100 -c:a pcm_s16le fa.wav
```

## Validate before packaging

Run from the repository root:

```powershell
python .\\tools\\validate_audio.py
python .\\tools\\validate_audio.py --strict
```

The first command reports missing files without blocking development. The strict check is the release gate and requires all six audio slots to be valid.

Only include recordings you own or are licensed to redistribute. Keep private recordings out of public releases unless the rights holder has explicitly permitted redistribution.
