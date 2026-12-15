#include "alvor_ffmpeg_internal.h"

#include <stdlib.h>

int avk_decode_open_stream(AVFormatContext *fmt, int index, AVCodecContext **out_ctx) {
  AVStream *stream = fmt->streams[index];
  const AVCodec *codec = avcodec_find_decoder(stream->codecpar->codec_id);
  if (!codec) {
    avk_set_error("No FFmpeg decoder available for stream codec.");
    return -1;
  }
  AVCodecContext *ctx = avcodec_alloc_context3(codec);
  if (!ctx) {
    avk_set_error("Failed to allocate decoder context.");
    return -1;
  }
  int ret = avcodec_parameters_to_context(ctx, stream->codecpar);
  if (ret >= 0 && stream->codecpar->codec_type == AVMEDIA_TYPE_VIDEO) ctx->thread_count = 0;
  if (ret < 0 || (ret = avcodec_open2(ctx, codec, NULL)) < 0) {
    avcodec_free_context(&ctx);
    avk_set_av_error("avcodec_open2(decode)", ret);
    return ret;
  }
  *out_ctx = ctx;
  return 0;
}

int64_t avk_decode_frame_pts_us(AVStream *stream, const AVFrame *frame) {
  int64_t ts = frame->best_effort_timestamp;
  if (ts == AV_NOPTS_VALUE) return 0;
  return av_rescale_q(ts, stream->time_base, (AVRational){1, 1000000});
}

avk_video_decoder *avk_video_decoder_open(const char *path, int32_t target_audio_sample_rate,
                                          int32_t target_audio_channels) {
  avk_clear_error();
  if (!path) {
    avk_set_error("Null decoder input path.");
    return NULL;
  }
  avk_video_decoder *dec = (avk_video_decoder *)calloc(1, sizeof(avk_video_decoder));
  if (!dec) {
    avk_set_error("Out of memory allocating decoder.");
    return NULL;
  }
  dec->video_index = -1;
  dec->packet = av_packet_alloc();
  dec->frame = av_frame_alloc();
  int ret = avformat_open_input(&dec->fmt, path, NULL, NULL);
  if (ret < 0 || !dec->packet || !dec->frame) {
    avk_set_av_error("avformat_open_input", ret < 0 ? ret : AVERROR(ENOMEM));
    avk_video_decoder_close(dec);
    return NULL;
  }
  ret = avformat_find_stream_info(dec->fmt, NULL);
  if (ret < 0) {
    avk_set_av_error("avformat_find_stream_info", ret);
    avk_video_decoder_close(dec);
    return NULL;
  }
  dec->info.duration_us = dec->fmt->duration != AV_NOPTS_VALUE ? dec->fmt->duration : 0;
  dec->info.fps_den = 1;

  int vidx = av_find_best_stream(dec->fmt, AVMEDIA_TYPE_VIDEO, -1, -1, NULL, 0);
  if (vidx >= 0 && avk_decode_open_stream(dec->fmt, vidx, &dec->video_ctx) == 0) {
    dec->video_index = vidx;
    dec->info.has_video = 1;
    dec->info.width = dec->video_ctx->width;
    dec->info.height = dec->video_ctx->height;
    AVRational fr = av_guess_frame_rate(dec->fmt, dec->fmt->streams[vidx], NULL);
    if (fr.num > 0 && fr.den > 0) {
      dec->info.fps_num = fr.num;
      dec->info.fps_den = fr.den;
    }
    dec->sws = sws_getContext(dec->info.width, dec->info.height, dec->video_ctx->pix_fmt, dec->info.width,
                              dec->info.height, AV_PIX_FMT_RGBA, SWS_BILINEAR, NULL, NULL, NULL);
    if (!dec->sws) {
      avk_set_error("sws_getContext(decode) failed.");
      avk_video_decoder_close(dec);
      return NULL;
    }
  }

  if (avk_decode_init_audio(dec, target_audio_sample_rate, target_audio_channels) < 0) {
    avk_video_decoder_close(dec);
    return NULL;
  }
  if (!dec->info.has_video && !dec->info.has_audio) {
    avk_set_error("Media file has no decodable video or audio stream.");
    avk_video_decoder_close(dec);
    return NULL;
  }
  return dec;
}

int32_t avk_video_decoder_get_info(const avk_video_decoder *dec, avk_video_info *out_info) {
  avk_clear_error();
  if (!dec || !out_info) {
    avk_set_error("Null decoder or info pointer.");
    return -1;
  }
  *out_info = dec->info;
  return 0;
}

