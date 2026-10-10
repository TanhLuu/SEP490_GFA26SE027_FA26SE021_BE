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
| GET | /tenants/{tenantId}/configuration | tenantId, defaultProviderCode, defaultModelCode, isEnabled, maxOutputTokens, dailyTotalTokenBudget, monthlyTotalTokenBudget, createdAt, updatedAt |
| PUT | /tenants/{tenantId}/configuration | defaultProviderCode, defaultModelCode, isEnabled, maxOutputTokens?, dailyTotalTokenBudget?, monthlyTotalTokenBudget? |
| GET | /tenants/{tenantId}/token-usage | tenantId, daily/monthly {periodStart, periodEnd, budget, usedTokens, reservedTokens, remainingTokens, unlimited, resetAt} |

Provider response additionally contains id, code, createdAt, updatedAt. Model response contains
id, providerId, code, createdAt, updatedAt (no providerCode; Web joins the provider list).
Optional numeric limits are null for no configured ceiling; positive integers otherwise.
Output-token/context-window limits are at most int32. Web accepts safe integers only.
Periods/reset are UTC. Editing budgets preserves usage and reservations; it never resets counts.
Disabled configurations may be prepared with disabled defaults; enabled defaults require a usable CHAT model/provider.
Existing historical provider/model identity conflicts return 409; tenant configuration absence returns
404 AI_ADMIN_TENANT_CONFIGURATION_NOT_FOUND. Validation returns 400/422. Downstream authentication,
transport/configuration failure maps to safe 503 (not a browser-session 401). Other 404/409 and safe
AI codes are preserved. Browser responses exclude unexpected downstream properties.

No actual credential/key/token is returned. Provider secretReference is only an environment-variable
reference; provision the actual secret externally. REMOTE requires HTTPS; AI's existing destination
validation remains authoritative. Platform-to-AI uses existing AiEntitlement BaseUrl/AllowedAuthority:
HTTPS in Production, explicit Development loopback HTTP only; no redirects, cookies or automatic retry.

This adds operational AI screens, not plan-level AI quotas. AI_ACCESS remains the purchased
entitlement; configuring an enabled provider/tenant never grants an absent/expired entitlement.
Existing quotas, human Event confirmation, AI projections and business lifecycles remain unchanged.
No migration or DB schema change. New development bootstrap config enables only Platform as the
additional admin subject and preserves existing unrelated values. Restart AI/Platform after setup.
