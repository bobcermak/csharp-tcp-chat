#!/usr/bin/env bash
# Writes the model: line in the frontmatter of workflow skills and agents.
# Defaults come from .claude/workflow/models.txt, project overrides from
# "model.<name>": "<model>" keys in .claude/workflow.json.
# Model is haiku, sonnet, opus, a full model ID (claude-...), or session (no model: line).
# Usage: apply-models.sh [--check] [project-dir]
#   --check  only report files whose model: line differs, exit 1 if any.

check=0
if [ "${1:-}" = "--check" ]; then check=1; shift; fi
root="${1:-${CLAUDE_PROJECT_DIR:-$PWD}}"
cd "$root" || exit 1

defaults=".claude/workflow/models.txt"
config=".claude/workflow.json"
if [ ! -f "$defaults" ]; then
  echo "Missing $defaults" >&2
  exit 1
fi

# Collect name/model pairs: defaults first, overrides later win.
pairs=$(grep -v '^[[:space:]]*#' "$defaults" | awk 'NF >= 2 { print $1, $2 }')
if [ -f "$config" ]; then
  overrides=$(tr ',{}' '\n\n\n' < "$config" \
    | sed -n 's/.*"model\.\([A-Za-z0-9_-]*\)"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1 \2/p')
  [ -n "$overrides" ] && pairs="$pairs
$overrides"
fi

# Resolves a skill or agent name to its file.
target_file() {
  if [ -f ".claude/skills/$1/SKILL.md" ]; then echo ".claude/skills/$1/SKILL.md"
  elif [ -f ".claude/agents/$1.md" ]; then echo ".claude/agents/$1.md"
  fi
}

# Prints the current model: value from the frontmatter, empty when absent.
current_model() {
  awk 'NR == 1 && $0 != "---" { exit } NR > 1 && $0 == "---" { exit }
       NR > 1 && /^model:/ { sub(/^model:[[:space:]]*/, ""); sub(/\r$/, ""); print; exit }' "$1"
}

# Rewrites the frontmatter so it has the given model (empty = no model: line).
write_model() {
  tmp="$1.tmp.$$"
  # Keep the file's ending: workflow files have no trailing newline.
  trail=0
  [ -z "$(tail -c 1 "$1")" ] && trail=1
  awk -v model="$2" -v trail="$trail" '
    function out(s) { if (n++) printf "\n"; printf "%s", s }
    NR == 1 { out($0); infm = ($0 == "---" || $0 == "---\r"); next }
    infm && ($0 == "---" || $0 == "---\r") {
      if (model != "" && !done) out("model: " model)
      infm = 0; out($0); next
    }
    infm && /^model:/ { next }
    { out($0) }
    infm && /^name:/ && model != "" && !done { out("model: " model); done = 1 }
    END { if (trail) printf "\n" }
  ' "$1" > "$tmp" && mv "$tmp" "$1"
}

# Keep only the last entry per name, in first-seen order.
final=$(printf '%s\n' "$pairs" | awk 'NF >= 2 { if (!($1 in m)) order[++n] = $1; m[$1] = $2 }
  END { for (i = 1; i <= n; i++) print order[i], m[order[i]] }')

status=0
while read -r name model; do
  [ -z "$name" ] && continue
  case "$model" in
    haiku|sonnet|opus|claude-*) want="$model" ;;
    session) want="" ;;
    *) echo "Skipping $name: unknown model '$model'" >&2; status=1; continue ;;
  esac
  file=$(target_file "$name")
  if [ -z "$file" ]; then
    echo "Skipping $name: no skill or agent with this name" >&2
    continue
  fi
  have=$(current_model "$file")
  [ "$have" = "$want" ] && continue
  if [ "$check" = 1 ]; then
    echo "$file: model '${have:-session}', expected '${want:-session}'"
    status=1
  else
    write_model "$file" "$want"
    echo "$file: ${have:-session} -> ${want:-session}"
  fi
done <<EOF
$final
EOF
exit $status