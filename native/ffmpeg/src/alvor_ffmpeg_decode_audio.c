#include "alvor_ffmpeg_internal.h"

#include <string.h>

#define AVK_MIX_CHUNK_FRAMES 512

static int is_bink_container(const AVFormatContext *fmt) {
  return fmt && fmt->iformat && fmt->iformat->name && strstr(fmt->iformat->name, "bink") != NULL;
}

static float pick_bink_track_gain(int track_ordinal, int src_channels, int out_channels) {
  if (track_ordinal == 0) return 1.0f;
  if (src_channels == 1 && out_channels >= 2) {
    // swresample already applies sqrt(1/2) (-3 dB) when upmixing mono to stereo.
    // Track 1 = Center (-3 dB net), Track 2 = LFE (-6 dB net via extra sqrt(1/2)).
    return track_ordinal == 1 ? 1.0f : 0.70710678f;
  }
  return 0.70710678f;
}

static int init_audio_track(avk_video_decoder *dec, int track_idx, int stream_index, float gain) {
  avk_audio_track *t = &dec->audio_tracks[track_idx];
  t->stream_index = stream_index;
  t->gain = gain;
  if (avk_decode_open_stream(dec->fmt, stream_index, &t->ctx) < 0) return -1;

  AVChannelLayout out_layout;
  av_channel_layout_default(&out_layout, dec->info.audio_channels);
  int ret = swr_alloc_set_opts2(&t->swr, &out_layout, AV_SAMPLE_FMT_FLT, dec->info.audio_sample_rate,
                                &t->ctx->ch_layout, t->ctx->sample_fmt, t->ctx->sample_rate, 0, NULL);
  av_channel_layout_uninit(&out_layout);
  if (ret < 0 || (ret = swr_init(t->swr)) < 0) {
    avk_set_av_error("swr_init(decode)", ret);
    return ret;
  }
  t->fifo = av_audio_fifo_alloc(AV_SAMPLE_FMT_FLT, dec->info.audio_channels, 8192);
  if (!t->fifo) {
    avk_set_error("Failed to allocate track audio FIFO.");
    return -1;
  }
  return 0;
}

int avk_decode_init_audio(avk_video_decoder *dec, int32_t target_rate, int32_t target_channels) {
  int best = av_find_best_stream(dec->fmt, AVMEDIA_TYPE_AUDIO, -1, -1, NULL, 0);
  if (best < 0) return 0;

  AVCodecParameters *primary_par = dec->fmt->streams[best]->codecpar;
  int stream_indices[AVK_MAX_AUDIO_TRACKS];
  int count = 0;
  if (is_bink_container(dec->fmt)) {
    for (unsigned int i = 0; i < dec->fmt->nb_streams && count < AVK_MAX_AUDIO_TRACKS; ++i) {
      AVCodecParameters *par = dec->fmt->streams[i]->codecpar;
      if (par->codec_type == AVMEDIA_TYPE_AUDIO && par->sample_rate == primary_par->sample_rate) {
        stream_indices[count++] = (int)i;
      }
    }
  }
  if (count <= 0) {
    stream_indices[0] = best;
    count = 1;
  }

  dec->info.has_audio = 1;
  dec->info.audio_sample_rate = target_rate > 0 ? target_rate : primary_par->sample_rate;
  dec->info.audio_channels = target_channels > 0 ? target_channels : primary_par->ch_layout.nb_channels;
  if (count > 1 && target_channels <= 0 && dec->info.audio_channels < 2) dec->info.audio_channels = 2;

  for (int i = 0; i < count; ++i) {
    AVCodecParameters *par = dec->fmt->streams[stream_indices[i]]->codecpar;
    float gain = count > 1 ? pick_bink_track_gain(i, par->ch_layout.nb_channels, dec->info.audio_channels) : 1.0f;
    dec->audio_track_count = i + 1;
    if (init_audio_track(dec, i, stream_indices[i], gain) < 0) return -1;
  }

  if (count > 1) {
    dec->audio_fifo = av_audio_fifo_alloc(AV_SAMPLE_FMT_FLT, dec->info.audio_channels, 8192);
    if (!dec->audio_fifo) {
      avk_set_error("Failed to allocate mixed audio FIFO.");
      return -1;
    }
  }
  return 0;
}

static AVAudioFifo *output_fifo(avk_video_decoder *dec) {
  if (dec->audio_track_count == 1) return dec->audio_tracks[0].fifo;
  return dec->audio_fifo;
}

