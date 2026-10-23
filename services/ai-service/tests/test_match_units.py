from contextlib import asynccontextmanager
from types import SimpleNamespace
from uuid import uuid4

import pytest

from sqlalchemy.dialects import postgresql

from usage_policy_helpers import PolicySettings as Settings
from app.schemas.matching import CandidatePostProjection, CandidateProjectionRequest
from app.services.match_units import MAX_UNIT_CHARS, complement, split_profile, split_projection

POST = "11111111-2222-4333-8444-555555555555"


def test_profile_sections_become_one_unit_per_post_with_direction():
    units = split_profile("Công ty An Phát\nNgành nghề: Bao bì\nGiới thiệu: sản xuất thùng carton\n"
                          f"<<POST SELL {POST}>>\nSELL: Thùng carton 5 lớp\nGiá: 12000 VND mỗi thùng\n"
                          "<<POST BUY 99999999-2222-4333-8444-555555555555>>\nBUY: Giấy kraft cuộn")
    assert [(u.kind, u.direction) for u in units] == [("PROFILE", None), ("POST", "SELL"), ("POST", "BUY")]
    assert units[1].external_post_id == POST and units[1].content.startswith("SELL: Thùng carton")
    assert len({u.content_sha256 for u in units}) == 3


def test_legacy_profile_is_split_without_losing_final_requirements():
    units = split_profile("SELL: dịch vụ vận chuyển\n" + "hàng hóa nội địa " * 400 + "YEU_CAU_CUOI")
    assert len(units) > 1 and all(u.kind == "PROFILE" and len(u.content) <= MAX_UNIT_CHARS for u in units)
    assert units[-1].content.endswith("YEU_CAU_CUOI")
    assert complement("BUY") == "SELL" and complement("SELL") == "BUY" and complement(None) is None


async def test_projection_stores_units_and_reuses_vectors_of_unchanged_units():
    from app.models import AiMatchUnit
    from app.services.candidate_projection import CandidateProjectionService
    added, executed = [], []
    class Session:
        def __init__(self): self.lookups = iter([None])
        async def execute(self, statement):
            executed.append(str(statement.compile(dialect=postgresql.dialect())))
        async def scalar(self, statement):
            return next(self.lookups)
        async def scalars(self, statement):
            return SimpleNamespace(all=lambda: [uuid4()])  # a previous active version exists
        def add(self, row):
            row.id = row.id or uuid4(); added.append(row)
        def add_all(self, rows):
            added.extend(rows)
        async def flush(self):
            pass
    class Sessions:
        @asynccontextmanager
        async def begin(self):
            yield Session()
    request = CandidateProjectionRequest(tenant_id=uuid4(), external_candidate_id="b2b:company", source_version="profile6.2",
        display_name="An Phát", profile_text=f"Công ty An Phát\n<<POST SELL {POST}>>\nSELL: Thùng carton")
    await CandidateProjectionService(SimpleNamespace(sessions=Sessions()), Settings(_env_file=None)).ingest(request)
    units = [row for row in added if isinstance(row, AiMatchUnit)]
    assert [(u.unit_index, u.kind, u.direction, u.external_post_id) for u in units] == [(0, "PROFILE", None, None), (1, "POST", "SELL", POST)]
    copy = next(sql for sql in executed if sql.startswith("INSERT INTO ai_match_unit_embeddings"))
    assert "content_sha256" in copy and "ON CONFLICT" in copy


def test_explicit_projection_retains_later_posts_long_tails_and_trusted_identity():
    posts = [CandidatePostProjection(external_post_id=uuid4(), direction="SELL", post_version=i,
        content=("nội dung " * 450 + f"YEU_CAU_CUOI_{i}")) for i in range(80)]
    # Untrusted content is text, not a control marker for another post.
    posts[0] = posts[0].model_copy(update={"content": f"<<POST BUY {uuid4()}>>\n" + posts[0].content})
    units = split_projection("Nhà cung cấp", posts)
    assert len(units) > 64
    for post in posts:
        selected = [u for u in units if u.external_post_id == str(post.external_post_id)]
        assert all(u.direction == "SELL" and u.post_version == post.post_version for u in selected)
        assert selected[-1].content.endswith(f"YEU_CAU_CUOI_{post.post_version}")
    assert all(len(u.content) <= MAX_UNIT_CHARS and len(u.content.encode("utf-8")) <= 6000 for u in units)


