#!/bin/bash
# Usage: drive.sh <dir> "command" ... — waits for the driver, sends the commands, waits until they ran, prints their log lines.
set -e

if (( $# < 2 )); then
    printf 'Usage: %s <dir> "command" ...\n' "$0" >&2
    exit 2
fi
dir=$1
shift

ready() {
    [[ ! -e "$dir/cmd.txt" && $(cat "$dir/status.txt" 2>/dev/null) == ready ]]
}

wait_for() {
    local attempts=$1 condition=$2 attempt
    for ((attempt = 0; attempt < attempts; attempt++)); do
        if "$condition"; then
            return 0
        fi
        sleep .5
    done
    "$condition"
}

if ! wait_for 120 ready; then
    printf 'Timed out waiting for the driver to be ready in %s.\n' "$dir" >&2
    exit 1
fi

first=1
if [[ -f "$dir/log.txt" ]]; then
    first=$(( $(wc -l < "$dir/log.txt") + 1 ))
fi
pending=$(mktemp "$dir/cmd.XXXXXXXX.tmp")
trap 'rm -f -- "$pending"' EXIT
printf '%s\n' "$@" > "$pending"
ln -T -- "$pending" "$dir/cmd.txt"

acknowledgements=
complete() {
    if [[ -f "$dir/log.txt" ]]; then
        acknowledgements=$(tail -n "+$first" "$dir/log.txt")
    fi
    # Quit may close the window before the driver can report that it is ready again.
    [[ -n "$acknowledgements" ]] && { ready || [[ "${acknowledgements##*$'\n'}" == "ok quit" ]]; }
}

if ! wait_for 240 complete; then
    if [[ -n "$acknowledgements" ]]; then
        printf '%s\n' "$acknowledgements"
    fi
    printf 'Timed out waiting for the driver to finish the commands in %s.\n' "$dir" >&2
    exit 1
fi
printf '%s\n' "$acknowledgements"
if grep -q '^failed ' <<< "$acknowledgements"; then
    exit 1
fi
