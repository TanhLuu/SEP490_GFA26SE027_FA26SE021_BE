# Backend continuous integration

The authoritative branch is `feature/integration_BackendCoreExperiences-final`.
Every service workflow accepts pull requests, matching path changes pushed to this branch,
and manual dispatch. Existing main/develop/integration branch triggers are preserved.

| Workflow | Required scope | Infrastructure |
| --- | --- | --- |
| backend-ci.yml | Release build of 7 .NET solutions; complete Gateway/IAM/Platform/Notification/Community suites | Disposable PostgreSQL 18 and normal per-service test roles |
| iam-ci.yml | .NET 8 restore, Release build, complete IAM tests, Docker image | Disposable PostgreSQL 18, normal iam_user |
| platform-tenant-ci.yml | .NET 8 restore, Release build, complete Platform tests, Docker image | Disposable platform_tenant_db_test, normal platform_tenant_user |
| notification-ci.yml | .NET 8 restore, Release build, complete Notification tests, Docker image | Disposable notification_db, normal notification_user; controlled SMTP |
| gateway-ci.yml | .NET 8 restore, Release build, complete Gateway tests, Docker image | Controlled downstreams; no DB |
| community-event-ci.yml | .NET 8 restore, Release build, all 18 curated cases (including 6 PostgreSQL), Docker image | Empty communityevent_test_<32 hex>, normal community_ci |
| company-membership-ci.yml | Release build plus existing Debug/runtime E2E prerequisites, complete Company tests, Docker image | Fixture-owned PostgreSQL/RabbitMQ, Company/Billing images and compiled Billing probe |
| billing-payment-ci.yml | Release build plus existing Debug/runtime E2E prerequisites, complete Billing tests, Docker image | Fixture-owned PostgreSQL/RabbitMQ, Billing/Company images and read-only Company Debug binaries |
| ai-ci.yml | Python 3.12, locked uv dependencies, complete pytest suite, Docker image | Disposable ai_test_* databases owned by ai_user; controlled HTTP provider |

All jobs use ubuntu-24.04 and fail on command/test failure. No tests are deleted,
filtered, skipped by workflow design, or allowed to fail silently. Community's old
276-case suite is intentionally not restored.

## Historical failures and fixture prerequisites

`docs/testing/REPORT5_TEST_SOURCE.md` is a frozen test execution catalog; this CI
setup does not rewrite its results. Its three Company System failures and one
Billing System failure recorded absent read-only E2E prerequisites. The existing
Company/Billing workflows build those prerequisites explicitly; their Debug
builds must remain because the runtime helpers resolve bin/Debug paths.
Separate Release builds verify delivery compilation.

The catalog's AI failure recorded a Windows loopback TIMEOUT versus UNAVAILABLE.
The AI workflow runs the full suite on Ubuntu; this environment difference is
not proof that a hosted run passes. Any actual failure remains a failed CI check.
Do not hide or delete the failing case. Hosted execution must be checked in GitHub Actions.

## CI versus deployment

The eight service workflows validate Docker images. backend-ci.yml adds a consolidated Release build and stable regression matrix. The seven pre-existing workflows
publish to GHCR only on a push to main, using the built-in GITHUB_TOKEN;
authoritative feature-branch pushes and pull requests do not publish.
Community only builds its image.

Image publication is not deployment. No workflow deploys to a production
environment: **CD: NOT CONFIGURED**. Existing deploy/docker-compose*.yml files
are operator/runtime configurations, not an automated deployment pipeline.
MoMo/VNPAY, external SMTP and real AI providers are not invoked by these CI suites.

Workflow validation: run actionlint against .github/workflows/*.yml.
Local test/build evidence is distinct from a real GitHub-hosted run.

## Hosted verification and current limitation (2026-10-08)

At c056765, seven of eight Backend service workflows passed on GitHub, including
Billing, AI and Community. Company failed one System test:
CanonicalComposeDockerOutageReadinessRecoveryAndVolumePersistence asserts
110 OpenAPI paths; the running service exposes 115. This is a stale test contract
assertion, not a missing CI file. The failing test and dedicated full-suite
workflow remain unchanged; Backend-wide green CI is not claimed.

The consolidated backend-ci.yml builds Company/Billing in Release and runs the
five stable complete suites. Their full system suites still run in the existing
dedicated workflows; this matrix does not suppress the Company failure.
A follow-up test-contract review is needed before changing the expected OpenAPI
counts. No business code or test source is changed by root normalization.
