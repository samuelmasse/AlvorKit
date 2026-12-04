#ifndef ALVOR_FFMPEG_H
#define ALVOR_FFMPEG_H

#include <stdint.h>

#ifdef __cplusplus
extern "C" {
#endif

#ifndef AVK_API
#if defined(_WIN32)
#if defined(AVK_FFMPEG_BUILD)
#define AVK_API __declspec(dllexport)
#else
#define AVK_API __declspec(dllimport)
#endif
#elif defined(__GNUC__)
#define AVK_API __attribute__((visibility("default")))
#else
#define AVK_API
#endif
#endif

/** Opaque video/audio muxing encoder backed by LGPL FFmpeg. */
typedef struct avk_video_encoder avk_video_encoder;

/** Opaque video/audio demuxing decoder backed by LGPL FFmpeg. */
typedef struct avk_video_decoder avk_video_decoder;

/** Video codec selection for encoding. */
typedef enum avk_video_codec {
  /** Select the best available platform encoder for the container extension. */
  AVK_VIDEO_CODEC_AUTO = 0,
  /** H.264 / AVC via platform hardware encoder (Media Foundation, VideoToolbox, or VA-API). */
  AVK_VIDEO_CODEC_H264 = 1,
  /** HEVC / H.265 via platform hardware encoder. */
  AVK_VIDEO_CODEC_HEVC = 2,
  /** Built-in LGPL MPEG-4 Part 2 software encoder fallback. */
  AVK_VIDEO_CODEC_MPEG4 = 3,
  /** Animated GIF encoder. */
  AVK_VIDEO_CODEC_GIF = 4,
  /** Built-in LGPL FFV1 lossless RGB encoder (Matroska / MKV container). */
  AVK_VIDEO_CODEC_FFV1 = 5
} avk_video_codec;

/** Audio codec selection for encoding. */
typedef enum avk_audio_codec {
  /** Do not create an audio stream. */
  AVK_AUDIO_CODEC_NONE = 0,
  /** Select the default audio codec for the output container. */
  AVK_AUDIO_CODEC_AUTO = 1,
  /** Built-in LGPL AAC audio encoder. */
  AVK_AUDIO_CODEC_AAC = 2,
  /** Uncompressed 16-bit little-endian PCM audio stream. */
  AVK_AUDIO_CODEC_PCM_S16LE = 3
} avk_audio_codec;

/** Kind of payload produced by avk_video_decoder_read_next. */
typedef enum avk_frame_kind {
  /** An unrecoverable decoding or I/O error occurred; inspect avk_last_error. */
  AVK_FRAME_KIND_ERROR = -1,
  /** End of media stream reached cleanly. */
  AVK_FRAME_KIND_EOF = 0,
  /** One RGBA8 video frame was written into the caller buffer. */
  AVK_FRAME_KIND_VIDEO = 1,
  /** One chunk of interleaved float32 PCM audio frames was written into the caller buffer. */
  AVK_FRAME_KIND_AUDIO = 2
} avk_frame_kind;

/** Fixed-width encoder configuration passed to avk_video_encoder_open. */
typedef struct avk_video_encode_config {
  /** Frame width in pixels (must be positive and even for YUV 4:2:0 codecs). */
  int32_t width;
  /** Frame height in pixels (must be positive and even for YUV 4:2:0 codecs). */
  int32_t height;
  /** Frame rate numerator (for example 30 or 60). */
  int32_t fps_num;
  /** Frame rate denominator (for example 1). */
  int32_t fps_den;
  /** Target video bitrate in bits per second, or 0 for a resolution-scaled default. */
  int32_t video_bitrate;
  /** Non-zero when input RGBA rows are bottom-up (OpenGL framebuffer layout) and should be flipped vertically. */
  int32_t flip_y;
  /** Requested video codec. */
  avk_video_codec video_codec;
  /** Requested audio codec (AVK_AUDIO_CODEC_NONE disables audio). */
  avk_audio_codec audio_codec;
  /** Input interleaved float32 PCM sample rate in Hz, or 0 when audio is disabled. */
  int32_t audio_sample_rate;
  /** Input interleaved float32 PCM channel count (1 or 2), or 0 when audio is disabled. */
  int32_t audio_channels;
  /** Target audio bitrate in bits per second, or 0 for default (192000). */
  int32_t audio_bitrate;
} avk_video_encode_config;

/** Fixed-width stream metadata populated by avk_video_decoder_get_info. */
typedef struct avk_video_info {
  /** Decoded video frame width in pixels, or 0 when no video stream exists. */
  int32_t width;
  /** Decoded video frame height in pixels, or 0 when no video stream exists. */
  int32_t height;
  /** Nominal frame rate numerator, or 0 when unknown. */
  int32_t fps_num;
  /** Nominal frame rate denominator, or 1 when unknown. */
  int32_t fps_den;
  /** Container duration in microseconds, or 0 when unknown. */
  int64_t duration_us;
  /** Non-zero when a decodable video stream is present. */
  int32_t has_video;
  /** Non-zero when a decodable audio stream is present. */
  int32_t has_audio;
  /** Output audio sample rate in Hz (resampled to target when configured). */
  int32_t audio_sample_rate;
  /** Output audio channel count (remixed to target when configured). */
  int32_t audio_channels;
} avk_video_info;

/** Returns the most recent thread-local UTF-8 error message from an alvor_ffmpeg call, or an empty string. */
AVK_API const char *avk_last_error(void);

/** Opens a video/audio output file for encoding; returns NULL on failure. */
AVK_API avk_video_encoder *avk_video_encoder_open(const char *path, const avk_video_encode_config *config);

/** Encodes one RGBA8 video frame at presentation frame index pts_index; returns 0 on success, non-zero on failure. */
AVK_API int32_t avk_video_encoder_write_video_rgba(
    avk_video_encoder *encoder,
    const uint8_t *rgba,
    int32_t stride_bytes,
    int64_t pts_index);

/** Encodes frame_count interleaved float32 PCM audio frames; returns 0 on success, non-zero on failure. */
AVK_API int32_t avk_video_encoder_write_audio_f32(
    avk_video_encoder *encoder,
    const float *samples,
    int32_t frame_count);

/** Flushes buffered video and audio packets and writes the container trailer; returns 0 on success. */
AVK_API int32_t avk_video_encoder_finish(avk_video_encoder *encoder);

/** Releases all native encoder resources (safe to call with NULL or after avk_video_encoder_finish). */
AVK_API void avk_video_encoder_close(avk_video_encoder *encoder);

/** Opens a media file for decoding; pass 0 for target audio rate/channels to keep the source audio format. */
AVK_API avk_video_decoder *avk_video_decoder_open(
    const char *path,
    int32_t target_audio_sample_rate,
    int32_t target_audio_channels);

/** Populates out_info with decoded stream dimensions, timing, and audio format; returns 0 on success. */
AVK_API int32_t avk_video_decoder_get_info(const avk_video_decoder *decoder, avk_video_info *out_info);

/**
 * Reads the next decoded video frame (top-down RGBA8) or interleaved float32 PCM audio chunk.
 * Pass NULL for rgba_out or audio_out to skip converting that stream kind.
 */
AVK_API avk_frame_kind avk_video_decoder_read_next(
    avk_video_decoder *decoder,
    uint8_t *rgba_out,
    int32_t rgba_stride_bytes,
    float *audio_out,
    int32_t audio_capacity_frames,
    int32_t *out_audio_frames,
    int64_t *out_pts_us);

/** Seeks the decoder to timestamp_us microseconds and flushes internal queues; returns 0 on success. */
AVK_API int32_t avk_video_decoder_seek(avk_video_decoder *decoder, int64_t timestamp_us);

/** Releases all native decoder resources (safe to call with NULL). */
AVK_API void avk_video_decoder_close(avk_video_decoder *decoder);

#ifdef __cplusplus
}
#endif

#endif
