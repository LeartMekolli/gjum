#!/usr/bin/env bash
# PreToolUse hook (matcher: Bash). Enforces the CLAUDE.md rules on Bash:
# agents may run checks that change nothing (build, test, type check, lint),
# but never install, scaffold, migrate, run git writes or change files.
# Input: JSON on stdin. Exit 2 = block the command, stderr goes to Claude.
set -euo pipefail

cmd=$(jq -r '.tool_input.command // empty')

user_runs() {
  echo "Blocked: '$1' is for the user to run. Write the exact command for them, stop, and wait for their output." >&2
  exit 2
}
read_only() {
  echo "Blocked: Bash is read-only here ('$1'). Change files only with the Edit or Write tool so the user sees the diff." >&2
  exit 2
}

# Writing redirects anywhere in the command. Ignore harmless ones (2>&1, >/dev/null) first.
clean=$(sed -E 's/[0-9]*>&[0-9]+//g; s/[0-9]*>[[:space:]]*\/dev\/null//g' <<<"$cmd")
grep -q '>' <<<"$clean" && read_only ">"

# Check each command in a chain (&&, ||, ;, |, subshells) on its own.
while IFS= read -r seg; do
  read -r -a w <<<"$seg" || true
  # Skip leading VAR=value assignments and wrappers (env, xargs, sudo…), so `env npm i` is still npm.
  while [[ ${#w[@]} -gt 0 && ( "${w[0]}" == *=* || "${w[0]##*/}" =~ ^(env|command|exec|xargs|sudo|time|nohup|nice)$ ) ]]; do
    w=("${w[@]:1}")
  done
  [[ ${#w[@]} -eq 0 ]] && continue
  w0=${w[0]##*/}; w1=${w[1]:-}; w2=${w[2]:-}   # /bin/rm counts as rm

  case "$w0" in
    dotnet)
      case "$w1" in
        build|test|list|--info|--version|--list-sdks|--list-runtimes) ;;
        *) user_runs "dotnet $w1" ;;
      esac ;;
    npm)
      case "$w1" in
        test|ls|--version) ;;
        run) case "$w2" in lint|test|typecheck) ;; *) user_runs "npm run $w2" ;; esac ;;
        *) user_runs "npm $w1" ;;
      esac ;;
    npx)
      [[ "$w1" == tsc && "$seg" == *--noEmit* ]] || user_runs "npx $w1" ;;
    git)
      case "$w1" in
        add|checkout|switch|restore|reset|stash|rebase|merge|rm|mv|clean|apply|cherry-pick|revert|commit|push|pull|tag|branch)
          [[ "$w1" == branch && ( -z "$w2" || "$w2" == --show-current || "$w2" == -a || "$w2" == -r ) ]] || user_runs "git $w1" ;;
      esac ;;
    pnpm|yarn|bun|node|expo|eas|tsc|eslint|prettier|jest|orval|openapi-typescript|nswag|docker|docker-compose|psql|brew|pip|pip3|bash|sh|zsh)
      user_runs "$w0" ;;
    rm|mv|cp|touch|mkdir|tee|ln|chmod|chown|python|python3|truncate|dd)
      read_only "$w0" ;;
    sed|perl)
      [[ "$seg" =~ [[:space:]]-[a-zA-Z]*i|--in-place ]] && read_only "$w0 -i" ;;
    find)
      [[ "$seg" == *-delete* || "$seg" =~ -exec(dir)?[[:space:]]+(rm|mv) ]] && read_only "find -delete/-exec" ;;
  esac
  # Fixers rewrite files even through an allowed script.
  [[ "$seg" == *--fix* || "$seg" =~ --update(Snapshot)?([[:space:]]|$) ]] && read_only "--fix"
done < <(sed -E 's/&&|\|\|/;/g' <<<"$cmd" | tr ';&|()\n' '\n\n\n\n\n\n')

exit 0
