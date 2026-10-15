"""Bounded embeddings under the package, token and failover policy."""
import json
import math
from uuid import uuid4

from app.schemas.execution import ExecutionRequest, Message
from app.services.errors import ErrorCode, ExecutionError
from app.services.execution_service import create_execution_service


def cosine(left, right):
    if not left or len(left) != len(right):
        raise ExecutionError(ErrorCode.INVALID_RESPONSE)
    # Scale first, avoiding overflow from malicious but finite provider numbers.
    a, b = max(abs(x) for x in left), max(abs(x) for x in right)
    if not a or not b:
        raise ExecutionError(ErrorCode.INVALID_RESPONSE)
    left, right = [x / a for x in left], [x / b for x in right]
    value = sum(x*y for x, y in zip(left, right)) / math.sqrt(sum(x*x for x in left)*sum(x*x for x in right))
    return max(0.0, min(1.0, value))


class EmbeddingService:
    def __init__(self, execution):
        self.execution = execution

    async def embed(self, tenant, texts):
        _, vectors = await self.embed_with_model(tenant, texts)
        return vectors

    async def embed_with_model(self, tenant, texts, *, with_identity=False):
        if not 1 <= len(texts) <= 32 or any(not value.strip() or len(value) > 8000 for value in texts):
            raise ExecutionError(ErrorCode.CONTEXT_INVALID_INPUT)
        # A batch stays within the execution byte bound even for multibyte profiles.
        byte_budget = 200000 // len(texts)
        texts = [value.encode("utf-8")[:byte_budget].decode("utf-8", errors="ignore") for value in texts]
        request = ExecutionRequest(tenant_id=tenant, capability="embedding.generate", correlation_id=str(uuid4()),
            requested_max_output_tokens=1, messages=tuple(Message(role="user", content=value) for value in texts))
        # Derived caches must retain the selected model identity.
        # A batch is encoded by one selected model so vectors have the same space/dimension.
        result = await self.execution.execute(request)
        if result.status != "SUCCEEDED" or not result.content:
            raise ExecutionError(ErrorCode.INVALID_RESPONSE)
        try:
            vectors = json.loads(result.content)
            if not isinstance(vectors, list) or len(vectors) != len(texts):
                raise ValueError
            for vector in vectors:
                if not isinstance(vector, list) or not 1 <= len(vector) <= 8192 or any(
                        type(x) not in (float, int) or not math.isfinite(x) for x in vector):
                    raise ValueError
                cosine(vectors[0], vector)
            if result.model_id is None:
                raise ValueError
            if with_identity:
                if not result.embedding_identity or len(result.embedding_identity) != 64:
                    raise ValueError
                return result.model_id, result.embedding_identity, vectors
            return result.model_id, vectors
        except (ValueError, TypeError, OverflowError):
            raise ExecutionError(ErrorCode.INVALID_RESPONSE) from None


def create_embedding_service(database, settings):
    return EmbeddingService(create_execution_service(database, settings))
