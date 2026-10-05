"""Tenant quotas reserve FINAL messages; accounting never retains prompt content.

Lock order: conversation session lock (if any) -> tenant transaction lock ->
execution/reservation rows. No budget lock/transaction survives provider I/O.
"""
import hashlib
from datetime import datetime, timedelta, timezone
from uuid import UUID

from sqlalchemy import select, text

from app.db.base import utc_now
from app.models import AiExecution, AiTenantConfiguration, AiTokenBudgetReservation, AiTokenUsagePeriod
from app.services.errors import ErrorCode, ExecutionError


def period_windows(now: datetime):
    day = now.astimezone(timezone.utc).replace(hour=0, minute=0, second=0, microsecond=0)
    month = day.replace(day=1)
    next_month = month.replace(year=month.year+1, month=1) if month.month == 12 else month.replace(month=month.month+1)
    return (("DAILY", day, day+timedelta(days=1)), ("MONTHLY", month, next_month))


def estimate_input_tokens(messages):
    # Approximation of content characters, not exact provider tokenization.
    return (sum(len(message.content) for message in messages)+3)//4


async def lock_tenant(session, tenant: UUID):
    key = int.from_bytes(hashlib.sha256(b"ai-token-budget:"+tenant.bytes).digest()[:8], "big", signed=True)
    await session.execute(text("SELECT pg_advisory_xact_lock(:key)"), {"key": key})


