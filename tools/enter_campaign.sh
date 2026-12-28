#!/usr/bin/env bash
# Drive a freshly launched preview copy from the title screen into chapter 1
# (save slot 1) and stop as soon as the FPS mod writes its first input log.
# Mouse only: the Paradox notice appears late and its focused button is
# "Read notice", so Enter/Space/Esc there open the Steam overlay browser.
# Usage: tools/enter_campaign.sh <game_test dir> <screenshot dir>
set -u
GT="$1"; SHOTS="$2"
L="$GT/MagickaFirstPerson.log"
for i in $(seq 1 40); do
  t=$(powershell -NoProfile -c "(Get-Process Magicka -ErrorAction SilentlyContinue).MainWindowTitle")
  [ -n "$t" ] && break; sleep 2
done
sleep 12
d() { um win drive --proc Magicka focus "$@" >/dev/null 2>&1; }
ok() { d "move 773 546" "sleep 500" "click 773 546" "sleep 3000"; }
d "click 640 360" "sleep 15000"; ok; ok; ok                   # title, Paradox notice OK
d "move 520 320" "sleep 400" "click 520 320" "sleep 3500"     # Story
d "move 600 210" "sleep 400" "click 600 210" "sleep 3000"     # save slot 1
d "move 848 680" "sleep 400" "click 848 680" "sleep 10000"    # Start
for i in $(seq 1 40); do
  [ -f "$L" ] && break
  d "click 640 360" "sleep 2000"                              # advance book/dialogue
done
um win shot --exe Magicka.exe "$SHOTS/entered.png" --scale 0.5 >/dev/null 2>&1
[ -f "$L" ] && echo "in game" || echo "FPS log not found"
