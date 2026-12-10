#!/usr/bin/env python3
"""The Word document of the docx film: a one-page abstract two co-authors have reviewed, with
comments (a reply thread, a resolved comment, one with no range) and tracked changes (a
replacement, an insertion, a deletion, a formatting change). The people and the study are made up.

Hand-built OOXML, like tests/fixtures/make-review-docx.py, set in Liberation Serif so LibreOffice
lays it out the same on every machine. Line spacing is Word's default (1.08). (At 1.25, railmark
0.24.0 placed tracked changes one line too high: #88, fixed after 0.24.0.)

    make-proposal-docx.py OUT.docx
"""
import sys, zipfile

W = ('xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main" '
     'xmlns:w14="http://schemas.microsoft.com/office/word/2010/wordml" '
     'xmlns:w15="http://schemas.microsoft.com/office/word/2012/wordml" '
     'xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"')
NALEDI, TOM = "Naledi Dube", "Tom Becker"
D1, D2 = 'w:date="2026-11-24T09:12:00Z"', 'w:date="2026-11-25T14:40:00Z"'


def r(t, rpr=""): return f'<w:r>{rpr}<w:t xml:space="preserve">{t}</w:t></w:r>'
def p(*xs, ppr=""): return f'<w:p>{ppr}{"".join(xs)}</w:p>'
def cs(i): return f'<w:commentRangeStart w:id="{i}"/>'
def ce(i): return f'<w:commentRangeEnd w:id="{i}"/><w:r><w:commentReference w:id="{i}"/></w:r>'
def ins(i, a, t, d=D2): return f'<w:ins w:id="{i}" w:author="{a}" {d}>{r(t)}</w:ins>'
def dele(i, a, t, d=D1):
    return f'<w:del w:id="{i}" w:author="{a}" {d}><w:r><w:delText xml:space="preserve">{t}</w:delText></w:r></w:del>'


TITLE = '<w:pPr><w:spacing w:after="240"/></w:pPr>'
BOLD_TITLE = '<w:rPr><w:b/><w:sz w:val="34"/></w:rPr>'
body = [
    p(r("Reading at high magnification: a pilot study", BOLD_TITLE), ppr=TITLE),
    p(r("Readers with low vision often enlarge text until only a few words fit on the screen. At that "
        "size, finding the start of the next line takes effort, and readers lose their place. We "
        "describe a pilot study of "),
      f'<w:r><w:rPr><w:b/><w:rPrChange w:id="20" w:author="{NALEDI}" {D1}><w:rPr/></w:rPrChange></w:rPr>'
      '<w:t>rail reading</w:t></w:r>',
      r(", which keeps the reader locked to one line of text at a time.")),
    p(cs(0), r("Twelve participants"), ce(0), r(" read "), cs(2), r("four short articles"), ce(2),
      r(" each, two with a standard PDF viewer and two with rail reading. We "),
      dele(10, TOM, "utilize", D2), ins(11, TOM, "use"),
      r(" the order of conditions as a control, and record reading speed"),
      ins(12, TOM, " in words per minute"),
      r(" and the number of times readers lost their place.")),
    p(r("Readers lost their place far less often with rail reading, and their reading speed rose by a "),
      dele(13, NALEDI, "very "),
      r("significant margin. Most participants said they would choose rail reading for long documents.")),
    p(r("These results suggest that line-locked reading deserves a larger study."),
      '<w:r><w:commentReference w:id="3"/></w:r>'),
]
sect = ('<w:sectPr><w:pgSz w:w="11906" w:h="16838"/><w:pgMar w:top="1440" w:right="1440" w:bottom="1440" '
        'w:left="1440" w:header="720" w:footer="720"/></w:sectPr>')
doc = (f'<?xml version="1.0" encoding="UTF-8" standalone="yes"?><w:document {W}><w:body>'
       f'{"".join(body)}{sect}</w:body></w:document>')


def cm(i, a, t, pid, d):
    return (f'<w:comment w:id="{i}" w:author="{a}" {d}><w:p w14:paraId="{pid}"><w:r>'
            f'<w:t xml:space="preserve">{t}</w:t></w:r></w:p></w:comment>')


comments = (f'<?xml version="1.0" encoding="UTF-8" standalone="yes"?><w:comments {W}>'
            + cm(0, NALEDI, "Is twelve enough? Say why in the methods.", "00000001", D1)
            + cm(1, TOM, "The power analysis is in Appendix A. I will cite it here.", "00000002", D2)
            + cm(2, NALEDI, "List the four articles in an appendix.", "00000003", D1)
            + cm(3, TOM, "Add a sentence on the limits of a study this small.", "00000004", D2)
            + '</w:comments>')
cx = (f'<?xml version="1.0" encoding="UTF-8" standalone="yes"?><w15:commentsEx {W}>'
      '<w15:commentEx w15:paraId="00000001" w15:done="0"/>'
      '<w15:commentEx w15:paraId="00000002" w15:paraIdParent="00000001" w15:done="0"/>'
      '<w15:commentEx w15:paraId="00000003" w15:done="1"/>'
      '<w15:commentEx w15:paraId="00000004" w15:done="0"/></w15:commentsEx>')
styles = (f'<?xml version="1.0" encoding="UTF-8" standalone="yes"?><w:styles {W}><w:docDefaults><w:rPrDefault><w:rPr>'
          '<w:rFonts w:ascii="Liberation Serif" w:hAnsi="Liberation Serif" w:cs="Liberation Serif" w:eastAsia="Liberation Serif"/>'
          '<w:sz w:val="26"/><w:szCs w:val="26"/></w:rPr></w:rPrDefault><w:pPrDefault><w:pPr>'
          '<w:spacing w:after="200" w:line="259" w:lineRule="auto"/></w:pPr></w:pPrDefault></w:docDefaults></w:styles>')
ct = ('<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">'
      '<Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>'
      '<Default Extension="xml" ContentType="application/xml"/>'
      '<Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/>'
      '<Override PartName="/word/comments.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.comments+xml"/>'
      '<Override PartName="/word/commentsExtended.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.commentsExtended+xml"/>'
      '<Override PartName="/word/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.styles+xml"/></Types>')
rels = ('<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">'
        '<Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="word/document.xml"/></Relationships>')
drels = ('<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">'
         '<Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/comments" Target="comments.xml"/>'
         '<Relationship Id="rId2" Type="http://schemas.microsoft.com/office/2011/relationships/commentsExtended" Target="commentsExtended.xml"/>'
         '<Relationship Id="rIdS" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/></Relationships>')

with zipfile.ZipFile(sys.argv[1], "w") as z:
    for name, text in [("[Content_Types].xml", ct), ("_rels/.rels", rels), ("word/document.xml", doc),
                       ("word/_rels/document.xml.rels", drels), ("word/styles.xml", styles),
                       ("word/comments.xml", comments), ("word/commentsExtended.xml", cx)]:
        info = zipfile.ZipInfo(name, date_time=(2026, 1, 1, 0, 0, 0))
        info.compress_type = zipfile.ZIP_DEFLATED
        z.writestr(info, text)
