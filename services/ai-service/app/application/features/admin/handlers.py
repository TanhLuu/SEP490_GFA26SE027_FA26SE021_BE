from app.core.config import Settings
from app.db.session import Database
from app.models import AiModel, AiProvider
from app.services.admin_configuration import AdminConfiguration
from app.services.errors import ErrorCode, ExecutionError
from app.services.token_budget import TokenBudget

from .commands import ConfigureTenantCommand, PutModelCommand, PutProviderCommand
from .queries import GetTenantConfigurationQuery, GetTokenUsageQuery, ListModelsQuery, ListProvidersQuery


def configuration_service(database: Database, settings: Settings) -> AdminConfiguration:
    if database.sessions is None:
        raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE)
    return AdminConfiguration(database, settings)


class ListProvidersQueryHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = configuration_service(database, settings)

    async def handle(self, query: ListProvidersQuery):
        return await self.service.list_metadata(AiProvider)


class ListModelsQueryHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = configuration_service(database, settings)

    async def handle(self, query: ListModelsQuery):
        return await self.service.list_metadata(AiModel)


class GetTenantConfigurationQueryHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = configuration_service(database, settings)

    async def handle(self, query: GetTenantConfigurationQuery):
        return await self.service.tenant(query.tenant_id)


class GetTokenUsageQueryHandler:
    def __init__(self, database: Database, settings: Settings):
        configuration_service(database, settings)
        self.service = TokenBudget(database, settings)

    async def handle(self, query: GetTokenUsageQuery):
        return await self.service.usage(query.tenant_id)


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


class ConfigureTenantCommandHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = configuration_service(database, settings)

    async def handle(self, command: ConfigureTenantCommand):
        return await self.service.tenant(command.tenant_id, command.body)
