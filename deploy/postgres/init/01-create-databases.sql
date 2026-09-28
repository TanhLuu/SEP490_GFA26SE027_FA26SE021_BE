-- Executed by the official PostgreSQL entrypoint only on an empty data volume.
-- Passwords come from container environment variables, not SQL literals.
\set ON_ERROR_STOP on
REVOKE CONNECT ON DATABASE postgres FROM PUBLIC;
REVOKE CONNECT ON DATABASE template1 FROM PUBLIC;

\getenv iam_password IAM_DB_PASSWORD
SELECT format('CREATE ROLE %I LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION PASSWORD %L',
              'iam_user', :'iam_password') \gexec
CREATE DATABASE iam_db OWNER iam_user;
REVOKE ALL ON DATABASE iam_db FROM PUBLIC;
GRANT CONNECT ON DATABASE iam_db TO iam_user;

\getenv platform_tenant_password PLATFORM_TENANT_DB_PASSWORD
SELECT format('CREATE ROLE %I LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION PASSWORD %L',
              'platform_tenant_user', :'platform_tenant_password') \gexec
CREATE DATABASE platform_tenant_db OWNER platform_tenant_user;
REVOKE ALL ON DATABASE platform_tenant_db FROM PUBLIC;
GRANT CONNECT ON DATABASE platform_tenant_db TO platform_tenant_user;

\getenv company_membership_password COMPANY_MEMBERSHIP_DB_PASSWORD
SELECT format('CREATE ROLE %I LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION PASSWORD %L',
              'company_membership_user', :'company_membership_password') \gexec
CREATE DATABASE company_membership_db OWNER company_membership_user;
REVOKE ALL ON DATABASE company_membership_db FROM PUBLIC;
GRANT CONNECT ON DATABASE company_membership_db TO company_membership_user;

\getenv community_event_password COMMUNITY_EVENT_DB_PASSWORD
SELECT format('CREATE ROLE %I LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION PASSWORD %L',
              'community_event_user', :'community_event_password') \gexec
CREATE DATABASE community_event_db OWNER community_event_user;
REVOKE ALL ON DATABASE community_event_db FROM PUBLIC;
GRANT CONNECT ON DATABASE community_event_db TO community_event_user;

\getenv b2b_networking_password B2B_NETWORKING_DB_PASSWORD
SELECT format('CREATE ROLE %I LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION PASSWORD %L',
              'b2b_networking_user', :'b2b_networking_password') \gexec
CREATE DATABASE b2b_networking_db OWNER b2b_networking_user;
REVOKE ALL ON DATABASE b2b_networking_db FROM PUBLIC;
GRANT CONNECT ON DATABASE b2b_networking_db TO b2b_networking_user;

\getenv billing_payment_password BILLING_PAYMENT_DB_PASSWORD
SELECT format('CREATE ROLE %I LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION PASSWORD %L',
              'billing_payment_user', :'billing_payment_password') \gexec
CREATE DATABASE billing_payment_db OWNER billing_payment_user;
REVOKE ALL ON DATABASE billing_payment_db FROM PUBLIC;
GRANT CONNECT ON DATABASE billing_payment_db TO billing_payment_user;

\getenv notification_password NOTIFICATION_DB_PASSWORD
SELECT format('CREATE ROLE %I LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION PASSWORD %L',
              'notification_user', :'notification_password') \gexec
CREATE DATABASE notification_db OWNER notification_user;
REVOKE ALL ON DATABASE notification_db FROM PUBLIC;
GRANT CONNECT ON DATABASE notification_db TO notification_user;

\getenv insights_audit_password INSIGHTS_AUDIT_DB_PASSWORD
SELECT format('CREATE ROLE %I LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION PASSWORD %L',
              'insights_audit_user', :'insights_audit_password') \gexec
CREATE DATABASE insights_audit_db OWNER insights_audit_user;
REVOKE ALL ON DATABASE insights_audit_db FROM PUBLIC;
GRANT CONNECT ON DATABASE insights_audit_db TO insights_audit_user;

\getenv ai_password AI_DB_PASSWORD
SELECT format('CREATE ROLE %I LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION PASSWORD %L',
              'ai_user', :'ai_password') \gexec
CREATE DATABASE ai_db OWNER ai_user;
REVOKE ALL ON DATABASE ai_db FROM PUBLIC;
GRANT CONNECT ON DATABASE ai_db TO ai_user;
