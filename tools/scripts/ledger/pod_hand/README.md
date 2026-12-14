# PoD hand readings (s186)

One JSON file per reading pass: `{"tpov_00ec:3497": ["W", "PodX.Method, the program's keys; PodXTests"], ...}`.
`pod_ledger.py` loads every `*.json` here in name order; a later file overrides an earlier one, and all of them
override the citation pass and `POD_STATUS_HAND`. Status: W (the routine's body is ported as PoD has it: name the
C# and its test or oracle), P (only a seam, a stand-in, another game's port over changed code: say what differs),
N (platform or by design), `—` (not a routine).
