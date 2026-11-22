"""Live-model component evaluation; no application DB, credentials, tenants or quota writes."""
import argparse
import asyncio
import hashlib
import json
import math
from dataclasses import replace
from pathlib import Path
import sys
import time
from uuid import uuid4

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / 'services/ai-service'))
from cases import CASES, DOCUMENTS
from app.core.config import Settings
from app.core.errors import ExecutionError
from app.features.assistant.assistant_language import language_instruction, retrieval_queries, bounded_search_plan
from app.features.assistant.assistant_planner import (
    PlanValidator, normalized_phrase, parse_plan, planner_payload, planner_prefix, planning_prompt)
from app.features.assistant.assistant_policy import DOCUMENT_PROMPT
from app.features.assistant.assistant_scope import scope_response
from app.features.assistant.assistant_social import social_act
from app.features.assistant.assistant_planner import TurnPlan
from app.features.assistant.assistant_turn import state_payload, JsonTextValidator
from app.features.entitlement.usage_policy import apply_configuration
from app.features.entitlement.usage_policy_schemas import DEFAULT_USAGE_CONFIGURATION
from app.features.execution.grounded_execution import GroundedExecutionService
from app.features.execution.langchain_adapters import LangChainOpenAiTransport, chunk_structured_langchain
from app.features.execution.output_validation import AssistantOutputValidator, EvidenceBoundOutputValidator, evidence_numbers
from app.features.execution.schemas import Message
from app.features.knowledge.retrieval_ranking import terms, fuse_hits
from app.features.assistant.assistant_grounding import rank_passages
from app.features.knowledge.schemas import ContextHit, GroundedExecutionRequest
from app.providers.model_selector import SelectedModel


def compact(text):
    return ''.join(normalized_phrase(text).split())


def cosine(a, b):
    return sum(x*y for x,y in zip(a,b)) / max(1e-12, math.sqrt(sum(x*x for x in a)*sum(y*y for y in b)))


