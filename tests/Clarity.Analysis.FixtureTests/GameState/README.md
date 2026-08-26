# Golden-output fixture tests

This folder pins `GameStateReconstructor`'s output for a known input to a committed JSON file
("the golden file") and asserts every run reproduces it exactly. Phases 8–13 all follow this same
pattern for their own engines — this is the first one, established here.

## What a golden file is

A golden file is not test *input* — it's a **verified, correct output**, captured once by
actually running the code and hand-checking specific values against the source fixture, then
committed as the pass/fail baseline for every future run. Unlike an ordinary assertion, it pins
the *entire* output shape at once, so it catches accidental changes an assertion-by-assertion test
might miss (a field silently disappearing, an unrelated value shifting) — at the cost of being
opaque about *why* a diff appeared until someone reads it.

## Updating a golden file (only when a reconstruction rule legitimately changes)

1. Confirm the change to `GameStateReconstructor` is intentional and correct — this is a manual
   judgment call, not something the test suite can make for you.
2. Run `GameStateReconstructorGoldenTests` once. On a mismatch, the failure message includes the
   full `actualJson` it produced — copy that out (or temporarily add a `File.WriteAllText` in the
   test to dump it directly).
3. Hand-verify the new values against the fixture's raw JSON the same way the original golden file
   was verified (see the Phase 7 completion summary for exactly which values were spot-checked —
   champion identity per participant, per-frame gold/xp/level/position against the raw Timeline
   JSON, and every event's fields against the raw Timeline event that produced it).
4. Overwrite `Golden/reconstructed-timeline.golden.json` with the new, verified output.
5. **The diff in this file must be reviewed by a human before merging.** A golden-file diff is a
   behavior change to every downstream analysis engine — treat it with the same scrutiny as a
   schema migration, not as routine generated output.

Never hand-edit the golden file to make a failing test pass. If the test fails, the reconstructor
either has a real bug (fix the code) or a real intentional change (regenerate per the steps
above) — there is no third option.
