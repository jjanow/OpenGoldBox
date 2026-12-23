#!/usr/bin/env bash
# WORK=/tmp/gb-... dqk_trace_walk.sh :N TAG FACING PATH : walks a path of N, E, S, W steps in the 3D view from the facing
# (N E S W): turns, steps, answers "press Return" (dqk_trace_wait.sh). Stops when the script waits in anything but the
# walk's EXIT (00) / CLRTEXT_EXIT (23). Prints the keys sent, with the instruction it stands in.
R=$(cd "$(dirname "$0")" && pwd)
d=$1; t=$2; f=$3; p=$4; o=NESW
idx() { local a=${o%%"$1"*}; echo ${#a}; }
for ((i = 0; i < ${#p}; i++)); do
  c=${p:i:1}
  case $(( ($(idx "$c") - $(idx "$f") + 4) % 4 )) in
    1) "$R/dosbox_xvfb.sh" key "$d" Right; echo -n "Right ";;
    2) "$R/dosbox_xvfb.sh" key "$d" Down; echo -n "Down ";;
    3) "$R/dosbox_xvfb.sh" key "$d" Left; echo -n "Left ";;
  esac
  f=$c; sleep 0.6; "$R/dosbox_xvfb.sh" key "$d" Up; sleep 0.6
  w=$("$R/dqk_trace_wait.sh" "$d" "$t" 40); echo "Up [$w]"
  [[ $w == "E "????" 00 "* || $w == "E "????" 23 "* ]] || { echo "stopped, facing $f, left: ${p:i+1}"; exit 1; }
done
