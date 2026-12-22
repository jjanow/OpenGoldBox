#!/usr/bin/env bash
# Interactive traced DKoK v1.10 boot (test copies only):  WORK=/tmp/gb-... dkk_trace_boot.sh :N TAG [SAVEDIR]
# Builds a traced test copy in $WORK/i_TAG, starts DOSBox-X on Xvfb display :N (dosbox_xvfb.sh, null sound), passes
# the logo, credits and PLAY / DEMO line, loads save slot A (from SAVEDIR if given, else the shipped party), picks
# Begin Adventuring and answers the journal question. Leaves the game running; the E9 log is $WORK/i_TAG.log.
# Then send keys with dkk_trace_keys.sh and turn the log into a trace with  sed 's/.*E9h: //'  on its E9h lines.
# Env: WORK, GOLDBOX_DKK_DIR (required), SLOT=b (load that slot; a save names its member files, so it keeps its
# letter), MENU=1 (stop at the start menu, nothing loaded), COK=DIR (Champions' save files, put into KRYNN/SAVE for
# the import), DEADLINE (s, default 1500).
set -e
R=$(cd "$(dirname "$0")" && pwd)
W=${WORK:?set WORK to a scratch folder}; d=$1; t=$2; g=$W/i_$t
python3 -I "$R/dkk_dosbox_game.py" "${GOLDBOX_DKK_DIR:?}" "$g" --trace ${COK:+--cok "$COK"} >/dev/null
[ -n "$3" ] && cp "$3"/* "$g/SAVE/"
export OUT=$W/iout_$t DEADLINE=${DEADLINE:-1500} MACHINE=ega CYCLES=10000 CONF_EXTRA=$'[dosbox]\nbochs debug port e9 = true\n[log]\nlogfile='$W/i_$t.log
T=$R/dosbox_xvfb.sh
$T start "$d" "$g" $'ECLTRACE\nSTART' >/dev/null
k() { "$T" key "$d" "$@"; }
sleep 6; for _ in 1 2 3 4; do k Return; sleep 4.5; done
if [ -z "$MENU" ]; then
  k Down Down Return; sleep 2; k shift+d; sleep 2; k "shift+${SLOT:-a}"; sleep 5  # Load Saved Game, DEATH, slot A
  k Down Down Down Down Down; sleep 1; k Return; sleep 5                  # Begin Adventuring
  "$T" type "$d" x; k Return; sleep 6
fi
echo booted
