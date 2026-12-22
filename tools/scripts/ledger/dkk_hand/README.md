# DKoK hand readings (G3, s231 on)

One JSON file per lane: `{"tpov_0068:1234": {"d": "what differs from the pair", "v": "small change", "st": "P", "ev": "..."}}`.
`dkk_ledger.py` loads every `*.json` here in name order; a later file overrides an earlier one key by key. Keys, all
optional: `d` difference against the nearer pair, `v` verdict (same / layout only / small change / changed / new /
dead), `st` status (W = C# runs it for DKoK: name the C#, its test and the live non-test caller in `ev`; P = read, not
ported; U = not read; N = platform or by design), `ev` evidence, `lane`, `role`, `port`, `rules` (true / false: a row or not).
Name files `s231_<lane>.json`; rebuild the document with the commands in `docs/re/dkk-routine-ledger.md`.
