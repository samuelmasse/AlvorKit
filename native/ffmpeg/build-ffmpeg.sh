#!/usr/bin/env bash
set -euo pipefail

# Builds stripped LGPL FFmpeg 7.1.x shared libraries into INSTALL_DIR.
# Args: <os: windows|linux|macos> <arch: x64|x86|arm64|arm> <src_dir> <build_dir> <install_dir>
OS_KIND="$1"
ARCH="$2"
SRC_DIR="$3"
BUILD_DIR="$4"
INSTALL_DIR="$5"

if command -v cygpath >/dev/null 2>&1; then
  SRC_DIR="$(cygpath -u "$SRC_DIR")"
  BUILD_DIR="$(cygpath -u "$BUILD_DIR")"
  INSTALL_DIR="$(cygpath -u "$INSTALL_DIR")"
fi

STAMP="$INSTALL_DIR/.alvor-ffmpeg-built"
if [[ -f "$STAMP" ]]; then
  echo "FFmpeg already built at $INSTALL_DIR"
  exit 0
fi

mkdir -p "$BUILD_DIR" "$INSTALL_DIR"
cd "$BUILD_DIR"

COMMON_FLAGS=(
  "--prefix=$INSTALL_DIR"
  "--enable-shared"
  "--disable-static"
  "--disable-programs"
  "--disable-doc"
  "--disable-debug"
  "--disable-everything"
  "--disable-network"
  "--disable-autodetect"
  "--disable-avdevice"
  "--disable-avfilter"
  "--enable-swscale"
  "--enable-swresample"
  "--enable-protocol=file"
  "--enable-muxer=mp4,webm,matroska,gif"
  "--enable-demuxer=mov,matroska,bink,gif,avi,ogg,mp3,wav"
  "--enable-decoder=h264,hevc,vp8,vp9,av1,mpeg4,ffv1,bink,binkaudio_dct,binkaudio_rdft,gif,aac,opus,vorbis,mp3,pcm_s16le,pcm_f32le"
  "--enable-parser=h264,hevc,vp8,vp9,av1,mpeg4video,gif,aac,opus,vorbis,mpegaudio"
  "--enable-bsf=h264_mp4toannexb,hevc_mp4toannexb,extract_extradata"
  "--enable-encoder=aac,mpeg4,ffv1,gif,pcm_s16le"
)

PLATFORM_FLAGS=()
if [[ "$OS_KIND" == "windows" ]]; then
  # Put MSVC cl.exe/link.exe/lib.exe first, then pure MSYS2 /usr/bin (ahead of Git Bash tools to prevent path mangling).
  CL_DIR="$(dirname "$(command -v cl.exe)")"
  export PATH="$CL_DIR:/usr/bin:$PATH"
  echo "Using cl: $(command -v cl.exe), link: $(command -v link.exe), make: $(command -v make), awk: $(command -v awk)"
  PLATFORM_FLAGS+=(
    "--toolchain=msvc"
    "--extra-cflags=-MT"
    "--extra-ldflags=-NODEFAULTLIB:msvcrt.lib"
    "--enable-mediafoundation"
    "--enable-encoder=h264_mf,hevc_mf,aac_mf"
  )
  case "$ARCH" in
    x64)   PLATFORM_FLAGS+=("--arch=x86_64") ;;
    x86)   PLATFORM_FLAGS+=("--arch=x86") ;;
    arm64) PLATFORM_FLAGS+=("--arch=aarch64" "--enable-cross-compile" "--target-os=win32" "--disable-asm") ;;
    *)     echo "Unsupported Windows arch: $ARCH" >&2; exit 1 ;;
  esac
elif [[ "$OS_KIND" == "linux" ]]; then
  PLATFORM_FLAGS+=(
    "--enable-pic"
    "--extra-ldflags=-Wl,-rpath,\$\$ORIGIN"
  )
  case "$ARCH" in
    x64)   PLATFORM_FLAGS+=("--arch=x86_64") ;;
    arm64) PLATFORM_FLAGS+=("--arch=aarch64") ;;
    arm)   PLATFORM_FLAGS+=("--arch=arm" "--enable-cross-compile" "--cross-prefix=arm-linux-gnueabihf-" "--target-os=linux") ;;
    *)     echo "Unsupported Linux arch: $ARCH" >&2; exit 1 ;;
  esac
elif [[ "$OS_KIND" == "macos" ]]; then
  MAC_MIN="${MACOSX_DEPLOYMENT_TARGET:-11.0}"
  MAC_ARCH="arm64"
  FF_ARCH="aarch64"
  if [[ "$ARCH" == "x64" ]]; then
    MAC_ARCH="x86_64"
    FF_ARCH="x86_64"
  fi
  PLATFORM_FLAGS+=(
    "--arch=$FF_ARCH"
    "--cc=clang"
    "--enable-videotoolbox"
    "--enable-audiotoolbox"
    "--enable-encoder=h264_videotoolbox,hevc_videotoolbox,aac_at"
    "--extra-cflags=-arch $MAC_ARCH -mmacosx-version-min=$MAC_MIN"
    "--extra-ldflags=-arch $MAC_ARCH -mmacosx-version-min=$MAC_MIN"
  )
  if [[ "$(uname -m)" != "$MAC_ARCH" ]]; then
    PLATFORM_FLAGS+=("--enable-cross-compile" "--target-os=darwin")
  fi
else
  echo "Unsupported OS: $OS_KIND" >&2
  exit 1
fi

"$SRC_DIR/configure" "${COMMON_FLAGS[@]}" "${PLATFORM_FLAGS[@]}"

JOBS="$(nproc 2>/dev/null || sysctl -n hw.ncpu 2>/dev/null || echo 4)"
make -j"$JOBS"
make install
touch "$STAMP"
