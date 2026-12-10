#!/usr/bin/env bash
# SessionStart hook of the agentic workflow copied into the project.
# Prints the workflow rules for the project's mode and the state of the system
# architecture. Output goes to the agent as context. Silent in projects without
# .claude/workflow.json, except for a hint when an old copied workflow is found.

workflow_root="$(cd "$(dirname "$0")/.." && pwd)"
start="${CLAUDE_PROJECT_DIR:-$PWD}"

# Find the project root: the nearest directory with .claude/workflow.json.
root=""
dir="$start"
while [ -n "$dir" ]; do
  if [ -f "$dir/.claude/workflow.json" ]; then root="$dir"; break; fi
  parent=$(dirname "$dir")
  [ "$parent" = "$dir" ] && break
  dir="$parent"
done

if [ -z "$root" ]; then
  # Without workflow.json, a sync point or the old status hook means the old copied workflow.
  if [ -f "$start/.claude/workflow-sync-point" ] || [ -f "$start/.claude/hooks/architecture-status.sh" ]; then
    echo "V projektu je stará verze agentic workflow. Když uživatel pracuje s workflow nebo dokumentací, nabídni převod přes /setup-workflow."
  fi
  exit 0
fi

config="$root/.claude/workflow.json"

# Reads a top-level string value from the flat JSON config.
cfg() {
  sed -n "s/.*\"$1\"[[:space:]]*:[[:space:]]*\"\([^\"]*\)\".*/\1/p" "$config" | head -n 1
}

mode=$(cfg mode)
[ -z "$mode" ] && mode="single"
arch_repo=$(cfg architectureRepo)
arch_branch=$(cfg architectureBranch)
[ -z "$arch_branch" ] && arch_branch="main"
system_docs=$(cfg systemDocs)
[ -z "$system_docs" ] && system_docs="docs/system"

arch_path="${ARCHITECTURE_REPO:-}"
if [ -z "$arch_path" ]; then
  arch_path=$(cfg architecturePath)
  [ -z "$arch_path" ] && arch_path="../$(basename "${arch_repo:-architecture}")"
  case "$arch_path" in
    /*|[A-Za-z]:*) ;;
    *) arch_path="$root/$arch_path" ;;
  esac
fi

render() {
  sed -e "s|{{ARCH_REPO}}|${arch_repo:-<není nastavené>}|g" \
      -e "s|{{ARCH_BRANCH}}|$arch_branch|g" \
      -e "s|{{SYSTEM_DOCS}}|$system_docs|g" "$1"
}

echo "# Agentic workflow, režim: $mode"
echo "Kořen projektu: $root"
echo
render "$workflow_root/rules/core.md"; echo
if [ -f "$workflow_root/rules/$mode.md" ]; then
  echo
  render "$workflow_root/rules/$mode.md"; echo
fi
# Projects with a UI also get the frontend interaction rules.
if bash "$workflow_root/scripts/detect-stack.sh" "$root" 2>/dev/null | grep -Eq '^role:(frontend|mobile|desktop)$'; then
  echo
  render "$workflow_root/rules/frontend.md"; echo
fi
echo
echo "## Stav"

# Unfinished setup: templates keep this marker until /setup-workflow fills them.
if grep -qs "workflow:setup-pending" "$root/CLAUDE.md"; then
  echo "- CLAUDE.md je zatím šablona. Než začneš s jinou prací, upozorni uživatele, ať spustí /setup-workflow."
elif [ "$mode" = "single" ]; then
  echo "- Workflow je nastavené, nic k hlášení."
fi

if [ "$mode" = "monorepo" ]; then
  if [ -d "$root/$system_docs" ]; then
    echo "- Architektura systému: $root/$system_docs"
  else
    echo "- Složka architektury $system_docs neexistuje. Nabídni /setup-workflow."
  fi
fi

if [ "$mode" = "multirepo" ]; then
  # The architecture repo itself does not need its own status.
  if [ -n "$arch_repo" ] && [ "$(basename "$root")" = "$(basename "$arch_repo")" ]; then
    exit 0
  fi
  if [ ! -d "$arch_path/.git" ]; then
    echo "- Klon repa architektury nebyl nalezen ($arch_path). Postupuj podle sekce 'Architektura systému' výše."
    exit 0
  fi
  cd "$arch_path" || exit 0
  notes=()
  if ! GIT_TERMINAL_PROMPT=0 git fetch --quiet origin 2>/dev/null; then
    notes+=("git fetch selhal, stav vůči origin nemusí být aktuální")
  fi
  branch=$(git rev-parse --abbrev-ref HEAD 2>/dev/null)
  [ "$branch" != "$arch_branch" ] && notes+=("klon není na větvi $arch_branch, ale na $branch")
  counts=$(git rev-list --left-right --count 'HEAD...@{u}' 2>/dev/null)
  if [ -n "$counts" ]; then
    read -r ahead behind <<<"$counts"
    # Fast-forward a clean clone; fetch already ran, so no network is needed.
    if [ "$behind" -gt 0 ] && [ "$ahead" -eq 0 ] && [ "$branch" = "$arch_branch" ] && [ -z "$(git status --porcelain)" ] \
      && git merge --ff-only --quiet '@{u}' 2>/dev/null; then
      notes+=("staženo $behind nových commitů z origin")
      behind=0
    fi
    [ "$behind" -gt 0 ] && notes+=("za origin o $behind commitů, před čtením spusť git pull --ff-only")
    [ "$ahead" -gt 0 ] && notes+=("$ahead nepushnutých commitů")
  fi
  dirty=$(git status --porcelain 2>/dev/null)
  [ -n "$dirty" ] && notes+=("necommitnuté změny: $(echo "$dirty" | awk '{print $NF}' | paste -sd ',' - | sed 's/,/, /g')")
  echo "- Klon repa architektury: $(pwd -P)"
  if [ ${#notes[@]} -eq 0 ]; then
    echo "- Stav klonu: aktuální a čistý."
  else
    for n in "${notes[@]}"; do echo "- $n"; done
  fi
fi
exit 0