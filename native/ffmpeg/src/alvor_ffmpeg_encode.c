#include "alvor_ffmpeg_internal.h"

#include <stdlib.h>
#include <string.h>

int avk_encode_drain_packets(AVFormatContext *fmt, AVCodecContext *ctx, AVStream *stream, AVPacket *pkt) {
  for (;;) {
    int ret = avcodec_receive_packet(ctx, pkt);
    if (ret == AVERROR(EAGAIN) || ret == AVERROR_EOF) return 0;
    if (ret < 0) {
      avk_set_av_error("avcodec_receive_packet", ret);
      return ret;
    }
    av_packet_rescale_ts(pkt, ctx->time_base, stream->time_base);
    pkt->stream_index = stream->index;
    ret = av_interleaved_write_frame(fmt, pkt);
    av_packet_unref(pkt);
    if (ret < 0) {
      avk_set_av_error("av_interleaved_write_frame", ret);
      return ret;
    }
  }
}

static int open_video_codec(avk_video_encoder *enc, const AVCodec *codec, const avk_video_encode_config *cfg) {
  enc->video_ctx = avcodec_alloc_context3(codec);
  if (!enc->video_ctx) {
    avk_set_error("Failed to allocate video codec context.");
    return -1;
  }
  enc->video_ctx->width = cfg->width;
  enc->video_ctx->height = cfg->height;
  enc->video_ctx->time_base = (AVRational){cfg->fps_den, cfg->fps_num};
  enc->video_ctx->framerate = (AVRational){cfg->fps_num, cfg->fps_den};
  enc->video_ctx->pix_fmt = avk_pick_video_pix_fmt(codec);
  AVDictionary *codec_opts = NULL;
  if (codec->id == AV_CODEC_ID_FFV1) {
    enc->video_ctx->level = 3;
    enc->video_ctx->gop_size = 1;
    enc->video_ctx->thread_count = 0;
    enc->video_ctx->thread_type = FF_THREAD_SLICE;
    av_dict_set(&codec_opts, "slices", "16", 0);
    av_dict_set(&codec_opts, "coder", "1", 0);
  } else {
    enc->video_ctx->gop_size = cfg->fps_num / (cfg->fps_den > 0 ? cfg->fps_den : 1);
    if (enc->video_ctx->gop_size < 1) enc->video_ctx->gop_size = 30;
    enc->video_ctx->max_b_frames = 0;
    int64_t bitrate = cfg->video_bitrate > 0 ? cfg->video_bitrate : (int64_t)cfg->width * cfg->height * 6;
    if (bitrate < 1000000) bitrate = 1000000;
    enc->video_ctx->bit_rate = bitrate;
  }
  if (enc->fmt->oformat->flags & AVFMT_GLOBALHEADER) enc->video_ctx->flags |= AV_CODEC_FLAG_GLOBAL_HEADER;
  int ret = avcodec_open2(enc->video_ctx, codec, &codec_opts);
  av_dict_free(&codec_opts);
  if (ret < 0) {
    avcodec_free_context(&enc->video_ctx);
    avk_set_av_error("avcodec_open2(video)", ret);
  }
  return ret;
}

static int init_video_stream(avk_video_encoder *enc, const char *path, const avk_video_encode_config *cfg) {
  const AVCodec *codec = avk_find_video_encoder(path, cfg->video_codec);
  if (!codec) {
    avk_set_error("No matching FFmpeg video encoder is available.");
    return -1;
  }
  enc->video_stream = avformat_new_stream(enc->fmt, NULL);
  if (!enc->video_stream) {
    avk_set_error("Failed to allocate video stream.");
    return -1;
  }
  int ret = open_video_codec(enc, codec, cfg);
  if (ret < 0 && cfg->video_codec == AVK_VIDEO_CODEC_AUTO && codec->id != AV_CODEC_ID_MPEG4 &&
      codec->id != AV_CODEC_ID_GIF) {
    const AVCodec *fallback = avcodec_find_encoder(AV_CODEC_ID_MPEG4);
    if (fallback) ret = open_video_codec(enc, fallback, cfg);
  }
  if (ret < 0) return ret;
  ret = avcodec_parameters_from_context(enc->video_stream->codecpar, enc->video_ctx);
  if (ret < 0) {
    avk_set_av_error("avcodec_parameters_from_context(video)", ret);
    return ret;
  }
  enc->video_stream->time_base = enc->video_ctx->time_base;
  enc->video_frame = av_frame_alloc();
  if (!enc->video_frame) {
    avk_set_error("Failed to allocate video frame.");
    return -1;
  }
  enc->video_frame->format = enc->video_ctx->pix_fmt;
  enc->video_frame->width = cfg->width;
  enc->video_frame->height = cfg->height;
  ret = av_frame_get_buffer(enc->video_frame, 32);
  if (ret < 0) {
    avk_set_av_error("av_frame_get_buffer(video)", ret);
    return ret;
  }
  enc->sws = sws_getContext(cfg->width, cfg->height, AV_PIX_FMT_RGBA, cfg->width, cfg->height,
                            enc->video_ctx->pix_fmt, SWS_BILINEAR, NULL, NULL, NULL);
  if (!enc->sws) {
    avk_set_error("sws_getContext failed.");
    return -1;
  }
  return 0;
}

