import json
from uuid import uuid4

import pytest

from app.services.member_assessment import CODES, MemberAssessmentOutputValidator, assessment_facts
from app.services.errors import ExecutionError


def facts():
    return dict(tenant_id=str(uuid4()), company_id=str(uuid4()), membership_id=str(uuid4()),
        company_name='Doanh nghiệp kiểm thử', industries=[], window_start='2026-09-24T00:00:00Z', window_end='2026-10-24T00:00:00Z',
        membership_ends_at=None, already_renewed=False, active_sell_posts=0, financial_read=False,
        overdue_invoices=None, oldest_due_at=None,
        activities=[dict(code=code, count=0, opportunities=None, available=True) for code in sorted(CODES)])


def assessment():
    return dict(observations=['Chưa ghi nhận hoạt động phù hợp.'], suggested_actions=['Liên hệ trao đổi nhu cầu của doanh nghiệp.'])


def test_summary_has_only_observations_and_support_actions_without_scores():
    result=json.loads(MemberAssessmentOutputValidator(facts(),3000).validate(json.dumps(assessment(),ensure_ascii=False)))
    assert set(result)=={'observations','suggested_actions'}
    assert len(assessment_facts(json.dumps(facts()))['activities'])==4


@pytest.mark.parametrize('case',['score','rating','risk','fabricated','language','empty','missing','percentage'])
def test_invalid_summaries_or_scoring_fields_are_rejected(case):
    value=assessment()
    if case=='score':value['score']=25
    if case=='rating':value['engagement_level']='LOW'
    if case=='risk':value['renewal_risk_level']='HIGH'
    if case=='fabricated':value['observations']=['Không hoạt động trong 999 tháng.']
    if case=='language':value['observations']=['The member is disengaged.']
    if case=='empty':value['observations']=[]
    if case=='missing':del value['suggested_actions']
    if case=='percentage':value['observations']=['Nguy cơ gia hạn là 0%.']
    with pytest.raises(ExecutionError):MemberAssessmentOutputValidator(facts(),3000).validate(json.dumps(value,ensure_ascii=False))


def test_unavailable_opportunities_are_preserved_and_finance_cannot_cross_permission_scope():
    data=facts()
    for activity in data['activities']:activity['available']=False
    assert len(assessment_facts(json.dumps(data))['activities'])==4
    data['overdue_invoices']=2
    with pytest.raises(ExecutionError):assessment_facts(json.dumps(data))


async def test_structured_assessment_survives_database_replay_and_cache_without_extra_model_calls():
    from sqlalchemy import select
    from usage_policy_helpers import PolicySettings as Settings
    from app.db.session import Database
    from app.models import AiEngagementAnalysis
    from app.schemas.advisory import EngagementRequest
    from app.schemas.context import ContextIngestionRequest
    from app.services.context_ingestion import ContextIngestionService
    from app.services.engagement_analysis import create_engagement_analysis_service
    from advisory_helpers import configure_provider
    from conftest import migrate, test_database_url
    from controlled_provider import controlled_provider
    url=test_database_url('memberassessment');migrate(url)
    database=Database(url);data=facts();tenant=data['tenant_id']
    settings=Settings(AI_ENVIRONMENT='Test',AI_PROVIDER_TIMEOUT_SECONDS=5,AI_ENGAGEMENT_MAX_INPUT_CHARS=12000,AI_ENGAGEMENT_MAX_RATIONALE_CHARS=3000,AI_ENGAGEMENT_CACHE_SECONDS=300)
    try:
        with controlled_provider(json.dumps(assessment(),ensure_ascii=False),'private-test-marker') as server:
            from uuid import UUID
            await configure_provider(database,server,UUID(tenant))
            await ContextIngestionService(database,settings).ingest(ContextIngestionRequest(tenant_id=tenant,source_type='APPROVED',external_source_id='member-facts',external_document_id='doc',source_version='v1',content='solar approved company profile'))
            service=create_engagement_analysis_service(database,settings)
            request=EngagementRequest(tenant_id=tenant,subject_type='MEMBERSHIP_ASSESSMENT',external_subject_id=data['company_id'],subject_version='snapshot-v1',interaction_summary=json.dumps(data),retrieval_query='solar',correlation_id='assessment',idempotency_key='first')
            first=await service.analyze(request)
            assert first.assessment['observations']==assessment()['observations'] and first.engagement_level=='UNKNOWN'
            replay=await service.analyze(request)
            assert replay.assessment==first.assessment and replay.duplicate and len(server.calls)==1
            cached=await service.analyze(request.model_copy(update={'idempotency_key':'second'}))
            assert cached.assessment==first.assessment and cached.duplicate and len(server.calls)==1
            async with database.sessions() as session:
                row=await session.scalar(select(AiEngagementAnalysis).where(AiEngagementAnalysis.id==cached.analysis_id))
                assert row.assessment_json==first.assessment and row.prompt_version=='support-v1'
            assert server.calls[0]['payload']['response_format']['type']=='json_schema'
            from app.db.tenant_storage import TenantSchemaProvisioner
            from app.db.tenancy import TenantSchemas
            state=await TenantSchemaProvisioner(url,TenantSchemas('Isolated')).ensure(UUID(tenant))
            assert state.status=='READY' and state.revision=='e2a6c0d4e818'
    finally:await database.close()


def test_invented_scores_in_prose_are_not_treated_as_observed_evidence():
    value=assessment();value['observations']=['Điểm tổng thể là 83/100.']
    with pytest.raises(ExecutionError):MemberAssessmentOutputValidator(facts(),3000).validate(json.dumps(value,ensure_ascii=False))
