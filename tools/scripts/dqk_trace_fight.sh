#!/usr/bin/env bash
# WORK=/tmp/gb-... dqk_trace_fight.sh :N TAG [SECONDS] : fights on QUICK. While the last line of the E9 log stays the COMBAT
# instruction, looks at the screen and presses q when the member menu stands (its first line AIM USE CAST GUARD QUICK). Stops after SECONDS
# (default 100), when the script goes on, or when nothing has moved for about 10 s (a prompt: look at $WORK/fight.png).
R=$(cd "$(dirname "$0")" && pwd)
W=${WORK:?set WORK to a scratch folder}; d=$1; log=$W/i_$2.log; max=${3:-100}
last() { grep -a 'E9h: E ' "$log" | tail -1; }
from=$(last); t0=$SECONDS; same=0; old=; why='still fighting'
while (( SECONDS - t0 < max )); do
  [[ $(last) != "$from" ]] && { why="the script went on after $((SECONDS - t0)) s"; break; }
  "$R/dosbox_xvfb.sh" shot "$d" "$W/fight-full.png" >/dev/null
  r=$(python3 - "$W" <<'P'
import hashlib, sys
from PIL import Image
im = Image.open(sys.argv[1] + '/fight-full.png').convert('RGB')
im = im.crop((0, im.size[1] - 400, 640, im.size[1])).resize((320, 200), 0)
im.save(sys.argv[1] + '/fight.png')
# the member menu has two lines of grey buttons: the upper one is grey over its whole length only there
row = [im.getpixel((x, 179)) for x in range(8, 200)]
grey = sum(1 for p in row if max(p) - min(p) < 24 and p[0] > 120)
print('menu' if grey > 60 else 'none', hashlib.md5(im.tobytes()).hexdigest())
P
)
  if [[ $r == menu* ]]; then "$R/dosbox_xvfb.sh" key "$d" q; same=0
  elif [[ $r == "$old" ]]; then same=$((same + 1)); (( same > 14 )) && { why='nothing moves'; break; }
  else same=0; fi
  old=$r; sleep 0.8
done
echo "$why"
