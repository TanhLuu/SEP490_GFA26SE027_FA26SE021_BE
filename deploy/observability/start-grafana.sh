#!/bin/sh
set -eu

password_file=${GF_SECURITY_ADMIN_PASSWORD__FILE:?Grafana password file is required}
if [ ! -e "$password_file" ]; then
    umask 077
    mkdir -p "$(dirname "$password_file")"
    # CSPRNG from the container kernel; never print the password to logs.
    password=$(od -An -N32 -tx1 /dev/urandom | tr -d ' \n')
    [ "${#password}" -eq 64 ] || { echo 'Grafana password generation failed' >&2; exit 1; }
    # Exclusive creation keeps an existing password if two starts overlap.
    (set -C; printf '%s\n' "$password" > "$password_file") 2>/dev/null || [ -s "$password_file" ]
    unset password
fi
[ -r "$password_file" ] && [ -s "$password_file" ] || {
    echo 'Grafana password file must be readable and non-empty' >&2
    exit 1
}
exec /run.sh "$@"