avk_video_encoder *avk_video_encoder_open(const char *path, const avk_video_encode_config *config) {
  avk_clear_error();
  if (!path || !config || config->width <= 0 || config->height <= 0 || config->fps_num <= 0 || config->fps_den <= 0) {
    avk_set_error("Invalid encoder path or configuration.");
    return NULL;
  }
  avk_video_encoder *enc = (avk_video_encoder *)calloc(1, sizeof(avk_video_encoder));
  if (!enc) {
    avk_set_error("Out of memory allocating encoder.");
    return NULL;
  }
  enc->width = config->width;
  enc->height = config->height;
  enc->flip_y = config->flip_y;
  enc->packet = av_packet_alloc();
  int ret = avformat_alloc_output_context2(&enc->fmt, NULL, NULL, path);
  if (ret < 0 || !enc->fmt || !enc->packet) {
    avk_set_av_error("avformat_alloc_output_context2", ret < 0 ? ret : AVERROR(ENOMEM));
    avk_video_encoder_close(enc);
    return NULL;
  }
  if (init_video_stream(enc, path, config) < 0 || avk_encode_init_audio(enc, path, config) < 0) {
    avk_video_encoder_close(enc);
    return NULL;
  }
  if (!(enc->fmt->oformat->flags & AVFMT_NOFILE)) {
    ret = avio_open(&enc->fmt->pb, path, AVIO_FLAG_WRITE);
    if (ret < 0) {
      avk_set_av_error("avio_open", ret);
      avk_video_encoder_close(enc);
      return NULL;
    }
  }
  AVDictionary *mux_opts = NULL;
  if (enc->fmt->oformat && enc->fmt->oformat->name && strstr(enc->fmt->oformat->name, "mp4")) {
    av_dict_set(&mux_opts, "movflags", "+faststart", 0);
  }
  ret = avformat_write_header(enc->fmt, &mux_opts);
  av_dict_free(&mux_opts);
  if (ret < 0) {
    avk_set_av_error("avformat_write_header", ret);
    avk_video_encoder_close(enc);
    return NULL;
  }
  return enc;
}

int32_t avk_video_encoder_write_video_rgba(avk_video_encoder *enc, const uint8_t *rgba, int32_t stride_bytes,
                                           int64_t pts_index) {
  avk_clear_error();
  if (!enc || !rgba || stride_bytes <= 0 || enc->finished) {
    avk_set_error("Invalid video frame arguments or encoder already finished.");
    return -1;
  }
  int ret = av_frame_make_writable(enc->video_frame);
  if (ret < 0) {
    avk_set_av_error("av_frame_make_writable", ret);
    return ret;
  }
  const uint8_t *src_slices[1] = {enc->flip_y ? rgba + (size_t)(enc->height - 1) * (size_t)stride_bytes : rgba};
  int src_strides[1] = {enc->flip_y ? -stride_bytes : stride_bytes};
  sws_scale(enc->sws, src_slices, src_strides, 0, enc->height, enc->video_frame->data, enc->video_frame->linesize);
  enc->video_frame->pts = pts_index;

  ret = avcodec_send_frame(enc->video_ctx, enc->video_frame);
  if (ret < 0) {
    avk_set_av_error("avcodec_send_frame(video)", ret);
    return ret;
  }
  return avk_encode_drain_packets(enc->fmt, enc->video_ctx, enc->video_stream, enc->packet);
}

int32_t avk_video_encoder_finish(avk_video_encoder *enc) {
  avk_clear_error();
  if (!enc || enc->finished) return 0;
  enc->finished = 1;

  int ret = avcodec_send_frame(enc->video_ctx, NULL);
  if (ret >= 0) ret = avk_encode_drain_packets(enc->fmt, enc->video_ctx, enc->video_stream, enc->packet);
  if (ret < 0) return ret;

  if (enc->audio_ctx) {
    ret = avk_encode_flush_audio(enc, 1);
    if (ret < 0) return ret;
    ret = avcodec_send_frame(enc->audio_ctx, NULL);
    if (ret >= 0) ret = avk_encode_drain_packets(enc->fmt, enc->audio_ctx, enc->audio_stream, enc->packet);
    if (ret < 0) return ret;
  }
  ret = av_write_trailer(enc->fmt);
  if (ret < 0) {
    avk_set_av_error("av_write_trailer", ret);
    return ret;
  }
  if (enc->fmt->pb && !(enc->fmt->oformat->flags & AVFMT_NOFILE)) avio_closep(&enc->fmt->pb);
  return 0;
}

void avk_video_encoder_close(avk_video_encoder *enc) {
  if (!enc) return;
  if (enc->fmt && enc->fmt->pb && !(enc->fmt->oformat->flags & AVFMT_NOFILE)) avio_closep(&enc->fmt->pb);
  if (enc->sws) sws_freeContext(enc->sws);
  if (enc->swr) swr_free(&enc->swr);
  if (enc->audio_fifo) av_audio_fifo_free(enc->audio_fifo);
  if (enc->video_frame) av_frame_free(&enc->video_frame);
  if (enc->audio_frame) av_frame_free(&enc->audio_frame);
  if (enc->packet) av_packet_free(&enc->packet);
  if (enc->video_ctx) avcodec_free_context(&enc->video_ctx);
  if (enc->audio_ctx) avcodec_free_context(&enc->audio_ctx);
  if (enc->fmt) avformat_free_context(enc->fmt);
  free(enc);
}
