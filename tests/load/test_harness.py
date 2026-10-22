"""Exercise the real k6 executable against an isolated fake HTTP server.

These tests verify the test scripts, never claim application performance.
"""
from http.server import BaseHTTPRequestHandler,ThreadingHTTPServer
import json
import os
from pathlib import Path
import subprocess
import tempfile
import threading
import unittest

TENANT='11111111-1111-4111-8111-111111111111'
COMPANY='22222222-2222-4222-8222-222222222222'
RESOURCE='33333333-3333-4333-8333-333333333333'


class HarnessTests(unittest.TestCase):
    def run_k6(self,*,bad_sse=False,production=False):
        binary=os.environ.get('K6_TEST_BINARY')
        self.assertTrue(binary and Path(binary).is_file(),'K6_TEST_BINARY must point to verified k6.')
        requests=[]
        class Handler(BaseHTTPRequestHandler):
            def log_message(self,*args):pass
            def respond(self,body,status=200,content_type='application/json'):
                raw=body.encode() if isinstance(body,str) else json.dumps(body).encode()
                self.send_response(status);self.send_header('Content-Type',content_type);self.send_header('Content-Length',str(len(raw)));self.end_headers();self.wfile.write(raw)
            def do_GET(self):
                requests.append(('GET',self.path))
                if self.path=='/health/ready':return self.respond('Healthy',content_type='text/plain')
                if self.path.endswith('/company-access'):return self.respond(dict(scopeType='COMPANY',scopeId=COMPANY,roles=[dict(code='BUSINESS_OWNER',type='SYSTEM')]))
                if self.headers.get('Authorization')!='Bearer fake-test-access':return self.respond({},401)
                return self.respond(dict(items=[]))
            def do_POST(self):
                requests.append(('POST',self.path))
                body=json.loads(self.rfile.read(int(self.headers.get('Content-Length','0'))) or '{}')
                if self.path.endswith('/auth/login'):
                    if body.get('email')!='load@example.invalid' or body.get('password')!='not-a-real-password':return self.respond({},401)
                    return self.respond(dict(accessToken='fake-test-access'))
                if self.headers.get('Authorization')!='Bearer fake-test-access':return self.respond({},401)
                if self.path.endswith('/auth/logout'):return self.respond('',204)
                if self.path.endswith('/conversations'):return self.respond(dict(conversationId=RESOURCE))
                if self.path.endswith('/messages/stream'):
                    event='event: error\ndata: {"code":"AI_ERROR"}\n\n' if bad_sse else 'event: done\ndata: {"content":"Câu trả lời kiểm thử","status":"COMPLETED"}\n\n'
                    return self.respond(event,content_type='text/event-stream')
                if self.path.endswith('/payment-intents'):return self.respond(dict(intent=dict(paymentIntentId=RESOURCE)))
                if self.path.endswith('/recommendations'):return self.respond(dict(items=[]))
                return self.respond({},404)
        server=ThreadingHTTPServer(('127.0.0.1',0),Handler)
        thread=threading.Thread(target=server.serve_forever,daemon=True);thread.start()
        try:
            with tempfile.TemporaryDirectory() as d:
                fixture=Path(d)/'fixture.json';report=Path(d)/'report.json'
                fixture.write_text(json.dumps(dict(testOnly=True,tenantId=TENANT,invoiceId=RESOURCE,needId=RESOURCE)))
                env=dict(os.environ,BIZCONNECT_ENVIRONMENT='Production' if production else 'Development',
                    LOAD_BASE_URL=f'http://127.0.0.1:{server.server_port}',LOAD_FIXTURE_FILE=str(fixture),
                    LOAD_EMAIL='load@example.invalid',LOAD_PASSWORD='not-a-real-password',LOAD_VUS='1',LOAD_DURATION='2s',LOAD_THINK_SECONDS='.2',
                    LOAD_PAYMENT='1',LOAD_AI='1',LOAD_MATCHING_AI='1',LOAD_AI_QUESTION='Câu hỏi kiểm thử',
                    LOAD_PAYMENT_PROVIDER_CONFIRMED='LOCAL_SIMULATOR',LOAD_VERIFICATION_KIND='SCRIPT_HARNESS_ONLY',LOAD_REPORT=str(report),
                    K6_NO_USAGE_REPORT='true',NO_COLOR='1')
                run=subprocess.run([binary,'run','--quiet','--no-color',str(Path(__file__).with_name('business.js'))],env=env,capture_output=True,text=True,encoding='utf8',timeout=60)
                logs=run.stdout+run.stderr
                for secret in ('not-a-real-password','fake-test-access'):self.assertNotIn(secret,logs,'Sensitive data leaked from harness.')
                result=json.loads(report.read_text(encoding='utf8')) if report.exists() else None
                return run.returncode,result,requests
        finally:server.shutdown();server.server_close();thread.join()

    def test_all_scenarios_and_aggregate_only_summary(self):
        code,report,requests=self.run_k6()
        self.assertEqual(code,0,'k6 harness scenarios must pass.')
        self.assertEqual(report['fixture_kind'],'SCRIPT_HARNESS_ONLY')
        for metric in ('feed_latency','b2b_latency','recommendations_latency','login_latency','ai_full_answer_latency','matching_ai_latency','payment_latency'):
            self.assertGreater(report['metrics'][metric]['values']['count'],0)
        serialized=json.dumps(report)
        self.assertNotIn('fake-test-access',serialized);self.assertNotIn('load@example.invalid',serialized)
        self.assertEqual(sum(path.endswith('/payment-intents') for method,path in requests),1)

    def test_sse_200_with_error_event_fails_threshold(self):
        code,report,_=self.run_k6(bad_sse=True)
        self.assertNotEqual(code,0)
        self.assertLess(report['metrics']['ai_success']['values']['rate'],1)

    def test_production_guard_blocks_before_http(self):
        code,report,requests=self.run_k6(production=True)
        self.assertNotEqual(code,0);self.assertIsNone(report);self.assertEqual(requests,[])


if __name__=='__main__':unittest.main()
