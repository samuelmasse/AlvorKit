#include "alvor_ffmpeg_internal.h"

int avk_encode_init_audio(avk_video_encoder *enc, const char *path, const avk_video_encode_config *cfg) {
  if (cfg->audio_codec == AVK_AUDIO_CODEC_NONE || cfg->audio_sample_rate <= 0 || cfg->audio_channels <= 0) return 0;
  const AVCodec *codec = avk_find_audio_encoder(path, cfg->audio_codec);
  if (!codec) return 0;

  enc->audio_stream = avformat_new_stream(enc->fmt, NULL);
  enc->audio_ctx = avcodec_alloc_context3(codec);
  if (!enc->audio_stream || !enc->audio_ctx) {
    avk_set_error("Failed to allocate audio stream or codec context.");
    return -1;
  }
  enc->audio_ctx->sample_fmt = avk_pick_audio_sample_fmt(codec);
  enc->audio_ctx->sample_rate = avk_pick_audio_sample_rate(codec, cfg->audio_sample_rate);
  av_channel_layout_default(&enc->audio_ctx->ch_layout, cfg->audio_channels);
  enc->audio_ctx->bit_rate = cfg->audio_bitrate > 0 ? cfg->audio_bitrate : 192000;
  enc->audio_ctx->time_base = (AVRational){1, enc->audio_ctx->sample_rate};
  if (enc->fmt->oformat->flags & AVFMT_GLOBALHEADER) enc->audio_ctx->flags |= AV_CODEC_FLAG_GLOBAL_HEADER;

  int ret = avcodec_open2(enc->audio_ctx, codec, NULL);
  if (ret < 0) {
    avk_set_av_error("avcodec_open2(audio)", ret);
    return ret;
  }
  ret = avcodec_parameters_from_context(enc->audio_stream->codecpar, enc->audio_ctx);
  if (ret < 0) {
    avk_set_av_error("avcodec_parameters_from_context(audio)", ret);
    return ret;
  }
  enc->audio_stream->time_base = enc->audio_ctx->time_base;

  AVChannelLayout in_layout;
  av_channel_layout_default(&in_layout, cfg->audio_channels);
  ret = swr_alloc_set_opts2(&enc->swr, &enc->audio_ctx->ch_layout, enc->audio_ctx->sample_fmt,
                            enc->audio_ctx->sample_rate, &in_layout, AV_SAMPLE_FMT_FLT, cfg->audio_sample_rate, 0, NULL);
  av_channel_layout_uninit(&in_layout);
  if (ret < 0 || (ret = swr_init(enc->swr)) < 0) {
    avk_set_av_error("swr_init(encode)", ret);
    return ret;
  }
  int frame_size = enc->audio_ctx->frame_size > 0 ? enc->audio_ctx->frame_size : 1024;
  enc->audio_fifo = av_audio_fifo_alloc(enc->audio_ctx->sample_fmt, enc->audio_ctx->ch_layout.nb_channels,
                                        frame_size * 4);
  enc->audio_frame = av_frame_alloc();
  if (!enc->audio_fifo || !enc->audio_frame) {
    avk_set_error("Failed to allocate audio FIFO or frame.");
    return -1;
  }
  enc->input_audio_rate = cfg->audio_sample_rate;
  enc->input_audio_channels = cfg->audio_channels;
  return 0;
}

int avk_encode_flush_audio(avk_video_encoder *enc, int drain_partial) {
  int frame_size = enc->audio_ctx->frame_size > 0 ? enc->audio_ctx->frame_size : 1024;
  while (av_audio_fifo_size(enc->audio_fifo) >= frame_size ||
         (drain_partial && av_audio_fifo_size(enc->audio_fifo) > 0)) {
    int count = av_audio_fifo_size(enc->audio_fifo);
    if (count > frame_size) count = frame_size;
    av_frame_unref(enc->audio_frame);
    enc->audio_frame->nb_samples = count;
    av_channel_layout_copy(&enc->audio_frame->ch_layout, &enc->audio_ctx->ch_layout);
    enc->audio_frame->format = enc->audio_ctx->sample_fmt;
    enc->audio_frame->sample_rate = enc->audio_ctx->sample_rate;
    int ret = av_frame_get_buffer(enc->audio_frame, 0);
    if (ret < 0) {
      avk_set_av_error("av_frame_get_buffer(audio)", ret);
      return ret;
    }
    if (av_audio_fifo_read(enc->audio_fifo, (void **)enc->audio_frame->data, count) < count) {
      avk_set_error("av_audio_fifo_read underrun.");
      return -1;
    }
    enc->audio_frame->pts = enc->audio_pts;
    enc->audio_pts += count;
    ret = avcodec_send_frame(enc->audio_ctx, enc->audio_frame);
    if (ret < 0) {
      avk_set_av_error("avcodec_send_frame(audio)", ret);
      return ret;
    }
    ret = avk_encode_drain_packets(enc->fmt, enc->audio_ctx, enc->audio_stream, enc->packet);
    if (ret < 0) return ret;
  }
  return 0;
}

int32_t avk_video_encoder_write_audio_f32(avk_video_encoder *enc, const float *samples, int32_t frame_count) {
  avk_clear_error();
  if (!enc || enc->finished) {
    avk_set_error("Invalid encoder or encoder already finished.");
    return -1;
  }
  if (!enc->audio_ctx || frame_count <= 0) return 0;
  if (!samples) {
    avk_set_error("Null audio sample buffer.");
    return -1;
  }
  int out_cap = (int)av_rescale_rnd(swr_get_delay(enc->swr, enc->input_audio_rate) + frame_count,
                                    enc->audio_ctx->sample_rate, enc->input_audio_rate, AV_ROUND_UP);
  uint8_t **converted = NULL;
  int linesize = 0;
  int ret = av_samples_alloc_array_and_samples(&converted, &linesize, enc->audio_ctx->ch_layout.nb_channels, out_cap,
                                               enc->audio_ctx->sample_fmt, 0);
  if (ret < 0) {
    avk_set_av_error("av_samples_alloc_array_and_samples", ret);
    return ret;
  }
  const uint8_t *in_planes[1] = {(const uint8_t *)samples};
  int out_count = swr_convert(enc->swr, converted, out_cap, in_planes, frame_count);
  if (out_count < 0) {
    av_freep(&converted[0]);
    av_freep(&converted);
    avk_set_av_error("swr_convert(encode)", out_count);
    return out_count;
  }
  ret = av_audio_fifo_realloc(enc->audio_fifo, av_audio_fifo_size(enc->audio_fifo) + out_count);
  if (ret >= 0) ret = av_audio_fifo_write(enc->audio_fifo, (void **)converted, out_count);
  av_freep(&converted[0]);
  av_freep(&converted);
  if (ret < 0) {
    avk_set_av_error("av_audio_fifo_write", ret);
    return ret;
  }
  return avk_encode_flush_audio(enc, 0);
}
