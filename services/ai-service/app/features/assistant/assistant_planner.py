"""Association-only turn decisions. Facts require current permitted documents."""
import json
import re
import unicodedata
from dataclasses import dataclass,replace
from difflib import SequenceMatcher
from app.features.execution.output_validation import strict_object, SearchQueryValidator, evidence_numbers, reject_output
from app.core.errors import ExecutionError, ErrorCode


def normalized_phrase(text):
    value=unicodedata.normalize('NFD',text.casefold()).replace('đ','d')
    value=''.join(c for c in value if not unicodedata.combining(c))
    return ' '.join(re.findall(r'[^\W_]+',value))


def reference_proof(reference):
    reply=reference.get('reply','');cited=reference.get('cited_text','')
    title=reference.get('document_title')
    if isinstance(title,str) and title and normalized_phrase(title) in normalized_phrase(cited):
        reply+='\n'+title
    return reply,cited

@dataclass(frozen=True)
class TurnPlan:
    mode: str
    queries: tuple[str, ...] = ()
    social_act: str | None = None
    subject: str | None = None
    operation: str = 'ANSWER'
    document_indices: tuple[int, ...] = ()
    document_scope: str = 'SEARCH'


def parse_plan(value):
    try:
        data = json.loads(value, object_pairs_hook=strict_object)
        if not isinstance(data, dict):
            raise ValueError
        mode = data.get('mode')
        if not isinstance(mode, str) or mode not in {
                'ANSWER_DIRECTLY', 'SEARCH_ASSOCIATION_DOCUMENTS',
                'ASK_CLARIFICATION', 'OUT_OF_SCOPE'}:
            raise ValueError
        if mode == 'ANSWER_DIRECTLY':
            if set(data) != {'mode','act'} or data['act'] not in {'GREETING','ACK','CLOSE','HELP','IDENTITY'}:
                raise ValueError
            return TurnPlan(mode,social_act=data['act'])
        if mode != 'SEARCH_ASSOCIATION_DOCUMENTS':
            if set(data) != {'mode'}:
                raise ValueError
            return TurnPlan(mode)
        if not {'mode','query','subject'} <= set(data) or set(data)-{'mode','query','subject','operation','document_indices','document_scope'}:
            raise ValueError
        operation=data.get('operation','ANSWER')
        indices=data.get('document_indices',[])
        scope=data.get('document_scope','SEARCH')
        if operation not in {'ANSWER','EXPLAIN','COMPARE','SUMMARIZE_SECTION','SUMMARIZE_DOCUMENT','EXTRACT_ALL'}:
            raise ValueError
        if (not isinstance(indices,list) or len(indices)>10 or any(type(i) is not int or i<1 for i in indices)
                or len(set(indices))!=len(indices) or scope not in {'SEARCH','ALL'} or (scope=='ALL' and indices)):
            raise ValueError
        question = data['query']
        subject=data['subject']
        if not isinstance(subject,str) or not 1 <= len(subject.strip()) <= 200:
            raise ValueError
        if not isinstance(question, str) or not 1 <= len(question) <= 1400:
            raise ValueError
        queries = tuple(dict.fromkeys(q.strip() for q in question.strip().splitlines()))
        if not 1 <= len(queries) <= 2 or any(not q or len(q) > 700 for q in queries):
            raise ValueError
        for query in queries:
            SearchQueryValidator(700).validate(query)
        return TurnPlan(mode, queries, subject=subject.strip(), operation=operation, document_indices=tuple(indices), document_scope=scope)
    except (ValueError, TypeError):
        raise ExecutionError(ErrorCode.ASSISTANT_INVALID_RESPONSE) from None


