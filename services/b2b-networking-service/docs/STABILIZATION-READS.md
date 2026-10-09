# Stabilization read contracts

All routes below use Gateway `/b2b-networking` prefix with unchanged bearer/correlation forwarding.

* GET `/api/tenants/{tenantId}/b2b/opportunities/invitations`: current own-tenant AA/CUSTOM with B2B_OPPORTUNITY_MANAGE. Query page=1,pageSize=20 (existing maximum 100), optional opportunityId and status PENDING/ACCEPTED/DECLINED/CANCELLED. Tenant constrained by join to persisted TradeOpportunity. Returns PagedResult<InvitationView> (items,page,pageSize,totalCount), unchanged fields opportunityInvitationId,tradeOpportunityId,companyId,invitedByAccountId,status,invitedAt,respondedAt. Does not expose hidden opportunity bodies.
* GET `/api/tenants/{tenantId}/b2b/introductions`: current own-tenant AA/CUSTOM with B2B_INTRODUCTION_MANAGE. Query page,pageSize,status (existing introduction vocabulary). Reads only introducerType=ASSOCIATION and introducerId=tenantId. Returns existing PagedResult<IntroductionView>; no new persistence.
* Existing company conversation message GET adds `partnerReceipt: {deliveredAt,readAt} | null`. Only messages sent by the actual caller account, still visible, contain earliest recorded delivery/read timestamps across partner receipts. The acknowledgement writer rejects the sender company. Other accounts (including another account of sender company) receive null. Recipient `ownReceipt` is unchanged. No recipient identifiers/names are exposed by the aggregate. No read mutation/realtime lifecycle changes; the existing refresh reloads receipt status.

Cross-tenant/permission denial is 403 before reading; invalid filters/pagination 400. Existing private chat stays BUSINESS_OWNER only. No schema/migrations changed.
