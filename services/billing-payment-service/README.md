# BizConnect Billing & Payment Service

Billing owns MoMo financial facts for PLATFORM_SUBSCRIPTION (Tenant→Platform), MEMBERSHIP_FEE and EVENT_FEE (Company→Tenant). Six net8.0 projects;independent Clean Architecture solution. No VNPAY/manual/bank-transfer/cash workflow;no foreign-service database or ProjectReference.

Implemented:own-Tenant ChargeRule/MoMo receiving configuration,read-only Membership Fee policy;trusted five-field source Invoice with idempotency/snapshots;Invoice lifecycle/version;PaymentIntent/Create/Query/signed IPN/atomic settlement;Receipt;privileged Refund with reservations/recovery;query-only reconciliation;reminders/scheduled reconciliation;durable Outbox/Inbox and real RabbitMQ adapter;production user/service JWT verification.

Persistence:17business tables/164columns;one frozen migration20261003152741_InitialBillingPaymentSchema;17internalRESTRICTFKs;40CHECKs. PostgreSQL18.4 application identity billing_payment_user,NOSUPERUSER. No Phase8 production/model change;one bounded broker test-fixture readiness fix retains19 discoveries/all assertions.

Runtime:https://localhost:5600/swagger (Development),41paths45operations. ProductionSwaggerUI/JSON404. DockerHTTP8080,USERapp UID1654;RabbitMQ separatecontainer,DNSrabbitmq. /health liveness remains200 during DB/broker outage;/health/ready returns503 when DB or required enabled broker unavailable and recovers200. MoMo reachability is not liveness.

```powershell
dotnet restore services/billing-payment-service/BizConnect.BillingPayment.sln
dotnet build services/billing-payment-service/BizConnect.BillingPayment.sln --no-restore
dotnet test services/billing-payment-service/BizConnect.BillingPayment.sln --no-build --logger trx
dotnet run --project services/billing-payment-service/src/BizConnect.BillingPayment.API --launch-profile https
docker build -f services/billing-payment-service/Dockerfile -t bizconnect-billing-phase7:20261004 .
```

Full suite19=5Unit+14Integration/System,including3 real-broker grouped workflows;see current authoritative result in the master below. Fixtures own disposable PostgreSQL/RabbitMQ;normal tests use controlled provider HTTP,RSA/IAM responses,never real MoMo credentials. Broker fixture waits internal TCP with90s bound,requires native AMQP auth,and bounds startup120s. Windows may request explicit trust for the exact temporary CA in R3;fixture removes it/private files/container in finally. Do not bypass TLS. When registry cannot pull Ryuk,set TESTCONTAINERS_RYUK_DISABLED=true only for that test process;explicit fixture cleanup remains required. Existing read-only finalized Company binaries/image are prerequisites for R3 nested E2E,not a cross-service build.

External configuration only:ConnectionStrings__DefaultConnection;BillingUserAuthentication public RSA issuer/audience/kid/PublicKeyPem/IamBaseUrl;BillingServiceAuthentication public RSA issuer/kid/PublicKeyPem (audience billing-payment-service);MoMo merchant/secret references,HTTPScallbacks and exact-reference credentials;RabbitMQ credentials/vhost/CA/server name;worker opt-ins/cadence. No key/secret value belongs in appsettings,Markdown,Git or API. Missing trust fails closed503;anonymous401;forbidden403;no role/header bypass.

RabbitMQ.Client7.2.2,Testcontainers.RabbitMq4.15.0,pinned RabbitMQ4.3.4. Outbox marksPUBLISHED only native-confirmed mandatory routing;crash-after-confirm may replay same UUID:at-least-once. Inbox validates exact authenticated producer/type/version and commits before manual ACK,with bounded retry/DLQ. ProductionAMQPS uses normal chain/hostname/revocation checks,TLS1.2/1.3;plaintext forbidden. Least-privilege exchange/topic ACL,non-admin/non-guest/no-impersonator runtime users.

Controlled current Billing→RabbitMQ→read-only Company PAID→MembershipACTIVE,duplicate and commit-before-ACK assertions belong to R3. Production user verifier combines RS256 with uncached IAM profile/scoped authority;external deployment still required. ReminderTRIGGERED=enqueued and OutboxPUBLISHED=broker-confirmed,not Notification delivery. Receipt is a financial record,not generated PDF.

**MOMO SANDBOX NOT EXECUTED — SAFE CREDENTIALS/TRANSACTION UNAVAILABLE.** No real-money/provider production reachability,UAT,human sign-off or source coverage is claimed. RegistryEOF was mitigated only in ignored verification harness by official cached resolved .NETbase digests;canonicalDockerfile unchanged.

Exactly five canonical documents:

- [README](README.md)
- [Swagger test guide](docs/BILLING-PAYMENT-SWAGGER-TEST-GUIDE.md)
- [Runbook](docs/BILLING-PAYMENT-RUNBOOK.md)
- [FE integration](docs/BILLING-PAYMENT-FE-INTEGRATION.md)
- [Final self-contained test master](docs/testing/BILLING-PAYMENT-TEST-REPORT-SOURCE.md)

Master:33sections;19automated inventory;5Unit+11non-Unit=16formal cases;technical evidence distinct from human sign-off;only§12 current authoritative result. Phase8 checkpoint520375b1a80b122c90b800babf783f3b2165a057 published normally;final SHA/local-remote-clean proof is recorded by final execution. No force push.