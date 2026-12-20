"""B2B partner matching benchmark: the AI Service's matching steps and B2B's own code on fixed cases.

AI side (this process, application functions): B2B projection text -> normalization -> category admission -> keyword
relevance (PostgreSQL ts_rank_cd, computed on literals, no table read) -> embeddings and cosine -> combined score and
threshold -> product verification with the live chat model -> best unit per company and ranking.
B2B side (b2b/ console, application code): projection text, trade conditions, basic ranking, response validation with
the displayed order and the supply plan.

Two rankings are validated by B2B for each subject:
  pipeline  what the AI Service would return;
  oracle    every expected match (Y/P) accepted with its real relevance score, ties ordered against the order goals,
            so the displayed order is measured independently of product verification.
No application data is read or written: no tenant, candidate, quota or execution journal.
"""
import argparse
import asyncio
import json
import math
import os
import subprocess
import sys
import time
import uuid
from datetime import datetime
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
sys.path.insert(0, str(ROOT / 'services/ai-service'))
sys.path.insert(0, str(HERE))

import asyncpg  # noqa: E402

import cases  # noqa: E402
import cases_extended  # noqa: E402
import cases_hard  # noqa: E402
from app.core.config import Settings  # noqa: E402
from app.features.execution.langchain_adapters import LangChainOpenAiTransport  # noqa: E402
from app.features.execution.schemas import Message  # noqa: E402
from app.features.knowledge.postgres_context_retriever import lexical_expression  # noqa: E402
from app.features.matching.match_units import complement, fragments  # noqa: E402
from app.features.matching.matching_service import (MatchingService, category_score, combined_score,  # noqa: E402
    meets_minimum, query_vector)
from app.features.matching.matching_validation import normalize_match_text  # noqa: E402
from app.features.matching.product_relevance import (ProductFitValidator, category_compatible, fitted,  # noqa: E402
    other_category, product_fit_request, product_label, rule_verdict, trade_pair)
from app.features.matching.schemas import MatchRequest, PreparedMatch  # noqa: E402
from app.providers.model_selector import SelectedModel  # noqa: E402

NAMESPACE = uuid.UUID('5d0c4f53-8f0e-4b5e-9c8c-2f1d6a3b7e10')
TENANT = uuid.uuid5(NAMESPACE, 'tenant')
TOP_K = 20  # B2B stores up to MatchingLimits.MaxTopK partners per post


def uid(*parts):
    return str(uuid.uuid5(NAMESPACE, ':'.join(parts)))


def case_file(extended=False, hard=False):
    """Cases with stable identities, in the form the B2B console reads (cases.py, plus cases_extended.py and
    cases_hard.py if asked)."""
    subjects = []
    for s in cases.SUBJECTS + (cases_extended.SUBJECTS if extended else []) + (cases_hard.SUBJECTS if hard else []):
        post = {**s['post'], 'id': 'SUBJECT', 'post_id': uid(s['key'], 'subject'), 'company_id': uid(s['key'], 'owner')}
        candidates = [{**c, 'post_id': uid(s['key'], c['id'], 'post'), 'company_id': uid(s['key'], c['id'], 'company')}
                      for c in s['candidates']]
        subjects.append({**s, 'post': post, 'candidates': candidates})
    return dict(tenant_id=str(TENANT), units={**cases.UNITS, **(cases_extended.UNITS if extended else {}),
        **(cases_hard.UNITS if hard else {})}, subjects=subjects)


def b2b(*args):
    command = ['dotnet', 'run', '--project', str(HERE / 'b2b'), '-c', 'Release', '--', *map(str, args)]
    done = subprocess.run(command, capture_output=True, text=True, encoding='utf-8', errors='replace')
    if done.returncode:
        sys.exit('B2B benchmark console failed:\n' + done.stdout[-3000:] + done.stderr[-3000:])


def unit_vector(vector):
    norm = math.sqrt(sum(x * x for x in vector))
    return [x / norm for x in vector]


def database_url(settings):
    """PostgreSQL only evaluates ts_rank_cd on literals; the AI Service's connection, else the local-dev configuration."""
    if settings.connection_string is not None:
        value = settings.connection_string.get_secret_value()
    else:
        path = Path(os.environ.get('LOCALAPPDATA', '')) / 'BizConnect/DevelopmentInfrastructure/ai.environment.json'
        if not path.is_file():
            sys.exit('Set ConnectionStrings__DefaultConnection (any PostgreSQL database; nothing is read or written).')
        value = json.loads(path.read_text(encoding='utf-8'))['ConnectionStrings__DefaultConnection']
    return value.replace('postgresql+asyncpg://', 'postgresql://')


