"""Fail-closed storage selection for the legacy demo seed during G2 cutover."""
import uuid


def reviewed_shared_services(review, tenant_id):
    # Company/AI/Notification ownership is being changed by Claude. A file from
    # that handoff, not an automatic guess, is required before the old seed runs.
    if review.get('confirmed_by') != 'Claude' or review.get('tenant_id') != str(tenant_id):
        raise RuntimeError('Cần bàn giao nơi ghi seed từ Claude cho đúng hiệp hội.')
    for database in ('company_membership_db', 'ai_db', 'notification_db'):
        if review.get('databases', {}).get(database) != {'mode': 'Shared', 'schema': 'public'}:
            raise RuntimeError('Seed cũ chỉ chạy khi Claude xác nhận ba service còn Shared; schema riêng cần seed qua API phù hợp.')


async def community_schema(connection, tenant_id):
    if not await connection.fetchval("SELECT to_regclass('public.community_tenant_schemas') IS NOT NULL"):
        raise RuntimeError('Không có sổ đăng ký schema Community; dừng seed, không tự chọn public.')
    row = await connection.fetchrow('SELECT schema_name,status FROM public.community_tenant_schemas WHERE tenant_id=$1', tenant_id)
    expected = 't_' + uuid.UUID(str(tenant_id)).hex
    if row is None or row['status'] != 'READY' or row['schema_name'] != expected:
        raise RuntimeError('Community chưa có schema READY đúng hiệp hội; không ghi dự phòng vào public.')
    return expected
