"""Typed account facts: the model chooses what to read, never invents its status."""
from datetime import timedelta, timezone
from html import escape
from app.prompts.registry import PromptContract

ACCOUNT_PROMPT = PromptContract('assistant.grounded', 'dialogue-account-v2',
    'Owner-authorized account facts rendered from typed tool data; no generation.')


def account_response(context, field):
    if context is None:
        return ('Hiện chưa kiểm tra được thông tin tài khoản của doanh nghiệp bạn. '
                'Bạn có thể xem thông tin hội viên hoặc Lịch sử giao dịch trên hệ thống.'), True
    statuses = {
        'DRAFT': 'Hóa đơn hội phí gần nhất đang là bản nháp, chưa ghi nhận thanh toán.',
        'ISSUED': 'Hóa đơn hội phí gần nhất đã phát hành và đang chờ thanh toán.',
        'PAID': 'Hóa đơn hội phí gần nhất của doanh nghiệp bạn đã thanh toán.',
        'VOID': 'Hóa đơn hội phí gần nhất đã hủy.',
    }
    fee = statuses.get(context.membership_fee_status,
        'Hiện chưa kiểm tra được trạng thái hóa đơn hội phí gần nhất. Bạn có thể đối chiếu trong Lịch sử giao dịch.')
    name = escape(' '.join((context.package_name or '').split()))
    package = f'Bạn đang sử dụng gói “{name}”.' if name else 'Hiện chưa ghi nhận được thông tin gói hội viên đang có hiệu lực.'
    expiry = ('Tư cách hội viên có thời hạn đến '+context.membership_ends_at.astimezone(
        timezone(timedelta(hours=7))).strftime('%H:%M ngày %d/%m/%Y')+' (giờ Việt Nam).') if context.membership_ends_at else (
        'Hiện chưa ghi nhận ngày kết thúc tư cách hội viên; không thể suy ra thời hạn gói.')
    package_expiry=('Gói hội viên đang dùng có thời hạn đến '+context.package_ends_at.astimezone(
        timezone(timedelta(hours=7))).strftime('%H:%M ngày %d/%m/%Y')+' (giờ Việt Nam).') if context.package_ends_at else (
        'Hiện chưa kiểm tra được ngày kết thúc gói đang dùng; không thể dùng ngày hết hạn tư cách hội viên để suy ra.')
    if field in {'PACKAGES', 'COMPARE_PACKAGES'}:
        if not context.packages:
            return 'Hiệp hội hiện chưa có gói hội viên đang bán.', False
        rows = ['Các gói hội viên đang bán của hiệp hội:']
        for offer in context.packages:
            title = escape(offer.name)
            cycle = {'MONTHLY': 'tháng', 'YEARLY': 'năm'}[offer.billing_cycle]
            whole, _, fraction = format(offer.price, 'f').partition('.')
            price = format(int(whole), ',').replace(',', '.') + (',' + fraction.rstrip('0') if fraction.rstrip('0') else '')
            current = ' (gói bạn đang dùng)' if offer.name == context.package_name else ''
            rows.append(f'**{title}{current}**: {price} đồng/{cycle}.')
            for benefit in offer.benefits:
                if not benefit.included:
                    continue
                value = 'không giới hạn' if benefit.limit is None else str(benefit.limit)
                rows.append(f'- {escape(benefit.name)}: {value} {escape(benefit.unit)}.')
        if field == 'COMPARE_PACKAGES':
            rows.extend(('', package, package_expiry,
                'Bạn có thể đối chiếu từng quyền lợi ở trên để chọn gói phù hợp nhu cầu.'))
        return '\n'.join(rows), False
    if field == 'PACKAGE_EXPIRY': return package_expiry, context.package_ends_at is None
    if field == 'FEE': return fee, context.membership_fee_status is None
    if field == 'PACKAGE': return package, not bool(name)
    if field == 'EXPIRY': return expiry, context.membership_ends_at is None
    return '\n\n'.join(('Tư cách hội viên của doanh nghiệp bạn đang hoạt động.', package, package_expiry, expiry, fee)), False