async def main(args):
    settings = apply_configuration(Settings().model_copy(update={
        'association_document_source_type': 'ASSOCIATION_DOCUMENT', 'provider_timeout_seconds': 120}),
        DEFAULT_USAGE_CONFIGURATION)
    transport = LangChainOpenAiTransport(settings)
    selection = SelectedModel(uuid4(), uuid4(), args.model, args.url, 512, temperature=0)
    embedding = replace(selection, provider_model_name=args.embedding, model_kind='EMBEDDING', max_output_tokens=None)
    tenant = uuid4()
    hits = []
    for identity,(title,text) in DOCUMENTS.items():
        for index,chunk in enumerate(chunk_structured_langchain(text,title,settings)):
            hits.append(ContextHit(uuid4(),uuid4(),uuid4(),'ASSOCIATION_DOCUMENT',str(tenant),identity,
                '1',title,index,chunk.content,hashlib.sha256(chunk.content.encode()).hexdigest(),1.))

    async def embed(texts):
        result = await transport.complete(embedding,tuple(Message(role='user',content=text) for text in texts))
        return json.loads(result.content)

    vectors = await embed([h.content for h in hits])
    results = []
    grounded = GroundedExecutionService(None,None,settings)
    output = Path(args.output)
    output.parent.mkdir(parents=True,exist_ok=True)
    for case in CASES:
        started = time.monotonic()
        item = {**case,'model':args.model,'component_evaluation':True}
        try:
            state = json.loads(state_payload([],None,None,case['question']))
            state['state']['documents'] = [dict(index=i,document_id=key,title=title,source_version='1')
                for i,(key,(title,_)) in enumerate(DOCUMENTS.items(),1)]
            if case['group']=='followup':
                state['state'].update(recent_user_requests=['Giới thiệu Diễn đàn Kết nối xanh.'],
                    topic_hint='Diễn đàn Kết nối xanh',last_answer_source='DOCUMENTS',
                    grounded_reference=dict(reply='Diễn đàn Kết nối xanh là chương trình trong thông báo.',
                        cited_text=DOCUMENTS['event'][1],document_title=DOCUMENTS['event'][0],document_ids=['event']))
            state = json.dumps(state,ensure_ascii=False)
            messages = (*planner_prefix(reference=case['group']=='followup'),
                        Message(role='user',content=planner_payload(state)))
            validator = PlanValidator(frozenset(evidence_numbers(state)),state)
            repaired = False
            courtesy = social_act(case['question'])
            if courtesy:
                plan = TurnPlan('ANSWER_DIRECTLY',social_act=courtesy)
            else:
                completion = await transport.complete(selection,messages,response_schema={'type':'object'})
                try:
                    plan = parse_plan(validator.validate(completion.content))
                except ExecutionError:
                    repaired = True
                    completion = await transport.complete(selection,(*messages,
                        Message(role='system',content=validator.repair_instruction)),response_schema={'type':'object'})
                    try:
                        plan = parse_plan(validator.validate(completion.content))
                    except ExecutionError:
                        plan = bounded_search_plan(state,case['question'])
                        item['planner_fallback'] = True
            item.update(mode=plan.mode,route_ok=plan.mode==case['expected_mode'],prompt_version=planning_prompt(state).version)
            selected = []
            if plan.queries:
                queries = retrieval_queries(plan.queries,case['question'])
                bundles = []
                for query in queries:
                    vector = (await embed([query]))[0]
                    semantic = sorted((replace(h,score=cosine(vector,v)) for h,v in zip(hits,vectors)),
                                      key=lambda h:-h.score)
                    wanted = set(terms(query))
                    lexical = sorted(hits,key=lambda h:-len(wanted.intersection(terms(h.content))))
                    bundles.append(rank_passages(fuse_hits(lexical,semantic,len(hits)),query,3))
                seen = set()
                for parts in zip(*bundles):
                    for hit in parts:
                        if hit.chunk_id not in seen:
                            selected.append(hit);seen.add(hit.chunk_id)
                selected = selected[:3]
                command = GroundedExecutionRequest(tenant_id=tenant,capability='assistant.grounded',
                    correlation_id='component-evaluation',retrieval_query='\n'.join(plan.queries),
                    source_types=('ASSOCIATION_DOCUMENT',),association_document_ids=tuple(DOCUMENTS),top_k=3,
                    messages=(Message(role='system',content=language_instruction(case['question'])),
                              Message(role='user',content=case['question']+'\nResolved question: '+plan.queries[0])))
                augmented,evidence = await grounded.prepare(command,prompt=DOCUMENT_PROMPT,evidence_hits=tuple(selected))
                completion = await transport.complete(selection,augmented.messages)
                answer_validator = JsonTextValidator(EvidenceBoundOutputValidator(
                    AssistantOutputValidator(4000,allow_english=True),len(selected),evidence.evidence_text,
                    user_text=case['question']),allow_plain=True)
                try:
                    answer = answer_validator.validate(completion.content)
                except ExecutionError:
                    if repaired:
                        raise
                    completion = await transport.complete(selection,(*augmented.messages,
                        Message(role='system',content=answer_validator.repair_instruction)))
                    answer = answer_validator.validate(completion.content)
                item['citation_documents'] = [c.external_document_id for c in evidence.citations]
                item['citation_identity_ok'] = all(any(
                    c.source_version==h.source_version and c.external_document_id==h.external_document_id
                    and c.excerpt==h.content for h in hits) for c in evidence.citations)
            else:
                answer = scope_response(case['question'],plan.mode,plan.social_act) or 'Clarification required'
                item['citation_documents'] = []
                item['citation_identity_ok'] = True
            retrieved = {h.external_document_id for h in selected}
            item.update(answer=answer,retrieval_ok=(set(case['documents'])<=retrieved if plan.queries else not case['documents']),
                fact_signal=all(any(compact(v) in compact(answer) for v in alternatives) for alternatives in case['facts']))
        except Exception as error:
            item.update(error=type(error).__name__+':'+str(getattr(error,'code','')),route_ok=False,retrieval_ok=False,fact_signal=False,citation_identity_ok=False)
        item['seconds'] = round(time.monotonic()-started,2)
        results.append(item)
        output.write_text(json.dumps(results,ensure_ascii=False,indent=2),encoding='utf-8')
        print(json.dumps({k:item.get(k) for k in ('id','mode','route_ok','retrieval_ok','fact_signal','error','seconds')},ensure_ascii=False),flush=True)
    for split in ('development','heldout'):
        rows = [r for r in results if r['split']==split]
        print(split+': '+json.dumps({key:sum(bool(r.get(key)) for r in rows) for key in
            ('route_ok','retrieval_ok','fact_signal','citation_identity_ok')}|{'count':len(rows)}),flush=True)


if __name__=='__main__':
    sys.stdout.reconfigure(encoding='utf-8')
    parser=argparse.ArgumentParser()
    parser.add_argument('--url',default='http://127.0.0.1:11434')
    parser.add_argument('--model',default='qwen2.5:3b')
    parser.add_argument('--embedding',default='nomic-embed-text')
    parser.add_argument('--output',required=True)
    asyncio.run(main(parser.parse_args()))
