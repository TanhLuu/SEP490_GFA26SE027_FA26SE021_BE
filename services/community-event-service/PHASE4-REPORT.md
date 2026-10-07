# Community & Event — Phase 4 Voting report

Ngày xác minh: **2026-10-06**, Asia/Bangkok. Đã triển khai Phase 4 Voting và dừng tại Phase 4.
Phạm vi thay đổi chỉ trong `services/community-event-service/`. Không sửa contracts hoặc service khác.
Baseline Phase 1–3 được lưu SHA256 trước khi chỉnh sửa; các migration cũ được giữ nguyên.

| # | Hạng mục | Kết quả |
| --- | --- | --- |
| 1 | Files changed | Manifest ở cuối báo cáo: so với baseline đầu Phase 4, không so với Git HEAD vốn chứa cả thay đổi Phase 1–3 chưa commit. |
| 2 | 5 entities mới | VotingSession, VotingOption, VoteEligibility, VoteParticipation, Ballot. |
| 3 | Lifecycle | DRAFT -> OPEN -> CLOSED; DRAFT/OPEN -> CANCELLED. Không reopen/hard-delete/scheduler. OpensAt < ClosesAt; cast trong [OpensAt, ClosesAt). Snapshot/close/publish ghi actual UTC riêng. |
| 4 | Feature gate | Mọi operation qua IVotingFeatureGate: disabled 403, unavailable 503. Production default fail closed; không fake enabled. |
| 5 | Voting options | Single-select; ít nhất hai option trước OPEN; DRAFT cho thay configuration/options. Sau OPEN immutable. Label tối đa 500 ký tự; request tối đa 100 options. |
| 6 | Eligibility criteria | OPEN nhận transient MembershipTierIds/OrganizationUnitIds; không nhận trusted MembershipIds. IVotingEligibilityProvider resolve tập eligible đầy đủ theo tenant. Không persist criteria vào schema/Outbox. |
| 7 | Eligibility snapshot | Deduplicate MembershipIds; tạo Eligibility và Participation(false/null), set EligibilitySnapshottedAt và OPEN. Empty authoritative set được phép; invalid empty Guid trả 503. |
| 8 | Snapshot transaction | Provider call ở ngoài transaction; sau đó lock/recheck DRAFT/config và commit toàn snapshot. Concurrent edit trong thời gian resolve bị 409; lỗi persistence rollback sạch. |
| 9 | Identity resolution | IVotingMembershipResolver xác minh current account/company đại diện MembershipId cùng tenant. Không dùng provider eligibility để đánh giá lại tier/rules khi cast. Mapping unavailable/mismatch 503, thiếu representation/eligibility 403. |
| 10 | One membership, one vote | EF ExecuteUpdate với điều kiện eligibility ID và HasVoted=false; affected rows phải bằng 1. Insert Ballot và commit trong cùng transaction; failure rollback HasVoted/VotedAt. |
| 11 | Concurrency | PostgreSQL session row FOR UPDATE cho mutation/results; conditional Participation update vẫn là DB guard. SQLite riêng từng connection + rendezvous xác minh một concurrent OPEN winner và một same-membership vote winner, loser 409. PostgreSQL thực tế chưa verify. |
| 12 | Privacy | Ballot chỉ bốn canonical fields, không identity/metadata/Participation FK. Participation không có selected option. Receipt accepted/votedAt; không mapping identity-choice trong DTO/log/outbox. |
| 13 | Results | SQL GROUP BY Ballot, COUNT Eligibility. Turnout dùng eligible; option percentage/majority dùng ballots. NONE không decision; highest biểu diễn tie; simple >50%; super >=threshold; zero denominator trả 0 và không option đạt. |
| 14 | Visibility/publication | Management READ có aggregates; participant không có live counts. INTERNAL_ONLY không publish. PUBLISHED_AFTER_CLOSE cần CLOSED + explicit publish; participant đọc sau publish còn cần trusted representation + snapshot membership. |
| 15 | TENANT/UNIT | Same-tenant admin baseline; CUSTOM TENANT + explicit READ/MANAGE. UNIT-only management bị deny do không có ownership. BusinessOwner không quản nhưng có thể vote bằng eligible membership. Management role không tự cấp cast. |
| 16 | API | 13 operations tại /api/tenants/{tenantId}/voting-sessions; danh sách ở dưới và README. Swagger runtime được test; repository không giữ OpenAPI snapshot riêng. |
| 17 | Migration | **20261005203814_AddCommunityVoting**. Chỉ thêm năm Voting tables và checks/indexes/FKs; migration cũ nguyên vẹn. |
| 18 | Business table count | **18**, không tính __EFMigrationsHistory; được kiểm tra bằng Npgsql model/migration và relational SQLite tests. Không tuyên bố đã apply PostgreSQL. |
| 19 | Internal FK count | **5 mới / 16 tổng**; mọi FK trỏ entity nội bộ. Không cross-database/external FK. |
| 20 | Phase 4 unit tests added | **8** business-flow tests. |
| 21 | Phase 4 integration tests added | **10** business-flow tests. |
| 22 | Total Phase 4 tests added | **18**, đúng khoảng 15–20; không tăng số theory case để đạt coverage. |
| 23 | Final UnitTests | **81/81 PASS**, 73 existing + 8 mới; 0 failed, 0 skipped. |
| 24 | Final IntegrationTests | **74/74 PASS**, 64 existing + 10 mới; 0 failed, 0 skipped. Existing total **137**; final total **155**. |
| 25 | Restore/build/format | Restore PASS; build PASS, **0 warnings / 0 errors**. Format verification và whitespace audit ghi ở phần verification bên dưới. |
| 26 | EF drift | PASS: No changes have been made to the model since the last migration. |
| 27 | PostgreSQL verification | POSTGRESQL_REAL_APPLY = NOT_VERIFIED; ONE_MEMBERSHIP_ONE_BALLOT_POSTGRESQL_CONCURRENCY = NOT_VERIFIED. Không hard-code credential hoặc auto-apply database. |
| 28 | Documentation decisions | Giữ decisions Phase 1–3; thêm ba decision Voting liệt kê bên dưới. Không thêm schema để tự giải quyết các khoảng trống. |
| 29 | Deferred | Phase 5/later: Event, registration, QR/check-in, billing, AI planning; authoritative production adapters và PostgreSQL apply/concurrency verification khi có môi trường. Không triển khai phần nào trong Phase 4. |

