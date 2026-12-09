# Film 2: notes out of a PDF. Attention Is All You Need (Vaswani et al., 2017, arXiv:1706.03762).
#
# The paper carries a reader's highlights and comments, written before the take by railmark itself
# from inputs/highlights.json (the same PDF annotations RailReader2 or Acrobat would write). The take
# turns them into Markdown filed under the paper's headings, pages through it with bat, shows one
# record of the JSON an agent would read, then exports the whole paper and lists its headings.
DURATION=${RM_DEMO_DURATION:-56}

setup_work() {
  railmark "$HERE/docs/attention-is-all-you-need.pdf" --apply-markup "$HERE/inputs/highlights.json" \
    -o "$WORK/paper.pdf" > /dev/null 2>&1
}

take() {
  pause 1.2
  step extract; run "railmark paper.pdf -o notes.md"; pause 2.2
  step read;    run "bat notes.md"; pause 5; shot notes1
                key space; pause 5; shot notes2; key q; pause 0.6
  step json;    key ctrl+l; pause 0.5
                run "railmark paper.pdf --format json -o - | jq '.annotations[0]'"; pause 6; shot json
  step export;  key ctrl+l; pause 0.5
                run "railmark paper.pdf --export --no-vlm -o paper.md"; pause 4.5; shot export
                key ctrl+l; pause 0.4
                run "grep '^#' paper.md | bat -l md"; pause 6; shot paper1
  pause 1
  step end
}
