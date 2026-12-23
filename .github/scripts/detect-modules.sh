#!/usr/bin/env bash
# Discover buildable modules in the GoodFood monorepo.
#
# Emits a JSON array of {name, path, type, dockerfile} on stdout, ready to be
# consumed as a GitHub Actions matrix. The type is derived from the build files
# present in the directory, not from its name: per docs/architecture-technique.md
# section 7, a service's technology can change without renaming the folder.
set -euo pipefail

roots=("services" "gateway" "apps")
modules="[]"

add() {
  local name="$1" path="$2" type="$3" docker=false
  [ -f "$path/Dockerfile" ] && docker=true
  modules="$(jq -c \
    --arg name "$name" --arg path "$path" --arg type "$type" --argjson docker "$docker" \
    '. + [{name: $name, path: $path, type: $type, dockerfile: $docker}]' <<<"$modules")"
}

for root in "${roots[@]}"; do
  [ -d "$root" ] || continue
  for dir in "$root"/*/; do
    [ -d "$dir" ] || continue
    path="${dir%/}"
    name="$(basename "$path")"
    if   compgen -G "$path/pom.xml"       > /dev/null; then add "$name" "$path" maven
    elif compgen -G "$path/build.gradle*" > /dev/null; then add "$name" "$path" gradle
    elif compgen -G "$path/*.sln" > /dev/null || compgen -G "$path/*.slnx" > /dev/null || compgen -G "$path/*.csproj" > /dev/null; then add "$name" "$path" dotnet
    elif compgen -G "$path/package.json"  > /dev/null; then add "$name" "$path" node
    elif [[ -f "$path/pyproject.toml" ]]; then add "$name" "$path" python
    else
      echo "::notice::Skipping $path (no recognised build file yet)" >&2
    fi
  done
done

echo "$modules"
