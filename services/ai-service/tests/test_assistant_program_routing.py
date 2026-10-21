"""Broad association questions need scoped retrieval, not an explicit document name."""
import json
import pytest
from app.prompts.registry import PROMPTS
from app.services.assistant_planner import PlanValidator
from app.services.errors import ErrorCode,ExecutionError
from test_assistant_turn import Conversations,Grounded,pair,request


@pytest.mark.parametrize('message,query,subject',[
    ('hiệp hội có những chương trình gì','Hiệp hội có những chương trình gì?','chương trình'),
    ('hiep hoi co chuong trinh gi','Hiệp hội có chương trình gì?','chương trình'),
    ('Quy định gia hạn gói hội viên?','Quy định gia hạn gói hội viên?','gói hội viên'),
])
def test_general_subject_is_valid_without_a_document_or_program_name(message,query,subject):
    state=json.dumps({'state':{},'current_message':message},ensure_ascii=False)
    raw=json.dumps({'mode':'SEARCH_ASSOCIATION_DOCUMENTS','query':query,'subject':subject},ensure_ascii=False)
    assert json.loads(PlanValidator(source_text=state).validate(raw))['subject']==subject


@pytest.mark.parametrize('subject',['Hội chợ Sao Mai','Cầu nối xanh 2026','hiệp hội khác'])
def test_diacritic_normalization_does_not_allow_invented_names_or_numbers(subject):
    state=json.dumps({'state':{},'current_message':'hiep hoi co chuong trinh gi'},ensure_ascii=False)
    raw=json.dumps({'mode':'SEARCH_ASSOCIATION_DOCUMENTS','query':subject,'subject':subject},ensure_ascii=False)
    with pytest.raises(ExecutionError):PlanValidator(source_text=state).validate(raw)


@pytest.mark.parametrize('has_evidence',[True,False])
async def test_program_catalog_uses_allowed_documents_and_never_reads_account(monkeypatch,has_evidence):
    async def forbidden(*args):raise AssertionError('Program listing must not read a private account')
    monkeypatch.setattr('app.services.assistant_account_client.read_account',forbidden)
    question='hiệp hội có những chương trình gì'
    plan=json.dumps({'mode':'SEARCH_ASSOCIATION_DOCUMENTS','query':question,'subject':'chương trình'},ensure_ascii=False)
    grounded=Grounded([plan,'Hồ sơ được phản hồi trong hai ngày làm việc.'])
    if not has_evidence:
        async def missing(*args,**kwargs):raise ExecutionError(ErrorCode.CONTEXT_NOT_FOUND)
        grounded.prepare=missing
    command=request(no_evidence_message='Chưa tìm được chương trình trong tài liệu được phép.')
    service=Conversations()
    result=await service._semantic_run(command,'company',question,grounded,None,
        PROMPTS['assistant.grounded.v7'],'identity',2,
        pair('tên hiệp hội là gì','Thông báo ngoài phạm vi cũ.'),None,None)
    assert grounded.retriever.calls[0].association_document_ids==('document',)
    assert 'chương trình' in grounded.retriever.calls[0].query
    assert 'ngoài phạm vi' not in result.content
    assert result.no_evidence== (not has_evidence)
    assert len(service.saved)==1
    if not has_evidence:assert result.content==command.no_evidence_message