class TokenBudget:
    BATCH_SIZE = 100
    # These failures prove that no successful completion was returned. Timeout,
    # unavailable, cancellation and invalid output remain ambiguous/conservative.
    CLEAR_FAILURES = {ErrorCode.SECRET_UNAVAILABLE.value, ErrorCode.REJECTED.value, ErrorCode.CAPACITY_EXCEEDED.value}

    def __init__(self, database, settings):
        self.database, self.settings = database, settings

    async def reserve(self, session, execution_id, request, normal_output_limit):
        # Claim and reservation commit atomically. A quota rejection rolls back
        # the claim, so there is no orphan execution or consumed idempotency key.
        await lock_tenant(session, request.tenant_id)
        config = await session.scalar(select(AiTenantConfiguration).where(AiTenantConfiguration.tenant_id == request.tenant_id))
        if config is None:
            raise ExecutionError(ErrorCode.TENANT_NOT_CONFIGURED)
        if not config.is_enabled:
            raise ExecutionError(ErrorCode.TENANT_DISABLED)
        estimated = estimate_input_tokens(request.messages)
        periods = []
        allowances = [] if normal_output_limit is None else [normal_output_limit]
        for (kind, start, end), limit in zip(period_windows(utc_now()), (config.daily_total_token_budget, config.monthly_total_token_budget)):
            period = await session.scalar(select(AiTokenUsagePeriod).where(
                AiTokenUsagePeriod.tenant_id == request.tenant_id, AiTokenUsagePeriod.period_kind == kind,
                AiTokenUsagePeriod.period_start_utc == start))
            if period is None:
                period = AiTokenUsagePeriod(tenant_id=request.tenant_id, period_kind=kind,
                    period_start_utc=start, period_end_utc=end, used_tokens=0, reserved_tokens=0)
                session.add(period)
                await session.flush()
            periods.append(period)
            if limit is not None:
                allowances.append(limit-period.used_tokens-period.reserved_tokens-estimated)
        # When ALL normal and time-period limits are NULL, a bounded output
        # reservation is still necessary for missing-usage/crash accounting.
        output = min(allowances) if allowances else self.settings.token_reservation_default_output_tokens
        if output <= 0:
            raise ExecutionError(ErrorCode.TOKEN_BUDGET_EXCEEDED)
        total = estimated+output
        for period in periods:
            period.reserved_tokens += total
        session.add(AiTokenBudgetReservation(execution_id=execution_id, tenant_id=request.tenant_id,
            daily_period_id=periods[0].id, monthly_period_id=periods[1].id,
            estimated_input_tokens=estimated, reserved_output_tokens=output, reserved_total_tokens=total, status="RESERVED"))
        await session.flush()
        return output

    async def reconcile(self, session, execution_id, *, actual_total=None, clear_failure=False):
        identity = await session.scalar(select(AiTokenBudgetReservation.tenant_id).where(AiTokenBudgetReservation.execution_id == execution_id))
        if identity is None:
            return False  # Historical executions predate reservation accounting.
        await lock_tenant(session, identity)
        reservation = await session.scalar(select(AiTokenBudgetReservation).where(
            AiTokenBudgetReservation.execution_id == execution_id).with_for_update())
        if reservation.status != "RESERVED":
            return False
        amount = 0 if clear_failure else actual_total if actual_total is not None else reservation.reserved_total_tokens
        for period_id in (reservation.daily_period_id, reservation.monthly_period_id):
            period = await session.get(AiTokenUsagePeriod, period_id)
            period.reserved_tokens -= reservation.reserved_total_tokens
            period.used_tokens += amount
        reservation.status = "RELEASED" if clear_failure else "FINALIZED"
        reservation.final_accounted_tokens = amount
        reservation.accounting_source = None if clear_failure else "ACTUAL_PROVIDER_USAGE" if actual_total is not None else "ESTIMATED_RESERVATION"
        reservation.finalized_at = reservation.updated_at = utc_now()
        await session.flush()
        return True

    async def recover_stale(self):
        if self.database.sessions is None:
            raise ExecutionError(ErrorCode.PERSISTENCE_UNAVAILABLE)
        cutoff = utc_now()-timedelta(seconds=self.settings.token_reservation_stale_after_seconds)
        async with self.database.sessions() as session:
            candidates = (await session.execute(select(AiTokenBudgetReservation.execution_id, AiTokenBudgetReservation.tenant_id).where(
                AiTokenBudgetReservation.status == "RESERVED", AiTokenBudgetReservation.updated_at < cutoff)
                .order_by(AiTokenBudgetReservation.updated_at, AiTokenBudgetReservation.id).limit(self.BATCH_SIZE))).all()
        count = 0
        for execution_id, tenant in candidates:
            async with self.database.sessions.begin() as session:
                # Same order as finalization. Do not first lock reservation then
                # wait on tenant: that would deadlock a concurrent completion.
                await lock_tenant(session, tenant)
                execution = await session.scalar(select(AiExecution).where(AiExecution.id == execution_id).with_for_update())
                reservation = await session.scalar(select(AiTokenBudgetReservation).where(
                    AiTokenBudgetReservation.execution_id == execution_id).with_for_update())
                if reservation.status != "RESERVED" or reservation.updated_at >= cutoff:
                    continue
                # Unknown outcome is charged conservatively; never retry provider.
                if execution.status in {"RUNNING", "PENDING"}:
                    execution.status, execution.error_code = "FAILED", ErrorCode.STALE_RECOVERED.value
                    execution.completed_at = execution.updated_at = utc_now()
                count += int(await self.reconcile(session, execution_id, actual_total=execution.total_tokens,
                    clear_failure=execution.total_tokens is None and execution.status == "FAILED" and execution.error_code in self.CLEAR_FAILURES))
        return count

    async def usage(self, tenant):
        async with self.database.sessions.begin() as session:
            await lock_tenant(session, tenant)
            config = await session.scalar(select(AiTenantConfiguration).where(AiTenantConfiguration.tenant_id == tenant))
            if config is None:
                raise ExecutionError(ErrorCode.TENANT_NOT_CONFIGURED)
            result = {}
            for (kind, start, end), limit in zip(period_windows(utc_now()), (config.daily_total_token_budget, config.monthly_total_token_budget)):
                row = await session.scalar(select(AiTokenUsagePeriod).where(AiTokenUsagePeriod.tenant_id == tenant,
                    AiTokenUsagePeriod.period_kind == kind, AiTokenUsagePeriod.period_start_utc == start))
                used, reserved = (row.used_tokens, row.reserved_tokens) if row else (0, 0)
                result[kind.lower()] = dict(period_start=start, period_end=end, budget=limit, used_tokens=used,
                    reserved_tokens=reserved, remaining_tokens=None if limit is None else max(limit-used-reserved, 0),
                    unlimited=limit is None, reset_at=end)
            return {"tenant_id": tenant, **result}
