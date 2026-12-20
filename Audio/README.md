# Voice clip preparation

The runtime folder expects these files:

| Required filename | Spoken line |
|---|---|
| `pepe.wav` | «пепе» |
| `shneine.wav` | «шнейне» |
| `fa.wav` | «фа» |
| `ehali_pepe.wav` | «Ехал Пепе через Шнене…» (optional rare triple-summon line) |

## Audio target

- WAV, PCM signed 16-bit.
- 44,100 Hz sample rate; mono is preferred for spatial enemy voice playback.
- Keep each clip short, cleanly trimmed, and with a tiny fade at the start/end to avoid clicks.
- Leave a little headroom; do not peak above -1 dBFS.
- Avoid music beds and long silence. Keep the original phrase intelligible.

## How to create the clips

1. Open a source clip you are allowed to edit in Audacity: <https://www.audacityteam.org/download/>.
2. Select only the phrase (include a little natural breath if it helps the timing).
3. Use Effect → Volume and Compression → Normalize, target peak about `-1 dB`.
4. Add a very short fade-in/fade-out if the edit starts or ends abruptly.
5. Export with File → Export Audio → WAV (Microsoft) → Signed 16-bit PCM; convert to mono if needed.
6. Save using the exact lowercase filenames above.

FFmpeg alternative for a clip you own or are licensed to edit:

```bash
ffmpeg -i source-video.mp4 -ss 00:00:04.200 -to 00:00:05.100 -vn -ac 1 -ar 44100 -c:a pcm_s16le pepe.wav
```

Replace the timestamps with the actual phrase boundaries. This command is an example only; no cut timestamps have been verified for the Telegram posts.

## Source / permission

The official public Telegram channel is <https://t.me/cartelgunwest>. Two previously identified post links are:

- <https://t.me/cartelgunwest/5339>
- <https://t.me/cartelgunwest/5333>

Telegram's web preview does not expose enough audio detail here to verify exact timestamps or guarantee that each contains a clean isolated phrase. Listen to the source yourself and choose the best recordings. Do not include the audio in a public mod release unless you have permission to redistribute it. Until then, keep the clips local/private and omit them from release archives.

## Validate the clips

After adding the three files, run `python tools/validate_audio.py` from the repository root. Use `python tools/validate_audio.py --strict` as a final packaging gate; it exits non-zero if any required file is missing or invalid.
