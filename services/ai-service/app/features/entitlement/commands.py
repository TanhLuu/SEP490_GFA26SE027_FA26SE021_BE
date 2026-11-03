from dataclasses import dataclass
from app.features.entitlement.company_membership_schemas import CompanyMembershipSnapshot
from app.features.entitlement.schemas import EntitlementSnapshot


@dataclass(frozen=True, slots=True)
class SyncEntitlementCommand:
    body: EntitlementSnapshot



@dataclass(frozen=True, slots=True)
class SyncCompanyMembershipCommand:
    body: CompanyMembershipSnapshot
