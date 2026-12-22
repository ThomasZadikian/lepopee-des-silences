#!/usr/bin/env bash
set -euo pipefail

repo_root=$(git rev-parse --show-toplevel)
cd "$repo_root"

forbidden_patterns=(
  '\.(only|skip|todo)\('
  '\[(Fact|Theory)[[:space:]]*\([^]]*Skip[[:space:]]*='
  '#if[[:space:]]+DISABLE_TEST'
)

test_source_dirs=(
  services
  packages
  apps/game-desktop
)

# Keep auxiliary tooling tests in scope if they are present.
if [[ -d scripts/dev/tests ]]; then
  test_source_dirs+=(scripts/dev/tests)
fi

search_test_sources() {
  local pattern=$1

  if command -v rg >/dev/null 2>&1; then
    rg --line-number --glob '*.{cs,ts,tsx,mts,cts,js,jsx,mjs,cjs}' "$pattern" \
      "${test_source_dirs[@]}"
    return
  fi

  grep --recursive --line-number --extended-regexp \
    --include='*.cs' --include='*.ts' --include='*.tsx' --include='*.mts' --include='*.cts' \
    --include='*.js' --include='*.jsx' --include='*.mjs' --include='*.cjs' \
    "$pattern" "${test_source_dirs[@]}"
}

status=0
for pattern in "${forbidden_patterns[@]}"; do
  if search_test_sources "$pattern"; then
    status=1
  fi
done

if [[ $status -ne 0 ]]; then
  echo "Focused, skipped or disabled tests are forbidden in CI." >&2
  exit "$status"
fi

echo "Test hygiene check passed."
