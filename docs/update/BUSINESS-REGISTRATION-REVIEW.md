# Business account onboarding and registration review

Public IAM registration creates an account awaiting email verification, without creating a Company or granting BUSINESS_OWNER. Only Super Admin creates associations. A verified applicant can create a Company registration; Company is PENDING_VERIFICATION and BusinessRegistration is DRAFT.

## Review workflow

`DRAFT -> SUBMITTED -> UNDER_REVIEW -> APPROVED | NEED_MORE_INFO | REJECTED`

Both NEED_MORE_INFO and REJECTED permit the same applicant to edit Company information, upload supplementary documents and resubmit the same registration. Resubmission returns to SUBMITTED; Super Admin must start a fresh review before approval. No replacement Company or duplicate TaxId is required.

Super Admin must provide a nonblank reason when requesting more information or rejecting. Reasons remain in BusinessRegistrationHistory; rejection also sets BusinessRegistration.DecisionReason. Successful resubmission clears current DecisionReason/ReviewedAt/ReviewedByAccountId while retaining historical decisions and the initial SubmittedAt.

## Existing API behavior changes

Gateway prefix: `/company-membership`. Service routes:

| Method | Path | Behavior |
| --- | --- | --- |
| PUT | /api/business-registrations/{registrationId} | Owning verified applicant can edit DRAFT, NEED_MORE_INFO or REJECTED; existing registration/company version checks apply. Identical values do not update versions/timestamps. |
| POST | /api/business-registrations/{registrationId}/documents | Existing metadata operation also accepts REJECTED, but requires real scoped storage evidence. |
| POST | /api/business-registrations/{registrationId}/documents/upload | Existing binary upload also accepts REJECTED. |
| POST | /api/business-registrations/{registrationId}/resubmit | Existing `{version}` command accepts NEED_MORE_INFO and REJECTED. |

Resubmission requires Company.UpdatedAt or a document's UploadedAt strictly after the latest NEED_MORE_INFO/REJECTED history timestamp. Saving unchanged Company fields does not count. Without supplementation, return 400 `REGISTRATION_SUPPLEMENT_REQUIRED`. Missing return history fails closed. Every new return decision resets the relevant boundary, so evidence from an earlier review round cannot qualify.

The required BUSINESS_REGISTRATION_CERTIFICATE and binary/checksum validation still run on submission and approval. Company stays PENDING_VERIFICATION during correction/resubmission; approval makes it ACTIVE and atomically produces the existing BusinessRegistrationApproved owner-provisioning intent. IAM remains authoritative for BUSINESS_OWNER access; asynchronous handoff may still be pending after Company approval.

## Web behavior

Accounts without a resolved workspace receive a link/menu to `/business-registration`. That page lists owned registrations and supports initial Company information and documents. Returned registration details expose correction/upload/resubmit actions, explain supplementation and show the existing review reasons/history. The existing validation-error recovery uses Reload Data before another mutation.

Public Register and Landing copy describe business account onboarding and SA-managed associations. Assigned association administrators retain the separate assigned-association/initial-plan path; no public association creation route is introduced.

## Database and scope

No table, column, index, constraint or migration changes. Existing Company timestamps, document timestamps and BusinessRegistrationHistory provide the supplementation boundary. No runtime data repair is required. Company-to-association relationships remain independent Membership rows with unique `(TenantId, CompanyId)`, allowing a Company to belong to multiple associations without extra IAM role assignments.

No new public API, DTO fields, SYSTEM roles, or change to membership fee/payment activation is introduced.
