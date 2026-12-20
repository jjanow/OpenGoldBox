# CoK hand readings (G6, s219 on)

One JSON file per lane: `{"tpov_0065:1234": ["W", "CokX.Method; CokXTests (oracle cok_x_oracle.py); live: FightKit.Create → ..."], ...}`.
`cok_ledger.py` loads every `*.json` here in name order; a later file overrides an earlier one, and all of them
override the citation pass and `COK_STATUS_HAND`. A C# citation without a reading here grades P, not W.
Status: W (the body is ported as CoK has it, oracle-checked, with a non-test caller on the live path: name the C#,
its test and the caller), P (oracle only, a seam, a stand-in, or another game's port over changed code: say what is
missing), N (platform or by design), `—` (not a routine). Name files `s219_<lane>.json`.
