#!/usr/bin/env bash
# Repairs data of the old demo seed (October 2026) that the current flows never produce.
#
# Companies (b1-b20, created 14/10/2026 through company verification only): joining an association
# requires an APPROVED BusinessRegistration of the company, so these owners could not join any association.
#
# For every company that IAM makes someone BUSINESS_OWNER of, is ACTIVE and verified, has no approved
# registration and whose owner has no registration yet, it inserts:
#   - an APPROVED registration (applicant = owner, submitted at company creation, approved at verification);
#   - the SUBMITTED -> APPROVED history entry, by the Super Admin;
#   - the latest BUSINESS_REGISTRATION_CERTIFICATE and EVIDENCE files of the company's verification cases.
#
# Associations (Hiệp hội Doanh nghiệp Quận Tân Bình, created 12/10/2026): ACTIVE without an approved
# legal dossier, so the directory does not show it as verified. For every ACTIVE association without an
# APPROVED verification it inserts an INITIAL verification approved by the Super Admin just before
# activation, with its DRAFT -> SUBMITTED -> APPROVED history (no file: the old seed uploaded none).
#
# IDs are derived from the company or association, so running it again changes nothing.
#
# demo-restore runs it with --direct after every restore (restore.sh), so `docker compose up` repairs a new
# machine and an existing server alike. By hand:
#   bash deploy/demo-snapshot/repair_legacy_data.sh --local    # developer machine, container postgres-pgvector
#   bash deploy/demo-snapshot/repair_legacy_data.sh --server   # server, from the BE repository root (docker compose)
#   add --dry-run to list the changes without writing.
set -euo pipefail

mode="" dry=0
for arg in "$@"; do
  case $arg in
    --local|--server|--direct) mode=${arg#--} ;;
    --dry-run) dry=1 ;;
    *) echo "Unknown option: $arg" >&2; exit 2 ;;
  esac
done
[[ -n $mode ]] || { echo "Usage: $0 --local|--server|--direct [--dry-run]" >&2; exit 2; }

psql_db() {
  if [[ $mode == direct ]]; then
    # Inside demo-restore: PGHOST, PGUSER and PGPASSWORD come from the container environment.
    psql -Xw -v ON_ERROR_STOP=1 -q -d "$1" "${@:2}"
  elif [[ $mode == local ]]; then
    docker exec -i postgres-pgvector psql -U postgres -v ON_ERROR_STOP=1 -X -q -d "$1" "${@:2}"
  else
    docker compose exec -T postgres bash /run/demo-config/run \
      sh -c 'psql -U "$POSTGRES_USER" -v ON_ERROR_STOP=1 -X -q -d "$0" "$@"' "$1" "${@:2}"
  fi
}

owners=$(psql_db iam_db -At <<'SQL'
select r.target_scope_id || ',' || r.account_id
from account_role_assignment r join role ro on ro.role_id = r.role_id
where r.status = 'ACTIVE' and r.target_scope_type = 'COMPANY' and ro.code = 'BUSINESS_OWNER';
SQL
)
admin=$(psql_db iam_db -At <<'SQL'
select r.account_id from account_role_assignment r join role ro on ro.role_id = r.role_id
where r.status = 'ACTIVE' and ro.code = 'SUPER_ADMIN' order by r.created_at limit 1;
SQL
)
[[ -n $owners ]] || { echo "No active company owner in IAM." >&2; exit 1; }
[[ $admin =~ ^[0-9a-f-]{36}$ ]] || { echo "No active Super Admin in IAM." >&2; exit 1; }

values=$(printf '%s\n' "$owners" | awk -F, 'NF == 2 && length($1) == 36 && length($2) == 36 && $1 ~ /^[0-9a-f-]+$/ && $2 ~ /^[0-9a-f-]+$/ { printf "%s(%c%s%c::uuid, %c%s%c::uuid)", sep, 39, $1, 39, 39, $2, 39; sep = ",\n" }')
[[ -n $values ]] || { echo "No valid company owner rows from IAM." >&2; exit 1; }

psql_db company_membership_db <<SQL
begin;
create temp table owners(company_id uuid primary key, account_id uuid not null) on commit drop;
insert into owners values
$values;

create temp table targets on commit drop as
select c.company_id, o.account_id, c.legal_name, c.created_at, c.verified_at,
       md5('legacy-registration:' || c.company_id)::uuid as registration_id