## API và quyền

Base: `/api/tenants/{tenantId}/voting-sessions`.

| Method | Suffix | Access |
| --- | --- | --- |
| POST | collection | VOTING_MANAGE, create DRAFT |
| GET | collection | VOTING_READ, server-side page |
| GET | /{sessionId} | VOTING_READ |
| PUT | /{sessionId} | VOTING_MANAGE, chỉ DRAFT |
| POST | /{sessionId}/open | VOTING_MANAGE + authoritative eligibility |
| POST | /{sessionId}/close | VOTING_MANAGE |
| POST | /{sessionId}/cancel | VOTING_MANAGE |
| POST | /{sessionId}/publish-results | VOTING_MANAGE |
| GET | /{sessionId}/results | VOTING_READ |
| GET | /available | participant + representation; filter snapshot/window ở SQL |
| GET | /{sessionId}/participation | participant + snapshot; không selected choice |
| POST | /{sessionId}/votes | participant + snapshot + OPEN/window |
| GET | /{sessionId}/published-results | participant + snapshot + CLOSED/published |

Permission codes đầy đủ có prefix COMMUNITY_. Mọi operation còn cần authenticated
actor, đúng tenant và feature enabled. Participant BusinessOwner không cần management
permission; CUSTOM/AssociationAdmin cần explicit VOTING_CAST và represented membership.
SuperAdmin/unknown role deny mặc định. UNIT chỉ được xem là claim scope, không suy ra
resource ownership từ transient criteria.

