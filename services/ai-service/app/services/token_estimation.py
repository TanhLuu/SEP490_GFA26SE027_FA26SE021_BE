"""Deployment-pinned local tokenizers; no request-triggered downloads or network calls."""
import json
from functools import lru_cache
from pathlib import Path


def fallback_estimate(messages):
    return 3 + sum(4 + (len(message.content.encode('utf-8')) + 2)//3 for message in messages) if messages else 0


@lru_cache(maxsize=16)
def _load(path, modified):
    from tokenizers import Tokenizer
    tokenizer = Tokenizer.from_file(path)
    tokenizer.no_truncation()
    tokenizer.no_padding()
    return tokenizer


def estimate(messages, settings, model_name=None):
    try:
        mapping = json.loads(settings.tokenizer_files_json or '{}')
        entry = mapping.get(model_name) if isinstance(mapping, dict) else None
        if isinstance(entry, str):
            path = Path(entry)
            stat = path.stat()
            if path.is_absolute() and stat.st_size <= 32 * 1048576:
                tokenizer = _load(str(path), stat.st_mtime_ns)
                # Text tokenization is model-specific. Framing remains conservative:
                # provider chat templates may add role/control tokens of their own.
                amount = 3 + sum(8 + len(tokenizer.encode(message.content, add_special_tokens=False).ids) for message in messages)
                return amount, 'MODEL_TOKENIZER_WITH_FRAMING_ESTIMATE'
    except Exception:
        # Tokenizer exceptions can contain source text/path; never expose/log them.
        pass
    return fallback_estimate(messages), 'UTF8_ESTIMATE'
