"""Version markers for server-owned scope, social and clarification responses."""
from app.prompts.registry import PromptContract


def reply_prompt(mode,social_act=None):
    kind='clarify' if mode=='ASK_CLARIFICATION' else 'scope' if mode=='OUT_OF_SCOPE' else (social_act or 'scope').lower()
    return PromptContract('assistant.grounded','documents-dialogue-'+kind+'-v2',
        'Use the Vietnamese server-owned scope, social or clarification response. '
        'No document or account facts are asserted by this source-free response.')
