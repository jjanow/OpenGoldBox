#!/usr/bin/env bash
# WORK=/tmp/gb-... dkk_trace_fight.sh :N LOGTAG [SECONDS] : fight a battle on QUICK. While the last line of the E9 log
# $WORK/i_LOGTAG.log stays the COMBAT instruction, looks at the screen every second and presses shift+q when the member
# menu (its highlighted first word, MOVE) is up, for at most SECONDS (default 100). "CONTINUE BATTLE" and other
# prompts are left alone: when nothing changes for 12 s it stops too. Takes $WORK/fight.png and says why it stopped.
R=$(cd "$(dirname "$0")" && pwd)
W=${WORK:?set WORK to a scratch folder}; d=$1; log=$W/i_$2.log; max=${3:-100}
last() { grep -a 'E9h: E ' "$log" | tail -1; }
from=$(last); t0=$SECONDS; same=0; old=
while (( SECONDS - t0 < max )); do
  [[ $(last) != "$from" ]] && { echo "script went on after $((SECONDS - t0)) s"; why=1; break; }
  "$R/dosbox_xvfb.sh" shot "$d" "$W/fight.png" >/dev/null
  r=$(python3 - "$W/fight.png" <<'P'
import hashlib, sys
from PIL import Image
im = Image.open(sys.argv[1]).convert('RGB'); im = im.resize((320, im.size[1] // 2), 0); h = im.size[1]
row = im.crop((0, h - 16, 32, h - 8)).tobytes(); white = sum(1 for i in range(0, len(row), 3) if min(row[i:i + 3]) > 200)
print('menu' if white > 128 else 'none', hashlib.md5(im.tobytes()).hexdigest())
P
)
  if [[ $r == menu* ]]; then "$R/dosbox_xvfb.sh" key "$d" shift+q; same=0
  elif [[ $r == "$old" ]]; then same=$((same + 1)); (( same > 12 )) && { echo "nothing moves"; why=1; break; }
  else same=0; fi
  old=$r; sleep 1
done
[[ $why ]] || echo "still fighting"
