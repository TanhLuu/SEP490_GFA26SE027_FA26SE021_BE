"""Tenant quotas reserve FINAL messages; accounting never retains prompt content.

Lock order: conversation session lock (if any) -> tenant transaction lock ->
execution/reservation rows. No budget lock/transaction survives provider I/O.
"""
import hashlib
from datetime import datetime, timedelta, timezone
from uuid import UUID

from sqlalchemy import select, text, func, case

from app.db.tenancy import across_associations
from app.db.base import utc_now
from app.models import AiExecution, AiModel, AiProvider, AiTokenBudgetReservation, AiTokenUsagePeriod
from app.models.entitlement import AiEntitlementProjection
from app.services.package_policy import current_policy
from app.services.errors import ErrorCode, ExecutionError
from app.services.token_estimation import estimate


def period_windows(now: datetime):
    day = now.astimezone(timezone.utc).replace(hour=0, minute=0, second=0, microsecond=0)
    month = day.replace(day=1)
    next_month = month.replace(year=month.year+1, month=1) if month.month == 12 else month.replace(month=month.month+1)
    return (("DAILY", day, day+timedelta(days=1)), ("MONTHLY", month, next_month))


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

    def estimate_input(self, messages, model_name=None):
        return estimate(messages, self.settings, model_name)[0]

    async def reserve(self, session, execution_id, request, normal_output_limit, *, model_name=None):
        # Claim and reservation commit atomically. A quota rejection rolls back
        # the claim, so there is no orphan execution or consumed idempotency key.
        await lock_tenant(session, request.tenant_id)
        config = await current_policy(session, request.tenant_id)
        embedding = getattr(request, 'capability', None) == 'embedding.generate'
        if embedding:
            normal_output_limit = 0  # Embeddings consume input tokens, never generated text.
        if config.max_output_tokens is not None:
            normal_output_limit = min(normal_output_limit, config.max_output_tokens) if normal_output_limit is not None else config.max_output_tokens
        estimated = self.estimate_input(request.messages, model_name)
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
        if output < 0 or (output == 0 and not embedding):
            raise ExecutionError(ErrorCode.TOKEN_BUDGET_EXCEEDED)
        total = estimated+output
        for period in periods:
            period.reserved_tokens += total
        session.add(AiTokenBudgetReservation(execution_id=execution_id, tenant_id=request.tenant_id,
            daily_period_id=periods[0].id, monthly_period_id=periods[1].id,
            estimated_input_tokens=estimated, reserved_output_tokens=output, reserved_total_tokens=total, status="RESERVED"))
        await session.flush()
        return output

    async def reserve_failover(self, session, execution_id, request, normal_output_limit, *, previous_uncertain, previous_output, model_name=None):
        """Keep one claim and accumulate uncertain attempts in its original UTC windows."""
        await lock_tenant(session, request.tenant_id)
        config = await current_policy(session, request.tenant_id)
        embedding = getattr(request, 'capability', None) == 'embedding.generate'
        if embedding:
            normal_output_limit = 0
        if config.max_output_tokens is not None:
            normal_output_limit = min(normal_output_limit, config.max_output_tokens) if normal_output_limit is not None else config.max_output_tokens
        reservation = await session.scalar(select(AiTokenBudgetReservation).where(
            AiTokenBudgetReservation.execution_id == execution_id).with_for_update())
        if reservation is None or reservation.status != "RESERVED":
            raise ExecutionError(ErrorCode.STALE_RECOVERED, execution_id)
        if not previous_uncertain:
            # Explicit rejection spent no generation quota; reuse its reservation.
            output = min(previous_output, normal_output_limit) if normal_output_limit is not None else previous_output
            if output < 0 or (output == 0 and not embedding):
                raise ExecutionError(ErrorCode.TOKEN_BUDGET_EXCEEDED)
            for period_id, limit in zip((reservation.daily_period_id, reservation.monthly_period_id),
                                       (config.daily_total_token_budget, config.monthly_total_token_budget)):
                period = await session.get(AiTokenUsagePeriod, period_id)
                if limit is not None and period.used_tokens + period.reserved_tokens > limit:
                    raise ExecutionError(ErrorCode.TOKEN_BUDGET_EXCEEDED)
            return output
        estimated = self.estimate_input(request.messages, model_name)
        periods = [await session.get(AiTokenUsagePeriod, identity) for identity in
                   (reservation.daily_period_id, reservation.monthly_period_id)]
        allowances = [] if normal_output_limit is None else [normal_output_limit]
        for period, limit in zip(periods, (config.daily_total_token_budget, config.monthly_total_token_budget)):
            if limit is not None:
                allowances.append(limit - period.used_tokens - period.reserved_tokens - estimated)
        output = min(allowances) if allowances else self.settings.token_reservation_default_output_tokens
        if output < 0 or (output == 0 and not embedding):
            raise ExecutionError(ErrorCode.TOKEN_BUDGET_EXCEEDED)
        total = estimated + output
        for period in periods:
            period.reserved_tokens += total
        reservation.estimated_input_tokens += estimated
        reservation.reserved_output_tokens += output
        reservation.reserved_total_tokens += total
        reservation.updated_at = utc_now()
        await session.flush()
        return output

    async def reconcile(self, session, execution_id, *, actual_total=None, clear_failure=False, estimated=False):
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
        reservation.accounting_source = None if clear_failure else "ACTUAL_PROVIDER_USAGE" if actual_total is not None and not estimated else "ESTIMATED_RESERVATION"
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
        # Statistics is read-only and remains available after a subscription expires.
        async with self.database.sessions() as session:
            projection = await session.get(AiEntitlementProjection, (tenant, "AI_ACCESS"))
            raw_policy = getattr(projection, "ai_token_policy", None)
            limits = (raw_policy.get("daily_total_token_budget"), raw_policy.get("monthly_total_token_budget")) if raw_policy is not None else (None, None)
            result = {}
            for (kind, start, end), limit in zip(period_windows(utc_now()), limits):
                row = await session.scalar(select(AiTokenUsagePeriod).where(AiTokenUsagePeriod.tenant_id == tenant,
                    AiTokenUsagePeriod.period_kind == kind, AiTokenUsagePeriod.period_start_utc == start))
                used, reserved = (row.used_tokens, row.reserved_tokens) if row else (0, 0)
                result[kind.lower()] = dict(period_start=start, period_end=end, budget=limit, used_tokens=used,
                    reserved_tokens=reserved, remaining_tokens=None if limit is None else max(limit-used-reserved, 0),
                    unlimited=limit is None, reset_at=end)
            statistics = await self._statistics(session, tenant)
            return {"tenant_id": tenant, "policy_configured": raw_policy is not None, **statistics, **result}

    async def statistics(self):
        async with self.database.sessions() as session:
            return merge_statistics(await across_associations(session, lambda: self._statistics(session), include_public=False))

    async def _statistics(self, session, tenant=None):
        # Execution tokens describe the final recorded provider result. Unknown failed
        # attempts are accounted conservatively in reservations, not attributed to a model.
        rows = (await session.execute(select(AiProvider.code, AiModel.code, AiModel.display_name,
            func.count(AiExecution.id), func.sum(case((AiExecution.status == "SUCCEEDED", 1), else_=0)),
            func.sum(case((AiExecution.status == "FAILED", 1), else_=0)),
            func.coalesce(func.sum(AiExecution.input_tokens), 0),
            func.coalesce(func.sum(AiExecution.output_tokens), 0),
            func.coalesce(func.sum(AiExecution.total_tokens), 0))
            .select_from(AiExecution)
            .join(AiModel, AiExecution.model_id == AiModel.id).join(AiProvider, AiExecution.provider_id == AiProvider.id)
            .where(*([AiExecution.tenant_id == tenant] if tenant is not None else []))
            .group_by(AiProvider.code, AiModel.code, AiModel.display_name)
            .order_by(AiProvider.code, AiModel.code))).all()
        models = [dict(provider_code=r[0], model_code=r[1], display_name=r[2], requests=r[3],
            succeeded=r[4], failed=r[5], input_tokens=r[6], output_tokens=r[7], total_tokens=r[8]) for r in rows]
        accounted = await session.scalar(select(func.coalesce(func.sum(AiTokenBudgetReservation.final_accounted_tokens), 0))
            .where(*([AiTokenBudgetReservation.tenant_id == tenant] if tenant is not None else [])))
        executions = select(AiExecution).where(AiExecution.resolution_kind.is_not(None),
            *([AiExecution.tenant_id == tenant] if tenant is not None else [])).subquery()
        duration = func.extract('epoch', executions.c.completed_at - executions.c.started_at) * 1000
        measurements = (await session.execute(select(executions.c.capability,
            func.count(), func.sum(case((executions.c.resolution_kind == 'CACHE', 1), else_=0)),
            func.sum(case((executions.c.resolution_kind == 'EVIDENCE', 1), else_=0)),
            func.sum(case((executions.c.error_code == ErrorCode.OUTPUT_TRUNCATED.value, 1), else_=0)),
            func.sum(case((executions.c.status == 'FAILED', 1), else_=0)),
            func.coalesce(func.sum(executions.c.input_tokens), 0), func.coalesce(func.sum(executions.c.output_tokens), 0),
            func.coalesce(func.avg(duration), 0), func.coalesce(func.sum(executions.c.provider_attempts), 0))
            .group_by(executions.c.capability).order_by(executions.c.capability))).all()
        capabilities = [dict(capability=r[0], requests=r[1], cache_hits=r[2], evidence_answers=r[3],
            truncated=r[4], failed=r[5], input_tokens=r[6], output_tokens=r[7], average_latency_ms=round(float(r[8])),
            provider_attempts=r[9]) for r in measurements]
        return {"models": models, "accounted_tokens_all_time": accounted, 'capabilities': capabilities}


