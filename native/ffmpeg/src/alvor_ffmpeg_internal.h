#ifndef ALVOR_FFMPEG_INTERNAL_H
#define ALVOR_FFMPEG_INTERNAL_H

#define AVK_FFMPEG_BUILD 1
#include "alvor_ffmpeg.h"

#include <libavcodec/avcodec.h>
#include <libavformat/avformat.h>
#include <libavutil/audio_fifo.h>
#include <libavutil/channel_layout.h>
#include <libavutil/error.h>
#include <libavutil/imgutils.h>
#include <libavutil/opt.h>
#include <libavutil/rational.h>
#include <libswresample/swresample.h>
#include <libswscale/swscale.h>

struct avk_video_encoder {
  AVFormatContext *fmt;
  AVStream *video_stream;
  AVCodecContext *video_ctx;
  AVFrame *video_frame;
  struct SwsContext *sws;
  AVStream *audio_stream;
  AVCodecContext *audio_ctx;
  AVFrame *audio_frame;
  SwrContext *swr;
  AVAudioFifo *audio_fifo;
  AVPacket *packet;
  int32_t width;
  int32_t height;
  int32_t flip_y;
  int32_t input_audio_rate;
  int32_t input_audio_channels;
  int64_t audio_pts;
  int32_t finished;
};

#define AVK_MAX_AUDIO_TRACKS 8

typedef struct avk_audio_track {
  int stream_index;
  AVCodecContext *ctx;
  SwrContext *swr;
  AVAudioFifo *fifo;
  float gain;
} avk_audio_track;

struct avk_video_decoder {
  AVFormatContext *fmt;
  int video_index;
  AVCodecContext *video_ctx;
  struct SwsContext *sws;
  avk_audio_track audio_tracks[AVK_MAX_AUDIO_TRACKS];
  int audio_track_count;
  AVAudioFifo *audio_fifo;
  AVPacket *packet;
  AVFrame *frame;
  avk_video_info info;
  int64_t next_audio_pts_us;
  int32_t eof_sent;
};

void avk_clear_error(void);
void avk_set_error(const char *message);
void avk_set_av_error(const char *context, int av_err);

const AVCodec *avk_find_video_encoder(const char *path, avk_video_codec requested);
const AVCodec *avk_find_audio_encoder(const char *path, avk_audio_codec requested);
enum AVPixelFormat avk_pick_video_pix_fmt(const AVCodec *codec);
enum AVSampleFormat avk_pick_audio_sample_fmt(const AVCodec *codec);
int avk_pick_audio_sample_rate(const AVCodec *codec, int preferred_rate);

int avk_encode_drain_packets(AVFormatContext *fmt, AVCodecContext *ctx, AVStream *stream, AVPacket *pkt);
int avk_encode_init_audio(avk_video_encoder *enc, const char *path, const avk_video_encode_config *cfg);
int avk_encode_flush_audio(avk_video_encoder *enc, int drain_partial);

int64_t avk_decode_frame_pts_us(AVStream *stream, const AVFrame *frame);
int avk_decode_open_stream(AVFormatContext *fmt, int index, AVCodecContext **out_ctx);
int avk_decode_init_audio(avk_video_decoder *dec, int32_t target_rate, int32_t target_channels);
int avk_decode_drain_audio(avk_video_decoder *dec, float *audio_out, int32_t cap_frames, int32_t *out_frames,
                           int64_t *out_pts_us);
int avk_decode_push_audio(avk_video_decoder *dec, int track_index, const AVFrame *frame);
int avk_decode_mix_audio_tracks(avk_video_decoder *dec, int flush);
void avk_decode_reset_audio(avk_video_decoder *dec);
void avk_decode_close_audio(avk_video_decoder *dec);

#endif
