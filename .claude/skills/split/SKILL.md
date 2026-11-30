---
name: split
description: Split the finished, uncommitted work in the working tree into feature branches of small, reviewable commits. Use when asked to "split the work", "carve the commits" or "prepare the branches", never on your own initiative.
---

# Splitting finished work into reviewable commits

The work is implemented first and committed afterwards (`CLAUDE.md`, "Commits and deployment"). This is the "afterwards": the working tree holds finished, uncommitted changes, and your part is to turn them into a history that reads as a sequence of small, logical steps. I merge.

**Work that belongs in one commit needs no branch.** When everything in the tree is one logical step, commit it straight to `main`: a branch and a merge commit around a single commit add nothing to review. If I asked for a new version, the release goes into that same commit. Everything below about branches applies from two commits up.

## 1. Understand what is there. Change nothing yet.

- Use this conversation, the "Unreleased" lines of `CHANGELOG.md`, and the docs and rules that changed.
- Look at everything: `git status`, `git diff` (and `git diff --cached`), and the untracked files. A file that moved shows as a deletion plus an untracked file.
- Run the checks from the real path (`cd "$(pwd -P)"`): `dotnet test PositiveRate.slnx`, and in `web/`: `npm run lint`, `npx ng test --watch=false`, `npx ng build`, and `npm run build:site`. If the end state is not clean, stop and say so: there is nothing to split until it is.

## 2. Propose the split, then wait for me.

Tell me, and do not create a branch or a commit before I agree. (For work that is one commit, say so and commit it to `main` without waiting, when I have already asked for it to be committed.)

1. **Which features are in the tree**, and a name for each.
2. **The branches**: `feature/<name>` for each. Several are stacked, each branching from the one before, never side by side from `main`. Related features may share a branch.
3. **The commits on each branch, in order**, each with a one-line message, the files (or parts of files) in it, and why it stands alone. The order, where it applies:
   - refactors with no change in behaviour (moves and renames alone, so the diff is trivial),
   - removals,
   - additions: the protocol, grader, and server with their tests before the pages that use them, and a grader change together with the pinned grades it moves,
   - courses,
   - docs and rules,
   - a release (`release` skill), as its own last commit, and only when I asked for a new version. Otherwise the changelog's lines stay under "Unreleased", each in the commit of the change it describes.
4. **What cannot be separated**: steps that must share a commit to stay green, and files that several steps touch.

Anything unrelated to the features (a change to `CLAUDE.md`, a rule, a skill, tooling) gets its own commit or branch; ask which.

## 3. Carve, once we agree.

- Create the branch from the current `HEAD`. The working tree comes along untouched. (No branch for a single commit: it goes on `main`.)
- For each commit, stage only what belongs to it. Stage part of a file with a patch (`git apply --cached` of a diff you wrote; `git add -p` is interactive and does not work here). Record a move as a rename: stage the old path's deletion and the new path together.
- **Each commit must pass on its own.** Check the staged state, not the working tree: `git stash push --keep-index --include-untracked`, run the checks its files call for (`dotnet test PositiveRate.slnx` for C#, a course, or a fixture; lint, tests, and both builds in `web/` for the web workspace), then `git stash pop`. If a state does not pass, move the missing piece into it or merge two steps, and tell me which.
- When a step needs a version of a file that the final tree no longer has (a file renamed in step 1 and deleted in step 5), recreate that intermediate version, or fold the change into the later step and tell me.
- Write each message for the maintainers who will read the history, not for me or yourself. The subject says what the commit does. The body says **why**: the reason, the rule of flying or grading, or the trade-off a reader cannot see in the diff. Leave the body out when there is no such reason; a subject alone is fine.
  - Do not repeat the diff: no lists of the files, renames, or functions it touches.
  - Do not state the obvious or describe the carving: no "nothing uses it yet", "removed in the next commit", "these share a commit to stay green". Tell me those things in the conversation instead.
  - Write only reasons you know from the work, the docs, or me. Do not make up a motivation.
- Commits are GPG-signed and I enter the passphrase: never pass `--no-gpg-sign`, and stop if signing fails. No co-author or tool attribution lines.
- **Never commit to `main`** except the single commit described at the top. **Never merge, never push.**

## 4. Finish.

- The last commit must leave nothing behind: `git status` is clean apart from files that are deliberately not committed.
- Report the branches and their commits (`git log --oneline main..feature/<name>`), which steps were merged or reordered and why, and anything left uncommitted.
- Say that it is ready for me to review and merge with `--no-ff`, and that pushing `main` deploys. After a single commit on `main`, say that it is there and not pushed.
