#!/usr/bin/env bash
#
# Regenerate static/resume.pdf from content/pages/resume.liquid.
#
#   ./deploy/make-resume-pdf.sh
#
# Wraps the resume page's body in a compact one-page print layout and prints
# it with headless Chrome (Chromium, Brave, or Edge also work). The result is
# what GET /resume serves to clients that ask for Accept: application/pdf
# (see Program.cs) — re-run this whenever the resume content changes.
#
# The resume body is copied as-is and styled with CSS only, so keep it plain
# HTML with no Liquid tags.
set -euo pipefail

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
root="$(dirname "$here")"
src="$root/content/pages/resume.liquid"
out="$root/static/resume.pdf"

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

info() { printf '\033[1;34m==>\033[0m %s\n' "$*"; }
warn() { printf '\033[1;33m!!\033[0m %s\n' "$*" >&2; }

# Front matter is <meta> lines; what remains is the page body.
grep -v -E '^<meta name="' "$src" > "$work/body.html"

# Self-contained print document: fonts are data-URI embedded in font.css, so
# the file can be printed from anywhere. The name/contact block lives here
# because the web page gets those from the site layout instead.
{
  cat <<'HTML'
<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<title>Saranga Buwaneka — Resume</title>
<style>
HTML
  cat "$root/static/fonts/font.css"
  cat <<'HTML'
</style>
<style>
  /* Print layout: A4, two columns, one page. Tokens match site.css. */
  @page { size: A4; margin: 0; }

  * { box-sizing: border-box; }

  body {
    margin: 0;
    padding: 10mm 11mm;
    background: #fff;
    color: #1c1917;
    font-family: "Instrument Sans", system-ui, sans-serif;
    font-size: 8.7pt;
    line-height: 1.3;
    -webkit-font-smoothing: antialiased;
  }

  a {
    color: inherit;
    text-decoration: underline;
    text-decoration-color: #d6d0c4;
    text-underline-offset: 0.15em;
  }

  /* — Header (name/contact; the page body's own header is hidden below) — */
  .pdf-head {
    margin-block-end: 3mm;
    padding-block-end: 2.5mm;
    border-block-end: 1px solid #d6d0c4;
  }

  .pdf-head h1 {
    margin: 0;
    font-size: 17pt;
    font-weight: 620;
    letter-spacing: -0.02em;
    line-height: 1.05;
  }

  .pdf-head .pdf-role {
    margin: 0.8mm 0 0;
    font-size: 9pt;
    color: #57534e;
  }

  .pdf-head .pdf-contact {
    margin: 0.8mm 0 0;
    font-size: 7.8pt;
    color: #57534e;
  }

  /* — Body, as two flowing columns — */
  .resume {
    column-count: 2;
    column-gap: 7mm;
    orphans: 2;
    widows: 2;
  }

  .resume__section {
    margin-block: 0 3mm;
    break-inside: auto;
  }

  .resume__section > h2 {
    margin: 0 0 1.2mm;
    font-size: 7.5pt;
    font-weight: 600;
    letter-spacing: 0.07em;
    text-transform: uppercase;
    color: #c2410c;
    break-after: avoid;
    break-inside: avoid;
  }

  .resume__entry {
    margin-block-end: 2.4mm;
    break-inside: avoid;
  }

  .resume__role {
    margin: 0;
    font-size: 9pt;
    font-weight: 600;
    letter-spacing: -0.01em;
  }

  .resume__role .resume__meta {
    font-weight: 400;
  }

  .resume__meta {
    margin: 0 0 0.6mm;
    font-size: 8pt;
    color: #57534e;
  }

  .resume__org {
    font-weight: 600;
    color: #1c1917;
  }

  .resume__list {
    margin: 0.7mm 0 0;
    padding-inline-start: 3.4mm;
    list-style: disc;
  }

  .resume__list li {
    margin-block-end: 0.7mm;
    break-inside: avoid;
  }

  .resume__list strong {
    font-weight: 600;
  }

  .resume__skills {
    display: grid;
    grid-template-columns: max-content 1fr;
    gap: 0.7mm 3mm;
    margin: 0;
    font-size: 8.2pt;
  }

  .resume__skills dt { font-weight: 600; }

  .resume__skills dd { margin: 0; color: #57534e; }

  .resume__section > p { margin: 0; }

  /* The web page carries its own header and link list; the printed page has
     both in .pdf-head instead. */
  .page-head,
  .resume__elsewhere { display: none; }
</style>
</head>
<body>
  <header class="pdf-head">
    <h1>Saranga Buwaneka</h1>
    <p class="pdf-role">Lead Full Stack Engineer @ Gapstars × OpenUp · Colombo, Sri Lanka</p>
    <p class="pdf-contact">
      <a href="mailto:bsaranga@gmail.com">bsaranga@gmail.com</a>
      · <a href="https://github.com/bsaranga">github.com/bsaranga</a>
      · <a href="https://www.linkedin.com/in/bsaranga/">linkedin.com/in/bsaranga</a>
      · <a href="https://saranga.dev">saranga.dev</a>
    </p>
  </header>
HTML
  cat "$work/body.html"
  cat <<'HTML'
</body>
</html>
HTML
} > "$work/resume.html"

chrome=""
for candidate in \
  "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome" \
  "/Applications/Google Chrome Canary.app/Contents/MacOS/Google Chrome Canary" \
  "/Applications/Chromium.app/Contents/MacOS/Chromium" \
  "/Applications/Brave Browser.app/Contents/MacOS/Brave Browser" \
  "/Applications/Microsoft Edge.app/Contents/MacOS/Microsoft Edge"
do
  if [ -x "$candidate" ]; then chrome="$candidate"; break; fi
done
[ -n "$chrome" ] || { echo "no Chrome-family browser found to print with" >&2; exit 1; }

info "printing with ${chrome##*/}"
"$chrome" --headless --disable-gpu --no-pdf-header-footer \
  --user-data-dir="$work/profile" \
  --print-to-pdf="$work/resume.pdf" \
  "file://$work/resume.html" 2> "$work/chrome.log" \
  || { warn "headless print failed:"; cat "$work/chrome.log" >&2; exit 1; }

mkdir -p "$(dirname "$out")"
mv "$work/resume.pdf" "$out"

# Count pages (raw objects plus anything inside compressed streams).
pages="$(python3 -I - "$out" <<'PY'
import re, sys, zlib

data = open(sys.argv[1], "rb").read()
pattern = re.compile(rb"/Type\s*/Page(?![sA-Za-z])")
hits = len(pattern.findall(data))
for match in re.finditer(rb"stream\r?\n(.*?)endstream", data, re.S):
    chunk = match.group(1)
    for candidate in (chunk, chunk.rstrip(b"\r\n")):
        try:
            hits += len(pattern.findall(zlib.decompress(candidate)))
            break
        except zlib.error:
            continue
print(hits)
PY
)"

info "wrote $out ($pages page(s))"
[ "$pages" = "1" ] || warn "expected a single page — tighten the print layout in this script"
