# Association name lookup

`GET /platform-tenant/api/admin/tenants/names?tenantIds=<uuid>&tenantIds=<uuid>`

The gateway forwards this to `GET /api/admin/tenants/names` in Platform-Tenant.
The existing SuperAdminOnly policy applies: IAM-confirmed SYSTEM SUPER_ADMIN in
PLATFORM scope. Association staff and business accounts cannot use this endpoint.

Supply 1–100 non-empty UUIDs. Invalid input returns 400. Duplicate IDs are
deduplicated; unknown IDs are omitted. The response contains only requested names:

```json
[{ "tenantId": "00000000-0000-0000-0000-000000000001", "displayName": "Association name" }]
```

`displayName` uses the profile display name, falling back to the legal name when
the profile is absent or its display name is empty. Results are ordered by ID.
This read-only projection avoids loading subscription/status history per label.
No database schema changes are required.
