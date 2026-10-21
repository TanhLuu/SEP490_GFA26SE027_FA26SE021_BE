"""Typed association identity and scope messages, never model-invented facts.

Platform is the existing signed owner of ASSOCIATION_PROFILE. Only its active,
unexpired title for this tenant identifies the selected association. Profile
content is not added to the document allowlist or used as policy evidence.
"""
import re
from sqlalchemy import func,or_,select
from sqlalchemy.exc import SQLAlchemyError
from app.models import AiContextDocument,AiContextSource
from app.services.errors import ErrorCode,ExecutionError


async def association_name(database,tenant):
    if getattr(database,'sessions',None) is None:
        return None
    try:
        async with database.sessions() as session:
            title=await session.scalar(select(AiContextDocument.title).join(AiContextSource,
                AiContextDocument.source_id==AiContextSource.id).where(
                AiContextSource.tenant_id==tenant,
                AiContextSource.source_type=='ASSOCIATION_PROFILE',
                AiContextSource.external_source_id==str(tenant),
                AiContextSource.is_active.is_(True),AiContextDocument.is_active.is_(True),
                AiContextDocument.external_document_id=='profile',
                or_(AiContextDocument.expires_at.is_(None),AiContextDocument.expires_at>func.now())
            ).limit(1))
    except SQLAlchemyError:
        raise ExecutionError(ErrorCode.CONTEXT_PERSISTENCE_UNAVAILABLE) from None
    if not isinstance(title,str) or not title.strip():
        return None
    # Render a name as prose, not links, HTML, template syntax or instructions.
    title=' '.join(title.split())[:255]
    return re.sub(r'([\\`*_{}\[\]()<>#!|])',r'\\\1',title)


async def scope_response(database,request,mode,act):
    """Presentation templates after model-selected intent, no input keyword routing."""
    if mode=='OUT_OF_SCOPE':
        return ('Tôi hỗ trợ các vấn đề của hiệp hội đang chọn dựa trên tài liệu của hiệp hội, '
            'cùng thông tin gói và thời hạn hội viên của bạn. Nội dung này nằm ngoài phạm vi hỗ trợ. '
            'Bạn muốn tra cứu vấn đề nào của hiệp hội?')
    if mode!='ANSWER_DIRECTLY':
        return None
    social={
        'GREETING':'Xin chào! Bạn muốn tìm hiểu nội dung gì của hiệp hội?',
        'ACK':'Rất vui được hỗ trợ bạn!',
        'CLOSE':'Tạm biệt bạn!',
    }
    if act in social:
        return social[act]
    name=await association_name(database,request.tenant_id)
    association=f'hiệp hội đang chọn: {name}' if name else 'hiệp hội bạn đang chọn trên màn hình'
    if act=='IDENTITY':
        return f'Tôi đang hỗ trợ về {association}.'
    if act=='HELP':
        return (f'Tôi giúp tra cứu, giải thích và tư vấn các vấn đề của {association} '
            'dựa trên tài liệu hiện có. Bạn cũng có thể hỏi gói hội viên đang dùng và thời hạn của mình. '
            'Nếu nguồn chưa có thông tin, tôi sẽ nói rõ thay vì tự suy đoán.')
    raise ExecutionError(ErrorCode.ASSISTANT_INVALID_RESPONSE)
