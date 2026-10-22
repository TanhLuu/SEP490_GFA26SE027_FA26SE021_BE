import hmac
import json
import os
from pathlib import Path
import subprocess
import tempfile
import threading
import unittest
from http.server import BaseHTTPRequestHandler,ThreadingHTTPServer
from unittest.mock import patch
from simulate_payos import canonical,sign,destination,fixture_data,send,successful_test


class Tests(unittest.TestCase):
    def test_canonical_nested_unicode_null_and_booleans(self):
        data={'z':[{'b':True,'a':'Việt Nam'}],'n':None,'b':'undefined','a':15}
        self.assertEqual(canonical(data),'a=15&b=&n=&z=[{"a":"Việt Nam","b":true}]')

    def test_destination_rejects_remote_credentials_path_and_redirect_query(self):
        for url in ('https://payos.vn/api/billing/payos/webhook','http://example.com/api/billing/payos/webhook',
            'http://localhost/anything','http://user@localhost/api/billing/payos/webhook','http://localhost/api/billing/payos/webhook?x=1'):
            with self.assertRaises(ValueError):destination(url)

    def test_fixture_requires_test_only_and_exact_confirmation(self):
        fixture={'testOnly':True,'data':{'orderCode':123,'amount':1000,'code':'00','paymentLinkId':'test-link'}}
        self.assertEqual(fixture_data(fixture,'123')['amount'],1000)
        with self.assertRaises(ValueError):fixture_data(fixture,'124')
        fixture['testOnly']=False
        with self.assertRaises(ValueError):fixture_data(fixture,'123')

    def test_non_development_never_sends(self):
        with patch.dict(os.environ,{'BIZCONNECT_ENVIRONMENT':'Production'}):
            with self.assertRaises(ValueError):send('http://localhost/api/billing/payos/webhook',{},'test-only')

    def test_unknown_order_200_cannot_pass_negative_signature_test(self):
        self.assertFalse(successful_test(200,invalid=True))
        self.assertTrue(successful_test(401,invalid=True))
        self.assertFalse(successful_test(503))

    def test_live_transport_valid_and_corrupt_signatures(self):
        key='unit-test-key-only';accepted=[]
        class Handler(BaseHTTPRequestHandler):
            def log_message(self,*args):pass
            def do_POST(self):
                payload=json.loads(self.rfile.read(int(self.headers['Content-Length'])))
                valid=hmac.compare_digest(payload['signature'],sign(payload['data'],key));accepted.append(valid)
                self.send_response(200 if valid else 401);self.end_headers()
        server=ThreadingHTTPServer(('127.0.0.1',0),Handler)
        thread=threading.Thread(target=server.serve_forever,daemon=True);thread.start()
        try:
            with patch.dict(os.environ,{'BIZCONNECT_ENVIRONMENT':'Development'}):
                url=f'http://127.0.0.1:{server.server_port}/api/billing/payos/webhook'
                self.assertEqual(send(url,{'orderCode':123,'amount':1000},key),200)
                self.assertEqual(send(url,{'orderCode':123,'amount':1000},key,invalid=True),401)
            self.assertEqual(accepted,[True,False])
        finally:server.shutdown();server.server_close();thread.join()

    def test_signature_parity_with_actual_billing_csharp_protocol(self):
        root=Path(__file__).resolve().parents[3]
        protocol=root/'services/billing-payment-service/src/BizConnect.BillingPayment.Infrastructure/Payments/PayOsProtocol.cs'
        with tempfile.TemporaryDirectory() as d:
            folder=Path(d)
            (folder/'Protocol.cs').write_text(protocol.read_text(encoding='utf8'),encoding='utf8')
            (folder/'Parity.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable><TreatWarningsAsErrors>true</TreatWarningsAsErrors></PropertyGroup></Project>')
            (folder/'Program.cs').write_text('''using System.Text.Json;
using BizConnect.BillingPayment.Infrastructure.Payments;
using var input=JsonDocument.Parse(Console.ReadLine()!);
Console.Write(PayOsProtocol.Sign(PayOsProtocol.DataInput(input.RootElement.GetProperty("data")),input.RootElement.GetProperty("key").GetString()!));
namespace BizConnect.BillingPayment.Application.Payments {
public record PayOsDestination(Uri CancelUrl,Uri ReturnUrl);
public record PayOsOrder(long Amount,string Description,long OrderCode);
}''')
            built=subprocess.run(['dotnet','build',str(folder/'Parity.csproj'),'-v','quiet'],capture_output=True,text=True,timeout=120)
            self.assertEqual(built.returncode,0,'Protocol parity harness must compile.')
            data={'amount':1000,'orderCode':123,'description':'Phí mô phỏng','optional':None,'nested':[{'b':True,'a':2}]}
            result=subprocess.run(['dotnet',str(folder/'bin/Debug/net8.0/Parity.dll')],input=json.dumps({'data':data,'key':'test-only'})+'\n',capture_output=True,text=True,encoding='utf8',timeout=30)
            self.assertEqual(result.returncode,0)
            self.assertTrue(hmac.compare_digest(result.stdout,sign(data,'test-only')),'Signature parity failed; no digest logged.')


if __name__=='__main__':unittest.main()
