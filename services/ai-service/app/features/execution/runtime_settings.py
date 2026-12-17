"""Server-owned generation settings; no DB policy lookup on an AI request."""
import hashlib
import json


def pin_settings(settings):
    if settings.runtime_settings_fingerprint is not None:
        return settings
    values = {key: value for key, value in settings.model_dump(mode='json').items()
              if key.startswith(('assistant_', 'document_read_', 'document_workflow_', 'rag_', 'conversation_history_'))}
    values['matching_requests_per_company_minute'] = settings.matching_requests_per_company_minute
    digest = hashlib.sha256(json.dumps(values, sort_keys=True, separators=(',', ':')).encode()).hexdigest()
    return settings.model_copy(update=dict(runtime_settings_fingerprint=digest,
        conversation_message_max_chars=max(settings.assistant_max_input_chars, settings.assistant_max_output_chars),
        conversation_history_max_chars=settings.assistant_history_max_chars))


def function_output_limit(capability, requested, settings):
    if capability == 'embedding.generate':
        return requested
    if 'explanation' in capability:
        cap = settings.matching_max_output_tokens
    elif 'engagement' in capability:
        cap = settings.engagement_max_output_tokens
    elif capability in {'assistant.grounded', 'assistant.understanding', 'assistant.intent'}:
        cap = settings.assistant_summary_max_output_tokens
        if requested is not None and capability != 'assistant.intent':
            # Only an explicit complete-list request asks for more than the summary budget.
            cap = max(cap, min(requested, settings.assistant_extract_max_output_tokens))
    else:
        cap = settings.assistant_max_output_tokens
    return min(requested, cap) if requested is not None else cap
