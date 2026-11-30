import json
from types import SimpleNamespace
from unittest.mock import AsyncMock
from uuid import uuid4

import pytest

from app.core.errors import ErrorCode,ExecutionError
from app.features.assistant.answer_verification import AnswerReviewValidator,verify_answer
from app.features.assistant.document_evidence import EvidenceQuote,DocumentAnswerValidator,source_quote
from app.features.execution.schemas import ExecutionRequest,ExecutionResult,Message


SOURCE='The annual membership fee is 2000000 VND. Renewal costs 1200000 VND.'
QUESTION='What is the annual membership fee?'


def test_whitespace_inside_a_date_recovers_the_exact_original_source():
    original='Hủy từ ngày 20/12/2026 trở đi không được hoàn phí.'
    assert source_quote('Hủy từ ngày 20/12/ 2026 trở đi không được hoàn phí.',original)==original


@pytest.mark.parametrize('changed',[
    'Hủy từ ngày 21/12/2026 trở đi không được hoàn phí.',
    'Hủy từ ngày 20/12/2026 trở đi được hoàn phí.',
    'Hủy từ ngày 20-12-2026 trở đi không được hoàn phí.',
])
def test_whitespace_recovery_cannot_change_a_fact_or_remove_a_negation(changed):
    with pytest.raises(ExecutionError):source_quote(changed,'Hủy từ ngày 20/12/2026 trở đi không được hoàn phí.')


def test_retrieval_translation_never_becomes_an_answer_instruction():
    from app.features.assistant.document_synthesis import synthesis_messages
    from app.prompts.registry import PromptContract
    messages=synthesis_messages(PromptContract('assistant.understanding','test','Read sources'),
        QUESTION,(),False,[QUESTION,'literal user question','price of vietnam tour package'])
    payload=json.loads(messages[-1].content)
    assert payload['resolved_questions']==[QUESTION]
    assert 'tour package' not in messages[-1].content


def setup(answer,verdict='SUPPORTED',quote='The annual membership fee is 2000000 VND.'):
    quotes=(EvidenceQuote(SimpleNamespace(),SOURCE),)
    draft=json.dumps({'sections':[{'text':answer,'sources':[1]}]})
    usage=ExecutionResult(uuid4(),'SUCCEEDED',None,None,content=json.dumps({
        'verdict':verdict,'passages':[{'source':1,'quote':quote}]}))
    execution=SimpleNamespace(execute=AsyncMock(return_value=usage))
    command=ExecutionRequest(tenant_id=uuid4(),correlation_id='review',capability='assistant.grounded',
        messages=(Message(role='user',content=QUESTION),))
    validator=DocumentAnswerValidator(quotes,4000,QUESTION,'en')
    return execution,command,quotes,draft,validator


async def test_review_accepts_a_direct_answer_with_narrow_source_proof():
    execution,command,quotes,draft,validator=setup('The annual membership fee is 2000000 VND.')
    content,extracted=await verify_answer(execution,command,QUESTION,quotes,draft,validator,32000)
    assert content==draft and not extracted
    assert execution.execute.await_args.kwargs['repair_invalid_output'] is True


async def test_same_number_does_not_justify_a_new_unrelated_entity():
    execution,command,quotes,draft,validator=setup('The exclusive tropical travel package costs 2000000 VND.')
    content,extracted=await verify_answer(execution,command,QUESTION,quotes,draft,validator,32000)
    assert extracted and 'travel' not in content
    assert 'annual membership fee' in content


async def test_wrong_fee_cannot_borrow_a_number_elsewhere_in_the_same_chunk():
    execution,command,quotes,draft,validator=setup('The annual membership fee is 1200000 VND.')
    content,extracted=await verify_answer(execution,command,QUESTION,quotes,draft,validator,32000)
    assert extracted and '1200000' not in content and '2000000' in content


async def test_two_amounts_in_one_proof_cannot_be_swapped_in_a_fluent_answer():
    execution,command,quotes,draft,validator=setup('The annual membership fee is 1200000 VND.',quote=SOURCE)
    content,extracted=await verify_answer(execution,command,QUESTION,quotes,draft,validator,32000)
    assert extracted
    assert json.loads(content)['sections'][0]['text']=='According to the document: “'+SOURCE+'”'


