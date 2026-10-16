"""Pure contract regressions; no database or model provider is used."""
from uuid import uuid4

import pytest
from pydantic import ValidationError
from google.protobuf.descriptor_pb2 import FileDescriptorProto
from app.grpc_gen import ai_service_pb2 as pb
from app.schemas.company_membership import CompanyMembershipSnapshot


def snapshot():
    return dict(tenant_id=uuid4(), company_id=uuid4(), membership_id=uuid4(),
        company_version=1, membership_version=1, eligible=True,
        display_name="Company", industries=["Software"])


def test_profile_retains_public_core_without_retired_fields():
    value = CompanyMembershipSnapshot(**snapshot()).model_dump()
    assert value["industries"] == ["Software"]
    assert "capabilities" not in value
    for field in ("products", "capabilities", "markets", "representatives", "website_url", "company_size"):
        with pytest.raises(ValidationError):
            CompanyMembershipSnapshot(**{**snapshot(), field: []})


def test_inactive_snapshot_cannot_publish_profile_text():
    with pytest.raises(ValidationError):
        CompanyMembershipSnapshot(**{**snapshot(), "eligible": False})
    body = snapshot()
    body.update(eligible=False, display_name=None, industries=[])
    assert not CompanyMembershipSnapshot(**body).eligible


def test_removed_proto_field_is_reserved_and_never_reused():
    descriptor = FileDescriptorProto.FromString(pb.DESCRIPTOR.serialized_pb)
    message = next(m for m in descriptor.message_type if m.name == "SyncCompanyMembershipRequest")
    assert "capabilities" not in {f.name for f in message.field}
    assert "capabilities" in message.reserved_name
    assert any(r.start <= 10 < r.end for r in message.reserved_range)


def test_removed_products_proto_field_is_reserved():
    descriptor = FileDescriptorProto.FromString(pb.DESCRIPTOR.serialized_pb)
    message = next(m for m in descriptor.message_type if m.name == "SyncCompanyMembershipRequest")
    assert "products" not in {f.name for f in message.field}
    assert "products" in message.reserved_name
    assert any(r.start <= 11 < r.end for r in message.reserved_range)
