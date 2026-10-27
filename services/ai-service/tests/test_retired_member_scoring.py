from uuid import uuid4

from sqlalchemy import text
from sqlalchemy.ext.asyncio import create_async_engine

from app.models import AiEngagementAnalysis, AiExecution
from app.main import create_app
from usage_policy_helpers import PolicySettings as Settings
from conftest import migrate, reset_schema, test_database_url as database_url

RETIRED = {'membership_id', 'numeric_score', 'risk_level', 'available_points',
           'risk_probability', 'ml_model_version', 'ml_status'}


def test_retired_scoring_api_and_model_are_absent():
    app = create_app(Settings(AI_ENVIRONMENT='Test'))
    assert '/internal/ai/engagement/risk/v2' not in app.openapi()['paths']
    assert RETIRED.isdisjoint(AiEngagementAnalysis.__table__.columns.keys())
    assert '/internal/ai/engagement/analyze' in app.openapi()['paths']


async def test_upgrade_removes_scores_but_preserves_analysis_and_execution_history():
    from app.db.session import Database
    url = database_url('retiredscores')
    await reset_schema(url)
    migrate(url, revision='e8a4c2b6d110')
    database = Database(url)
    tenant, execution, analysis = uuid4(), uuid4(), uuid4()
    try:
        async with database.sessions() as session:
            session.add(AiExecution(id=execution, tenant_id=tenant, capability='engagement.analysis',
                                   correlation_id='migration-retirement-test', status='SUCCEEDED'))
            await session.flush()
            session.add(AiEngagementAnalysis(id=analysis, tenant_id=tenant, subject_type='MEMBERSHIP',
                external_subject_id='synthetic-member', subject_version='v1', execution_id=execution,
                input_fingerprint='a'*64, context_fingerprint='b'*64, retrieved_chunk_count=1,
                prompt_key='engagement.analysis', prompt_version='v1', engagement_level='UNKNOWN',
                rationale_text='Lịch sử kiểm thử được bảo toàn.', rationale_sha256='c'*64))
            await session.commit()
        async with database.sessions() as session:
            await session.execute(text("UPDATE ai_engagement_analyses SET membership_id=:member, numeric_score=70, risk_level='LOW', available_points=100, ml_status='RULES_ONLY', prompt_key='engagement-risk-v2' WHERE id=:id"), {'member':uuid4(),'id':analysis})
            await session.commit()
    finally:
        await database.close()
    migrate(url)
    engine = create_async_engine(url)
    try:
        async with engine.connect() as connection:
            columns = (await connection.scalars(text("SELECT column_name FROM information_schema.columns WHERE table_schema='public' AND table_name='ai_engagement_analyses'"))).all()
            assert RETIRED.isdisjoint(columns)
            value = (await connection.execute(text('SELECT id, execution_id, rationale_text FROM ai_engagement_analyses WHERE id=:id'), {'id':analysis})).one()
            assert value.id == analysis and value.execution_id == execution
            assert value.rationale_text == 'Lịch sử kiểm thử được bảo toàn.'
    finally:
        await engine.dispose()