def auc(positive, negative):
    pairs = [(p > n) + 0.5 * (p == n) for p in positive for n in negative]
    return sum(pairs) / len(pairs) if pairs else None


class AiSide:
    def __init__(self, args, settings):
        self.settings = settings
        self.transport = LangChainOpenAiTransport(settings)
        self.chat = SelectedModel(uuid.uuid4(), uuid.uuid4(), args.model, args.url, 128, temperature=0, server_slots=1)
        self.embedding = SelectedModel(uuid.uuid4(), uuid.uuid4(), args.embedding, args.url, None, model_kind='EMBEDDING', server_slots=1)
        self.llm_seconds, self.embed_seconds, self.decisions = [], 0.0, {}

    async def embed(self, texts):
        started = time.monotonic()
        vectors = []
        for start in range(0, len(texts), 31):
            result = await self.transport.complete(self.embedding, tuple(Message(role='user', content=t) for t in texts[start:start + 31]))
            vectors += json.loads(result.content)
        self.embed_seconds += time.monotonic() - started
        return vectors

    async def product_fit(self, buy, sell):
        if (buy, sell) not in self.decisions:
            validator = ProductFitValidator()
            started = time.monotonic()
            result = await self.transport.complete(self.chat, product_fit_request(buy, sell), response_schema=validator.schema)
            self.llm_seconds.append(time.monotonic() - started)
            self.decisions[buy, sell] = json.loads(validator.validate(result.content))['fit']
        return self.decisions[buy, sell]

    async def rank(self, subject, projected, connection):
        """One subject through the AI Service matching steps; returns per-candidate details and both rankings."""
        post, settings = subject['post'], self.settings
        query = normalize_match_text(projected['query'], settings)
        request = MatchRequest(owner_company_id=uuid.UUID(post['company_id']), tenant_id=TENANT, subject_type='NEED',
            external_subject_id=post['post_id'], subject_version='1', query_text=query, top_k=TOP_K, candidate_id_prefix='b2b:',
            subject_direction=post['direction'], category_code=post['cat'], parent_category_code=post['parent'])
        prepared = PreparedMatch(request, query, TOP_K)
        opposite = complement(post['direction'])
        units = []
        for c in subject['candidates']:
            if c['direction'] != opposite:
                continue
            content = normalize_match_text(projected['candidates'][c['id']]['text'], settings, profile=True)
            for index, fragment in enumerate(fragments(content)):
                units.append(dict(case=c, unit_id=uuid.uuid5(NAMESPACE, c['post_id'] + f':{index}'), content=fragment))
        query_vec = query_vector(await self.embed(list(fragments(query))))
        query_norm = math.sqrt(sum(x * x for x in query_vec))
        for unit, vector in zip(units, await self.embed([u['content'] for u in units]), strict=True):
            unit['cosine'] = sum(a * b for a, b in zip(unit_vector(vector), query_vec)) / query_norm
        # Keyword relevance on the subject's product label, as MatchingService.lexical does for directed requests.
        expression = lexical_expression(product_label(query))
        for unit in units:
            unit['keyword'] = float(await connection.fetchval(
                "select ts_rank_cd(to_tsvector('simple'::regconfig, $1), to_tsquery('simple'::regconfig, $2))",
                unit['content'], expression)) if expression else 0.0
        # Category admission mirrors MatchingService.unit_filters (category_compatible applies the same rule in Python).
        for unit in units:
            c = unit['case']
            unit['admitted'] = category_compatible(request, c['cat'], c['parent'])
        top = max([u['keyword'] for u in units if u['admitted'] and u['keyword'] > 0], default=0.0) or 1.0
        rows = []
        for unit in units:
            c = unit['case']
            unit['score'] = combined_score(unit['cosine'], unit['keyword'] if unit['admitted'] else 0.0, top)
            unit['final'] = category_score(unit['score'], request, c['cat'], c['parent'])
            unit['fit'] = None
            if not unit['admitted']:
                unit['stage'] = 'category'
            elif not meets_minimum(unit['final'], settings.match_semantic_min_score):
                unit['stage'] = 'threshold'
            else:
                pair = trade_pair(post['direction'], query, unit['content'])
                rule = rule_verdict(*pair, other_category(request, c['cat'])) if pair[0] and pair[1] else 'empty'
                unit['fit'] = rule and 'DIFFERENT' or await self.product_fit(*pair)
                row = fitted(dict(score=unit['score']), unit['fit'])
                if rule:
                    unit['stage'] = rule + '-rule'
                elif row is None:
                    unit['stage'] = 'llm'
                else:
                    unit['stage'] = None
                    rows.append(dict(candidate_id=uuid.UUID(c['company_id']), external_candidate_id='b2b:' + c['company_id'],
                        candidate_type='COMPANY', source_version='1', display_name=c['id'], profile_sha256='0' * 64,
                        score=row['score'], category_code=c['cat'], parent_category_code=c['parent'], unit_id=unit['unit_id'],
                        matched_post_id=c['post_id'], matched_post_version=1))
        ranked = MatchingService(None, settings).best(rows, prepared, settings.match_semantic_min_score)
        pipeline = [dict(id=r.display_name, rank=r.rank, score=r.score) for r in ranked]
        # Oracle: expected matches accepted; equal scores put the "worse" side of an order goal first.
        worse = {w for _, w, _ in subject['order_goals']}
        best_unit = {}
        for unit in units:
            key = unit['case']['id']
            if key not in best_unit or unit['final'] > best_unit[key]['final']:
                best_unit[key] = unit
        expected = [u for u in best_unit.values() if u['case']['expect'] in ('Y', 'P')]
        expected.sort(key=lambda u: (-u['final'], u['case']['id'] not in worse, u['case']['id']))
        oracle = [dict(id=u['case']['id'], rank=i, score=u['final']) for i, u in enumerate(expected[:TOP_K], 1)]
        details = {key: dict(cosine=u['cosine'], keyword=u['keyword'], final=u['final'], stage=u['stage'], fit=u['fit'])
                   for key, u in best_unit.items()}
        return details, dict(pipeline=pipeline, oracle=oracle)