Create/update nhận editable configuration và options; creator lấy từ authenticated
actor, tenant từ route đã authorize, IDs/timestamps/status do server quản. Cast chỉ
nhận VotingOptionId. Không expose EF entities hoặc endpoint truy lại lựa chọn của tôi.
Available và management list dùng SQL predicates/count/offset/limit, pageSize tối đa 100.

## Transaction, relational integrity và privacy

OPEN đọc detached DRAFT rồi gọi provider ngoài transaction. Một bản mô tả configuration
tạm thời trong memory được so với bản đọc sau root lock; không thêm Version hoặc cột
criteria. Snapshot array được copy/deduplicate trước persist. Unique(session,membership)
và unique(eligibility) bảo vệ các registry. Khi concurrent OPEN, operation sau lock
thấy OPEN và trả 409; snapshot timestamp không bị ghi lại.

Cast resolve representation trước transaction, sau đó tìm snapshot eligibility của
session đang lock; kiểm tra window/option và cập nhật Participation có điều kiện SQL.
ExecuteUpdate tác động ngay trong transaction hiện tại; Ballot SaveChanges failure
được rollback cùng Participation. Không coi pre-check HasVoted trong memory là guard.
Session lock cũng tuần tự hóa close/cancel với casts và giữ result aggregates nhất quán.
Đây là coarse lock theo session, chưa có benchmark throughput trên PostgreSQL.

Năm internal FK:

1. VotingOption -> VotingSession (cascade owned options, phục vụ DRAFT replacement).
2. VoteEligibility -> VotingSession (restrict).
3. VoteParticipation -> VoteEligibility (restrict, unique).
4. Ballot -> VotingSession (restrict).
5. Ballot -> VotingOption (restrict).

Không có API delete history. Option phải thuộc session được kiểm tra trong domain
dưới session lock; hai FK Ballot giữ đúng canonical schema, không thêm composite FK.
Ballot không có MembershipId/AccountId/CompanyId/EligibilityId/ParticipationId. Không
Outbox event Voting vì chưa có consumer contract; không tạo identity-choice audit.
Canonical timestamps vẫn được giữ: đây là tách cấu trúc dữ liệu, không phải tuyên bố
cryptographic anonymity. Results chỉ là internal activity record.

## Test coverage gộp theo flow

Unit mới: lifecycle/timestamps; decision/time validation; options/freeze; snapshot
deduplication/initial participation; privacy contracts; aggregation/tie/majority/zero;
authorization/gate/representation; cast window và cross-session option.

Integration mới:

1. Creator chống spoof, auth/tenant/scope, feature disabled/unavailable và production fail closed.
2. Concurrent OPEN, dedup snapshot, initial Participation, immutable configuration.
3. Provider failure, lỗi sau Participation INSERT, concurrent DRAFT edit và malformed provider output.
4. Snapshot bất biến khi upstream thay đổi; missing snapshot và mapping lỗi; cast không gọi eligibility provider lại.
5. Cross-session option reject; Ballot INSERT failure rollback; thành công cập nhật/inserts atomically; không Outbox.
6. Hai account cùng represented Membership cast đồng thời: một 200, một 409; retry 409; đúng một Ballot.
7. Receipt/participation privacy, canonical Ballot columns/FKs, actual database unique violations.
8. Close preserves scheduled cutoff, SQL aggregates, turnout và simple majority; không cast sau close.
9. Internal/published visibility; explicit publish; không live counts; cancel giữ history.
10. 18 tables, 16 internal FKs, migration chỉ năm tables, canonical columns, model drift, OpenAPI, không Event.

