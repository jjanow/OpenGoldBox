#!/usr/bin/env bash
# Traced Dark Queen v1.1 boot (test copies only):  WORK=/tmp/gb-... dqk_trace_boot.sh :N TAG [SAVEFILE.QSV...]
# Builds a traced test copy in $WORK/i_TAG, starts DOSBox-X on Xvfb display :N (dosbox_xvfb.sh, null sound), passes the
# logo and credits, loads a save slot, picks Begin and answers the journal question. The E9 log is $WORK/i_TAG.log.
# A SAVEFILE goes into SAVE\ under its own name (SAVGAMB.QSV = slot B); without one there is only the shipped slot A.
# Then drive it with dqk_trace_keys.sh. Env: WORK, GOLDBOX_DQK_DIR (required), SLOT=b (default a), MENU=1 (stop at the start menu),
# SOUND=3 (DQK.CFG's sound device; CONF_MORE = more lines for the DOSBox-X conf), DEADLINE (s, default 900).
set -e
R=$(cd "$(dirname "$0")" && pwd)
W=${WORK:?set WORK to a scratch folder}; d=$1; t=$2; g=$W/i_$t; shift 2
python3 -I "$R/dqk_dosbox_game.py" "${GOLDBOX_DQK_DIR:?}" "$g" --trace --sound "${SOUND:-6}" >/dev/null
for f in "$@"; do                                     # each slot needs its vault too: without one the next SAVE asks for the disk
  cp -- "$f" "$g/SAVE/"; v=${f##*/SAVGAM}; v=VAULT${v%.*}.DAT
  if [ -e "${f%/*}/$v" ]; then cp -- "${f%/*}/$v" "$g/SAVE/"; elif [ ! -e "$g/SAVE/$v" ]; then cp -- "$g/VAULTA.DAT" "$g/SAVE/$v"; fi
done
export OUT=$W/iout_$t DEADLINE=${DEADLINE:-900} CYCLES=${CYCLES:-15000} CONF_EXTRA=$'[dosbox]\nbochs debug port e9 = true\n[log]\nlogfile='$W/i_$t.log$'\n'${CONF_MORE:-}
T=$R/dosbox_xvfb.sh
$T start "$d" "$g" $'ECLTRACE\nDQK SB220 SI7 RB330' >/dev/null
k() { "$T" key "$d" "$@"; }
sleep 5; for _ in 1 2 3; do k Return; sleep 3; done
k p; sleep 2
if [ -z "$MENU" ]; then
  k l; sleep 1.5; k t; sleep 1.5; k "${SLOT:-a}"; sleep 3; k b; sleep 3
  "$T" type "$d" x; k Return; sleep 3
fi
"$T" shot "$d" "$W/$t-boot.png"
