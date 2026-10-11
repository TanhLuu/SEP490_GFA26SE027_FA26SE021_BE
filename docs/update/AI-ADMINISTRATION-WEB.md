# Super Admin AI administration

Web calls the existing Gateway `/platform-tenant` route. Platform authenticates the real
IAM token and live session/PLATFORM authority through its existing SuperAdminOnly policy.
Controller -> MediatR -> application authorization/tenant existence -> typed AI HTTP client.
AI private `/internal/ai/admin/**` routes remain blocked by Gateway. Browser headers and
tokens are never forwarded to AI. Platform signs a 120-second RS256 service JWT with its
existing dedicated AiServiceAuthentication key. AI must allow `platform-tenant-service`
in AI_ADMIN_SERVICE_SUBJECTS and pins this subject to AI_PLATFORM_ENTITLEMENT_KEY_ID.

## Browser contract

All responses are camelCase. All routes below start with `/platform-tenant/api/admin/platform/ai`.
GET providers/models return complete arrays; no invented pagination. PUT is create-or-update.

| Method | Path | Body / response |
| --- | --- | --- |
| GET | /providers | AiProviderResponse[] |
| PUT | /providers/{code} | displayName, providerKind (LOCAL/REMOTE), adapterType (OPENAI_COMPATIBLE), baseUrl, secretReference (nullable env://NAME), isEnabled |
| GET | /models | AiModelResponse[] |
| PUT | /models/{code} | providerCode, displayName, providerModelName, modelKind (CHAT/EMBEDDING), contextWindow?, maxOutputTokens?, isEnabled |
| GET | /statistics | models[] {providerCode, modelCode, displayName, requests, succeeded, failed, inputTokens, outputTokens, totalTokens}, accountedTokensAllTime |
| GET | /tenants/{tenantId}/model-policy | tenantId, aiModels, aiTokenPolicy, sourcePlanVersionId, effectiveUntil |
| GET | /tenants/{tenantId}/token-usage | tenantId, policyConfigured, daily/monthly {periodStart, periodEnd, budget, usedTokens, reservedTokens, remainingTokens, unlimited, resetAt}, models[], accountedTokensAllTime |

Provider response additionally contains id, code, createdAt, updatedAt. Model response contains
id, providerId, code, createdAt, updatedAt (no providerCode; Web joins the provider list).
Optional numeric limits are null for no configured ceiling; positive integers otherwise.
Output-token/context-window limits are at most int32. Web accepts safe integers only.
Periods/reset are UTC. Editing budgets preserves usage and reservations; it never resets counts.
Existing historical provider/model identity conflicts return 409. Per-Tenant configuration GET/PUT have been removed (404). Validation returns 400/422. Downstream authentication,
transport/configuration failure maps to safe 503 (not a browser-session 401). Other 404/409 and safe
AI codes are preserved. Browser responses exclude unexpected downstream properties.

No actual credential/key/token is returned. Provider secretReference is only an environment-variable
reference; provision the actual secret externally. REMOTE requires HTTPS; AI's existing destination
validation remains authoritative. Platform-to-AI uses existing AiEntitlement BaseUrl/AllowedAuthority:
HTTPS in Production, explicit Development loopback HTTP only; no redirects, cookies or automatic retry.

Model/provider metadata remains global SuperAdmin administration. AI model selection and limits are
owned by the purchased package; there is no Tenant-specific configuration form or write API.
The Web route `/admin/ai/statistics` shows all-time model execution statistics and links to
`/admin/ai/statistics/:tenantId` for purchased models and current UTC day/month counters.
Old `/admin/ai/tenants` links lead to statistics, never to editable operational configuration.

Package quotas use the existing PlanVersionQuota schema: AI_OUTPUT_TOKENS,
AI_TOKENS_PER_DAY and AI_TOKENS_PER_MONTH under AI_ACCESS. Omitted limits are unlimited at the
package layer; zero prevents further usage. Model/request output ceilings still apply.
The signed projection adds ai_token_policy, requiring AI migration f30b98e176a4 after e91ac042f773.
It is immutable for a purchased PlanVersion, including during a newer sync revision.
No existing Tenant configuration row is read to select a model or admit/reserve tokens.
Historical rows remain stored; no table/data is deleted. A missing model/token policy denies
provider execution until a valid purchased package policy is synced.

Usage APIs are read-only and work after entitlement expiry or when no legacy configuration
exists. They do not grant AI access. Model statistics count executions, not provider attempts,
and sum the final execution's recorded input/output/total tokens. AccountedTokensAllTime includes
conservative failed-attempt estimates from reservations; these unknown tokens are not incorrectly
assigned to the final model. Usage/reservations are preserved on package change. No API keys,
prompts or generated responses are returned. All statistics retain SuperAdminOnly live IAM checks
and the dedicated authenticated Platform-to-AI boundary.


## Ordered package models and connection probes

Only Super Admin may call POST /providers/{code}/test (empty body) and
POST /models/{code}/test ({providerCode}). Response: success, code, providerCode,
modelCode (nullable), modelAvailable (nullable), checkedAt. The AI service probes
GET /v1/models with stored provider credentials, bounded timeout and response size,
no redirects and no completion. This is not a generation-quality or embedding test.

PlanConfigurationRequest/CreatePlanVersionRequest and PlanVersionResponse add
aiModels: ordered array of {providerCode, modelCode}, at most 8 distinct references.
Explicit AI_ACCESS configurations require enabled CHAT models and enabled providers.
The order selects the first eligible model, then the next package model on provider
availability failure. Each model is attempted once; authorization, quota, invalid output
or business validation never trigger failover. Uncertain failed attempts consume a
conservative token estimate; another attempt requires enough budget.
Purchased PlanVersions are immutable. New policy applies to new purchases/renewals.
NULL or an explicit empty list on old versions denies model execution. Metadata-only edits preserve a legacy policy; a new AI configuration
must choose models. Policy is synced with the existing signed entitlement revision,
lease, REST and gRPC. No public/private auth boundary changes.

GET /tenants/{tenantId}/model-policy reads the signed purchased model/token policy without creating
any operational configuration. REST and gRPC carry the same ai_token_policy object; gRPC requires
both model_policy_applied and token_policy_applied acknowledgements where applicable. A missing
acknowledgement triggers secure REST fallback, never silent loss of model/budget constraints.

## Provider and model management on one page

Web `/admin/ai/providers` lists providers. Opening a provider navigates to
`/admin/ai/providers/:providerCode`, showing its details and its own model list.
Create/edit/delete actions on that detail page are scoped to the selected provider.
The old `/admin/ai/models` route redirects to the combined page.

SuperAdminOnly adds DELETE `/api/admin/platform/ai/providers/{code}` and DELETE
`/api/admin/platform/ai/models/{code}?providerCode={providerCode}`. Successful deletion
returns HTTP 200 with `{deleted:true}`. Platform forwards these actions over the
existing dedicated authenticated AI administration boundary, with an empty JSON body.

Deletion is rejected with HTTP 409 when a provider still has models, a package version
references the provider/model, or execution history or a stored tenant configuration
references the resource. This preserves package versions and usage history; no cascade
delete, database schema change or migration is introduced. Web requires confirmation
and displays the reason when deletion is blocked. Existing connection probes remain.
