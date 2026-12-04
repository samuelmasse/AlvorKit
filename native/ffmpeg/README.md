# AlvorKit.FFmpeg.Native

Stripped **LGPL-2.1-or-later** FFmpeg shared libraries (`avutil`, `avcodec`, `avformat`, `swscale`, `swresample`) plus the minimal AlvorKit C video facade (`alvor_ffmpeg`) for cross-platform video/audio encoding and decoding.

## Enabled Surface

- **Containers (mux):** MP4 (`+faststart`), WebM, Matroska (MKV), GIF.
- **Containers (demux):** MP4/MOV, WebM/Matroska, Bink 1 (`.bik`), GIF, AVI, Ogg, MP3, WAV.
- **Video decoders:** H.264, HEVC, VP8, VP9, AV1, MPEG-4, FFV1, Bink 1, GIF.
- **Audio decoders:** AAC, Opus, Vorbis, MP3, Bink Audio, PCM (`s16le`, `f32le`).
- **Video encoders:** Platform hardware H.264/HEVC (`h264_mf`/`hevc_mf` on Windows, `h264_videotoolbox`/`hevc_videotoolbox` on macOS, `h264_vaapi`/`hevc_vaapi` on Linux when `libva` is present), plus LGPL software `ffv1` (lossless RGB in MKV), `mpeg4`, and `gif`.
- **Audio encoders:** Built-in LGPL `aac`, `pcm_s16le` (plus platform `aac_mf` / `aac_at`).

Built strictly without `--enable-gpl` or `--enable-nonfree` and dynamically linked so the LGPL FFmpeg shared libraries can be inspected or replaced independently.