static int receive_any_audio_track(avk_video_decoder *dec) {
  for (int i = 0; i < dec->audio_track_count; ++i) {
    AVCodecContext *ctx = dec->audio_tracks[i].ctx;
    if (!ctx) continue;
    int aret = avcodec_receive_frame(ctx, dec->frame);
    if (aret == 0) {
      int pret = avk_decode_push_audio(dec, i, dec->frame);
      av_frame_unref(dec->frame);
      if (pret < 0) {
        avk_set_av_error("avk_decode_push_audio", pret);
        return -1;
      }
      return 1;
    }
    if (aret != AVERROR(EAGAIN) && aret != AVERROR_EOF) {
      avk_set_av_error("avcodec_receive_frame(audio)", aret);
      return -1;
    }
  }
  return 0;
}

avk_frame_kind avk_video_decoder_read_next(avk_video_decoder *dec, uint8_t *rgba_out, int32_t rgba_stride_bytes,
                                           float *audio_out, int32_t audio_capacity_frames, int32_t *out_audio_frames,
                                           int64_t *out_pts_us) {
  avk_clear_error();
  if (!dec) {
    avk_set_error("Null decoder pointer.");
    return AVK_FRAME_KIND_ERROR;
  }
  if (out_audio_frames) *out_audio_frames = 0;

  for (;;) {
    if (avk_decode_drain_audio(dec, audio_out, audio_capacity_frames, out_audio_frames, out_pts_us)) {
      return AVK_FRAME_KIND_AUDIO;
    }
    if (dec->video_ctx) {
      int vret = avcodec_receive_frame(dec->video_ctx, dec->frame);
      if (vret == 0) {
        if (rgba_out && rgba_stride_bytes > 0) {
          uint8_t *dst[1] = {rgba_out};
          int dst_stride[1] = {rgba_stride_bytes};
          sws_scale(dec->sws, (const uint8_t *const *)dec->frame->data, dec->frame->linesize, 0, dec->info.height, dst,
                    dst_stride);
        }
        if (out_pts_us) *out_pts_us = avk_decode_frame_pts_us(dec->fmt->streams[dec->video_index], dec->frame);
        av_frame_unref(dec->frame);
        return AVK_FRAME_KIND_VIDEO;
      }
      if (vret != AVERROR(EAGAIN) && vret != AVERROR_EOF) {
        avk_set_av_error("avcodec_receive_frame(video)", vret);
        return AVK_FRAME_KIND_ERROR;
      }
    }
    int ares = receive_any_audio_track(dec);
    if (ares < 0) return AVK_FRAME_KIND_ERROR;
    if (ares > 0) continue;

    if (dec->eof_sent) {
      if (avk_decode_mix_audio_tracks(dec, 1) < 0) return AVK_FRAME_KIND_ERROR;
      if (avk_decode_drain_audio(dec, audio_out, audio_capacity_frames, out_audio_frames, out_pts_us)) {
        return AVK_FRAME_KIND_AUDIO;
      }
      return AVK_FRAME_KIND_EOF;
    }

    int rret = av_read_frame(dec->fmt, dec->packet);
    if (rret == AVERROR_EOF) {
      dec->eof_sent = 1;
      if (dec->video_ctx) avcodec_send_packet(dec->video_ctx, NULL);
      for (int i = 0; i < dec->audio_track_count; ++i) {
        if (dec->audio_tracks[i].ctx) avcodec_send_packet(dec->audio_tracks[i].ctx, NULL);
      }
      continue;
    }
    if (rret < 0) {
      avk_set_av_error("av_read_frame", rret);
      return AVK_FRAME_KIND_ERROR;
    }
    if (dec->packet->stream_index == dec->video_index && dec->video_ctx) {
      avcodec_send_packet(dec->video_ctx, dec->packet);
    } else {
      for (int i = 0; i < dec->audio_track_count; ++i) {
        if (dec->packet->stream_index == dec->audio_tracks[i].stream_index && dec->audio_tracks[i].ctx) {
          avcodec_send_packet(dec->audio_tracks[i].ctx, dec->packet);
          break;
        }
      }
    }
    av_packet_unref(dec->packet);
  }
}

int32_t avk_video_decoder_seek(avk_video_decoder *dec, int64_t timestamp_us) {
  avk_clear_error();
  if (!dec || timestamp_us < 0) {
    avk_set_error("Invalid decoder or negative seek timestamp.");
    return -1;
  }
  int ret = av_seek_frame(dec->fmt, -1, timestamp_us, AVSEEK_FLAG_BACKWARD);
  if (ret < 0) {
    avk_set_av_error("av_seek_frame", ret);
    return ret;
  }
  if (dec->video_ctx) avcodec_flush_buffers(dec->video_ctx);
  avk_decode_reset_audio(dec);
  dec->eof_sent = 0;
  return 0;
}

void avk_video_decoder_close(avk_video_decoder *dec) {
  if (!dec) return;
  if (dec->sws) sws_freeContext(dec->sws);
  avk_decode_close_audio(dec);
  if (dec->frame) av_frame_free(&dec->frame);
  if (dec->packet) av_packet_free(&dec->packet);
  if (dec->video_ctx) avcodec_free_context(&dec->video_ctx);
  if (dec->fmt) avformat_close_input(&dec->fmt);
  free(dec);
}
