"""Pinned deployment policy for unit tests whose fake database has no SQL capability."""
from app.services.usage_policy import apply_configuration, defaults


async def deployment_policy(database, settings):
    return apply_configuration(settings, defaults(settings))
