# Film 3: a Word review, as a PDF review. The document and its reviewers are made up
# (inputs/make-proposal-docx.py): a one-page abstract with comments, a reply, a resolved comment
# and tracked changes from two co-authors.
#
# LibreOffice shows the .docx first (opened before the recording starts), then is closed; railmark
# turns it into a PDF of the original text with every comment and change as a PDF annotation, and
# RailReader2 opens that PDF with its Comments pane.
# RailReader2 3.95's Comments pane sets its entries in the UI font (#327-#329), so they are taller than
# they were: the list scrolls 3 + 6 notches (about 50 px each) to show the reply and the resolved comment
# ("Status: Completed") together.
DURATION=${RM_DEMO_DURATION:-62}
PTR_START="1700 900"

setup_work() {
  python3 -I "$HERE/inputs/make-proposal-docx.py" "$WORK/abstract.docx"
  # A LibreOffice profile with no first-run tip or "what's new" bar.
  local U=$HOME/.config/libreoffice/4/user; mkdir -p "$U"
  local V; V=$(soffice --version 2>/dev/null | awk '{print $2}' | cut -d. -f1-2)
  cat > "$U/registrymodifications.xcu" <<XCU
<?xml version="1.0" encoding="UTF-8"?>
<oor:items xmlns:oor="http://openoffice.org/2001/registry" xmlns:xs="http://www.w3.org/2001/XMLSchema" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
<item oor:path="/org.openoffice.Office.Common/Misc"><prop oor:name="ShowTipOfTheDay" oor:op="fuse"><value>false</value></prop></item>
<item oor:path="/org.openoffice.Office.Common/Misc"><prop oor:name="FirstRun" oor:op="fuse"><value>false</value></prop></item>
<item oor:path="/org.openoffice.Setup/Product"><prop oor:name="ooSetupLastVersion" oor:op="fuse"><value>$V</value></prop></item>
<item oor:path="/org.openoffice.Office.Common/Misc"><prop oor:name="UseDocumentOOXMLLocking" oor:op="fuse"><value>false</value></prop></item>
</oor:items>
XCU
}

prepare() {
  setsid soffice --nologo --norestore "$WORK/abstract.docx" > "$TAKE_DIR/soffice.log" 2>&1 < /dev/null &
  wait_win "abstract" 60 2>/dev/null || sleep 20
  sleep 6; xdotool mousemove 1700 900   # off LibreOffice's zoom slider (its tooltip)
}

take() {
  pause 6.5;    shot word
  step close;   key ctrl+q; pause 2
  step convert; run "railmark --from-docx abstract.docx | jq -c '.[] | [.kind, .author]'"; pause 4.5; shot converted
  step open;    run "railreader2 abstract.pdf"; wait_win "^railreader2" 40; step shown; pause 7; shot opened
  step zoom;    ptr_to 960 250 900; pause 0.4; zoom_wheel up 7 1100; pause 3; shot zoomed
  step pane;    click_at 205 20 900; pause 0.6; ptr_to 248 380 500; pause 0.5
                ptr_to 560 384 300; ptr_to 652 580 400; pause 0.3; click; pause 1.2
  step widen;   drag 223 700 560 700 900; pause 2; shot pane
  step list;    ptr_to 300 640 700; pause 0.6; wheel down 3; pause 2.5; wheel down 6; pause 2.5; shot list
                ptr_to 1500 980 900; pause 3
  step end
}
