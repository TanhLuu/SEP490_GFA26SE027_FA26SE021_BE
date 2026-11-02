from app.core.config import Settings
from app.db.session import Database
from app.features.entitlement.company_membership import CompanyMembershipProjection
from app.features.entitlement.service import EntitlementProjection
from .commands import SyncEntitlementCommand, SyncCompanyMembershipCommand


class SyncEntitlementCommandHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = EntitlementProjection(database)

    async def handle(self, command: SyncEntitlementCommand):
        return await self.service.ingest(command.body)



class SyncCompanyMembershipCommandHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = CompanyMembershipProjection(database, settings)

    async def handle(self, command: SyncCompanyMembershipCommand):
        return await self.service.ingest(command.body)