def evaluate(subject, projected, details, rankings, validated):
    """Per-candidate outcome and the subject's metrics."""
    shown = {item['id']: item for item in validated['pipeline']['items']}
    ranked = {item['id'] for item in rankings['pipeline']}
    oracle = {item['id']: item for item in validated['oracle']['items']}
    basic = {item['id']: item for item in projected['basic']}
    rows, counts = [], dict(ai=dict(TP=0, FN=0, FP=0, TN=0, P_kept=0, P=0), basic=dict(TP=0, FN=0, FP=0, TN=0, P_kept=0, P=0),
                            conditions=dict(ok=0, total=0), saturated=0, admitted=0)
    for c in subject['candidates']:
        d = details[c['id']]
        # Verified but past the top-k of the AI response: a product decision of "keep", the list was just full.
        stage = 'shown' if c['id'] in shown else d['stage'] or ('b2b-validation' if c['id'] in ranked else 'top-k')
        for side, kept in (('ai', stage in ('shown', 'top-k')), ('basic', c['id'] in basic)):
            m = counts[side]
            if c['expect'] == 'P':
                m['P'] += 1
                m['P_kept'] += kept
            else:
                m[('TP' if kept else 'FN') if c['expect'] == 'Y' else ('FP' if kept else 'TN')] += 1
        actual = {x['code']: x['status'] for x in projected['candidates'][c['id']]['conditions']}
        wrong = {}
        for code, status in (c['conditions'] or {}).items():
            counts['conditions']['total'] += 1
            if actual.get(code) == status:
                counts['conditions']['ok'] += 1
            else:
                wrong[code] = f"{actual.get(code, '-')} (kỳ vọng {status})"
        if d['stage'] != 'category':
            counts['admitted'] += 1
            counts['saturated'] += d['final'] >= 0.9999
        rows.append(dict(id=c['id'], group=c['group'], expect=c['expect'], note=c['note'], cosine=round(d['cosine'], 3),
            keyword=round(d['keyword'], 3), final=round(d['final'], 4), fit=d['fit'], outcome=stage, rank=shown.get(c['id'], {}).get('rank'),
            basic_rank=basic.get(c['id'], {}).get('rank'), conditions=actual, condition_errors=wrong))
    goals = []
    for better, worse, reason in subject['order_goals']:
        b, w = oracle.get(better), oracle.get(worse)
        verdict = 'thiếu' if b is None or w is None else ('đạt' if b['rank'] < w['rank'] else 'không đạt')
        goals.append(dict(better=better, worse=worse, reason=reason, verdict=verdict,
                          ranks=[b and b['rank'], w and w['rank']], scores=[b and round(b['score'], 4), w and round(w['score'], 4)]))
    finals = {c['id']: details[c['id']]['final'] for c in subject['candidates']}
    separation = auc([finals[c['id']] for c in subject['candidates'] if c['expect'] == 'Y'],
                     [finals[c['id']] for c in subject['candidates'] if c['expect'] == 'N'])
    return dict(rows=rows, counts=counts, goals=goals, separation_auc=separation,
                supply_plan=validated['oracle']['supply_plan'], pipeline_supply_plan=validated['pipeline']['supply_plan'])


