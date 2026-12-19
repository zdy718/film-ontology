# Fountain support (parser `filmos-fountain/0.1.0`)

Input: UTF-8 text, at most 5 MB. A BOM and CRLF line endings are accepted.

| Element | Import | Export | Notes |
|---|---|---|---|
| Title page (key: value) | ✅ | ✅ | Stored on the screenplay revision. |
| Scene headings (INT/EXT/EST/I/E, forced `.`) | ✅ | ✅ | Split into setting, location and time of day (the last ` - ` segment). Headings are labels, not identity. |
| Scene numbers `#12#` | ✅ | optional | |
| Action, forced action `!` | ✅ | ✅ | The writer forces ambiguous lines. |
| Character, forced `@`, extensions `(V.O.)` `(O.S.)` `(CONT'D)` | ✅ | ✅ | Character name normalised for FEATURES links. |
| Dialogue, parentheticals | ✅ | ✅ | |
| Dual dialogue `^` | ✅ | ✅ | |
| Transitions (`… TO:`, forced `>`) | ✅ | ✅ | |
| Centered `>text<` | ✅ | ✅ | |
| Sections `#`, synopses `=` | ✅ | outline mode | |
| Notes `[[…]]` | ✅ | ✅ | `[[filmos:…]]` notes carry identity markers. |
| Boneyard `/* … */` | ✅ (ignored for fingerprints) | ❌ | |
| Page breaks `===` | ✅ | ✅ | |
| Lyrics `~` | ✅ | ✅ | |
| Emphasis markup (`*`, `_`) | kept as text | kept as text | Not interpreted in 0.1. |

Unsupported or unexpected input produces **parser diagnostics** on the import run; it never makes the run fail silently.
