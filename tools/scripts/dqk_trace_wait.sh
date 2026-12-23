#!/usr/bin/env bash
# WORK=/tmp/gb-... dqk_trace_wait.sh :N TAG [SECONDS] : presses Return for as long as the E9 log $WORK/i_TAG.log stands at a
# WAITKEY, JOURNAL or DAMAGE (1D, 1F, 2E), then says which instruction the program waits in (a menu, COMBAT, EXIT = the walk). At most
# SECONDS (default 60).
R=$(cd "$(dirname "$0")" && pwd)
W=${WORK:?set WORK to a scratch folder}; d=$1; log=$W/i_$2.log; max=${3:-60}
last() { tail -c 4000 "$log" | grep -a 'E9h: E ' | tail -1 | sed 's/.*E9h: //'; }
t0=$SECONDS; old=; same=0; n=0
while (( SECONDS - t0 < max )); do
  size=$(stat -c %s "$log"); l=$(last)
  if [[ $size == "$old" ]]; then same=$((same + 1)); else same=0; fi
  old=$size
  if (( same >= 7 )); then
    [[ $l == "E "????" 1D "* || $l == "E "????" 1F "* || $l == "E "????" 2E "* ]] || break
    "$R/dosbox_xvfb.sh" key "$d" Return; n=$((n + 1)); same=0
  fi
  sleep 0.4
done
echo "$l (Return x $n)"
