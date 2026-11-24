#!/usr/bin/env bash
# Kept for existing instructions; the repair lives with the demo snapshot and runs automatically on restore.
exec bash "$(dirname "$0")/../../../deploy/demo-snapshot/repair_legacy_data.sh" "$@"