async def test_a_paraphrase_cannot_drop_the_negation_or_refund_condition():
    source='Refunds are only allowed before the deadline. Late requests are not refunded.'
    execution,command,_,draft,_=setup('Late requests are refunded.',quote=source)
    quotes=(EvidenceQuote(SimpleNamespace(),source),)
    validator=DocumentAnswerValidator(quotes,4000,'Are late requests refunded?','en')
    content,extracted=await verify_answer(execution,command,'Are late requests refunded?',quotes,draft,validator,32000)
    assert extracted and 'Late requests are not refunded.' in content
    assert json.loads(content)['sections'][0]['text']=='According to the document: “'+source+'”'


async def test_irrelevant_prose_is_replaced_with_verified_verbatim_evidence():
    execution,command,quotes,draft,validator=setup('Membership is important.','EXTRACT')
    content,extracted=await verify_answer(execution,command,QUESTION,quotes,draft,validator,32000)
    assert extracted and 'According to the document' in content
    assert json.loads(content)['sections'][0]['sources']==[1]


async def test_independent_evidence_review_never_sees_the_generated_draft():
    execution,command,quotes,draft,validator=setup('Invented exclusive travel package 2000000 VND.')
    await verify_answer(execution,command,QUESTION,quotes,draft,validator,32000)
    payload=json.loads(execution.execute.await_args.args[0].messages[-1].content)
    assert set(payload)=={'question','sources'}
    assert 'travel' not in json.dumps(payload)


async def test_failed_synthesis_can_recover_only_from_original_source_quotes():
    execution,command,quotes,_,validator=setup('Unused draft.')
    content,extracted=await verify_answer(execution,command,QUESTION,quotes,None,validator,32000)
    assert extracted and '2000000' in content


async def test_context_limit_never_bypasses_the_evidence_review():
    execution,command,quotes,draft,validator=setup('The annual membership fee is 2000000 VND.')
    with pytest.raises(ExecutionError) as failure:
        await verify_answer(execution,command,QUESTION,quotes,draft,validator,100)
    assert failure.value.code==ErrorCode.CONVERSATION_MESSAGE_TOO_LARGE
    execution.execute.assert_not_awaited()


@pytest.mark.parametrize('code',[ErrorCode.TIMEOUT,ErrorCode.ENTITLEMENT_DENIED,ErrorCode.ANALYSIS_LIMIT_REACHED])
async def test_verification_never_swallows_provider_quota_or_authorization_errors(code):
    execution,command,quotes,draft,validator=setup('The annual membership fee is 2000000 VND.')
    execution.execute.side_effect=ExecutionError(code)
    with pytest.raises(ExecutionError) as failure:
        await verify_answer(execution,command,QUESTION,quotes,draft,validator,32000)
    assert failure.value.code==code


async def test_a_no_evidence_verdict_never_publishes_the_draft():
    execution,command,quotes,draft,validator=setup('The answer is invented.')
    execution.execute.return_value=ExecutionResult(uuid4(),'SUCCEEDED',None,None,
        content='{"verdict":"NO_EVIDENCE","passages":[]}')
    with pytest.raises(ExecutionError) as failure:
        await verify_answer(execution,command,QUESTION,quotes,draft,validator,32000)
    assert failure.value.code==ErrorCode.CONTEXT_NOT_FOUND


@pytest.mark.parametrize('payload',[
    {'verdict':[],'passages':[]},
    {'verdict':'SUPPORTED','passages':[]},
    {'verdict':'EXTRACT','passages':[{'source':2,'quote':SOURCE}]},
    {'verdict':'EXTRACT','passages':[{'source':True,'quote':SOURCE}]},
    {'verdict':'NO_EVIDENCE','passages':[{'source':1,'quote':SOURCE}]},
    {'verdict':'EXTRACT','passages':[{'source':1,'quote':'A fabricated source quote that never existed.'}]},
])
def test_model_proof_cannot_fabricate_quotes_or_reference_hidden_sources(payload):
    quotes=(EvidenceQuote(SimpleNamespace(),SOURCE),)
    with pytest.raises(ExecutionError):AnswerReviewValidator(quotes).validate(json.dumps(payload))