def rates(m):
    found, wanted = m['TP'], m['TP'] + m['FN']
    precision = m['TP'] / (m['TP'] + m['FP']) if m['TP'] + m['FP'] else None
    return precision, (found / wanted if wanted else None), (m['TP'] + m['TN']) / max(1, m['TP'] + m['TN'] + m['FP'] + m['FN'])


def pct(value):
    return '—' if value is None else f'{100 * value:.0f}%'


def report(results, summary, previous=None):
    for key, r in results.items():
        print(f"\n=== {r['name']} ===")
        print(f"{'Mã':4} {'KV':2} {'cos':>5} {'từkhóa':>6} {'điểm':>6}  {'Kết quả AI':<16} {'Dự phòng':<8} Tình huống")
        for row in r['rows']:
            outcome = {'shown': f"hạng {row['rank']}", 'top-k': f'ngoài top {TOP_K}'}.get(row['outcome'], 'loại: ' + row['outcome'])
            if row['outcome'] in ('shown', 'top-k') and row.get('fit') == 'PARTIAL':
                outcome += ' (gần)'
            mark = '' if row['expect'] == 'P' else ('✓' if (row['outcome'] in ('shown', 'top-k')) == (row['expect'] == 'Y') else '✗')
            fallback = f"hạng {row['basic_rank']}" if row['basic_rank'] else '-'
            print(f"{row['id']:4} {row['expect']:2} {row['cosine']:5.3f} {row['keyword']:6.2f} {row['final']:6.3f}  "
                  f"{mark} {outcome:<14} {fallback:<8} {row['note']}")
            for code, error in row['condition_errors'].items():
                print(f"{'':6}điều kiện {code}: {error}")
        for g in r['goals']:
            print(f"  Thứ tự [{g['verdict']}] {g['better']} trên {g['worse']}: {g['reason']} (hạng {g['ranks']}, điểm {g['scores']})")
        plan = r['supply_plan']
        if plan:
            print(f"  Kế hoạch nguồn cung (oracle): {plan['Mode']} {plan['Status']} {plan['CoveragePercent']}%, "
                  f"{len(plan['Parts'])} phần, {plan['SufficientPartnerCount']} đối tác đủ một mình")
    print('\n=== TỔNG HỢP ===')
    for side, label in (('ai', 'AI matching'), ('basic', 'Dự phòng (không AI)')):
        m = summary[side]
        precision, recall, accuracy = rates(m)
        print(f"{label:20} đúng {pct(accuracy)} | chính xác {pct(precision)} | tìm được {m['TP']}/{m['TP'] + m['FN']} bài đúng ({pct(recall)}) | "
              f"gợi ý sai {m['FP']} | 'gần khớp' được giữ {m['P_kept']}/{m['P']}")
    c = summary['conditions']
    print(f"{'Điều kiện giao dịch':20} đúng {c['ok']}/{c['total']}")
    g = summary['goals']
    print(f"{'Mục tiêu thứ tự':20} đạt {g['đạt']}/{sum(g.values())}")
    print(f"{'Điểm chạm trần 1,0':20} {summary['saturated']}/{summary['admitted']} bài qua lọc danh mục")
    separation = summary['separation_auc']
    print(f"{'Tách bài đúng/sai':20} AUC {'—' if separation is None else f'{separation:.2f}'} (1,0 = điểm luôn cao hơn ở bài đúng)")
    print(f"{'Thời gian':20} embedding {summary['embed_seconds']:.1f}s, LLM {summary['llm_calls']} lần, trung bình {summary['llm_avg_seconds']:.2f}s")
    if previous:
        print('\n=== SO VỚI LẦN TRƯỚC ===')
        old = {(k, row['id']): row for k, r in previous['results'].items() for row in r['rows']}
        changed = 0
        for key, r in results.items():
            for row in r['rows']:
                before = old.get((key, row['id']))
                if before and (before['outcome'] in ('shown', 'top-k')) != (row['outcome'] in ('shown', 'top-k')):
                    changed += 1
                    print(f"  {row['id']} ({row['expect']}): {before['outcome']} -> {row['outcome']} | {row['note']}")
        for side in ('ai', 'basic'):
            p0, r0, a0 = rates(previous['summary'][side])
            p1, r1, a1 = rates(summary[side])
            print(f"  {side}: đúng {pct(a0)} -> {pct(a1)}, tìm được {pct(r0)} -> {pct(r1)}, chính xác {pct(p0)} -> {pct(p1)}")
        if not changed:
            print('  Không có bài nào đổi kết quả giữ/loại.')


