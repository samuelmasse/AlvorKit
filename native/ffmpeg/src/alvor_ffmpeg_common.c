#include "alvor_ffmpeg_internal.h"

#include <stdio.h>
#include <string.h>

#if defined(_MSC_VER)
#define AVK_TLS __declspec(thread)
#else
#define AVK_TLS __thread
#endif

static AVK_TLS char avk_tls_error[512];

void avk_clear_error(void) { avk_tls_error[0] = '\0'; }

void avk_set_error(const char *message) {
  if (!message) {
    avk_tls_error[0] = '\0';
    return;
  }
  snprintf(avk_tls_error, sizeof(avk_tls_error), "%s", message);
}

void avk_set_av_error(const char *context, int av_err) {
  char buf[AV_ERROR_MAX_STRING_SIZE];
  av_strerror(av_err, buf, sizeof(buf));
  snprintf(avk_tls_error, sizeof(avk_tls_error), "%s: %s (%d)", context, buf, av_err);
}

const char *avk_last_error(void) { return avk_tls_error; }

static int ends_with_ci(const char *text, const char *suffix) {
  size_t tlen = strlen(text);
  size_t slen = strlen(suffix);
  if (slen > tlen) return 0;
  const char *p = text + (tlen - slen);
  for (size_t i = 0; i < slen; i++) {
    char a = p[i];
    char b = suffix[i];
    if (a >= 'A' && a <= 'Z') a = (char)(a - 'A' + 'a');
    if (b >= 'A' && b <= 'Z') b = (char)(b - 'A' + 'a');
    if (a != b) return 0;
  }
  return 1;
}

static const AVCodec *find_first_encoder(const char *const *names, size_t count) {
  for (size_t i = 0; i < count; i++) {
    const AVCodec *codec = avcodec_find_encoder_by_name(names[i]);
    if (codec) return codec;
  }
  return NULL;
}

const AVCodec *avk_find_video_encoder(const char *path, avk_video_codec requested) {
  if (requested == AVK_VIDEO_CODEC_GIF || (requested == AVK_VIDEO_CODEC_AUTO && ends_with_ci(path, ".gif"))) {
    return avcodec_find_encoder(AV_CODEC_ID_GIF);
  }
  if (requested == AVK_VIDEO_CODEC_H264 || requested == AVK_VIDEO_CODEC_AUTO) {
    static const char *const h264_names[] = {"h264_mf", "h264_videotoolbox", "libopenh264"};
    const AVCodec *c = find_first_encoder(h264_names, sizeof(h264_names) / sizeof(h264_names[0]));
    if (c || requested == AVK_VIDEO_CODEC_H264) return c;
    return avcodec_find_encoder(AV_CODEC_ID_MPEG4);
  }
  if (requested == AVK_VIDEO_CODEC_HEVC) {
    static const char *const hevc_names[] = {"hevc_mf", "hevc_videotoolbox"};
    return find_first_encoder(hevc_names, sizeof(hevc_names) / sizeof(hevc_names[0]));
  }
  if (requested == AVK_VIDEO_CODEC_MPEG4) {
    return avcodec_find_encoder(AV_CODEC_ID_MPEG4);
  }
  if (requested == AVK_VIDEO_CODEC_FFV1) {
    return avcodec_find_encoder(AV_CODEC_ID_FFV1);
  }
  return NULL;
}

const AVCodec *avk_find_audio_encoder(const char *path, avk_audio_codec requested) {
  if (requested == AVK_AUDIO_CODEC_NONE || ends_with_ci(path, ".gif")) return NULL;
  if (requested == AVK_AUDIO_CODEC_PCM_S16LE) return avcodec_find_encoder(AV_CODEC_ID_PCM_S16LE);
  if (requested == AVK_AUDIO_CODEC_AAC || requested == AVK_AUDIO_CODEC_AUTO) {
    const AVCodec *aac = avcodec_find_encoder_by_name("aac");
    if (aac) return aac;
    return avcodec_find_encoder(AV_CODEC_ID_AAC);
  }
  return NULL;
}

enum AVPixelFormat avk_pick_video_pix_fmt(const AVCodec *codec) {
  if (codec->id == AV_CODEC_ID_GIF) return AV_PIX_FMT_RGB8;
  if (codec->id == AV_CODEC_ID_FFV1) return AV_PIX_FMT_BGR0;
  const enum AVPixelFormat *fmts = NULL;
  int count = 0;
  if (avcodec_get_supported_config(NULL, codec, AV_CODEC_CONFIG_PIX_FORMAT, 0, (const void **)&fmts, &count) >= 0 &&
      fmts && count > 0) {
    for (int i = 0; i < count; i++) {
      if (fmts[i] == AV_PIX_FMT_NV12) return AV_PIX_FMT_NV12;
    }
    for (int i = 0; i < count; i++) {
      if (fmts[i] == AV_PIX_FMT_YUV420P) return AV_PIX_FMT_YUV420P;
    }
    return fmts[0];
  }
  return AV_PIX_FMT_YUV420P;
}

enum AVSampleFormat avk_pick_audio_sample_fmt(const AVCodec *codec) {
  const enum AVSampleFormat *fmts = NULL;
  int count = 0;
  if (avcodec_get_supported_config(NULL, codec, AV_CODEC_CONFIG_SAMPLE_FORMAT, 0, (const void **)&fmts, &count) >= 0 &&
      fmts && count > 0) {
    for (int i = 0; i < count; i++) {
      if (fmts[i] == AV_SAMPLE_FMT_FLTP) return AV_SAMPLE_FMT_FLTP;
    }
    for (int i = 0; i < count; i++) {
      if (fmts[i] == AV_SAMPLE_FMT_FLT) return AV_SAMPLE_FMT_FLT;
    }
    return fmts[0];
  }
  return AV_SAMPLE_FMT_FLTP;
}

int avk_pick_audio_sample_rate(const AVCodec *codec, int preferred_rate) {
  const int *rates = NULL;
  int count = 0;
  if (avcodec_get_supported_config(NULL, codec, AV_CODEC_CONFIG_SAMPLE_RATE, 0, (const void **)&rates, &count) >= 0 &&
      rates && count > 0) {
    int best = rates[0];
    int best_diff = best > preferred_rate ? best - preferred_rate : preferred_rate - best;
    for (int i = 0; i < count; i++) {
      int diff = rates[i] > preferred_rate ? rates[i] - preferred_rate : preferred_rate - rates[i];
      if (diff < best_diff) {
        best = rates[i];
        best_diff = diff;
      }
    }
    return best;
  }
  return preferred_rate;
}
