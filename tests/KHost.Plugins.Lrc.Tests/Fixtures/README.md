# Test fixtures

Files read by the tests. Each is listed with where it came from and its licence; only files whose
licence fits this MIT repository are kept here.

| file | what it holds | source | licence |
|---|---|---|---|
| `eslyric-inline-stamps.lrc` | The ESLyric variant of Enhanced LRC: `[mm:ss.xxx]` stamps between the words of a line rather than `<mm:ss.xx>`, as in the AMLL TTML DB's `.eslrc` files. A CJK line with a stamp per character and no spaces, a Latin line with spaces, a space stamped on its own followed by the `[00:00.000]` placeholder ESLyric writes after it, and a last line with no closing stamp. Counting words only, no real lyrics. | Hand-made for this repository, after the structure of `am-lyrics/1118757873.eslrc` in https://github.com/amll-dev/amll-ttml-db (whose lyrics are not copied) | MIT, as this repository |
