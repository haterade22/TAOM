# RCA: the module version gate let a broken manifest pass (2026-12-02, #1700)

We took over the co-op tools, and they refuse a PC whose TAOM modules carry different versions. One public
v2.0.42 zip had shipped such a set. The new check in `package_release.py` was meant to stop the next one. Three
reviewers (the Tooling lens, lens 5 with lens 7, and Gemini) each found that it passed the most likely fault.
Nothing of this was committed or shipped.

## Findings

| # | Sev | Bug | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| 1 | HIGH on the tooling scale, MEDIUM for two reviewers | `module_version_mismatch` left out a module whose `SubModule.xml` is missing, does not parse, or has no or an empty `<Version>`. A slip in the hand edit of `TAOM_Map` or the Armory would have passed | Gate | I wrote "not this check's finding" in the docstring and a test that pinned it. No other check reads those two files | Such a module now counts as one that differs. The test feeds four broken files, and each of the five modules is the odd one once |
| 2 | MEDIUM | The documented command for the Coop pin passed with a wrong `CoopBinDir`: the project then compiles nothing and `dotnet test` runs zero tests | Gate | The command was tried only with the right path | Both documents use `binding-gate.runsettings`, where zero tests and Inconclusive fail. Tried with a wrong path: exit 1 |
| 3 | MEDIUM | `release-process.md` told the reader to set the Coop version in step 9, after the tag | Release order | The line was added beside the trap it belongs to, not at the step where files still change | The field is in the version table of step 4, and step 9 only checks it |
| 4 | LOW | My fix of the skill `channel-sync` said that the public channel folder holds the v2.0.41 Armory. Only one zip did | Unread claim | I took it from the issue text and did not read the folder | The sentence is gone. The reviewer of the corrected diff found it by a read of the file |
| 5 | LOW | The module's README, which ships to players, named TAOM v2.0.42 and a separate zip | Stale text | No test reads it | `ManifestTests.Readme_NamesTheManifestsCoopAndNoTaomVersion` |

## Root-cause pattern

Findings 1 and 2 repeat a recorded cause:
[build-tooling-workflow.md](lessons/build-tooling-workflow.md), "A release gate reads what the packager ships,
and fails closed on every input it did not see" (2026-09-24). That lesson covered the DLL gate of the same
file. The new check was written beside it and still used `continue` for what it could not read. The gate for the
repeat is in the same change: tests that fail when an unreadable input passes. A lint for "a gate that skips"
is not possible, because the same `continue` is correct in the tool's reports, which never refuse.

## Why each agent missed these

None did. The Claude lenses and Gemini ran on the first diff, and each found number 1 on its own. Gemini
found numbers 2, 3 and 5, and the two lenses found parts of them. No second wave ran: no HIGH reached a
player. One more reviewer cross-examined the findings and the corrected diff. That run found number 4 and
refuted two Gemini findings (a relative `CoopBinDir`, the dry-run test).