int avk_decode_mix_audio_tracks(avk_video_decoder *dec, int flush) {
  if (dec->audio_track_count <= 1 || !dec->audio_fifo) return 0;

  int ch = dec->info.audio_channels;
  if (ch <= 0 || ch > 8) return 0;

  for (;;) {
    int ready = flush ? 0 : av_audio_fifo_size(dec->audio_tracks[0].fifo);
    for (int i = 0; i < dec->audio_track_count; ++i) {
      int sz = av_audio_fifo_size(dec->audio_tracks[i].fifo);
      if (flush) {
        if (sz > ready) ready = sz;
      } else {
        if (sz < ready) ready = sz;
      }
    }
    if (ready <= 0) break;

    int chunk = ready < AVK_MIX_CHUNK_FRAMES ? ready : AVK_MIX_CHUNK_FRAMES;
    float mixed[AVK_MIX_CHUNK_FRAMES * 8];
    float temp[AVK_MIX_CHUNK_FRAMES * 8];
    int total_samples = chunk * ch;
    memset(mixed, 0, (size_t)total_samples * sizeof(float));

    for (int i = 0; i < dec->audio_track_count; ++i) {
      int avail = av_audio_fifo_size(dec->audio_tracks[i].fifo);
      int take = avail < chunk ? avail : chunk;
      if (take <= 0) continue;
      void *planes[1] = {temp};
      int got = av_audio_fifo_read(dec->audio_tracks[i].fifo, planes, take);
      float g = dec->audio_tracks[i].gain;
      int n = got * ch;
      for (int s = 0; s < n; ++s) mixed[s] += temp[s] * g;
    }
    for (int s = 0; s < total_samples; ++s) {
      if (mixed[s] > 1.0f) mixed[s] = 1.0f;
      else if (mixed[s] < -1.0f) mixed[s] = -1.0f;
    }

    int ret = av_audio_fifo_realloc(dec->audio_fifo, av_audio_fifo_size(dec->audio_fifo) + chunk);
    if (ret < 0) return ret;
    void *out_planes[1] = {mixed};
    ret = av_audio_fifo_write(dec->audio_fifo, out_planes, chunk);
    if (ret < 0) return ret;
  }
  return 0;
}

int avk_decode_drain_audio(avk_video_decoder *dec, float *audio_out, int32_t cap_frames, int32_t *out_frames,
                           int64_t *out_pts_us) {
  AVAudioFifo *fifo = output_fifo(dec);
  if (!fifo || av_audio_fifo_size(fifo) <= 0) return 0;
  int avail = av_audio_fifo_size(fifo);
  if (!audio_out || cap_frames <= 0) {
    av_audio_fifo_drain(fifo, avail);
    return 0;
  }
  int take = avail < cap_frames ? avail : cap_frames;
  void *planes[1] = {audio_out};
  int read = av_audio_fifo_read(fifo, planes, take);
  if (out_frames) *out_frames = read;
  if (out_pts_us) *out_pts_us = dec->next_audio_pts_us;
  if (dec->info.audio_sample_rate > 0) {
    dec->next_audio_pts_us += ((int64_t)read * 1000000LL) / dec->info.audio_sample_rate;
  }
  return read > 0 ? 1 : 0;
}

int avk_decode_push_audio(avk_video_decoder *dec, int track_index, const AVFrame *frame) {
  avk_audio_track *t = &dec->audio_tracks[track_index];
  AVAudioFifo *out = output_fifo(dec);
  if (track_index == 0 && out && av_audio_fifo_size(out) == 0 && av_audio_fifo_size(t->fifo) == 0) {
    dec->next_audio_pts_us = avk_decode_frame_pts_us(dec->fmt->streams[t->stream_index], frame);
  }
  int out_cap = (int)av_rescale_rnd(swr_get_delay(t->swr, t->ctx->sample_rate) + frame->nb_samples,
                                    dec->info.audio_sample_rate, t->ctx->sample_rate, AV_ROUND_UP);
  uint8_t **converted = NULL;
  int linesize = 0;
  int ret = av_samples_alloc_array_and_samples(&converted, &linesize, dec->info.audio_channels, out_cap,
                                               AV_SAMPLE_FMT_FLT, 0);
  if (ret < 0) return ret;
  int out_count = swr_convert(t->swr, converted, out_cap, (const uint8_t **)frame->extended_data, frame->nb_samples);
  if (out_count >= 0) {
    ret = av_audio_fifo_realloc(t->fifo, av_audio_fifo_size(t->fifo) + out_count);
    if (ret >= 0) ret = av_audio_fifo_write(t->fifo, (void **)converted, out_count);
  } else {
    ret = out_count;
  }
  av_freep(&converted[0]);
  av_freep(&converted);
  if (ret < 0) return ret;
  return avk_decode_mix_audio_tracks(dec, 0);
}

void avk_decode_reset_audio(avk_video_decoder *dec) {
  for (int i = 0; i < dec->audio_track_count; ++i) {
    if (dec->audio_tracks[i].ctx) avcodec_flush_buffers(dec->audio_tracks[i].ctx);
    if (dec->audio_tracks[i].fifo) av_audio_fifo_reset(dec->audio_tracks[i].fifo);
  }
  if (dec->audio_fifo) av_audio_fifo_reset(dec->audio_fifo);
}

void avk_decode_close_audio(avk_video_decoder *dec) {
  for (int i = 0; i < dec->audio_track_count; ++i) {
    if (dec->audio_tracks[i].swr) swr_free(&dec->audio_tracks[i].swr);
    if (dec->audio_tracks[i].fifo) av_audio_fifo_free(dec->audio_tracks[i].fifo);
    if (dec->audio_tracks[i].ctx) avcodec_free_context(&dec->audio_tracks[i].ctx);
  }
  dec->audio_track_count = 0;
  if (dec->audio_fifo) av_audio_fifo_free(dec->audio_fifo);
  dec->audio_fifo = NULL;
}
