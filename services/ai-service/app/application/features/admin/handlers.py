from app.core.config import Settings
from app.db.session import Database
from app.models import AiModel, AiProvider
from app.services.admin_configuration import AdminConfiguration
from app.services.errors import ErrorCode, ExecutionError
from app.services.token_budget import TokenBudget
from app.services.token_reset import TokenResetService
from .commands import ResetTokensCommand

from .commands import DeleteModelCommand, DeleteProviderCommand, PutModelCommand, PutProviderCommand, TestConnectionCommand
from .queries import AvailableModelsQuery, GetStatisticsQuery, GetTenantModelPolicyQuery, GetTokenUsageQuery, ListAdaptersQuery, ListModelsQuery, ListProvidersQuery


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


class GetTenantModelPolicyQueryHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = configuration_service(database, settings)

    async def handle(self, query: GetTenantModelPolicyQuery):
        return await self.service.model_policy(query.tenant_id)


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


class TestConnectionCommandHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = configuration_service(database, settings)

    async def handle(self, command: TestConnectionCommand):
        return await self.service.test_connection(command.provider_code, command.model_code)


class GetStatisticsQueryHandler:
    def __init__(self, database: Database, settings: Settings):
        configuration_service(database, settings)
        self.service = TokenBudget(database, settings)

    async def handle(self, query: GetStatisticsQuery):
        return await self.service.statistics()


class ListAdaptersQueryHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = configuration_service(database, settings)

    async def handle(self, query: ListAdaptersQuery):
        return self.service.list_adapters()


class AvailableModelsQueryHandler:
    def __init__(self, database: Database, settings: Settings):
        self.service = configuration_service(database, settings)

    async def handle(self, query: AvailableModelsQuery):
        return await self.service.test_connection(query.provider_code, discovery=True)

class ResetTokensCommandHandler:
    def __init__(self, database, settings):
        self.service = TokenResetService(database)

    async def handle(self, command: ResetTokensCommand):
        return await self.service.reset(command.body)