MODEL_TOTALS = ("requests", "succeeded", "failed", "input_tokens", "output_tokens", "total_tokens")
CAPABILITY_TOTALS = ("requests", "cache_hits", "evidence_answers", "truncated", "failed", "input_tokens", "output_tokens", "provider_attempts")


def merge_statistics(parts):
    """Adds per-association statistics (same shape as TokenBudget._statistics); latency is request-weighted."""
    if len(parts) == 1:
        return parts[0]
    models, capabilities, accounted = {}, {}, 0
    for part in parts:
        accounted += part["accounted_tokens_all_time"]
        for row in part["models"]:
            into = models.setdefault((row["provider_code"], row["model_code"]), {**row, **{k: 0 for k in MODEL_TOTALS}})
            for key in MODEL_TOTALS:
                into[key] += row[key]
        for row in part["capabilities"]:
            into = capabilities.setdefault(row["capability"], {**row, **{k: 0 for k in CAPABILITY_TOTALS}, "latency_total": 0})
            for key in CAPABILITY_TOTALS:
                into[key] += row[key]
            into["latency_total"] += row["average_latency_ms"] * row["requests"]
    merged = []
    for key in sorted(capabilities):
        row = capabilities[key]
        latency = row.pop("latency_total")
        row["average_latency_ms"] = round(latency / row["requests"]) if row["requests"] else 0
        merged.append(row)
    return {"models": [models[key] for key in sorted(models)], "accounted_tokens_all_time": accounted, "capabilities": merged}
