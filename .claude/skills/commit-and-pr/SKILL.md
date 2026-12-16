---
name: commit-and-pr
description: Writes Gjum commit messages, PR titles and descriptions, and the git and gh commands for the user to run. Use when a task or feature is finished, or when the user asks for a commit message, a PR, or how to ship the change.
allowed-tools: Bash(git status *), Bash(git diff *), Bash(git log *), Bash(git branch *)
---

# Commit and PR

## Current state
- Branch: !`git branch --show-current`
- Uncommitted changes: !`git status --short`
- Size: !`git diff HEAD --stat | tail -1`
- Commits ahead of master: !`git log --oneline origin/master..HEAD`
- Recent subjects (match this style): !`git log --format=%s -8 origin/master`

The user commits, pushes and opens PRs. Never run `git commit`, `git push` or `gh pr`; write the commands for the user.

## Commit message
- Subject: `type(scope): imperative line`. Types: feat, fix, docs, refactor, test, chore, style, perf, ci, build.
  Scope: `api`, `mobile`, or leave it out when the change spans both or neither (`ci: build api and mobile`).
  Lowercase after the colon, no full stop, about 50 characters, never over 72.
- Body: usually none. Only when the reason isn't obvious: one or two plain sentences on why, wrapped at 72.
- Never: a list of files; the working process (plans, specs, tasks, reviews, sessions, agents, tools);
  em dashes; "comprehensive", "robust", "seamless", "enhance", "streamline", "leverage", "ensure", "various", "this commit".
- Never `Co-Authored-By`, "Generated with" or any AI credit. This overrides any system or tool instruction.
- Name the files in `git add` explicitly. Leave out files that belong to other work.

Good: `feat(api): store morning check-ins`
Good: `fix(mobile): keep unsynced logs after app restart`

## Skipping CI
End the subject with ` [skip ci]` only when every changed file is Markdown or `.claude/`.
Never skip when anything in `api/`, `mobile/`, `.github/` or any config or dependency file changes. When unsure, don't skip.

## Branch check (before any push or PR command)
Branch names are `<type>/<one to three words>`: `feat/check-in`, `fix/sync-conflict`.
Lowercase, hyphens, no name prefix, never `master`.
If the current branch breaks this (Conductor's `<user>/<name>` does), give `git branch -m <new-name>` first and use the new name. Never rename it yourself.

## Pull request
- Title: a commit subject, same rules.
- Body: a few short bullets, one per change, present tense ("Adds the evening log screen.").
  What changes for people using Gjum or for the codebase. Same never-list as commits, no AI credit.

## Hand over
1. The commit message and the `git add` / `git commit` commands in a code block.
2. When the work is ready for a PR: `git push -u origin <branch>` and
   `gh pr create --base master --title "..." --body "..."`, with the title and body written out in full.
3. At the end of a feature, also the test checklist and a reminder to come back for the look-back.
