#!/bin/bash
# 받은 음원 → 게임용: 배경음악은 끊김 없이 반복되게(44마디 + 1마디 겹쳐 잇기), 효과음은 앞뒤 무음 자르고 음량 맞춤
# 사용: bash sounds/build.sh "/경로/Lily Pond Loop.wav"   (효과음 원본은 sounds/original/)
set -e
cd "$(dirname "$0")/.."
A=unity/Assets/PopGrid/Resources/Pond/Audio; O=sounds/original; mkdir -p "$A"
P=96.0004; XF=2.1818; E=$(python3 -c "print(${P}+${XF})")
if [ -n "$1" ]; then
  ffmpeg -hide_banner -loglevel error -y -i "$1" -filter_complex "[0:a]atrim=${XF}:${E},asetpts=PTS-STARTPTS[body];[0:a]atrim=0:${XF},asetpts=PTS-STARTPTS[head];[body][head]acrossfade=d=${XF}:c1=tri:c2=tri,volume=-3dB,aresample=44100" -ac 1 "$A/music.wav"   # 이 ffmpeg에는 ogg 인코더가 없어 wav로 (빌드할 때 Unity가 압축)
fi
proc() {
  ffmpeg -hide_banner -loglevel error -y -i "$1" -af "silenceremove=start_periods=1:start_threshold=${3}:start_duration=0.002,areverse,silenceremove=start_periods=1:start_threshold=${3}:start_duration=0.01,areverse,afade=t=in:d=0.003,apad=pad_dur=0.03" -ac 1 -ar 44100 /tmp/pg_tmp.wav
  d=$(ffprobe -v error -show_entries format=duration -of csv=p=0 /tmp/pg_tmp.wav)
  g=$(ffmpeg -hide_banner -i /tmp/pg_tmp.wav -af volumedetect -f null - 2>&1 | grep max_volume | sed 's/.*: //; s/ dB//')
  gain=$(python3 -c "print(-3-(${g}))"); st=$(python3 -c "print(max(0,${d}-0.05))")
  ffmpeg -hide_banner -loglevel error -y -i /tmp/pg_tmp.wav -af "volume=${gain}dB,afade=t=out:st=${st}:d=0.05" "$A/$2.wav"
  echo "$2 ${d}s gain ${gain}dB"
}
proc "$(ls $O/*"A single tiny w"*)" tap -45dB
proc "$(ls $O/*"A round water d"*)" grow -55dB
proc "$(ls $O/*"A fat water dro"*)" pop -45dB
proc "$(ls $O/*"Thin ice cracki"*)" ice -45dB
proc "$(ls $O/*"A tiny soft wat"*)" click -45dB
proc "$(ls $O/*"Bright marimba"*)" clear -50dB
proc "$(ls $O/*"Soft marimba pl"*)" lose -50dB
