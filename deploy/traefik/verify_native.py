"""Exercise the real Traefik binary against temporary HTTP upstreams, no containers."""
import base64
import hashlib
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import json
import os
from pathlib import Path
import socket
import subprocess
import tempfile
import threading
import time
import unittest
from urllib.error import HTTPError
from urllib.request import ProxyHandler, Request, build_opener

from routing import atomic_write, configuration, switch


def port():
    with socket.socket() as sock:
        sock.bind(('127.0.0.1',0))
        return sock.getsockname()[1]


class Handler(BaseHTTPRequestHandler):
    def do_GET(self):
        if self.headers.get('Upgrade','').lower()=='websocket':
            accept=base64.b64encode(hashlib.sha1((self.headers['Sec-WebSocket-Key']+
                '258EAFA5-E914-47DA-95CA-C5AB0DC85B11').encode()).digest()).decode()
            self.send_response(101);self.send_header('Upgrade','websocket')
            self.send_header('Connection','Upgrade');self.send_header('Sec-WebSocket-Accept',accept)
            self.end_headers();return
        self.send_response(200)
        self.send_header('Content-Type','application/json');self.end_headers()
        self.wfile.write(json.dumps(dict(slot=self.server.slot,path=self.path,host=self.headers.get('Host'))).encode())
    def log_message(self,*args):pass


class NativeTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        binary=Path(os.environ['TRAEFIK_TEST_BINARY']).resolve(strict=True)
        cls.binary=binary
        cls.temp=tempfile.TemporaryDirectory();cls.folder=Path(cls.temp.name)
        cls.upstreams=[]
        for slot in ('blue','green','web'):
            server=ThreadingHTTPServer(('127.0.0.1',0),Handler);server.slot=slot
            threading.Thread(target=server.serve_forever,daemon=True).start();cls.upstreams.append(server)
        cls.listen=port();cls.proxy=f'http://127.0.0.1:{cls.listen}'
        cls.route=cls.folder/'dynamic'/'routes.yml'
        cls.addresses=[f'http://127.0.0.1:{s.server_port}' for s in cls.upstreams]
        atomic_write(cls.route,configuration('localhost',*cls.addresses))
        (cls.folder/'native.toml').write_text(
            '[entryPoints.web]\naddress="127.0.0.1:'+str(cls.listen)+'"\n'
            '[entryPoints.ping]\naddress="127.0.0.1:'+str(port())+'"\n[ping]\nentryPoint="ping"\n'
            '[providers]\nprovidersThrottleDuration="100ms"\n[providers.file]\nwatch=true\n'
            'directory='+json.dumps(cls.route.parent.as_posix())+'\n[log]\nlevel="ERROR"\n',encoding='utf8')
        cls.log=(cls.folder/'native.log').open('w',encoding='utf8')
        cls.process=subprocess.Popen([str(binary),'--configFile='+str(cls.folder/'native.toml')],
            stdout=cls.log,stderr=cls.log,creationflags=getattr(subprocess,'CREATE_NO_WINDOW',0))
        for _ in range(60):
            try:
                if cls.get('/health/ready')[0]==200:return
            except OSError:pass
            if cls.process.poll() is not None:raise RuntimeError('Traefik rejected native configuration.')
            time.sleep(.1)
        raise RuntimeError('Traefik readiness timeout.')

    @classmethod
    def get(cls,path,host='hbba.localhost'):
        try:
            with build_opener(ProxyHandler({})).open(Request(cls.proxy+path,headers={'Host':host}),timeout=2) as response:
                return response.status,json.loads(response.read()),dict(response.headers)
        except HTTPError as error:return error.code,None,dict(error.headers)

    @classmethod
    def tearDownClass(cls):
        cls.process.terminate();cls.process.wait(timeout=5);cls.log.close()
        for server in cls.upstreams:server.shutdown();server.server_close()
        cls.temp.cleanup()

    def test_01_subdomain_web_api_and_unknown_hosts(self):
        for host in ('localhost','hbba.localhost','hoi-2.localhost'):
            status,body,_=self.get('/business/home',host)
            self.assertEqual((status,body['slot'],body['host']),(200,'web',host))
            status,body,_=self.get('/company-membership/api/example',host)
            self.assertEqual((status,body['slot'],body['path']),(200,'blue','/company-membership/api/example'))
        for host in ('outside.example','nested.hbba.localhost','-bad.localhost','localhost.evil'):
            self.assertEqual(self.get('/',host)[0],404)

    def test_02_websocket_upgrade_reaches_gateway(self):
        with socket.create_connection(('127.0.0.1',self.listen),timeout=3) as sock:
            sock.sendall(b'GET /b2b-networking/hubs/messages HTTP/1.1\r\nHost: hbba.localhost\r\n'
                b'Connection: Upgrade\r\nUpgrade: websocket\r\nSec-WebSocket-Version: 13\r\n'
                b'Sec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==\r\n\r\n')
            self.assertIn(b'101 Switching Protocols',sock.recv(4096))

    def test_03_real_health_gated_switch_and_file_reload(self):
        self.assertEqual(switch(self.route,'green',self.addresses[1],self.proxy,'hbba.localhost',wait=10),'green')
        status,body,headers=self.get('/iam/api/example')
        self.assertEqual((status,body['slot']),(200,'green'))
        self.assertEqual(headers.get('X-Bizconnect-Gateway-Slot'),'green')

    def test_04_container_healthcheck_command_reads_ping_configuration(self):
        check=subprocess.run([str(self.binary),'healthcheck','--configFile='+str(self.folder/'native.toml'),'--ping','--ping.entrypoint=ping'],capture_output=True,text=True,timeout=5)
        self.assertEqual(check.returncode,0,'Traefik healthcheck command must succeed against configured ping entrypoint.')


if __name__=='__main__':unittest.main()
