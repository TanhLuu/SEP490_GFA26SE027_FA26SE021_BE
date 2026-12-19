#!/bin/sh
set -eu

for model in qwen2.5:3b qwen3-embedding:0.6b; do
    if ollama show "$model" >/dev/null 2>&1; then
        printf 'Model already downloaded: %s\n' "$model"
    else
        printf 'Downloading model: %s\n' "$model"
        ollama pull "$model"
    fi
done