async def main(args):
    output = Path(args.output or ROOT / '.local/matching-benchmark' / f"result-{datetime.now():%Y%m%d-%H%M%S}.json")
    output.parent.mkdir(parents=True, exist_ok=True)
    work = output.with_suffix('')
    cases_path, projected_path = Path(f'{work}.cases.json'), Path(f'{work}.projected.json')
    rankings_path, validated_path = Path(f'{work}.rankings.json'), Path(f'{work}.validated.json')
    case_set = case_file(args.extended, args.hard)
    cases_path.write_text(json.dumps(case_set, ensure_ascii=False, indent=1), encoding='utf-8')
    b2b('project', cases_path, projected_path)
    projected = json.loads(projected_path.read_text(encoding='utf-8'))
    settings = Settings()
    ai = AiSide(args, settings)
    connection = await asyncpg.connect(database_url(settings))
    details, rankings = {}, {}
    try:
        for s in case_set['subjects']:
            details[s['key']], rankings[s['key']] = await ai.rank(s, projected[s['key']], connection)
    finally:
        await connection.close()
    rankings_path.write_text(json.dumps(rankings, ensure_ascii=False, indent=1), encoding='utf-8')
    b2b('evaluate', cases_path, rankings_path, validated_path)
    validated = json.loads(validated_path.read_text(encoding='utf-8'))
    results, summary = {}, dict(ai=dict(TP=0, FN=0, FP=0, TN=0, P_kept=0, P=0), basic=dict(TP=0, FN=0, FP=0, TN=0, P_kept=0, P=0),
                                conditions=dict(ok=0, total=0), goals={'đạt': 0, 'không đạt': 0, 'thiếu': 0}, saturated=0, admitted=0)
    positives, negatives = [], []
    for s in case_set['subjects']:
        r = evaluate(s, projected[s['key']], details[s['key']], rankings[s['key']], validated[s['key']])
        results[s['key']] = dict(name=s['name'], **r)
        for side in ('ai', 'basic'):
            for k, v in r['counts'][side].items():
                summary[side][k] += v
        for k in ('ok', 'total'):
            summary['conditions'][k] += r['counts']['conditions'][k]
        for g in r['goals']:
            summary['goals'][g['verdict']] += 1
        summary['saturated'] += r['counts']['saturated']
        summary['admitted'] += r['counts']['admitted']
        positives += [row['final'] for row in r['rows'] if row['expect'] == 'Y']
        negatives += [row['final'] for row in r['rows'] if row['expect'] == 'N']
    summary.update(separation_auc=auc(positives, negatives), embed_seconds=ai.embed_seconds, llm_calls=len(ai.llm_seconds),
                   llm_avg_seconds=sum(ai.llm_seconds) / max(1, len(ai.llm_seconds)))
    previous = json.loads(Path(args.compare).read_text(encoding='utf-8')) if args.compare else None
    report(results, summary, previous)
    output.write_text(json.dumps(dict(created_at=datetime.now().isoformat(timespec='seconds'), model=args.model,
        embedding=args.embedding, results=results, summary=summary), ensure_ascii=False, indent=1, default=str), encoding='utf-8')
    for path in (cases_path, projected_path, rankings_path, validated_path):
        path.unlink()
    print(f'\nKết quả: {output}')


if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8')
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument('--url', default='http://127.0.0.1:11434/v1', help='OpenAI-compatible model server')
    parser.add_argument('--model', default='qwen2.5:3b', help='chat model used for product verification')
    parser.add_argument('--embedding', default='nomic-embed-text', help='embedding model')
    parser.add_argument('--output', help='result JSON (default .local/matching-benchmark/result-<time>.json)')
    parser.add_argument('--compare', help='earlier result JSON to compare with')
    parser.add_argument('--extended', action='store_true', help='add the eight industries of cases_extended.py (203 cases)')
    parser.add_argument('--hard', action='store_true', help='add the misleading posts of cases_hard.py')
    asyncio.run(main(parser.parse_args()))
