import json
from dataclasses import asdict, replace
from uuid import uuid4

import pytest

from usage_policy_helpers import PolicySettings as Settings
from app.schemas.execution import ContextCitation
from app.services.assistant_topic import citation_records, public_citation, TOPIC_KEY
from app.services.assistant_turn import planning_command
from app.services.assistant_reference import reference_messages
from test_assistant_turn import pair, request


def citation():
    return ContextCitation('ASSOCIATION_DOCUMENT','association','document',
        '[DEMO] Cầu nối xanh 2026 - HBBA-AI-DEMO-1910',
        'Chương trình Cầu nối xanh 2026 dành cho hội viên.',1.,'1')


def test_source_label_excludes_the_unrelated_document_code_and_stays_private_on_replay():
    c=citation()
    record=citation_records((c,),'Chương trình Cầu nối xanh 2026 dành cho hội viên.')[0]
    assert record[TOPIC_KEY]=='Cầu nối xanh 2026'
    assert public_citation(record)==c and public_citation(asdict(c))==c
    assert TOPIC_KEY not in asdict(public_citation(record))
    with pytest.raises(TypeError):public_citation({**record,'unknown_field':'not permitted'})


def test_a_resolved_quoted_subject_survives_unnamed_answers_without_saving_old_facts():
    c=citation()
    records=citation_records((c,),'Buổi gặp diễn ra trực tuyến.',subject='Cầu nối xanh 2026')
    assert records[0][TOPIC_KEY]=='Cầu nối xanh 2026'
    # Only the newest turn remains: no dependency on the first named answer.
    rows=pair('thời gian','Buổi gặp diễn ra trực tuyến.')
    rows[0].citations=records
    _,_,_,state=planning_command(request(),'chi tiết',Settings(_env_file=None),rows)
    payload=json.loads(reference_messages(state)[-1].content)
    assert payload['topic']=='Cầu nối xanh 2026'
    assert 'HBBA-AI-DEMO-1910' not in json.dumps(payload,ensure_ascii=False)
    assert 'trực tuyến' not in json.dumps(payload,ensure_ascii=False)


def test_topic_label_cannot_cross_documents_or_accept_an_invented_name():
    c=citation()
    other=replace(c,external_document_id='other',title='Quy chế và hội phí')
    records=citation_records((c,other),'Buổi gặp diễn ra trực tuyến.',subject='Cầu nối xanh 2026')
    assert TOPIC_KEY in records[0] and TOPIC_KEY not in records[1]
    assert TOPIC_KEY not in citation_records((c,),'Chưa rõ.',subject='Cầu nối biển 2027')[0]


def test_old_unnamed_reply_can_use_same_source_named_history_but_not_another_source():
    c=citation()
    recent=pair('thời gian','Buổi gặp diễn ra trực tuyến.')
    recent[0].citations=[asdict(c)]
    previous=pair('có chương trình nào','Chương trình Cầu nối xanh 2026 dành cho hội viên.')
    previous[0].citations=[asdict(c)]
    _,_,_,state=planning_command(request(),'chi tiết',Settings(_env_file=None),recent+previous)
    assert json.loads(state)['state']['grounded_reference']['topic']=='Cầu nối xanh 2026'
    previous[0].citations=[asdict(replace(c,external_document_id=str(uuid4())))]
    _,_,_,state=planning_command(request(),'chi tiết',Settings(_env_file=None),recent+previous)
    assert 'topic' not in json.loads(state)['state']['grounded_reference']


def test_corrupt_internal_label_is_not_accepted_as_a_reference():
    c=citation();rows=pair('thời gian','Buổi gặp diễn ra trực tuyến.')
    rows[0].citations=[{**asdict(c),TOPIC_KEY:'Tên bí mật 2099'}]
    _,_,_,state=planning_command(request(),'chi tiết',Settings(_env_file=None),rows)
    assert 'topic' not in json.loads(state)['state']['grounded_reference']


async def test_persisted_pair_contains_internal_topic_but_user_message_does_not():
    from types import SimpleNamespace
    from app.services.conversations import ConversationService
    command=request();saved=[]
    class OwnedConversation(ConversationService):
        async def owned(self,*args,**kwargs):return SimpleNamespace(id=command.conversation_id)
    service=OwnedConversation(None,Settings(_env_file=None))
    await service._persist_pair(SimpleNamespace(add=saved.append),command,'company','thời gian',2,
        uuid4(),'Buổi gặp diễn ra trực tuyến.',(citation(),),topic='Cầu nối xanh 2026')
    assert len(saved)==2 and saved[0].role=='USER' and saved[0].citations==[]
    assert saved[1].citations[0][TOPIC_KEY]=='Cầu nối xanh 2026'
    assert public_citation(saved[1].citations[0])==citation()
