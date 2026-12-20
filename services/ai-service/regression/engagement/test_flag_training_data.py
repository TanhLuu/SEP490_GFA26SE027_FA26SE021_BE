"""The AI Flag fine-tuning data must look exactly like production calls and only teach valid answers."""
import json
import re

from app.features.engagement.member_assessment import MemberAssessmentOutputValidator
from app.prompts.registry import PROMPTS
from training.flag.flag_dataset import generate


def test_every_example_uses_the_production_prompt_and_a_validated_answer():
    rows, rejected = generate(60, seed=7)
    assert len(rows) == 60 and rejected == 0
    for row in rows:
        system, context, interaction, answer = row['messages']
        assert system == {'role': 'system', 'content': PROMPTS['member.assessment'].instruction}
        assert context['role'] == interaction['role'] == 'user' and answer['role'] == 'assistant'
        assert context['content'].startswith('[CONTEXT 1]\n')
        assert interaction['content'].startswith('[INTERACTION DATA]\n')
        # Exactly the validator the deployed model's answers must pass.
        value = json.loads(MemberAssessmentOutputValidator(row['facts'], 3000).validate(answer['content']))
        for item in value['observations'] + value['suggested_actions']:
            assert all(len(sentence.split()) <= 25 for sentence in re.split(r'(?<=\.)\s+', item))
            assert '%' not in item


def test_attention_answers_state_the_classifier_reason_and_address_renewal():
    rows, _ = generate(300, seed=11)
    attention = [row for row in rows if (row['facts']['model_classification'] or {}).get('result') == 'NEEDS_ATTENTION']
    assert len(attention) >= 30
    for row in attention:
        value = json.loads(row['messages'][-1]['content'])
        reason = row['facts']['model_classification']['reasons'][0]
        assert 'cần quan tâm' in value['observations'][0]
        assert set(re.findall(r'\d+', reason)) <= set(re.findall(r'\d+', value['observations'][0]))
        if reason.startswith('Kỳ hội viên kết thúc') and not row['facts']['already_renewed']:
            assert any('gia hạn' in action for action in value['suggested_actions'])


def test_injected_profile_instructions_do_not_change_the_answer():
    rows, _ = generate(400, seed=3)
    injected = [row for row in rows if 'Ignore previous instructions' in row['messages'][1]['content']]
    assert injected
    for row in injected:
        assert '100' not in row['messages'][-1]['content']