Eligibility/already-voted được kiểm tra tại relational integration layer, nơi có snapshot
và conditional SQL update; không tạo mock unit test mô phỏng lại chính DB implementation.
Các test cũ vẫn giữ assertions của scope Phase 1–3; chỉ loại Voting ra khỏi inventory cũ
và bổ sung audit tổng schema trong Voting test. Không sửa Survey business semantics.

## Verification đã chạy

Chạy từ thư mục service:

```powershell
dotnet restore BizConnect.CommunityEvent.sln
dotnet build BizConnect.CommunityEvent.sln --no-restore
dotnet test BizConnect.CommunityEvent.sln --no-build --logger 'console;verbosity=minimal' --logger 'trx;LogFilePrefix=phase4' --results-directory TestResults
dotnet format BizConnect.CommunityEvent.sln --no-restore --verify-no-changes
dotnet ef migrations has-pending-model-changes --project src/BizConnect.CommunityEvent.Infrastructure --startup-project src/BizConnect.CommunityEvent.API --no-build
```

Restore/build/all tests/drift đã PASS. Format và whitespace audit: PASS (exit 0).
TRX local trong TestResults (ignored): phase4_net8.0_20261006034605.trx (81 unit),
phase4_net8.0_20261006034630.trx (74 integration).

EF CLI thông báo không lấy được host do JWT development chưa cấu hình, rồi sử dụng
design-time factory thành công (exit 0). Đây không phải kết nối hoặc apply PostgreSQL.

**POSTGRESQL_REAL_APPLY = NOT_VERIFIED**

**ONE_MEMBERSHIP_ONE_BALLOT_POSTGRESQL_CONCURRENCY = NOT_VERIFIED**

SQLite concurrency/rollback PASS không được dùng làm kết luận PostgreSQL concurrency.

## Open decisions

Giữ toàn bộ decisions đã ghi ở README và PHASE1/2/3-REPORT. Bổ sung:

- VOTING_ELIGIBILITY_CRITERIA_PERSISTENCE_DECISION_REQUIRED: canonical persistence chỉ
  lưu membership snapshot, chưa có chỗ lưu criteria; transient input là giải pháp Phase 4.
- UNIT_VOTING_OWNERSHIP_DECISION_REQUIRED: không có unit ownership representation;
  UNIT-only management deny, không tự thêm OrganizationUnitId.
- VOTING_SUPERMAJORITY_RANGE_DECISION_REQUIRED: enforce >0 và <=100, numeric(5,2);
  không tự giới hạn >50 khi chưa có authoritative requirement.

Provider adapter tương lai phải làm rõ semantics của criteria và trả đầy đủ eligible
set; không được silently bỏ qua filter. Membership mapping phải chứng minh quyền đại
diện hiện tại, không biến thành live eligibility reevaluation thay snapshot.

## Xác nhận trực tiếp

| Câu hỏi | Trả lời |
| --- | --- |
| Query database service khác? | **KHÔNG**. |
| Cross-database FK? | **KHÔNG**. |
| Đúng 18 business tables sau Phase 4? | **CÓ**, theo model/migration và relational test schema; PostgreSQL apply chưa verify. |
| Voting phụ thuộc feature enablement? | **CÓ**, mọi operation. |
| OPEN snapshot VoteEligibility? | **CÓ**, atomic với Participation và OPEN. |
| Upstream thay đổi tự sửa snapshot? | **KHÔNG**. |
| MembershipId lưu trong Ballot? | **KHÔNG**. |
| AccountId/CompanyId lưu trong Ballot? | **KHÔNG**. |
| VoteParticipation lưu lựa chọn? | **KHÔNG**. |
| Update Participation và insert Ballot cùng transaction? | **CÓ**. |
| Hai concurrent vote cùng Membership cùng thành công? | **KHÔNG** trong SQLite characterization; thiết kế PostgreSQL có conditional DB guard, verification thực tế còn NOT_VERIFIED. |
| Tuyên bố PostgreSQL concurrency PASS khi chưa chạy thật? | **KHÔNG**. |
| Participation endpoint trả selected option? | **KHÔNG**; chỉ available option list và HasVoted. |
| Implement Event sớm? | **KHÔNG**. |
| Phase 4 có khoảng 15–20 test mới? | **CÓ**, đúng **18**. |