@dataclass(frozen=True)
class PlanValidator:
    allowed_numbers: frozenset = frozenset()
    source_text: str = ''
    failure_code = ErrorCode.ASSISTANT_INVALID_RESPONSE

    def validate(self, value):
        # Remove only an extra catalog-title echo, never an arbitrary third
        # search question. The transport still has the same input/output cap.
        try:
            raw=json.loads(value,object_pairs_hook=strict_object);payload=json.loads(self.source_text)
            query=raw.get('query') if isinstance(raw,dict) else None
            titles={d.get('title') for d in payload.get('state',{}).get('documents',[])}
            if raw.get('mode')=='SEARCH_ASSOCIATION_DOCUMENTS' and isinstance(query,str) and len(query)<=1400:
                lines=query.strip().splitlines()
                if len(lines)==3 and lines[0].strip()==payload.get('current_message','').strip() and lines[2].strip() in titles:
                    raw['query']='\n'.join(lines[:2]);value=json.dumps(raw,ensure_ascii=False)
        except (ValueError,TypeError,AttributeError):pass
        plan = parse_plan(value)
        try: documents=json.loads(self.source_text).get('state',{}).get('documents',[])
        except (ValueError,TypeError,AttributeError): documents=[]
        chosen=[d for d in documents if d.get('index') in plan.document_indices]
        if len(chosen)!=len(plan.document_indices):
            reject_output(self.failure_code,'PLANNER_DOCUMENT_NOT_ALLOWED')
        if not evidence_numbers('\n'.join(plan.queries)) <= self.allowed_numbers:
            raise ExecutionError(self.failure_code)
        if plan.subject:
            # Omitted Vietnamese accents do not change phrase provenance.
            # Keep word order and number validation; do not substitute names.
            normalized=normalized_phrase
            context=self.source_text
            state={};data={}
            try:
                data=json.loads(context);state=data.get('state',{})
                context='\n'.join(str(x) for x in [data.get('current_message',''),*state.get('recent_user_requests',[]),
                    state.get('pending_question') or '',state.get('topic_hint') or ''])
                for document in chosen:context+='\n'+document.get('title','')
            except (ValueError,TypeError,AttributeError):
                pass
            # A name introduced in a previous answer is a valid discourse
            # referent only if it also occurs in that turn's cited source.
            reference = state.get('grounded_reference', {}) if isinstance(state, dict) else {}
            quoted_reply,quoted_source=reference_proof(reference) if isinstance(reference,dict) else ('','')
            # Models may wrap an actual program name with its association's
            # name. That compound phrase is not a verbatim document title.
            # Resolve a quoted core shared by reply + source; never use this
            # to add an entity, change numbers, or bypass fresh retrieval.
            if (isinstance(reference,dict) and reference
                    and not (normalized(plan.subject) in normalized(quoted_reply)
                        and normalized(plan.subject) in normalized(quoted_source))
                    and normalized(plan.subject) not in normalized(context)):
                canonical=_reference_subject(plan.subject,reference,normalized)
                if canonical and normalized(canonical) in normalized('\n'.join(plan.queries)):
                    plan=replace(plan,subject=canonical)
            joined=normalized('\n'.join(plan.queries))
            if normalized(plan.subject) not in joined:
                # Small models prefix a generic head ("Chương trình X") that the query omits. Keep the
                # longest trailing core that the query quotes; the provenance checks below still apply.
                words=plan.subject.split()
                for start in range(1,len(words)-1):
                    core=' '.join(words[start:])
                    if normalized(core) in joined:
                        plan=replace(plan,subject=core)
                        break
            if (isinstance(reference, dict)
                    and normalized(plan.subject) in normalized(quoted_reply)
                    and normalized(plan.subject) in normalized(quoted_source)):
                context += '\n' + plan.subject
            if (normalized(plan.subject) not in normalized(context)
                    or normalized(plan.subject) not in normalized('\n'.join(plan.queries))):
                current=data.get('current_message','') if isinstance(data,dict) else ''
                # A clear standalone question needs no invented subject: search the user's own words
                # (verbatim, so provenance holds) instead of asking them to repeat it.
                if (isinstance(current,str) and not reference and len(current.split())>=4 and len(current)<=700
                        and evidence_numbers(current)<=self.allowed_numbers):
                    # Re-anchor a paraphrased subject to the actual question,
                    # retaining the bounded translated search hint. Dropping it
                    # hid English table labels from Vietnamese role questions.
                    # Queries remain untrusted hints under the same allowlist,
                    # number/script validators and shared topK budget.
                    queries=tuple(dict.fromkeys((current.strip(),*plan.queries[1:])))[:2]
                    plan=replace(plan,subject=current.strip(),queries=queries)
                else:
                    reject_output(self.failure_code,'PLANNER_SUBJECT_NOT_IN_CONTEXT')
        data={'mode':plan.mode}
        if plan.queries:data['query']='\n'.join(plan.queries)
        if plan.social_act:data['act']=plan.social_act
        if plan.subject:data['subject']=plan.subject
        if plan.operation!='ANSWER':data['operation']=plan.operation
        if plan.queries:
            data['document_indices']=list(plan.document_indices)
            data['document_scope']=plan.document_scope
        return json.dumps(data,ensure_ascii=False,separators=(',',':'))

    @property
    def repair_instruction(self):
        return ('Return the complete supplied JSON schema with all required fields. '
                'Copy a search subject only from the current message, prior user requests or a chosen document title. '
                'Use one standalone query in the original language. If the intended subject or task cannot be resolved, '
                'set operation=ASK_CLARIFICATION with empty query, subject and document_indices. '
                'Do not invent an entity or search unrelated documents.')


def _reference_subject(subject,reference,normalized,*,all_numbers=True):
    spans=list(re.finditer(r'[^\W_]+',subject))
    tokens=[normalized(span.group()) for span in spans]
    quoted,cited=reference_proof(reference);reply=normalized(quoted)
    # Prefer the document label to a longer association name in its body.
    for source in (cited.split('\n',1)[0],cited):
        matches=SequenceMatcher(None,tokens,normalized(source).split(),autojunk=False).get_matching_blocks()
        for match in sorted(matches,key=lambda x:x.size,reverse=True):
            if match.size<3:continue
            candidate=subject[spans[match.a].start():spans[match.a+match.size-1].end()]
            if normalized(candidate) in reply and (not all_numbers or evidence_numbers(candidate)==evidence_numbers(subject)):
                return candidate
    return None


def planner_payload(state, operation=None):
    data = json.loads(state)
    value = data['state']
    parts = ['Người dùng trước: '+text for text in value['recent_user_requests'][-2:]]
    source=value.get('last_answer_source')
    if source=='DOCUMENTS':parts.append('Lượt trước đang giải thích quy định/chương trình từ tài liệu hiệp hội.')
    if value['topic_hint']:
        parts.append('Chủ đề đang trao đổi: '+value['topic_hint'])
    if value['pending_question']:
        parts.append('Trợ lý vừa hỏi: '+value['pending_question'])
    payload={'context':'\n'.join(parts)}
    if 'documents' in value:
        payload['documents']=[{'index':d['index'],'title':d['title']} for d in value['documents']]
        payload['documents_truncated']=value.get('documents_truncated',False)
    reference=value.get('grounded_reference')
    if reference:
        payload['previous_document_reference']={
            'topic':reference.get('topic') or reference.get('document_title'),
            'quoted_source':reference.get('cited_text','')}
    payload['current_message']=data['current_message']
    if operation is not None:payload['requested_operation']=operation
    return json.dumps(payload,ensure_ascii=False,separators=(',',':'))
