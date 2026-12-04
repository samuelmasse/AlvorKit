#include "alvor_ffmpeg_internal.h"

int avk_decode_init_audio(avk_video_decoder *dec, int audio_index, int32_t target_rate, int32_t target_channels) {
  dec->audio_index = audio_index;
  dec->info.has_audio = 1;
  dec->info.audio_sample_rate = target_rate > 0 ? target_rate : dec->audio_ctx->sample_rate;
  dec->info.audio_channels = target_channels > 0 ? target_channels : dec->audio_ctx->ch_layout.nb_channels;

  AVChannelLayout out_layout;
  av_channel_layout_default(&out_layout, dec->info.audio_channels);
  int ret = swr_alloc_set_opts2(&dec->swr, &out_layout, AV_SAMPLE_FMT_FLT, dec->info.audio_sample_rate,
                                &dec->audio_ctx->ch_layout, dec->audio_ctx->sample_fmt, dec->audio_ctx->sample_rate, 0,
                                NULL);
  av_channel_layout_uninit(&out_layout);
  if (ret < 0 || (ret = swr_init(dec->swr)) < 0) {
    avk_set_av_error("swr_init(decode)", ret);
    return ret;
  }
  dec->audio_fifo = av_audio_fifo_alloc(AV_SAMPLE_FMT_FLT, dec->info.audio_channels, 8192);
  if (!dec->audio_fifo) {
    avk_set_error("Failed to allocate decoder audio FIFO.");
    return -1;
  }
  return 0;
}

int avk_decode_drain_audio(avk_video_decoder *dec, float *audio_out, int32_t cap_frames, int32_t *out_frames,
                           int64_t *out_pts_us) {
  if (!dec->audio_fifo || av_audio_fifo_size(dec->audio_fifo) <= 0) return 0;
  int avail = av_audio_fifo_size(dec->audio_fifo);
  if (!audio_out || cap_frames <= 0) {
    av_audio_fifo_drain(dec->audio_fifo, avail);
    return 0;
  }
  int take = avail < cap_frames ? avail : cap_frames;
  void *planes[1] = {audio_out};
  int read = av_audio_fifo_read(dec->audio_fifo, planes, take);
  if (out_frames) *out_frames = read;
  if (out_pts_us) *out_pts_us = dec->next_audio_pts_us;
  if (dec->info.audio_sample_rate > 0) {
    dec->next_audio_pts_us += ((int64_t)read * 1000000LL) / dec->info.audio_sample_rate;
  }
  return read > 0 ? 1 : 0;
}

int avk_decode_push_audio(avk_video_decoder *dec, const AVFrame *frame) {
  if (av_audio_fifo_size(dec->audio_fifo) == 0) {
    dec->next_audio_pts_us = avk_decode_frame_pts_us(dec->fmt->streams[dec->audio_index], frame);
  }
  int out_cap = (int)av_rescale_rnd(swr_get_delay(dec->swr, dec->audio_ctx->sample_rate) + frame->nb_samples,
                                    dec->info.audio_sample_rate, dec->audio_ctx->sample_rate, AV_ROUND_UP);
  uint8_t **converted = NULL;
  int linesize = 0;
  int ret = av_samples_alloc_array_and_samples(&converted, &linesize, dec->info.audio_channels, out_cap,
                                               AV_SAMPLE_FMT_FLT, 0);
  if (ret < 0) return ret;
  int out_count = swr_convert(dec->swr, converted, out_cap, (const uint8_t **)frame->extended_data, frame->nb_samples);
  if (out_count >= 0) {
    ret = av_audio_fifo_realloc(dec->audio_fifo, av_audio_fifo_size(dec->audio_fifo) + out_count);
    if (ret >= 0) ret = av_audio_fifo_write(dec->audio_fifo, (void **)converted, out_count);
  } else {
    ret = out_count;
  }
  av_freep(&converted[0]);
  av_freep(&converted);
  return ret < 0 ? ret : 0;
}