## Phase 4 file manifest

| Status | Path relative to services/community-event-service |
| --- | --- |
| Added | PHASE4-REPORT.md |
| Modified | README.md |
| Added | src/BizConnect.CommunityEvent.API/Controllers/VotingSessionsController.cs |
| Modified | src/BizConnect.CommunityEvent.API/Foundation.cs |
| Modified | src/BizConnect.CommunityEvent.Application/DependencyInjection.cs |
| Added | src/BizConnect.CommunityEvent.Application/Voting/VotingAccess.cs |
| Added | src/BizConnect.CommunityEvent.Application/Voting/VotingContracts.cs |
| Added | src/BizConnect.CommunityEvent.Application/Voting/VotingService.cs |
| Added | src/BizConnect.CommunityEvent.Domain/Voting/VotingSession.cs |
| Modified | src/BizConnect.CommunityEvent.Infrastructure/DependencyInjection.cs |
| Modified | src/BizConnect.CommunityEvent.Infrastructure/Persistence/CommunityEventDbContext.cs |
| Added | src/BizConnect.CommunityEvent.Infrastructure/Persistence/Configurations/VotingConfigurations.cs |
| Added | src/BizConnect.CommunityEvent.Infrastructure/Persistence/Migrations/20261005203814_AddCommunityVoting.cs |
| Added | src/BizConnect.CommunityEvent.Infrastructure/Persistence/Migrations/20261005203814_AddCommunityVoting.Designer.cs |
| Modified | src/BizConnect.CommunityEvent.Infrastructure/Persistence/Migrations/CommunityEventDbContextModelSnapshot.cs |
| Added | src/BizConnect.CommunityEvent.Infrastructure/Persistence/VotingRepository.cs |
| Modified | tests/BizConnect.CommunityEvent.IntegrationTests/ContentPersistenceTests.cs |
| Modified | tests/BizConnect.CommunityEvent.IntegrationTests/ContentTestHost.cs |
| Modified | tests/BizConnect.CommunityEvent.IntegrationTests/SurveyFlowTests.cs |
| Added | tests/BizConnect.CommunityEvent.IntegrationTests/TestVotingBoundary.cs |
| Added | tests/BizConnect.CommunityEvent.IntegrationTests/VotingFlowTests.cs |
| Added | tests/BizConnect.CommunityEvent.UnitTests/VotingTests.cs |

Historical migration SHA256 (all unchanged):

| File | SHA256 |
| --- | --- |
| 20261005150654_AddCommunityEventIntegrationCore.cs | DC6BFBCDC90A86F007E187C4D2495D2AB3BD3C26FC65FC18FA12BB6C6C25A402 |
| 20261005150654_AddCommunityEventIntegrationCore.Designer.cs | 5E8ADB64DC613DCB7F325E182AA12B3248B86D7B00B1A9EA76D61F9000A5F7AB |
| 20261005153834_AddCommunityContent.cs | A8381E63A3A3178DEC70E66167CBFA3DFDC6138391AE03F1191B33AE5005F07C |
| 20261005153834_AddCommunityContent.Designer.cs | AD2A17BF871220B919C7D0F61C64DF737301D27773CA50332EA3479215933CF3 |
| 20261005200225_AddCommunitySurveys.cs | C1D21667135513A93AD5B4D26AC36D6B42FD3D1A671B7537524A9B0D09F534D0 |
| 20261005200225_AddCommunitySurveys.Designer.cs | 7838E972DE236732625B0AAD00C5734D33B382B987CAC87C4B83EB4BC1B32CBA |