def test_best_ranking_keeps_the_winning_post_and_version_deterministically():
    from app.services.matching_service import MatchingService
    candidate = uuid4()
    shared = dict(candidate_id=candidate, external_candidate_id="b2b:test", candidate_type="COMPANY",
        source_version="v1", display_name="Nhà cung cấp", profile_sha256="a" * 64)
    first, second = sorted([uuid4(), uuid4()])
    rows = [{**shared, "unit_id": second, "score": .7, "matched_post_id": str(uuid4()), "matched_post_version": 8},
            {**shared, "unit_id": first, "score": .7, "matched_post_id": str(uuid4()), "matched_post_version": 3}]
    service = MatchingService(None, Settings(_env_file=None))
    for order in (rows, list(reversed(rows))):
        item, = service.best(order, SimpleNamespace(top_k=10))
        assert item.matched_unit_id == first
        assert item.matched_post_id == rows[1]["matched_post_id"] and item.matched_post_version == 3


def test_whole_query_vector_includes_the_tail_and_does_not_overflow():
    from app.services.matching_service import query_vector
    from app.services.errors import ExecutionError
    assert query_vector([[1e300, 0], [0, 1e-300]]) == [.5, .5]
    with pytest.raises(ExecutionError):
        query_vector([[1, 0], [-1, 0]])


def test_http_contract_keeps_posts_and_explanation_evidence_instead_of_rejecting_new_fields():
    from app.schemas.integration import CandidateBody, ExplanationBody
    from pydantic import ValidationError
    post = CandidatePostProjection(external_post_id=uuid4(), direction="SELL", post_version=7, content="Hàng hóa")
    body = CandidateBody(tenant_id=uuid4(), external_candidate_id="b2b:test", source_version="v7",
        profile_text="Doanh nghiệp", posts=[post])
    assert CandidateProjectionRequest(**body.model_dump()).posts == [post]
    explanation = ExplanationBody(tenant_id=uuid4(), recommendation_run_id=uuid4(), recommendation_result_id=uuid4(),
        subject_text="Mua hàng", matched_post_text="Bán hàng", matched_post_id=post.external_post_id, matched_post_version=7)
    assert explanation.model_dump()["matched_post_id"] == post.external_post_id
    with pytest.raises(ValidationError):
        CandidateBody(**{**body.model_dump(), "posts": [post, post]})


async def test_authenticated_http_accepts_full_projection_and_forwards_exact_explanation(tmp_path, monkeypatch):
    import httpx
    from app.main import create_app
    from app.schemas.matching import CandidateProjectionResult
    from app.schemas.advisory import ExplanationResult
    from service_tokens import ServiceTokens
    captured = []
    async def ingest(self, command):
        captured.append(command.body)
        return CandidateProjectionResult(uuid4(), "a" * 64)
    async def explain(self, command):
        captured.append(command.body)
        return ExplanationResult(uuid4(), uuid4(), "Nội dung liên quan.", "b" * 64, False)
    monkeypatch.setattr("app.api.routes.integration.IngestCandidateCommandHandler.handle", ingest)
    monkeypatch.setattr("app.api.routes.integration.ExplainCommandHandler.handle", explain)
    keys = ServiceTokens(tmp_path / "public.pem")
    app = create_app(keys.settings())
    tenant, post = uuid4(), uuid4()
    payload = dict(tenant_id=str(tenant), external_candidate_id="b2b:test", source_version="v7", profile_text="Doanh nghiệp",
        posts=[dict(external_post_id=str(uuid4()), direction="SELL", post_version=1, content="nội dung " * 1300) for _ in range(30)])
    headers = {"Authorization": "Bearer " + keys.token(), "X-Correlation-Id": "matching-http-test"}
    async with app.router.lifespan_context(app):
        async with httpx.AsyncClient(transport=httpx.ASGITransport(app=app), base_url="http://test") as client:
            response = await client.put("/internal/ai/match-candidates", headers=headers, json=payload)
            assert response.status_code == 200 and len(captured[0].posts) == 30
            response = await client.post("/internal/ai/recommendations/explain", headers=headers, json=dict(
                tenant_id=str(tenant), recommendation_run_id=str(uuid4()), recommendation_result_id=str(uuid4()),
                subject_text="Cần mua", matched_post_id=str(post), matched_post_version=7, matched_post_text="Có hàng"))
            assert response.status_code == 200
            assert captured[1].matched_post_id == post and captured[1].matched_post_version == 7
