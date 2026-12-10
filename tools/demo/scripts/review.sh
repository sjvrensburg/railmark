# Film 1: an AI review. Attention Is All You Need (Vaswani et al., 2017, arXiv:1706.03762).
#
# The plan an agent wrote (inputs/review.json: five remarks on the abstract, one of each kind) is
# shown, applied with railmark, and the marked PDF opened in RailReader2: zoomed to the abstract,
# then the Comments pane, where each remark is listed under "AI Reviewer".
#
# RailReader2's coordinates are those of its own notes film (same paper, UI scale 2.25): 9 notches
# at (960, 640) bring the abstract to the middle of the frame; View is at (205, 20).
# RailReader2 3.95's Comments pane sets its entries in the UI font (#327-#329), so they are taller than
# they were: the list scrolls 4 + 6 notches (about 50 px each) to show the last remark, the note, whole.
DURATION=${RM_DEMO_DURATION:-60}

setup_work() {
  cp "$HERE/docs/attention-is-all-you-need.pdf" "$WORK/paper.pdf"
  cp "$HERE/inputs/review.json" "$WORK/review.json"
}

take() {
  pause 1.2
  step plan;   run "bat review.json"; pause 6.5; shot plan
  step apply;  key ctrl+l; pause 0.6
               run "railmark paper.pdf --apply-markup review.json | jq -c '.[] | [.type, .action]'"
               pause 4; shot applied
  step open;   run "railreader2 paper-marked.pdf"; wait_win "^railreader2" 40; step shown; pause 7; shot opened
  step zoom;   ptr_to 960 640 900; pause 0.4; zoom_wheel up 9 1100; pause 3; shot zoomed
  step pane;   click_at 205 20 900; pause 0.6; ptr_to 248 380 500; pause 0.5
               ptr_to 560 384 300; ptr_to 652 580 400; pause 0.3; click; pause 1.2
  step widen;  drag 223 700 560 700 900; pause 2; shot pane
  step list;   ptr_to 300 640 700; pause 0.6; wheel down 4; pause 2.5; wheel down 6; pause 2.5; shot list
               ptr_to 1500 980 900; pause 3
  step end
}
