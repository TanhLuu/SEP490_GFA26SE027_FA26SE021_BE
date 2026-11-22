"""In-memory registry of trained member classifiers, installed in place of app.features.engagement.renewal_registry."""
from datetime import datetime, timezone
from types import SimpleNamespace
from uuid import uuid4

from app.core.errors import ErrorCode, ExecutionError
from app.features.engagement import renewal_registry


def model_row(**overrides):
    values = dict(id=uuid4(), model_version="renewal-2026-11-08", source="SYNTHETIC", synthetic=True, is_active=False,
                  selected_algorithm="logistic_regression", threshold=0.4, trained_threshold=0.4, threshold_source="TRAINED",
                  threshold_curve=[], metrics={}, parameters={}, training_rows=600, positive_rows=120,
                  created_by_account_id=uuid4(), trained_at=datetime(2026, 11, 8, tzinfo=timezone.utc))
    values.update(overrides)
    return SimpleNamespace(**values)


class FakeRegistry:
    def __init__(self, monkeypatch):
        self.rows = []
        for name in ("save", "listed", "activate", "set_threshold", "delete", "active"):
            monkeypatch.setattr(renewal_registry, name, getattr(self, name))

    def find(self, model_id):
        return next((row for row in self.rows if row.id == model_id), None)

    async def save(self, _database, result, *, activate, actor=None, source=None):
        row = model_row(model_version=result.model_version, source=source, synthetic=result.synthetic, is_active=activate,
                        selected_algorithm=result.selected_algorithm, threshold=result.threshold, trained_threshold=result.threshold,
                        threshold_curve=result.threshold_curve, metrics=result.metrics, parameters=result.parameters,
                        training_rows=result.training_rows, positive_rows=result.positive_rows, created_by_account_id=actor)
        self.rows.append(row)
        return row

    async def listed(self, _database):
        return list(reversed(self.rows))

    async def activate(self, _database, model_id):
        row = self.find(model_id)
        if row is not None:
            for other in self.rows:
                other.is_active = other is row
        return row

    async def set_threshold(self, _database, model_id, threshold):
        row = self.find(model_id)
        if row is not None:
            row.threshold = row.trained_threshold if threshold is None else threshold
            row.threshold_source = "TRAINED" if threshold is None else "MANUAL"
        return row

    async def delete(self, _database, model_id):
        row = self.find(model_id)
        if row is None:
            return False
        if row.is_active:
            raise ExecutionError(ErrorCode.ENGAGEMENT_MODEL_IN_USE)
        self.rows.remove(row)
        return True

    async def active(self, _database):
        return next((row for row in self.rows if row.is_active), None)
