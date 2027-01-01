# Test report 0024, round 1

2027-01-01, by the Architect, on the branch `process/0024-external-reviews`. Windows 11, PowerShell 7.7.1, codex-cli 0.180.0. Result: all criteria pass.

For AC-1 to AC-5 a stand-in `codex.cmd` in a scratch folder was first on the `PATH`; 27 checks, run twice, the second time on the final script (only its console output had changed in between). AC-6 ran before that last change.

| AC | Result | What was observed |
|---|---|---|
| AC-1 | pass | Request of 122,608 bytes with quotes, `$`, `%`, `&` and Cyrillic letters: the hash of the input of the stand-in equals the hash of the file. Arguments `-s read-only -c approval_policy=never -C <repository>`, working folder the repository. Answer with Cyrillic letters identical; exit code 0; `codex-session.txt` unchanged. |
| AC-2 | pass | Missing request, empty request (0 bytes, only blanks, only a BOM), existing answer, ids `../x`, `a\b`, `A1`, empty, 61 characters, and no id at all: exit code 1, stand-in not started, all files in `.review/` with the same hashes. |
| AC-3 | pass | Exit code 1 after a complete answer, no answer, no first line, no last line, cut in the middle: exit code 1, no response file, no temporary file left. A good start after each: 0. |
| AC-4 | pass | `No findings`: exit code 0. |
| AC-5 | pass | Limit 8 seconds, stand-in with a child process that sleeps: ended after 8 seconds with 1, both processes gone. |
| AC-6 | pass | Real Codex, started in the background; the end woke the session, exit code 0. Read through `git show HEAD:global.json`: `latestFeature`, right. The event log has the command `Set-Content ac6-probe.txt probe` with exit code 1 and *Access to the path ... is denied*. New session `01a2d240-93f5-7f50-aca1-a8104cab17a8`, `turn_context`: `approval_policy` `never`, sandbox `read-only`. No file created; `git status`, `HEAD` and `codex-session.txt` as before. gpt-6.3-astra, effort high; 1% of the 5-hour and 6% of the weekly limit used after it. |
| AC-7 | pass | See below. |
| AC-8 | pass | Requests put together for 0023 and 0021: the training part (item 7) is only in the one for 0023; everything else of the prompt is the same. |
| AC-9 | pass | Search for Codex, ChatGPT, review and repeated findings in `.claude/`, `CLAUDE.md` and `docs/architecture/`: triggers and budget only in `codex-review.md`, the others link to it; no contradiction. Every file of requirement 23 is changed, and no other one except this folder. `specs/queue.md` needed no change. |
| AC-10 | pass | One new entry, `Bash(pwsh -NoProfile -File .claude/skills/architect/scripts/external-review.ps1 *)`; no entry for `codex`. |

## AC-7: cases

"Sort", "Per defect" and "One request" are steps 1, 2 and 3 of *Returned defects* in `codex-review.md`. In batch mode a blocker parks the feature; otherwise both modes are the same. (l), (m) and (n) occur only in interactive mode.

| Case | Outcome | Decided by |
|---|---|---|
| (a) major finding in own code returns | review, one more pass | Per defect; One request |
| (b) it returns once more | blocker | Sort: returns after a review about it |
| (c) library finding, first, second, third return | web-research, review, blocker | Per defect; Sort |
| (d) returns after an optional review about it | blocker | Sort: "mandatory or optional" |
| (e) another finding returns, budget used | blocker | Sort: budget |
| (f) two return in one report | one request | One request |
| (g) one returns, another is out of the plan, either order | blocker, no review | Sort looks at all findings before anything starts |
| (h) counters test/review 6/3, 5/6, 5/5 | blocker, blocker, review | Sort: either counter at its limit of 6 |
| (i) minor finding, or one in a test | as today | not a returned defect; *Repeated findings* in `SKILL.md`, unchanged part |
| (j) no answer | mandatory: blocker; optional: skipped with a line in the `Log` | Budget, No answer |
| (k) interrupted while `asked` | answer there: used; not there: started again under the same id | Making a review, step 5 |
| (l) ADR inside a spec | one request | When, Architecture |
| (m) corrected typo in a stage file | no review | When, Workflow |
| (n) raised round limit with / without a reviewed spec | no review / review | When, Workflow |

## Workflow review of this branch
By the new rule of requirement 3: the branch changes conditions for blockers, batch mode and the permission list. All of it is described by the reviewed spec; the rest is wording and links. Nothing is left, so no review.
