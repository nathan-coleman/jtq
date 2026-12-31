#!/usr/bin/env bash
# Tags the checked-out commit of main with the next version, if the package has changed since the last one.
# Writes the commit's tag, if it has one, to the "tag" output of the workflow step.
#
# It can run again for the same commit, because a tag is never moved.
set -euo pipefail

package_paths=(Jtq README.md THIRD-PARTY-NOTICES.txt)

# Prints the highest version among the tag names it reads. Pre-releases don't count.
highest_version() {
  local number='(0|[1-9][0-9]*)'
  { grep -E "^v$number\.$number\.$number$" || true; } | sort --version-sort | tail -n 1
}

# Prints the labels of the pull requests that were merged since a tag.
merged_labels() {
  local commits commit
  commits="$(git rev-list --first-parent "$1..HEAD")"
  for commit in $commits; do
    gh api "repos/$GITHUB_REPOSITORY/commits/$commit/pulls" \
      --jq '.[] | select(.merged_at) | .labels[].name' || return 1
  done
}

raise() {
  local major minor patch
  IFS=. read -r major minor patch <<< "${1#v}"
  if grep -qx major <<< "$2"; then
    echo "v$((major + 1)).0.0"
  elif grep -qx minor <<< "$2"; then
    echo "v$major.$((minor + 1)).0"
  else
    echo "v$major.$minor.$((patch + 1))"
  fi
}

tag="$(git tag --points-at HEAD | highest_version)"
if [[ -n "$tag" ]]; then
  echo "This commit is already $tag."
  echo "tag=$tag" >> "$GITHUB_OUTPUT"
  exit
fi

latest="$(git tag | highest_version)"
if [[ -z "$latest" ]]; then
  echo "::error::There is no version tag to count from. Push the first one by hand, such as v0.1.0."
  exit 1
fi

if ! git merge-base --is-ancestor "$latest" HEAD; then
  echo "$latest is newer than this commit, so nothing is tagged."
  exit
fi

if git diff --quiet "$latest" HEAD -- "${package_paths[@]}"; then
  echo "The package has not changed since $latest, so nothing is tagged."
  exit
fi

labels="$(merged_labels "$latest")"
tag="$(raise "$latest" "$labels")"
git push origin "HEAD:refs/tags/$tag"
echo "Tagged $tag."
echo "tag=$tag" >> "$GITHUB_OUTPUT"
