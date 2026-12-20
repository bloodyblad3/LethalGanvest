# Ganvest voice bank

The six current release WAV recordings are already included in this folder. Keep their filenames unchanged: the runtime loader and Thunderstore packager use these names. When replacing an authorized recording, overwrite its matching WAV and run the strict audio validator before packaging.

The release build copies the recordings into the mod's `BepInEx/plugins/GanvestCompany/Audio` directory.

| Filename | Role in game |
|---|---|
| `fa.wav` | Ganvest's short call when the hunt begins |
| `pepe.wav` | Regular Pepe summon line |
| `shneine.wav` | Observation / return-to-wandering line |
| `watafa.wav` | Stun / close-range taunt |
| `ehal-pepe-rmx.wav` | Special rare triple-Pepe summon track with the tongue twister |
| `koko-shneine-pepe.wav` | One complete ambient Ganvest voice line: Pepe, Shneine, fa, watafa and watafo. It is played as one intact recording, never split into pieces. |

The runtime and validator also accept the previous project names: `sheine.wav` / `shene.wav` for the observation line, `tongue_twister.wav` / `ehali_pepe.wav` for the special summon, and `random_phrases.wav` as the previous filename for the complete ambient line. Your current filenames do not need to be renamed.

## Audio format

Use:
- WAV container, uncompressed PCM.
- Signed 16-bit samples.
- 44,100 Hz sample rate.
- Mono preferred; stereo is accepted.
- Keep the four short callouts under 8 seconds.
- Keep the special-summon tongue-twister track under 5 minutes.
- Keep the complete ambient recording under 180 seconds.
- Leave a small amount of headroom (peak at or below -1 dBFS) and avoid clicks at the start/end of each recording.

The ambient recording is loaded and played from beginning to end as a single clip. Pauses inside the recording are preserved; the mod does not inspect or split them.

## Prepare / convert audio

Audacity: import the source, trim the phrase, use Effect → Volume and Compression → Normalize (peak about -1 dB), then File → Export Audio → WAV (Microsoft) → Signed 16-bit PCM. Convert to mono when practical.

FFmpeg example for a recording you own or have permission to edit:

```bash
ffmpeg -i source-file -vn -ac 1 -ar 44100 -c:a pcm_s16le fa.wav
```

## Validate before packaging

Run from the repository root:

```powershell
python .\tools\validate_audio.py
python .\tools\validate_audio.py --strict
```

The first command reports missing files without blocking development. The strict check is the release gate and requires all six audio slots to be valid.

Only include recordings you own or are licensed to redistribute. Keep private recordings out of public releases unless the rights holder has explicitly permitted redistribution.