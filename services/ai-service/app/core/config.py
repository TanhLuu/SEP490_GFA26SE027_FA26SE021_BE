from pathlib import Path
from typing import Literal

from pydantic import Field, SecretStr, field_validator, model_validator
from pydantic_settings import BaseSettings, SettingsConfigDict
from sqlalchemy.engine import make_url

_SERVICE_ENV = Path(__file__).resolve().parent.parent.parent / ".env"


class Settings(BaseSettings):
    model_config = SettingsConfigDict(
        hide_input_in_errors=True,
        env_file=(_SERVICE_ENV, ".env"),
        env_file_encoding="utf-8",
        extra="ignore",
    )

    environment: Literal["Development", "Test", "Production"] = Field(
        default="Production", validation_alias="AI_ENVIRONMENT"
    )
    log_level: Literal["DEBUG", "INFO", "WARNING", "ERROR", "CRITICAL"] = Field(
        default="INFO", validation_alias="AI_LOG_LEVEL"
    )
    connection_string: SecretStr | None = Field(
        default=None, validation_alias="ConnectionStrings__DefaultConnection"
    )
    database_auto_migrate: bool = Field(default=True, validation_alias="Database__AutoMigrate")
    database_admin_connection: SecretStr | None = Field(default=None, repr=False,
        validation_alias="ConnectionStrings__DatabaseAdmin")

    @field_validator("database_admin_connection", mode="before")
    @classmethod
    def empty_database_admin(cls, value):
        return value or None

    # Platform machine trust, only for POST /api/internal/tenant-storage/{tenant_id} (audience ai-service).
    platform_storage_issuer: str | None = Field(default=None, max_length=2048, validation_alias="AI_PLATFORM_STORAGE_ISSUER")
    platform_storage_key_id: str | None = Field(default=None, max_length=128, validation_alias="AI_PLATFORM_STORAGE_KEY_ID")
    platform_storage_public_key_path: str | None = Field(default=None, max_length=4096, repr=False, validation_alias="AI_PLATFORM_STORAGE_PUBLIC_KEY_PATH")
    # LangChain adapters (I2), kept only where the 60-question evaluation shows no loss; "native" is the default pipeline.
    context_splitter: Literal["native", "langchain"] = Field(default="langchain", validation_alias="AI_CONTEXT_SPLITTER")
    chat_engine: Literal["native", "langchain"] = Field(default="langchain", validation_alias="AI_CHAT_ENGINE")
    grpc_enabled: bool = Field(default=False, validation_alias="AI_GRPC_ENABLED")
    redis_cache_enabled: bool = Field(default=False, validation_alias="AI_REDIS_CACHE_ENABLED")
    redis_cache_url: SecretStr | None = Field(default=None, repr=False, validation_alias="AI_REDIS_CACHE_URL")
    redis_control_url: SecretStr | None = Field(default=None, repr=False, validation_alias="AI_REDIS_CONTROL_URL")
    redis_key_prefix: str = Field(default="bizconnect", pattern=r"^[A-Za-z0-9_-]{1,64}$", validation_alias="AI_REDIS_KEY_PREFIX")
    redis_timeout_seconds: float = Field(default=0.25, ge=0.05, le=3, allow_inf_nan=False, validation_alias="AI_REDIS_TIMEOUT_SECONDS")
    redis_failure_cooldown_seconds: float = Field(default=5, ge=0.1, le=60, allow_inf_nan=False, validation_alias="AI_REDIS_FAILURE_COOLDOWN_SECONDS")
    redis_max_value_bytes: int = Field(default=524288, ge=1024, le=4194304, validation_alias="AI_REDIS_MAX_VALUE_BYTES")
    redis_history_seconds: int = Field(default=300, ge=0, le=3600, validation_alias="AI_REDIS_HISTORY_SECONDS")
    redis_matching_seconds: int = Field(default=120, ge=0, le=3600, validation_alias="AI_REDIS_MATCHING_SECONDS")
    redis_allow_insecure: bool = Field(default=False, validation_alias="AI_REDIS_ALLOW_INSECURE")
    grpc_tls_cert_path: str | None = Field(default=None, validation_alias="AI_GRPC_TLS_CERT_PATH")
    grpc_tls_key_path: str | None = Field(default=None, validation_alias="AI_GRPC_TLS_KEY_PATH")
    grpc_allow_development_http: bool = Field(default=False, validation_alias="AI_GRPC_ALLOW_DEVELOPMENT_HTTP")
    grpc_port: int = Field(default=5900, ge=1, le=65535, validation_alias="AI_GRPC_PORT")
    provider_timeout_seconds: float = Field(
        default=30, ge=0.05, le=120, allow_inf_nan=False,
        validation_alias="AI_PROVIDER_TIMEOUT_SECONDS",
    )
    # Local launcher only. Loading weights has its own budget and never consumes a tenant analysis.
    local_model_warmup_enabled: bool = Field(default=False, validation_alias="AI_LOCAL_MODEL_WARMUP_ENABLED")
    local_ollama_url: str = Field(default="http://127.0.0.1:11434", validation_alias="AI_LOCAL_OLLAMA_URL")
    local_model_warmup_timeout_seconds: float = Field(default=240, ge=1, le=600,
        validation_alias="AI_LOCAL_MODEL_WARMUP_TIMEOUT_SECONDS")
    local_model_check_seconds: float = Field(default=15, ge=1, le=120,
        validation_alias="AI_LOCAL_MODEL_CHECK_SECONDS")
    local_ollama_max_concurrency: int = Field(default=1, ge=1, le=16,
        validation_alias="AI_LOCAL_OLLAMA_MAX_CONCURRENCY")
    local_model_probe_seconds: float = Field(default=300, ge=15, le=3600,
        validation_alias="AI_LOCAL_MODEL_PROBE_SECONDS")
    # How long a request may wait for a free slot of its provider before AI_BUSY (the provider timeout starts
    # after that). Background work waits longer and is retried by its job queue; keep it under the callers'
    # HTTP timeouts (Insights narrative: 180 s).
    model_queue_wait_seconds: float = Field(default=30, ge=0, le=120, allow_inf_nan=False,
                                            validation_alias="AI_MODEL_QUEUE_WAIT_SECONDS")
    model_background_wait_seconds: float = Field(default=60, ge=0, le=150, allow_inf_nan=False,
                                                 validation_alias="AI_MODEL_BACKGROUND_WAIT_SECONDS")
    # Bounded queues per model server: beyond these a request is answered AI_BUSY at once ("try again later").
    model_queue_max_waiting: int = Field(default=500, ge=1, le=100000, validation_alias="AI_MODEL_QUEUE_MAX_WAITING")
    model_queue_max_waiting_per_association: int = Field(default=50, ge=1, le=10000,
                                                         validation_alias="AI_MODEL_QUEUE_MAX_WAITING_PER_ASSOCIATION")
    # The model servers' OLLAMA_CONTEXT_LENGTH: Ollama silently cuts a longer prompt, so a model's context window
    # cannot be configured above it (and is this value when the Super Admin leaves it empty).
    model_context_window_max: int = Field(default=8192, ge=512, le=1048576, validation_alias="AI_MODEL_CONTEXT_WINDOW_MAX")
    # Deployment-owned selection. With no explicit code, exactly one enabled model of that kind is required.
    runtime_chat_provider: str | None = Field(default=None, validation_alias="AI_CHAT_PROVIDER_CODE")
    runtime_chat_model: str | None = Field(default=None, validation_alias="AI_CHAT_MODEL_CODE")
    runtime_embedding_provider: str | None = Field(default=None, validation_alias="AI_EMBEDDING_PROVIDER_CODE")
    runtime_embedding_model: str | None = Field(default=None, validation_alias="AI_EMBEDDING_MODEL_CODE")
    runtime_selection_override: dict | None = Field(default=None, exclude=True)
    # Optional dedicated chat model per AI function (catalog model code). Empty = the shared chat model.
    # Lets each function run its own fine-tuned model: document assistant, B2B matching, member Flag analysis.
    assistant_chat_model_code: str | None = Field(default=None, pattern=r'^[A-Za-z0-9._:-]{1,64}$',
        validation_alias="AI_ASSISTANT_CHAT_MODEL_CODE")
    matching_chat_model_code: str | None = Field(default=None, pattern=r'^[A-Za-z0-9._:-]{1,64}$',
        validation_alias="AI_MATCHING_CHAT_MODEL_CODE")
    flag_chat_model_code: str | None = Field(default=None, pattern=r'^[A-Za-z0-9._:-]{1,64}$',
        validation_alias="AI_FLAG_CHAT_MODEL_CODE")

    @field_validator("assistant_chat_model_code", "matching_chat_model_code", "flag_chat_model_code", mode="before")
    @classmethod
    def empty_function_model(cls, value):
        return value.strip() or None if isinstance(value, str) else value
    embedding_reconcile_enabled: bool = Field(default=True, validation_alias="AI_EMBEDDING_RECONCILE_ENABLED")
    embedding_reconcile_seconds: int = Field(default=15, ge=5, le=3600, validation_alias="AI_EMBEDDING_RECONCILE_SECONDS")
    assistant_max_input_chars: int = Field(default=2000, ge=50, le=8000, validation_alias='AI_QUESTION_MAX_CHARS')
    assistant_active_turns: int = Field(default=8, ge=1, le=16, validation_alias='AI_ASSISTANT_ACTIVE_TURNS')
    assistant_cache_seconds: int = Field(default=86400, ge=0, le=2592000, validation_alias='AI_ANSWER_CACHE_SECONDS')
    matching_requests_per_company_minute: int = Field(default=10, ge=1, le=600, validation_alias='AI_MATCHING_REQUESTS_PER_COMPANY_MINUTE')
    runtime_settings_fingerprint: str | None = Field(default=None, exclude=True)
    # Requests one association runs at once on one model server, so a single association cannot take every slot.
    model_association_default_concurrency: int = Field(default=2, ge=1, le=16,
                                                       validation_alias="AI_MODEL_ASSOCIATION_DEFAULT_CONCURRENCY")
    context_max_document_chars: int = Field(default=200000, ge=1, le=1000000, validation_alias="AI_CONTEXT_MAX_DOCUMENT_CHARS")
    context_chunk_size_chars: int = Field(default=1200, ge=1, le=16000, validation_alias="AI_CONTEXT_CHUNK_SIZE_CHARS")
    context_chunk_overlap_chars: int = Field(default=150, ge=0, le=15999, validation_alias="AI_CONTEXT_CHUNK_OVERLAP_CHARS")
    rag_default_top_k: int = Field(default=5, ge=1, le=100, validation_alias="AI_RAG_DEFAULT_TOP_K")
    rag_citation_excerpt_chars: int = Field(default=600, ge=1, le=16000, validation_alias="AI_RAG_CITATION_EXCERPT_CHARS")
    rag_candidate_pool_size: int = Field(default=31, ge=1, le=31, validation_alias="AI_RAG_CANDIDATE_POOL_SIZE")
    company_context_key_id: str = Field(default="", max_length=128, validation_alias="AI_COMPANY_CONTEXT_KEY_ID")
    context_writer_service_subjects: str = Field(default="", max_length=10000, validation_alias="AI_CONTEXT_WRITER_SERVICE_SUBJECTS")
    association_document_source_type: str = Field(default="", max_length=64, validation_alias="AI_ASSOCIATION_DOCUMENT_SOURCE_TYPE")
    rag_semantic_min_score: float = Field(default=0.1, ge=-1, le=1, validation_alias="AI_RAG_SEMANTIC_MIN_SCORE")
    # Below this semantic score a partner is not suggested: content without meaning ("123") resembles every post faintly.
    match_semantic_min_score: float = Field(default=0.55, ge=0, le=1, validation_alias="AI_MATCH_SEMANTIC_MIN_SCORE")
    rag_max_top_k: int = Field(default=40, ge=1, le=100, validation_alias="AI_RAG_MAX_TOP_K")
    rag_max_context_chars: int = Field(default=16000, ge=1, le=24000, validation_alias="AI_RAG_MAX_CONTEXT_CHARS")
    match_max_profile_chars: int = Field(default=20000, ge=1, le=100000, validation_alias="AI_MATCH_MAX_PROFILE_CHARS")
    match_max_query_chars: int = Field(default=8000, ge=1, le=16000, validation_alias="AI_MATCH_MAX_QUERY_CHARS")
    match_default_top_k: int = Field(default=5, ge=1, le=100, validation_alias="AI_MATCH_DEFAULT_TOP_K")
    match_max_top_k: int = Field(default=20, ge=1, le=100, validation_alias="AI_MATCH_MAX_TOP_K")
    explanation_max_input_chars: int = Field(default=20000, ge=1, le=24000, validation_alias="AI_EXPLANATION_MAX_INPUT_CHARS")
    explanation_max_output_chars: int = Field(default=3000, ge=1, le=8000, validation_alias="AI_EXPLANATION_MAX_OUTPUT_CHARS")
    assistant_max_output_chars: int = Field(default=4000, ge=1, le=8000, validation_alias="AI_ASSISTANT_MAX_OUTPUT_CHARS")
    assistant_temperature: float | None = Field(default=0, ge=0, le=1, validation_alias="AI_ASSISTANT_TEMPERATURE")
    # Hybrid "thinking" models (e.g. qwen3.5) otherwise spend the whole output budget reasoning and return no JSON.
    # "none" disables reasoning on Ollama's OpenAI-style API; set "off" to omit the field for servers that reject it.
    provider_reasoning_effort: Literal["none", "low", "medium", "high", "off"] = Field(
        default="none", validation_alias="AI_PROVIDER_REASONING_EFFORT")
    # v5 measured better than v6 on qwen2.5:3b (CPU); v6's longer rules are kept for evaluating stronger models.
    assistant_cache_max_entries: int = Field(default=512, ge=1, le=100000, validation_alias="AI_ASSISTANT_CACHE_MAX_ENTRIES")
    # Query vectors reused for repeated retrieval queries (fixed engagement query, common questions); 0 disables.
    query_embedding_cache_seconds: int = Field(default=300, ge=0, le=86400, validation_alias="AI_QUERY_EMBEDDING_CACHE_SECONDS")
    query_embedding_cache_max_entries: int = Field(default=256, ge=1, le=10000, validation_alias="AI_QUERY_EMBEDDING_CACHE_MAX_ENTRIES")
    engagement_max_input_chars: int = Field(default=12000, ge=1, le=24000, validation_alias="AI_ENGAGEMENT_MAX_INPUT_CHARS")
    engagement_max_rationale_chars: int = Field(default=3000, ge=1, le=8000, validation_alias="AI_ENGAGEMENT_MAX_RATIONALE_CHARS")
    engagement_cache_seconds: int = Field(default=2592000, ge=0, le=2592000, validation_alias="AI_ENGAGEMENT_CACHE_SECONDS")
    iam_issuer: str | None = Field(default=None, max_length=2048, validation_alias="AI_IAM_ISSUER")
    iam_audience: str | None = Field(default=None, max_length=256, validation_alias="AI_IAM_AUDIENCE")
    iam_expected_kid: str | None = Field(default=None, max_length=128, validation_alias="AI_IAM_EXPECTED_KID")
    iam_public_key_path: str | None = Field(default=None, max_length=4096, repr=False, validation_alias="AI_IAM_PUBLIC_KEY_PATH")
    allowed_service_subjects: str = Field(default="", max_length=10000, repr=False, validation_alias="AI_ALLOWED_SERVICE_SUBJECTS")
    admin_service_subjects: str = Field(default="", max_length=10000, repr=False, validation_alias="AI_ADMIN_SERVICE_SUBJECTS")
    insights_engagement_key_id: str | None = Field(default=None, max_length=128, validation_alias="AI_INSIGHTS_ENGAGEMENT_KEY_ID")
    platform_entitlement_key_id: str | None = Field(default=None, max_length=128, validation_alias="AI_PLATFORM_ENTITLEMENT_KEY_ID")
    iam_trusted_keys_json: str | None = Field(default=None, max_length=65536, repr=False, validation_alias="AI_IAM_TRUSTED_KEYS_JSON")
    execution_stale_after_seconds: int = Field(default=300, ge=30, le=86400, validation_alias="AI_EXECUTION_STALE_AFTER_SECONDS")
    internal_max_body_bytes: int = Field(default=262144, ge=1024, le=4194304, validation_alias="AI_INTERNAL_MAX_BODY_BYTES")
    document_upload_max_bytes: int = Field(default=10485760, ge=1024, le=20971520, validation_alias="AI_DOCUMENT_UPLOAD_MAX_BYTES")
    document_pdf_max_pages: int = Field(default=200, ge=1, le=500, validation_alias="AI_DOCUMENT_PDF_MAX_PAGES")
    # Association knowledge documents (AA uploads): own type allowlist and page budget.
    association_document_max_pages: int = Field(default=50, ge=1, le=500, validation_alias="AI_ASSOCIATION_DOCUMENT_MAX_PAGES")
    # Page estimate for formats without fixed pages (TXT, DOCX): characters per page.
    document_chars_per_page: int = Field(default=3000, ge=500, le=20000, validation_alias="AI_DOCUMENT_CHARS_PER_PAGE")
    document_docx_max_entries: int = Field(default=1000, ge=2, le=2000, validation_alias="AI_DOCUMENT_DOCX_MAX_ENTRIES")
    document_docx_max_uncompressed_bytes: int = Field(default=52428800, ge=1024, le=104857600, validation_alias="AI_DOCUMENT_DOCX_MAX_UNCOMPRESSED_BYTES")
    document_docx_max_compression_ratio: float = Field(default=100, ge=1, le=200, allow_inf_nan=False, validation_alias="AI_DOCUMENT_DOCX_MAX_COMPRESSION_RATIO")
    # On by default: stale-execution recovery and the purges below (each purge keeps its own 0 = off switch).
    maintenance_enabled: bool = Field(default=True, validation_alias="AI_MAINTENANCE_ENABLED")
    maintenance_interval_seconds: int = Field(default=3600, ge=1, le=86400, validation_alias="AI_MAINTENANCE_INTERVAL_SECONDS")
    projection_purge_after_days: int = Field(default=0, ge=0, le=3650, validation_alias="AI_PROJECTION_PURGE_AFTER_DAYS")
    # Superseded B2B ranking runs (and their results) older than this are purged by maintenance; 0 keeps them.
    recommendation_purge_after_days: int = Field(default=7, ge=0, le=3650, validation_alias="AI_RECOMMENDATION_PURGE_AFTER_DAYS")
    conversation_max_messages: int = Field(default=200, ge=2, le=1000, validation_alias="AI_CONVERSATION_MAX_MESSAGES")
    conversation_history_max_messages: int = Field(default=6, ge=0, le=60, validation_alias="AI_CONVERSATION_HISTORY_MAX_MESSAGES")
    conversation_input_max_chars: int = Field(default=32000, ge=1024, le=64000, validation_alias="AI_CONVERSATION_INPUT_MAX_CHARS")
    # Technical generation budgets. Owned by the server (not the Super Admin policy) because a wrong value breaks
    # the assistant: a planner budget below ~128 tokens truncates its JSON, history 0 removes conversation memory.
    assistant_max_output_tokens: int = Field(default=384, ge=128, le=4096, validation_alias="AI_CHAT_OUTPUT_TOKENS")
    assistant_summary_max_output_tokens: int = Field(default=768, ge=128, le=8192, validation_alias="AI_SUMMARY_OUTPUT_TOKENS")
    # A complete list ("Liệt kê tất cả thành viên") needs more room than an ordinary answer or summary.
    assistant_extract_max_output_tokens: int = Field(default=1536, ge=128, le=8192, validation_alias="AI_EXTRACT_OUTPUT_TOKENS")
    matching_max_output_tokens: int = Field(default=512, ge=128, le=4096, validation_alias="AI_MATCHING_OUTPUT_TOKENS")
    engagement_max_output_tokens: int = Field(default=512, ge=128, le=4096, validation_alias="AI_ENGAGEMENT_OUTPUT_TOKENS")
    planning_output_tokens: int = Field(default=384, ge=128, le=1024, validation_alias="AI_PLANNING_OUTPUT_TOKENS")
    clarification_output_tokens: int = Field(default=128, ge=64, le=1024, validation_alias="AI_CLARIFICATION_OUTPUT_TOKENS")
    assistant_context_max_chars: int = Field(default=12000, ge=2000, le=24000, validation_alias="AI_ASSISTANT_CONTEXT_MAX_CHARS")
    document_read_max_calls: int = Field(default=8, ge=1, le=24, validation_alias="AI_DOCUMENT_READ_MAX_CALLS")
    document_read_max_chunks: int = Field(default=40, ge=1, le=100, validation_alias="AI_DOCUMENT_READ_MAX_CHUNKS")
    document_read_output_tokens: int = Field(default=768, ge=256, le=2048, validation_alias="AI_DOCUMENT_READ_OUTPUT_TOKENS")
    document_read_timeout_seconds: float = Field(default=30, ge=1, le=120, allow_inf_nan=False,
        validation_alias="AI_DOCUMENT_READ_TIMEOUT_SECONDS")
    document_read_max_citations: int = Field(default=16, ge=2, le=32, validation_alias="AI_DOCUMENT_READ_MAX_CITATIONS")
    document_workflow_timeout_seconds: int = Field(default=180, ge=30, le=600, validation_alias="AI_DOCUMENT_WORKFLOW_TIMEOUT_SECONDS")
    assistant_history_max_chars: int = Field(default=2000, ge=0, le=16000, validation_alias="AI_ASSISTANT_HISTORY_MAX_CHARS")
    conversation_default_ttl_days: int = Field(default=30, ge=1, le=90, validation_alias="AI_CONVERSATION_DEFAULT_TTL_DAYS")
    conversation_purge_after_days: int = Field(default=0, ge=0, le=90, validation_alias="AI_CONVERSATION_PURGE_AFTER_DAYS")
    conversation_lock_timeout_seconds: float = Field(default=30, ge=0.05, le=120, allow_inf_nan=False, validation_alias="AI_CONVERSATION_LOCK_TIMEOUT_SECONDS")

    @model_validator(mode="after")
    def context_limits(self):
        import re
        from urllib.parse import urlsplit
        if self.local_model_warmup_enabled:
            local = urlsplit(self.local_ollama_url)
            if (self.environment != 'Development' or local.scheme != 'http'
                    or local.hostname not in {'localhost', '127.0.0.1', '::1'}
                    or local.username or local.password or local.query or local.fragment
                    or local.path not in {'', '/'}):
                raise ValueError("Local model warmup requires a Development loopback Ollama origin")
        if self.redis_cache_enabled:
            for value in (self.redis_cache_url, self.redis_control_url):
                if value is None:
                    raise ValueError("Enabled Redis requires cache and control connections")
                try:
                    parsed = urlsplit(value.get_secret_value())
                    valid_port = parsed.port is None or 1 <= parsed.port <= 65535
                except ValueError:
                    raise ValueError("Invalid Redis connection configuration") from None
                if (parsed.scheme not in {'redis', 'rediss'} or not parsed.hostname or not valid_port
                        or parsed.fragment or parsed.query or not re.fullmatch(r'(?:/[0-9]{1,2})?', parsed.path)):
                    raise ValueError("Invalid Redis connection configuration")
                if self.environment == 'Production' and parsed.scheme != 'rediss' and not self.redis_allow_insecure:
                    raise ValueError("Production Redis requires TLS or explicit private-network opt-in")
        entries = self.admin_service_subjects.split(",") if self.admin_service_subjects else []
        general = {s.strip() for s in self.allowed_service_subjects.split(",") if s.strip()}
        if len(entries) > 100 or any(re.fullmatch(r"[A-Za-z0-9._:-]{1,100}", s.strip()) is None for s in entries):
            raise ValueError("Invalid admin service allowlist")
        if not {s.strip() for s in entries}.issubset(general):
            raise ValueError("Admin service subjects must be generally authorized services")
        if self.context_chunk_overlap_chars >= self.context_chunk_size_chars:
            raise ValueError("Context overlap must be smaller than chunk size")
        if self.rag_default_top_k > self.rag_max_top_k:
            raise ValueError("Default top_k must not exceed maximum top_k")
        if self.match_default_top_k > self.match_max_top_k:
            raise ValueError("Default matching top_k must not exceed maximum top_k")
        if self.assistant_summary_max_output_tokens < self.assistant_max_output_tokens:
            raise ValueError("Giới hạn tóm tắt phải từ giới hạn trả lời chat trở lên.")
        if self.assistant_extract_max_output_tokens < self.assistant_summary_max_output_tokens:
            raise ValueError("Giới hạn liệt kê toàn bộ phải từ giới hạn tóm tắt trở lên.")
        if max(self.planning_output_tokens, self.clarification_output_tokens) > self.assistant_max_output_tokens:
            raise ValueError("Các bước xử lý hội thoại không được vượt giới hạn trả lời chat.")
        return self

    @field_validator("connection_string", "database_admin_connection")
    @classmethod
    def validate_connection(cls, value: SecretStr | None) -> SecretStr | None:
        if value is None:
            return None
        try:
            url = make_url(value.get_secret_value())
            valid = url.drivername == "postgresql+asyncpg" and bool(url.database)
        except Exception:
            valid = False
        if not valid:
            raise ValueError("A PostgreSQL asyncpg connection URL is required")
        return value
