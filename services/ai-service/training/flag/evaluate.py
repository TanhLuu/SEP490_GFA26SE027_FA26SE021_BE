"""Score a chat model on the held-out Flag set exactly as production calls it (same messages and JSON schema).

Usage: python -m training.flag.evaluate --data <dir>/eval.jsonl --model qwen2.5:3b --url http://127.0.0.1:11434
"""
import argparse
import json
import re
import statistics
import time
import urllib.request

from app.core.errors import ExecutionError
from app.features.engagement.member_assessment import MemberAssessmentOutputValidator, RESPONSE_SCHEMA

FORBIDDEN = re.compile(r'%|xác suất|nguy cơ|rời hiệp hội|điểm số|chấm điểm|\bLOW\b|\bHIGH\b|\brisk\b', re.I)


def call(url, model, messages, timeout):
    body = json.dumps({'model': model, 'messages': messages, 'temperature': 0, 'max_tokens': 512,
                       'response_format': {'type': 'json_schema',
                                           'json_schema': {'name': 'member_assessment', 'schema': RESPONSE_SCHEMA, 'strict': True}}},
                      ensure_ascii=False).encode('utf-8')
    request = urllib.request.Request(url.rstrip('/') + '/v1/chat/completions', data=body,
                                     headers={'Content-Type': 'application/json'})
    started = time.perf_counter()
    with urllib.request.urlopen(request, timeout=timeout) as response:
        content = json.loads(response.read())['choices'][0]['message']['content']
    return content, time.perf_counter() - started


def score(row, content):
    facts = row['facts']
    result = {'valid': False, 'attention_reason': None, 'renewal_action': None, 'forbidden': False, 'long_sentence': False}
    try:
        value = json.loads(MemberAssessmentOutputValidator(facts, 3000).validate(content))
    except (ExecutionError, ValueError):
        return result
    result['valid'] = True
    sentences = [s for item in value['observations'] + value.get('suggested_actions', []) for s in re.split(r'(?<=\.)\s+', item)]
    result['long_sentence'] = any(len(s.split()) > 25 for s in sentences)
    result['forbidden'] = any(FORBIDDEN.search(s) for s in sentences)
    classification = facts.get('model_classification') or {}
    if classification.get('result') == 'NEEDS_ATTENTION':
        reason_numbers = set(re.findall(r'\d+', classification['reasons'][0])) if classification['reasons'] else set()
        result['attention_reason'] = any('cần quan tâm' in o.lower() and (not reason_numbers or reason_numbers & set(re.findall(r'\d+', o)))
                                         for o in value['observations'])
        # Production asks for observations only (Insights' rules decide the actions), so this is scored only when answered.
        if 'suggested_actions' in value and classification['reasons'] and classification['reasons'][0].startswith('Kỳ hội viên kết thúc'):
            result['renewal_action'] = any('gia hạn' in a.lower() for a in value['suggested_actions'])
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--data', required=True)
    parser.add_argument('--model', required=True)
    parser.add_argument('--url', default='http://127.0.0.1:11434')
    parser.add_argument('--limit', type=int, default=200)
    parser.add_argument('--timeout', type=float, default=180)
    parser.add_argument('--out')
    args = parser.parse_args()
    rows = [json.loads(line) for line in open(args.data, encoding='utf-8')][:args.limit]
    scores, latencies, outputs = [], [], []
    for index, row in enumerate(rows, 1):
        try:
            content, seconds = call(args.url, args.model, row['messages'][:3], args.timeout)
        except Exception as error:  # noqa: BLE001 - a transport failure counts as an invalid answer.
            content, seconds = f'ERROR {type(error).__name__}: {error}', args.timeout
        scores.append(score(row, content))
        latencies.append(seconds)
        outputs.append({'index': index, 'output': content, **scores[-1]})
        if index % 20 == 0:
            print(f'{index}/{len(rows)} valid={sum(s["valid"] for s in scores)}', flush=True)

    def rate(key):
        values = [s[key] for s in scores if s[key] is not None]
        return round(sum(values) / len(values), 3) if values else None
    valid = [s for s in scores if s['valid']]
    summary = {'model': args.model, 'examples': len(scores),
               'valid_rate': rate('valid'),
               'attention_reason_rate': rate('attention_reason'),
               'renewal_action_rate': rate('renewal_action'),
               'forbidden_rate': round(sum(s['forbidden'] for s in valid) / max(1, len(valid)), 3),
               'long_sentence_rate': round(sum(s['long_sentence'] for s in valid) / max(1, len(valid)), 3),
               'latency_median_s': round(statistics.median(latencies), 2),
               'latency_p90_s': round(sorted(latencies)[int(0.9 * (len(latencies) - 1))], 2)}
    print(json.dumps(summary, ensure_ascii=False, indent=2))
    if args.out:
        with open(args.out, 'w', encoding='utf-8') as handle:
            json.dump({'summary': summary, 'outputs': outputs}, handle, ensure_ascii=False, indent=1)


if __name__ == '__main__':
    main()
