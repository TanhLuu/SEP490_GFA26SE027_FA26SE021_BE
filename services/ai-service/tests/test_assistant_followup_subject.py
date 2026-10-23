"""Resolve omitted subjects from grounded turns, without treating old prose as facts."""
import json
import pytest
from usage_policy_helpers import PolicySettings as Settings
from app.services.assistant_turn import planning_command
from app.services.assistant_planner import PlanValidator
from app.services.output_validation import evidence_numbers
from app.services.errors import ExecutionError
from test_assistant_turn import pair,request

ANSWER='Hiệp hội có chương trình Cầu nối xanh 2026 dành cho hội viên.'
SOURCE='Chương trình Cầu nối xanh 2026. Hạn đăng ký và cách tham gia.'

def grounded_rows(answer=ANSWER, source=SOURCE):
    rows=pair('hiệp hội đang có chương trình gì',answer)
    rows[0].citations=[{'title':'Thông tin hội viên','excerpt':source}]
    return rows

def doc_plan(subject='Cầu nối xanh 2026'):
    return json.dumps({'mode':'SEARCH_ASSOCIATION_DOCUMENTS','subject':subject,
        'query':f'Thông tin chi tiết chương trình {subject}?'},ensure_ascii=False)

def test_omitted_subject_can_use_name_introduced_in_grounded_answer():
    command,_,_,state=planning_command(request(),'chi tiết',Settings(_env_file=None),grounded_rows())
    assert 'Cầu nối xanh 2026' in command.messages[-1].content
    value=PlanValidator(frozenset(evidence_numbers(state)),state).validate(doc_plan())
    assert json.loads(value)['subject']=='Cầu nối xanh 2026'

def test_reference_survives_intervening_clarification_but_not_history_disabled():
    rows=pair('chi tiết','Bạn muốn biết chi tiết nội dung nào?')+grounded_rows()
    command,_,_,state=planning_command(request(),'nói rõ hơn',Settings(_env_file=None),rows)
    assert 'Cầu nối xanh 2026' in command.messages[-1].content
    PlanValidator(frozenset(evidence_numbers(state)),state).validate(doc_plan())
    command,_,_,state=planning_command(request(),'chi tiết',Settings(_env_file=None,AI_ASSISTANT_HISTORY_MAX_CHARS=0),rows)
    assert 'Cầu nối xanh 2026' not in command.messages[-1].content
    with pytest.raises(ExecutionError):PlanValidator(frozenset(evidence_numbers(state)),state).validate(doc_plan())

@pytest.mark.parametrize('answer,source',[
    (ANSWER,'Tài liệu khác không có chương trình này.'),
    ('Tôi đã trả lời rồi.',SOURCE),
])
def test_old_answer_name_requires_both_answer_and_cited_text(answer,source):
    _,_,_,state=planning_command(request(),'chi tiết',Settings(_env_file=None),grounded_rows(answer,source))
    with pytest.raises(ExecutionError):PlanValidator(frozenset(evidence_numbers(state)),state).validate(doc_plan())

def test_ungrounded_and_private_answers_cannot_supply_a_document_subject():
    for kind in ['dialogue-account-v2','dialogue-guidance-v4']:
        rows=pair('Thông tin của tôi?',ANSWER);rows[0].turn_kind=kind
        _,_,_,state=planning_command(request(),'chi tiết',Settings(_env_file=None),rows)
        assert 'grounded_reference' not in json.loads(state)['state']
        with pytest.raises(ExecutionError):PlanValidator(frozenset(evidence_numbers(state)),state).validate(doc_plan())

def test_most_recent_grounded_subject_replaces_older_subject_without_orphan_pair():
    rows=grounded_rows('Chương trình Ngày kết nối 2028 sắp diễn ra.','Chương trình Ngày kết nối 2028.')+grounded_rows()
    command,_,_,state=planning_command(request(),'chi tiết',Settings(_env_file=None),rows)
    assert 'Ngày kết nối 2028' in command.messages[-1].content
    assert 'Cầu nối xanh 2026' not in command.messages[-1].content
    PlanValidator(frozenset(evidence_numbers(state)),state).validate(doc_plan('Ngày kết nối 2028'))
    orphan=rows[:1]
    _,_,_,state=planning_command(request(),'chi tiết',Settings(_env_file=None),orphan)
    assert 'grounded_reference' not in json.loads(state)['state']

def test_reference_does_not_bypass_total_history_and_input_allowances():
    settings=Settings(_env_file=None,AI_ASSISTANT_HISTORY_MAX_CHARS=1400)
    rows=grounded_rows(ANSWER+' Nội dung dài.'*1000,SOURCE+' Nội dung dài.'*1000)
    command,_,_,state=planning_command(request(),'chi tiết',settings,rows)
    assert len(json.dumps(json.loads(state)['state'],ensure_ascii=False))<=settings.assistant_history_max_chars
    assert sum(len(m.content) for m in command.messages)<=settings.conversation_input_max_chars


async def test_rephrasing_grounded_reply_retrieves_fresh_facts_for_the_same_subject():
    from test_assistant_turn import Grounded,Conversations
    from app.prompts.registry import PROMPTS
    rows=grounded_rows();rows[0].turn_kind='v7'
    grounded=Grounded(['{"mode":"ASK_CLARIFICATION"}',doc_plan(),
                       'Hồ sơ được phản hồi trong hai ngày làm việc.'])
    result=await Conversations()._semantic_run(request(),'company','Giải thích rõ hơn',grounded,None,
        PROMPTS['assistant.grounded.v7'],'test-identity',2,rows,None,None)
    assert 'Cầu nối xanh 2026' in grounded.retriever.calls[0].query
    assert 'hai ngày' in result.content
