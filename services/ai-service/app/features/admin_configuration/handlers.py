from app.features.entitlement.usage_meter import UsageMeter
from app.features.admin_configuration.queries import GetTenantUsageQuery, GetTenantsUsageQuery
from app.core.config import Settings
from app.db.session import Database
from app.models import AiModel, AiProvider
from app.features.admin_configuration.service import AdminConfiguration
from app.core.errors import ErrorCode, ExecutionError

from .commands import DeleteModelCommand, DeleteProviderCommand, PutModelCommand, PutProviderCommand, TestConnectionCommand
from .queries import AvailableModelsQuery, GetStatisticsQuery, ListModelsQuery, ListProvidersQuery


def configuration_service(database: Database, settings: Settings) -> AdminConfiguration:
    if database.sessions is None:
        raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE)
    return AdminConfiguration(database, settings)


class ListProvidersQueryHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = configuration_service(database, settings)

    async def handle(self, query: ListProvidersQuery):
        return await self.service.list_metadata(AiProvider)


class DeleteProviderCommandHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = configuration_service(database, settings)

    async def handle(self, command: DeleteProviderCommand):
        return await self.service.delete_provider(command.code)


class DeleteModelCommandHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = configuration_service(database, settings)

    async def handle(self, command: DeleteModelCommand):
        return await self.service.delete_model(command.provider_code, command.code)


class ListModelsQueryHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = configuration_service(database, settings)

    async def handle(self, query: ListModelsQuery):
        return await self.service.list_metadata(AiModel)



class PutProviderCommandHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = configuration_service(database, settings)

    async def handle(self, command: PutProviderCommand):
        return await self.service.put_provider(command.code, command.body)


class PutModelCommandHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = configuration_service(database, settings)

    async def handle(self, command: PutModelCommand):
        return await self.service.put_model(command.code, command.body)


class TestConnectionCommandHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = configuration_service(database, settings)

    async def handle(self, command: TestConnectionCommand):
        return await self.service.test_connection(command.provider_code, command.model_code)


class GetStatisticsQueryHandler:
    def __init__(self, database: Database, settings: Settings):
        configuration_service(database, settings)
        self.service = UsageMeter(database, settings)

    async def handle(self, query: GetStatisticsQuery):
        return await self.service.statistics()


class AvailableModelsQueryHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = configuration_service(database, settings)

    async def handle(self, query: AvailableModelsQuery):
        return await self.service.test_connection(query.provider_code, discovery=True)



class GetTenantUsageQueryHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = UsageMeter(database, settings)

    async def handle(self, query: GetTenantUsageQuery):
        return await self.service.usage(query.tenant_id)


class GetTenantsUsageQueryHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = UsageMeter(database, settings)

    async def handle(self, query: GetTenantsUsageQuery):
        return await self.service.tenants_usage(query.tenant_ids)
