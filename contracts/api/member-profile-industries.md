# Member profile and industry catalog

Gateway prefix: `/company-membership`. All endpoints require the authenticated end-user bearer.

## Association member profile

- GET `/api/association/tenants/{tenantId}/memberships/{membershipId}/profile`: exact association administrator; tenant is verified before reading the member. Returns `{company:{companyId,displayName,legalName,taxId,description,logoObjectKey,address,industries:[{industryId,code,name}]},accounts:[{displayName,email,phone}],registration:{registrationId,status,reviewedAt,documents:[{documentId,documentType,fileName,contentType,uploadedAt}]}|null}`.
- GET `/api/association/tenants/{tenantId}/memberships/{membershipId}/documents/{documentId}/view`: same tenant/member authorization; document must belong to the company's latest approved registration. PDF/PNG/JPEG bytes, inline, no-store, nosniff. No public storage URL or download action. Applies regardless of invitation/application/import membership provenance.
- IAM's private owner lookup adds optional `phone`; account identity comes from effective IAM BUSINESS_OWNER grants. Company email, phone and registered address come directly from Company. No copy of company data is stored on membership.
- Membership-only contacts and their CRUD/read endpoints are retired on Web/Mobile/BE. Company contact information is now stored in Company.email/phone/address; typed/labeled contact CRUD is retired.

- GET `/api/association/tenants/{tenantId}/memberships/{membershipId}/package-history`: same tenant/member authorization; returns `[{packageName,status,createdAt,startsAt,endsAt,billingInvoiceId}]` from purchased immutable versions.
- Association join-application dossier route changes from `.../approved-business-documents/{documentId}/download` to `.../view`, also inline/no-store. Business owners retain their own download endpoint.

## Industry catalog

- Existing GET `/api/industries?search=&page=1&pageSize=20` returns an array of ACTIVE catalog records only. Business clients show names and submit industry IDs internally.
- SUPER_ADMIN only: GET `/api/admin/industries?search=&status=&page=1&pageSize=20` returns `{items:[Industry],page,pageSize,total}`; GET `/api/admin/industries/{id}` reads one record.
- POST `/api/admin/industries`: `{code,name,status:"ACTIVE"|"INACTIVE"}`; returns 201 Industry.
- PUT `/api/admin/industries/{id}`: same body plus the version returned by GET; code is immutable after creation. Status can be toggled both ways.
- DELETE `/api/admin/industries/{id}?version={version}`: 204 only when no CompanyIndustry references exist.
- PUT and DELETE require the original opaque version. A missing or stale version returns 409 INDUSTRY_VERSION_CONFLICT. Reload before retrying.
- Industry = `{industryId,code,name,status,version}`. Code maximum 80, name maximum 200. Code trimmed/uppercased and unique ignoring case; ASCII letters/digits/underscore/hyphen/dot. Catalog is flat: no parent/child relationship.
- Errors: INDUSTRY_NOT_FOUND (404); INVALID_INDUSTRY/INVALID_STATUS (400); INDUSTRY_CODE_EXISTS/INDUSTRY_CODE_IMMUTABLE/INDUSTRY_NOT_ACTIVE/INDUSTRY_IN_USE (409).
- Industry edits and company assignments serialize on a shared database advisory lock. Existing inactive links remain readable; only new assignments require ACTIVE. Edits advance linked Company versions so existing B2B/AI snapshot synchronization updates the catalog content.

## Schema

Industry/CompanyIndustry tables are reused. A new migration removes only the retired MembershipContact table. Historical migrations stay intact. Back up existing contact data before applying; Dossier files, memberships, purchases and invoices are preserved. The later FlattenCompanyContactInformation migration moves CompanyContact EMAIL/PHONE/ADDRESS values into Company before dropping CompanyContact, ProductService and CompanyVisibilityPolicy.

Migration FlattenIndustryCatalog removes only parent_industry_id and its self-reference/index. Existing industry IDs and company/B2B assignments are preserved; previous child records, if present, become independent catalog records. Retired parent fields are rejected in write requests.
