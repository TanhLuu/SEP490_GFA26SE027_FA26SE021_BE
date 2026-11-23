#!/usr/bin/env bash
# Adds the missing approved business registration to companies of the old demo seed (b1-b20, created
# 14/10/2026 through company verification only). Joining an association requires an APPROVED
# BusinessRegistration of the company, so these owners could not join any association.
#
# For every company that IAM makes someone BUSINESS_OWNER of, is ACTIVE and verified, has no approved
# registration and whose owner has no registration yet, it inserts:
#   - an APPROVED registration (applicant = owner, submitted at company creation, approved at verification);
#   - the SUBMITTED -> APPROVED history entry, by the Super Admin;
#   - the latest BUSINESS_REGISTRATION_CERTIFICATE and EVIDENCE files of the company's verification cases.
# IDs are derived from the company, so running it again changes nothing.
#
#   bash repair_legacy_registrations.sh --local    # developer machine, container postgres-pgvector
#   bash repair_legacy_registrations.sh --server   # server, from the BE repository root (docker compose)
#   add --dry-run to list the companies without writing.
set -euo pipefail

mode="" dry=0
for arg in "$@"; do
  case $arg in
    --local|--server) mode=${arg#--} ;;
    --dry-run) dry=1 ;;
    *) echo "Unknown option: $arg" >&2; exit 2 ;;
  esac
done
[[ -n $mode ]] || { echo "Usage: $0 --local|--server [--dry-run]" >&2; exit 2; }

psql_db() {
  if [[ $mode == local ]]; then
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

values=$(printf '%s\n' "$owners" | awk -F, 'NF == 2 && $1 ~ /^[0-9a-f-]{36}$/ && $2 ~ /^[0-9a-f-]{36}$/ { printf "%s(%c%s%c::uuid, %c%s%c::uuid)", sep, 39, $1, 39, 39, $2, 39; sep = ",\n" }')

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
((dry)) && echo "Dry run: nothing was written." || echo "Done."
