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

# The longest text this system embeds (8000 characters) is about 2000 tokens. With the server's 8192 window the
# embedding model needs about 2.3 GB, so a 4 GB card keeps unloading it and the chat model for every question.
# Same name and weights: stored vectors and the registered catalog stay valid.
if ollama show qwen3-embedding:0.6b --parameters 2>/dev/null | grep -Eq '^num_ctx +2048$'; then
    printf 'Embedding window already set\n'
else
    printf 'FROM qwen3-embedding:0.6b\nPARAMETER num_ctx 2048\nPARAMETER num_batch 512\n' > /tmp/embedding.modelfile
    ollama create qwen3-embedding:0.6b -f /tmp/embedding.modelfile
    rm /tmp/embedding.modelfile
fi
