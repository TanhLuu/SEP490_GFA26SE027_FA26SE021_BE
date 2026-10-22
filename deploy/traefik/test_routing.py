import importlib.util
import json
from pathlib import Path
import tempfile
import unittest

spec=importlib.util.spec_from_file_location('routing',Path(__file__).with_name('routing.py'))
r=importlib.util.module_from_spec(spec);spec.loader.exec_module(r)


class RoutesTests(unittest.TestCase):
    def test_gradual_switch_and_failed_canary_restore_exact_previous_routes(self):
        with tempfile.TemporaryDirectory() as folder:
            path=Path(folder)/'routes.yml';r.atomic_write(path,self.config());old=path.read_bytes();weights=[]
            def delay(_):weights.append(json.loads(path.read_text())['http']['services']['gateway-active']['weighted']['services'][-1]['weight'])
            r.switch(path,'green','http://green','http://proxy','localhost',probe=lambda *a,**k:True,delay=delay,gradual=True)
            self.assertEqual(weights,[10,50])
            r.atomic_write(path,self.config())
            with self.assertRaises(ValueError):
                r.switch(path,'green','http://green','http://proxy','localhost',probe=lambda *a,**k:not k,delay=lambda _:None,gradual=True)
            self.assertEqual(path.read_bytes(),old)
    def config(self):return r.configuration('localhost','http://blue:8080','http://green:8080','http://web:5173')

    def test_api_prefixes_are_gateway_paths_and_host_is_preserved(self):
        value=self.config()['http']
        self.assertEqual(len(r.PREFIXES),8)
        for family in r.PREFIXES:self.assertIn(f'PathPrefix(`/{family}/`)',value['routers']['business-api']['rule'])
        self.assertIn('Host(`localhost`)',value['routers']['business-web']['rule'])
        self.assertTrue(value['services']['business-web']['loadBalancer']['passHostHeader'])
        self.assertNotIn('tls',value['routers']['business-api'])

    def test_invalid_origins_and_domains_are_rejected(self):
        for url in ('http://name:secret@host','http://host/path','http://host?x=1','file:///tmp/x'):
            with self.assertRaises(ValueError):r.origin(url)
        for host in ('localhost` || Host(`evil','*.localhost','-bad.localhost','a..localhost'):
            with self.assertRaises(ValueError):r.domain(host)
        with self.assertRaises(ValueError):r.configuration('localhost','http://a','http://b','http://c',tls=True)

    def test_wildcard_tls_is_explicit_and_dns_resolver_only(self):
        value=r.configuration('bizconnect.example','http://a','http://b','http://c',tls=True)
        self.assertEqual(value['http']['routers']['business-api']['tls']['domains'][0]['sans'],['*.bizconnect.example'])
        self.assertEqual(value['http']['routers']['business-web']['entryPoints'],['websecure'])

    def test_failed_candidate_does_not_mutate_route(self):
        with tempfile.TemporaryDirectory() as d:
            path=Path(d)/'routes.yml';r.atomic_write(path,self.config());old=path.read_bytes()
            with self.assertRaises(ValueError):r.switch(path,'green','http://green','http://proxy','tenant.localhost',probe=lambda *a,**k:False)
            self.assertEqual(old,path.read_bytes())

    def test_switch_is_confirmed_via_proxy(self):
        calls=[]
        def probe(*a,**k):calls.append((a,k));return True
        with tempfile.TemporaryDirectory() as d:
            path=Path(d)/'routes.yml';r.atomic_write(path,self.config())
            self.assertEqual(r.switch(path,'green','http://green','http://proxy','tenant.localhost',probe=probe),'green')
            value=json.loads(path.read_text())['http']
            self.assertEqual(value['services']['gateway-active']['weighted']['services'][0]['name'],'gateway-green')
            self.assertEqual(calls[-1][1],{'host':'tenant.localhost','slot':'green'})

    def test_failed_post_switch_probe_restores_previous_route(self):
        with tempfile.TemporaryDirectory() as d:
            path=Path(d)/'routes.yml';r.atomic_write(path,self.config());old=path.read_bytes()
            with self.assertRaises(ValueError):r.switch(path,'green','http://green','http://proxy','localhost',
                probe=lambda *a,**k:not k,delay=lambda _:None,wait=1)
            self.assertEqual(path.read_bytes(),old)

    def test_concurrent_switch_is_rejected(self):
        with tempfile.TemporaryDirectory() as d:
            path=Path(d)/'routes.yml';r.atomic_write(path,self.config())
            with r.exclusive(path):
                with self.assertRaises(ValueError):r.switch(path,'green','http://green','http://proxy','localhost')


if __name__=='__main__':unittest.main()
