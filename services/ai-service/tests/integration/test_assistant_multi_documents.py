"""Actual API, PostgreSQL and retrieval; only model HTTP decisions are controlled."""
import json
from uuid import uuid4

import pytest
from sqlalchemy import select,func,update

from app.db.tenancy import tenant_scope
from app.models import AiContextDocument,AiExecution

pytestmark=pytest.mark.integration


async def ask(host,tenant,allowed,selected,question):
    return await host.client.post('/internal/ai/assistant/answer',headers=host.headers(tenant),json={
        'tenant_id':str(tenant),'user_message':question,'retrieval_query':question,
        'source_types':['ASSOCIATION_DOCUMENT'],'association_document_ids':allowed,
        'document_selection_ids':selected})


async def test_five_documents_keep_all_citations_when_a_draft_omits_sources(ai_host):
    tenant=await ai_host.tenant()
    texts=[f'Applicants must submit category {i} registration certificates.' for i in range(1,6)]
    documents=[await ai_host.document(tenant,text,title=f'Applicant policy {i}') for i,text in enumerate(texts,1)]
    question='What documents must applicants submit?'
    ai_host.models.query_outputs=[{'query':question,'subject':'applicants','document_indices':[]}]
    ai_host.models.answer_outputs=[{'sections':[{'text':texts[0],'sources':[1]}]}]*2
    response=await ask(ai_host,tenant,documents,documents,question)
    assert response.status_code==200,response.text
    body=response.json()
    assert not body['no_evidence']
    assert {row['external_document_id'] for row in body['citations']}==set(documents)
    for text in texts:assert text in body['content']
    assert body['read_coverage']['documents_selected']==5
    assert body['read_coverage']['documents_read']==5
    reviews=[call for call in ai_host.models.calls if 'passages' in call.get(
        'response_format',{}).get('json_schema',{}).get('schema',{}).get('properties',{})]
    assert len(reviews)==5
    assert all('answer' not in json.loads(call['messages'][-1]['content']) for call in reviews)


async def test_comparison_preserves_conflicting_fees_with_each_original_source(ai_host):
    tenant=await ai_host.tenant()
    a=await ai_host.document(tenant,'The annual membership fee is 2000000 VND.',title='Original policy')
    b=await ai_host.document(tenant,'The annual membership fee is 3000000 VND.',title='Additional policy')
    question='Compare the annual membership fees in all selected documents.'
    ai_host.models.operation_outputs=[{'operation':'COMPARE'}]
    ai_host.models.query_outputs=[{'query':question,'subject':'annual membership fees','document_indices':[]}]
    response=await ask(ai_host,tenant,[a,b],[a,b],question)
    assert response.status_code==200,response.text
    body=response.json()
    assert '2000000' in body['content'] and '3000000' in body['content']
    sources={row['external_document_id']:row for row in body['citations']}
    assert set(sources)=={a,b}
    assert all('2000000' in row for row in sources[a]['supports'])
    assert all('3000000' in row for row in sources[b]['supports'])


async def test_identical_text_retains_both_selected_sources_and_excludes_hidden_or_foreign_data(ai_host):
    tenant=await ai_host.tenant();foreign=await ai_host.tenant()
    a=await ai_host.document(tenant)
    b=await ai_host.document(tenant)
    hidden=await ai_host.document(tenant,'The annual membership fee is 99000000 VND.',title='Unselected policy')
    await ai_host.document(foreign,'The annual membership fee is 88000000 VND.',external_id=a)
    ai_host.models.calls.clear()
    response=await ai_host.ask(tenant,[a,b,hidden],[a,b])
    assert response.status_code==200,response.text
    body=response.json()
    assert {row['external_document_id'] for row in body['citations']}=={a,b}
    assert '99000000' not in json.dumps(ai_host.models.calls)
    assert '88000000' not in json.dumps(ai_host.models.calls)


async def test_summary_marks_a_selected_document_without_indexed_content_as_partial(ai_host):
    tenant=await ai_host.tenant()
    a=await ai_host.document(tenant)
    missing=str(uuid4())
    question='Summarize all selected documents.'
    ai_host.models.operation_outputs=[{'operation':'SUMMARIZE_DOCUMENT'}]
    ai_host.models.query_outputs=[{'query':question,'subject':'selected documents','document_indices':[]}]
    response=await ask(ai_host,tenant,[a,missing],[a,missing],question)
    assert response.status_code==200,response.text
    body=response.json()
    assert body['read_coverage']['partial']
    assert body['read_coverage']['documents_selected']==2 and body['read_coverage']['documents_read']==1
    assert {row['external_document_id'] for row in body['citations']}=={a}
    assert 'not a complete document review' in body['content']


async def test_a_source_revoked_during_synthesis_cannot_be_published(ai_host):
    tenant=await ai_host.tenant()
    a=await ai_host.document(tenant)
    b=await ai_host.document(tenant)
    original=ai_host.models.handle

    async def revoke_during_answer(request):
        body=json.loads(request.content)
        response=await original(request)
        properties=body.get('response_format',{}).get('json_schema',{}).get('schema',{}).get('properties',{})
        if 'sections' in properties:
            with tenant_scope(tenant):
                async with ai_host.database.sessions.begin() as session:
                    await session.execute(update(AiContextDocument).where(
                        AiContextDocument.external_document_id==b).values(is_active=False))
        return response

    ai_host.models.handle=revoke_during_answer
    response=await ai_host.ask(tenant,[a,b],[a,b])
    assert response.status_code==409,response.text
    assert response.json()['code']=='AI_CONVERSATION_CONFLICT'
    with tenant_scope(tenant):
        async with ai_host.database.sessions() as session:
            assert await session.scalar(select(func.count()).select_from(AiExecution).where(
                AiExecution.capability=='assistant.grounded',AiExecution.status=='SUCCEEDED'))==0


async def test_invalid_reading_never_turns_unreviewed_raw_chunks_into_a_multi_source_answer(ai_host):
    tenant=await ai_host.tenant()
    long_policy='The annual membership fee is 2000000 VND and '+('the membership application follows the published association procedure '*20)+'.'
    a=await ai_host.document(tenant,long_policy)
    b=await ai_host.document(tenant,long_policy)
    question='Compare the annual membership fees in all selected documents.'
    ai_host.models.operation_outputs=[{'operation':'COMPARE'}]
    ai_host.models.query_outputs=[{'query':question,'subject':'annual membership fees','document_indices':[]}]
    ai_host.models.read_outputs=['invalid json','invalid json',{'passages':[]},{'passages':[]}]
    response=await ask(ai_host,tenant,[a,b],[a,b],question)
    assert response.status_code==404,response.text
    assert response.json()['code']=='AI_CONTEXT_NOT_FOUND'
    assert not any('sections' in call.get('response_format',{}).get('json_schema',{}).get('schema',{}).get(
        'properties',{}) for call in ai_host.models.calls)
