#!/usr/bin/env bash
# WORK=/tmp/gb-... dqk_trace_keys.sh :N SHOT KEY... : sends each key (or type:TEXT, or sleep:S) GAP s apart (default 0.8)
# to display :N, waits 1.5 s and saves the game's 320x200 picture as $WORK/SHOT.png.
R=$(cd "$(dirname "$0")" && pwd)
W=${WORK:?set WORK to a scratch folder}; d=$1; n=$2; shift 2
for k in "$@"; do
  case $k in
    type:*) "$R/dosbox_xvfb.sh" type "$d" "${k#type:}";;
    *) "$R/dosbox_xvfb.sh" key "$d" "$k";;
  esac
  sleep "${GAP:-0.8}"
done
sleep 1.5; "$R/dosbox_xvfb.sh" shot "$d" "$W/$n-full.png" >/dev/null
python3 - "$W/$n" <<'P'
import sys
from PIL import Image
im = Image.open(sys.argv[1] + '-full.png').convert('RGB')
im = im.crop((0, im.size[1] - 400, 640, im.size[1]))   # without DOSBox-X's menu bar
im.resize((320, 200), 0).save(sys.argv[1] + '.png')
P
