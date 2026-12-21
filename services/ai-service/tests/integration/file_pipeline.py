"""Actual multipart upload helpers, used with disposable integration hosts only."""

from uuid import UUID, uuid4

from sqlalchemy import func, select

from tests.documents.files import docx_bytes, marked, table_file

from app.db.tenancy import tenant_scope
from app.models import AiContextDocument, AiContextChunk, AiContextEmbedding


async def upload(
    host,
    tenant,
    data,
    filename="policy.txt",
    mime="text/plain",
    *,
    external_id=None,
    version="1",
    title="Membership policy",
    headers=None,
    metadata=None,
):
    identity = str(external_id or uuid4())
    fields = {
        "tenant_id": str(tenant),
        "source_type": "ASSOCIATION_DOCUMENT",
        "external_source_id": str(tenant),
        "external_document_id": identity,
        "source_version": version,
        "title": title,
    }
    fields.update(metadata or {})
    response = await host.client.post(
        "/internal/ai/context/files",
        headers=headers or host.headers(tenant),
        data=fields,
        files={"file": (filename, data, mime)},
    )
    return response, identity


async def stored(host, tenant, physical_id=None):
    with tenant_scope(tenant):
        async with host.database.sessions() as session:
            query = select(AiContextChunk.content).order_by(AiContextChunk.chunk_index)
            if physical_id:
                query = query.where(AiContextChunk.document_id == UUID(physical_id))
            content = "\n".join((await session.scalars(query)).all())
            counts = tuple(
                [
                    await session.scalar(select(func.count()).select_from(model))
                    for model in (AiContextDocument, AiContextChunk, AiContextEmbedding)
                ]
            )
    return content, counts


def membership_fees_docx():
    document, table = table_file(
        [
            ["Doanh nghiệp", "Hội phí", ""],
            ["", "", ""],
            ["An Bình", "2.000.000 đồng", "3.000.000 đồng"],
            ["Hòa Phát", "4.000.000 đồng", "5.000.000 đồng"],
        ]
    )
    table.cell(0, 1).merge(table.cell(0, 2)).text = "Hội phí"
    table.cell(0, 0).merge(table.cell(1, 0)).text = "Doanh nghiệp"
    table.cell(1, 1).text = "2025"
    table.cell(1, 2).text = "2026"
    marked(table.rows[0])
    marked(table.rows[1])
    return docx_bytes(document)
