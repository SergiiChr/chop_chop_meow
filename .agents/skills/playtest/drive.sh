#!/bin/bash
# Usage: drive.sh <dir> "command" ... — waits for the driver, sends the commands, waits until they ran, prints their log lines.
set -e

if (( $# < 2 )); then
    printf 'Usage: %s <dir> "command" ...\n' "$0" >&2
    exit 2
fi
dir=$1
shift
last_command=${!#}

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

exec {driver_lock}>"$dir/drive.lock"
if ! flock -n "$driver_lock"; then
    printf 'Another command batch is active in %s.\n' "$dir" >&2
    exit 1
fi
if ! ready; then
    printf 'The driver is no longer ready in %s.\n' "$dir" >&2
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
read_replies() {
    if [[ -f "$dir/log.txt" ]]; then
        acknowledgements=$(tail -n "+$first" "$dir/log.txt")
    fi
}

complete() {
    read_replies
    [[ -n "$acknowledgements" ]] || return 1
    if ready; then
        # Commands may have finished between the first read and the ready status.
        read_replies
        return 0
    fi
    # Quit can close the window before the driver reports that it is ready again.
    [[ "$last_command" == quit && "${acknowledgements##*$'\n'}" == "ok quit" ]]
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
