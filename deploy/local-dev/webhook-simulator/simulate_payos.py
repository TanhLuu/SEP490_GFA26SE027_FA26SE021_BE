"""Signed PayOS webhook simulator. Development + loopback only; never prints signed payloads."""
import argparse
import hashlib
import hmac
import json
import os
from pathlib import Path
from urllib.parse import urlsplit
import urllib.request


def canonical(data):
    if not isinstance(data,dict) or not all(isinstance(k,str) for k in data):raise ValueError('Object data required.')
    def value(v):
        if v is None or v in ('null','undefined'):return ''
        if isinstance(v,str):return v
        return json.dumps(v,sort_keys=isinstance(v,(dict,list)),ensure_ascii=False,separators=(',',':'),allow_nan=False)
    return '&'.join(k+'='+value(data[k]) for k in sorted(data))


def sign(data,key):
    if not key:raise ValueError('Checksum key required from environment.')
    return hmac.new(key.encode(),canonical(data).encode(),hashlib.sha256).hexdigest()


def destination(url):
    parsed=urlsplit(url)
    if (parsed.scheme!='http' or parsed.hostname not in {'localhost','127.0.0.1','::1'} or parsed.username or parsed.password or parsed.query or parsed.fragment
            or parsed.path not in {'/api/billing/payos/webhook','/billing-payment/api/billing/payos/webhook'}):
        raise ValueError('Only the exact loopback development webhook is allowed.')
    return url


def fixture_data(fixture,confirmation):
    if fixture.get('testOnly') is not True:raise ValueError('Explicit test-only fixture required.')
    data=fixture.get('data')
    if not isinstance(data,dict):raise ValueError('Missing webhook data.')
    order=data.get('orderCode');amount=data.get('amount')
    if (not isinstance(order,int) or isinstance(order,bool) or not 0<order<=9007199254740991 or str(order)!=confirmation
            or not isinstance(amount,int) or isinstance(amount,bool) or amount<=0):
        raise ValueError('Confirm the exact positive test order code and integer amount.')
    if data.get('code')!='00' or not isinstance(data.get('paymentLinkId'),str) or not data['paymentLinkId']:
        raise ValueError('Successful provider event needs code and paymentLinkId.')
    return data


class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self,*args,**kwargs):return None


def send(url,data,key,*,invalid=False):
    if os.environ.get('BIZCONNECT_ENVIRONMENT')!='Development':raise ValueError('Development environment required.')
    url=destination(url)
    signature=sign(data,key)
    if invalid:signature=('0' if signature[0]!='0' else '1')+signature[1:]
    body=json.dumps(dict(code='00',desc='success',success=True,data=data,signature=signature),ensure_ascii=False,separators=(',',':')).encode()
    request=urllib.request.Request(url,data=body,method='POST',headers={'Content-Type':'application/json'})
    # Do not honor system HTTP proxies for local traffic; never follow redirects with signed data.
    opener=urllib.request.build_opener(urllib.request.ProxyHandler({}),NoRedirect())
    try:
        with opener.open(request,timeout=30) as response:
            return response.status
    except urllib.error.HTTPError as error:return error.code


def successful_test(status,invalid=False):
    return status==401 if invalid else 200<=status<300


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--fixture',type=Path,required=True)
    parser.add_argument('--confirm-order-code',required=True)
    parser.add_argument('--url',required=True)
    parser.add_argument('--send',action='store_true')
    parser.add_argument('--invalid-signature',action='store_true')
    args=parser.parse_args()
    if os.environ.get('BIZCONNECT_ENVIRONMENT')!='Development':raise ValueError('Development environment required.')
    data=fixture_data(json.loads(args.fixture.read_text(encoding='utf-8-sig')),args.confirm_order_code)
    destination(args.url)
    if not args.send:
        print('Fixture hợp lệ. Chưa gửi webhook; không in payload/chữ ký.');return
    status=send(args.url,data,os.environ.get('PAYOS_SIMULATOR_CHECKSUM_KEY'),invalid=args.invalid_signature)
    print(json.dumps({'http_status':status,'invalid_signature_test':args.invalid_signature,'payment_verified':False}))
    # Unknown orders deliberately return 200 in Billing, even with a bad signature.
    # Settlement must be inspected via an authenticated payment status request.
    if not successful_test(status,args.invalid_signature):raise SystemExit(1)


if __name__=='__main__':
    try:main()
    except (OSError,ValueError,TypeError,KeyError):
        raise SystemExit('Không gửi được webhook dev; kiểm tra cấu hình. Không in khóa hoặc payload.') from None
