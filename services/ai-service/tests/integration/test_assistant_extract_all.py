"""EXTRACT_ALL reads every chunk of the selected report and lists every member."""
import json

import pytest

from tests.integration.test_assistant_long_live import long_text

pytestmark = pytest.mark.integration

MEMBERS = {
    3: 'Thành viên ban điều hành: Nguyễn Văn An giữ vai trò chủ tịch hiệp hội.',
    14: 'Thành viên ban điều hành: Trần Thị Bình giữ vai trò phó chủ tịch thường trực.',
    27: 'Thành viên ban điều hành: Lê Minh Châu giữ vai trò tổng thư ký hiệp hội.',
    39: 'Thành viên ban điều hành: Phạm Quốc Dũng giữ vai trò trưởng ban tài chính.',
}


def member_reader(sources, properties):
    # Select by source number only, exactly what the extraction reader contract allows.
    assert set(properties['passages']['items']['properties']) == {'source'}
    assert properties['passages']['maxItems'] == len(sources)
    return {'passages': [{'source': index} for index, source in enumerate(sources, 1)
                         if 'Thành viên ban điều hành' in source['content']]}


def complete_draft(sources):
    return {'sections': [{'text': '\n'.join('- ' + source['quote'].split('\n')[-1] for source in sources),
                          'sources': list(range(1, len(sources) + 1))}]}


def incomplete_draft(sources):
    return {'sections': [{'text': '- ' + sources[0]['quote'].split('\n')[-1], 'sources': [1]}]}


@pytest.mark.parametrize('classified', ['EXTRACT_ALL', 'ANSWER'])
@pytest.mark.parametrize('draft', [complete_draft, incomplete_draft])
async def test_extract_all_lists_every_member_of_a_long_report(ai_host, classified, draft):
    tenant = await ai_host.tenant()
    document = await ai_host.document(tenant, long_text(MEMBERS, sections=40), title='Báo cáo thường niên')
    question = 'Liệt kê tất cả thành viên ban điều hành trong báo cáo.'
    # Even a classifier that answers ANSWER is corrected by the explicit list wording.
    ai_host.models.operation_outputs = [{'operation': classified}]
    ai_host.models.query_outputs = [{'query': question, 'subject': 'thành viên ban điều hành', 'document_indices': []}]
    ai_host.models.read_outputs = [member_reader]
    ai_host.models.answer_outputs = [draft]
    response = await ai_host.client.post('/internal/ai/assistant/answer', headers=ai_host.headers(tenant), json={
        'tenant_id': str(tenant), 'user_message': question, 'retrieval_query': question,
        'source_types': ['ASSOCIATION_DOCUMENT'], 'association_document_ids': [document],
        'document_selection_ids': [document],
    })
    assert response.status_code == 200, response.text
    result = response.json()
    for name in ('Nguyễn Văn An', 'Trần Thị Bình', 'Lê Minh Châu', 'Phạm Quốc Dũng'):
        assert name in result['content']
    coverage = result['read_coverage']
    assert coverage['chunks_read'] == coverage['chunks_available'] and not coverage['partial']
    assert len(result['citations']) == len(MEMBERS)
    synthesis = [call for call in ai_host.models.calls if 'sections' in
                 call.get('response_format', {}).get('json_schema', {}).get('schema', {}).get('properties', {})]
    assert synthesis
    # The list gets its own budget (AI_EXTRACT_OUTPUT_TOKENS), above the 768-token summary budget.
    assert synthesis[0]['max_tokens'] == ai_host.settings.assistant_extract_max_output_tokens > 768
    schema = synthesis[0]['response_format']['json_schema']['schema']
    assert schema['properties']['sections']['maxItems'] == 12
    # No two-passage evidence review truncates the list.
    assert not any('verdict' in call.get('response_format', {}).get('json_schema', {}).get('schema', {})
                   .get('properties', {}) for call in ai_host.models.calls)
