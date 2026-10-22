"""G4-2: a profile whose content changes at the same Platform versions must not conflict forever."""
from contextlib import asynccontextmanager
from types import SimpleNamespace
from uuid import uuid4

from app.services.association_knowledge import AssociationKnowledge, AssociationProfile

SETTINGS = SimpleNamespace()


class Store:
    def __init__(self, previous=None):
        self.previous, self.calls = previous, 0

    async def execute(self, statement):
        pass

    async def scalar(self, statement):
        self.calls += 1
        if self.previous is None:
            return None
        return SimpleNamespace(id=uuid4()) if self.calls == 1 else self.previous


def database(store):
    class Transaction:
        @asynccontextmanager
        async def begin(self):
            yield store
    return SimpleNamespace(sessions=Transaction())


async def versions(monkeypatch, *bodies, previous=None):
    sent = []

    async def ingest(self, session, request, *args):
        sent.append(request.source_version)
        return SimpleNamespace(document_id=uuid4(), source_id=uuid4(), duplicate=False)
    monkeypatch.setattr("app.services.association_knowledge.ContextIngestionService.ingest_in_session", ingest)
    results = [await AssociationKnowledge(database(Store(previous)), SETTINGS).ingest(body) for body in bodies]
    return sent, results


async def test_same_versions_with_new_content_get_a_distinct_document_version(monkeypatch):
    tenant = uuid4()
    old = AssociationProfile(tenant_id=tenant, tenant_version=3, profile_version=7, eligible=True, display_name="Hiệp hội", description="cũ")
    new = AssociationProfile(tenant_id=tenant, tenant_version=3, profile_version=7, eligible=True, display_name="Hiệp hội", description="mới")
    sent, _ = await versions(monkeypatch, old, new, old)
    assert sent[0] != sent[1] and sent[0] == sent[2]
    assert all(v.startswith("at:3:7:") and len(v.split(":")) == 4 for v in sent)


async def test_legacy_two_part_version_still_orders_and_rejects_stale(monkeypatch):
    body = AssociationProfile(tenant_id=uuid4(), tenant_version=3, profile_version=7, eligible=True, display_name="Hiệp hội")
    sent, results = await versions(monkeypatch, body, previous="at:3:7")
    assert results == [{"status": "APPLIED"}] and len(sent) == 1
    sent, results = await versions(monkeypatch, body, previous="at:4:7:0123456789abcdef")
    assert results == [{"status": "STALE_IGNORED"}] and not sent