from "Company" c join owners o using (company_id)
where c.status = 'ACTIVE' and c.verified_at is not null
  and not exists (select 1 from "BusinessRegistration" r where r.company_id = c.company_id and r.status = 'APPROVED')
  and not exists (select 1 from "BusinessRegistration" r where r.applicant_account_id = o.account_id);

\echo 'Companies to repair:'
select legal_name, verified_at::date as approved_on from targets order by legal_name;

\echo 'Skipped: owner already has another registration (resolve by hand):'
select c.legal_name, r.status as owner_registration_status
from "Company" c join owners o using (company_id)
join "BusinessRegistration" r on r.applicant_account_id = o.account_id and r.company_id <> c.company_id
where not exists (select 1 from "BusinessRegistration" x where x.company_id = c.company_id and x.status = 'APPROVED');

insert into "BusinessRegistration" (registration_id, applicant_account_id, company_id, status, submitted_at,
  reviewed_by_account_id, reviewed_at, decision_reason, created_at, updated_at, version)
select registration_id, account_id, company_id, 'APPROVED', created_at, '$admin'::uuid, verified_at, null,
       created_at, verified_at, 0
from targets;

insert into "BusinessRegistrationHistory" (history_id, registration_id, from_status, to_status, reason,
  changed_by_account_id, changed_at)
select md5('legacy-registration-history:' || registration_id)::uuid, registration_id, 'SUBMITTED', 'APPROVED',
       null, '$admin'::uuid, verified_at
from targets;

insert into "BusinessRegistrationDocument" (document_id, registration_id, document_type, file_name, object_key,
  content_type, checksum_sha256, uploaded_at)
select distinct on (t.registration_id, d.document_type)
       md5('legacy-registration-document:' || t.registration_id || ':' || d.document_type)::uuid,
       t.registration_id, d.document_type, d.file_name, d.object_key, d.content_type, trim(d.checksum_sha256), d.uploaded_at
from targets t
join "CompanyVerificationCase" vc on vc.company_id = t.company_id
join "CompanyVerificationDocument" d on d.case_id = vc.case_id
where d.document_type in ('BUSINESS_REGISTRATION_CERTIFICATE', 'EVIDENCE')
order by t.registration_id, d.document_type, d.uploaded_at desc;

\echo 'Result:'
select (select count(*) from targets) as registrations,
       (select count(*) from "BusinessRegistrationDocument" d join targets t using (registration_id)) as documents;
$( ((dry)) && echo rollback || echo commit );
SQL

psql_db platform_tenant_db <<SQL
begin;
create temp table legacy_associations on commit drop as
select t.tenant_id, t.legal_name, coalesce(t.activated_at, t.created_at) as approved_at,
       md5('legacy-association-verification:' || t.tenant_id)::uuid as verification_id
from tenants t
where t.status = 'ACTIVE'
  and not exists (select 1 from association_verifications v where v.tenant_id = t.tenant_id and v.status = 'APPROVED');

\echo 'Associations to repair:'
select legal_name, approved_at::date as approved_on from legacy_associations order by legal_name;

insert into association_verifications (verification_id, tenant_id, kind, status, requested_document_types, reason, due_at,
  severity, suspended_by_case, decision_reason, submitted_at, decided_at, decided_by_account_id, created_at, updated_at, version)
select verification_id, tenant_id, 'INITIAL', 'APPROVED', '{}', null, null, null, false,
       'Hồ sơ pháp lý đầy đủ, hợp lệ.', approved_at - interval '30 minutes', approved_at - interval '1 minute',
       '$admin'::uuid, approved_at - interval '1 hour', approved_at - interval '1 minute', 3
from legacy_associations;

insert into association_verification_history (history_id, verification_id, from_status, to_status, reason,
  changed_by_account_id, changed_at)
select md5('legacy-association-history:' || verification_id || ':' || step.to_status)::uuid, verification_id,
       step.from_status, step.to_status, step.reason, step.actor, step.at
from legacy_associations,
lateral (values (null, 'DRAFT', null, null::uuid, approved_at - interval '1 hour'),
                ('DRAFT', 'SUBMITTED', null, null::uuid, approved_at - interval '30 minutes'),
                ('SUBMITTED', 'APPROVED', 'Hồ sơ pháp lý đầy đủ, hợp lệ.', '$admin'::uuid, approved_at - interval '1 minute'))
  as step(from_status, to_status, reason, actor, at);

\echo 'Result:'
select count(*) as association_verifications from legacy_associations;
$( ((dry)) && echo rollback || echo commit );
SQL
((dry)) && echo "Dry run: nothing was written." || echo "Done."
