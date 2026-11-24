"""Generate Traefik file-provider routes and health-gated blue/green switches.

No container/database lifecycle operations. Only the generated route file changes.
JSON is valid YAML; a .yml filename is used for Traefik's file-provider watcher.
"""
from __future__ import annotations
import argparse
from contextlib import contextmanager
import json
import os
from pathlib import Path
import re
import tempfile
import time
from urllib.error import HTTPError, URLError
from urllib.parse import urlsplit
from urllib.request import HTTPRedirectHandler, ProxyHandler, Request, build_opener

PREFIXES = ('iam', 'platform-tenant', 'company-membership', 'community-event',
            'b2b-networking', 'billing-payment', 'notification', 'insights-audit')
SLOT_HEADER = 'X-BizConnect-Gateway-Slot'
# Server-mode blue/green: active.yml in the traefik-dynamic volume holds only the slot
# selection (weighted services + slot response headers); routes.yml keeps every router.
COMPONENTS = {
    'gateway': dict(service='gateway', prefix='gateway', header='X-BizConnect-Gateway-Slot',
                    probe_path='/health/ready'),
    'web': dict(service='business-web', prefix='web', header='X-BizConnect-Web-Slot',
                probe_path='/'),
}


def origin(value):
    parsed = urlsplit(value)
    if (parsed.scheme not in {'http', 'https'} or not parsed.hostname or parsed.username
            or parsed.password or parsed.query or parsed.fragment or parsed.path not in {'', '/'}):
        raise ValueError('Upstream must be an HTTP(S) origin without credentials or path.')
    try:
        parsed.port
    except ValueError:
        raise ValueError('Invalid upstream port.') from None
    return value.rstrip('/')


def domain(value):
    value = value.lower()
    if len(value) > 253 or any(not re.fullmatch(r'[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?', x)
                               for x in value.split('.')):
        raise ValueError('Invalid base domain.')
    return value


def configuration(base, blue, green, web, active='blue', tls=False):
    base = domain(base)
    if active not in {'blue', 'green'} or tls and (base == 'localhost' or base.endswith('.localhost')):
        raise ValueError('Invalid active slot or TLS domain.')
    host = f'(Host(`{base}`) || HostRegexp(`^[a-z0-9](?:[a-z0-9-]{{0,61}}[a-z0-9])?\\.{re.escape(base)}$`))'
    paths = ' || '.join(f'Path(`/{p}`) || PathPrefix(`/{p}/`)' for p in PREFIXES)
    paths += ' || Path(`/health/ready`)'
    entry = ['websecure'] if tls else ['web']
    routers = {
        'business-api': dict(rule=f'{host} && ({paths})', priority=100, entryPoints=entry,
            service='gateway-active', middlewares=['active-slot', 'private-paths']),
        'business-web': dict(rule=host, priority=10, entryPoints=entry, service='business-web'),
    }
    if tls:
        for router in routers.values():
            router['tls'] = dict(certResolver='dns', domains=[dict(main=base, sans=['*.'+base])])
    # Internal-route protection remains authoritative at Gateway. The middleware
    # removes spoofed forwarding values; Traefik sets its own forwarding headers.
    return {'http': {'routers': routers, 'services': {
        'gateway-blue': {'loadBalancer': {'servers': [{'url': origin(blue)}]}},
        'gateway-green': {'loadBalancer': {'servers': [{'url': origin(green)}]}},
        'gateway-active': {'weighted': {'services': [{'name': 'gateway-'+active, 'weight': 1}]}},
        'business-web': {'loadBalancer': {'passHostHeader': True, 'servers': [{'url': origin(web)}]}},
    }, 'middlewares': {
        'active-slot': {'headers': {'customResponseHeaders': {SLOT_HEADER: active}}},
        'private-paths': {'headers': {'customRequestHeaders': {
            'X-Forwarded-Tenant': '', 'X-Tenant-Id': '', 'X-Effective-Permissions': '', 'X-User-Role': ''}}},
    }}}


def atomic_write(path, value):
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    if path.suffix not in {'.yml', '.yaml'}:
        raise ValueError('The route file must use a YAML extension.')
    fd, temp = tempfile.mkstemp(prefix='.routes-', suffix='.tmp', dir=path.parent)
    try:
        with os.fdopen(fd, 'w', encoding='utf8') as output:
            json.dump(value, output, ensure_ascii=False, indent=2)
            output.flush()
            os.fsync(output.fileno())
        # Keep the previous mode/owner: the switch may run as root (helper container)
        # while Traefik reads the file as UID 65532; mkstemp would leave root-only 0600.
        try:
            stat = os.stat(path)
            os.chmod(temp, stat.st_mode & 0o777)
            if hasattr(os, 'chown'):
                os.chown(temp, stat.st_uid, stat.st_gid)
        except (FileNotFoundError, PermissionError, OSError):
            pass
        os.replace(temp, path)
    finally:
        if os.path.exists(temp):
            os.unlink(temp)


class NoRedirect(HTTPRedirectHandler):
    def redirect_request(self, *args):
        return None


def healthy(base, *, host=None, slot=None, timeout=3, path='/health/ready', header=SLOT_HEADER):
    headers = {'Cache-Control': 'no-cache'}
    if host:
        headers['Host'] = host
    try:
        with build_opener(ProxyHandler({}), NoRedirect()).open(
                Request(origin(base)+path, headers=headers), timeout=timeout) as response:
            return response.status == 200 and (slot is None or response.headers.get(header) == slot)
    except (OSError, ValueError, HTTPError, URLError):
        return False


@contextmanager
def exclusive(path):
    lock = Path(str(path)+'.switch.lock')
    try:
        stream = lock.open('x', encoding='utf8')
    except FileExistsError:
        raise ValueError('Another switch holds the route lock; inspect it before retrying.') from None
    try:
        with stream:
            stream.write(str(os.getpid()))
        yield
    finally:
        lock.unlink()


def switch(path, target, probe_url, proxy_url, host, *, probe=healthy, delay=time.sleep, wait=15, gradual=False):
    path = Path(path)
    if target not in {'blue', 'green'} or not 1 <= wait <= 60:
        raise ValueError('Invalid slot or switch deadline.')
    # Validate before attempting any network/file mutation. No redirect or insecure TLS.
    origin(probe_url); origin(proxy_url); domain(host)
    with exclusive(path):
        old = json.loads(path.read_text(encoding='utf8'))
        services = old['http']['services']
        current = services['gateway-active']['weighted']['services'][0]['name']
        if current not in {'gateway-blue', 'gateway-green'}:
            raise ValueError('Unrecognized current gateway slot.')
        if not all(probe(probe_url) for _ in range(3)):
            raise ValueError('Candidate health failed; active route was not changed.')
        updated = json.loads(json.dumps(old))
        updated['http']['services']['gateway-active']['weighted']['services'] = [
            {'name': 'gateway-'+target, 'weight': 1}]
        updated['http']['middlewares']['active-slot']['headers']['customResponseHeaders'][SLOT_HEADER] = target
        try:
            if gradual and current != 'gateway-'+target:
                for percent in (10, 50):
                    partial = json.loads(json.dumps(old))
                    partial['http']['services']['gateway-active']['weighted']['services'] = [
                        {'name': current, 'weight': 100-percent}, {'name': 'gateway-'+target, 'weight': percent}]
                    atomic_write(path, partial)
                    delay(5)
                    if not probe(probe_url) or not probe(proxy_url, host=host):
                        raise ValueError('Candidate or proxy failed during ramp; previous route restored.')
            atomic_write(path, updated)
            for _ in range(wait):
                if probe(proxy_url, host=host, slot=target):
                    return target
                delay(1)
            raise ValueError('Proxy did not confirm the new slot; previous route restored.')
        except BaseException:
            atomic_write(path, old)
            raise


def active_slot(path, component):
    """Read the slot that the given component ('gateway' or 'web') currently serves."""
    spec = COMPONENTS[component]
    data = json.loads(Path(path).read_text(encoding='utf8'))
    name = data['http']['services'][spec['service']]['weighted']['services'][0]['name']
    expected = {spec['prefix']+'-blue-slot': 'blue', spec['prefix']+'-green-slot': 'green'}
    if name not in expected:
        raise ValueError('Unrecognized active slot for '+component+'.')
    return expected[name]


def set_active(path, component, target, probe_url, proxy_url, host, *, probe=healthy, delay=time.sleep, wait=15):
    """Health-gated switch of one component's active slot in active.yml (server mode).

    Same safety rails as switch(): 3 successful candidate probes before any change,
    atomic replace, proxy confirmation, restore on any failure, and an exclusive lock.
    """
    path = Path(path)
    spec = COMPONENTS[component]
    if target not in {'blue', 'green'} or not 1 <= wait <= 60:
        raise ValueError('Invalid slot or switch deadline.')
    origin(probe_url); origin(proxy_url); domain(host)
    with exclusive(path):
        old = json.loads(path.read_text(encoding='utf8'))
        current = active_slot(path, component)
        if not all(probe(probe_url, path=spec['probe_path'], header=spec['header']) for _ in range(3)):
            raise ValueError('Candidate health failed; active route was not changed.')
        updated = json.loads(json.dumps(old))
        updated['http']['services'][spec['service']]['weighted']['services'] = [
            {'name': spec['prefix']+'-'+target+'-slot', 'weight': 1}]
        updated['http']['middlewares'][spec['prefix']+'-active-slot']['headers']['customResponseHeaders'][spec['header']] = target
        try:
            atomic_write(path, updated)
            for _ in range(wait):
                if probe(proxy_url, host=host, slot=target, path=spec['probe_path'], header=spec['header']):
                    return target
                delay(1)
            raise ValueError('Proxy did not confirm the new slot; previous route restored.')
        except BaseException:
            atomic_write(path, old)
            raise


def main():
    parser = argparse.ArgumentParser(description='Cấu hình Traefik và chuyển gateway sau kiểm tra health.')
    commands = parser.add_subparsers(dest='command', required=True)
    init = commands.add_parser('init')
    init.add_argument('--base-domain', default='localhost')
    for name in ('blue', 'green', 'web', 'output'):
        init.add_argument('--'+name, required=True)
    init.add_argument('--active', choices=('blue', 'green'), default='blue')
    init.add_argument('--tls', action='store_true')
    change = commands.add_parser('switch')
    change.add_argument('--gradual', action='store_true', help='Health-gated 10%, 50%, 100% traffic ramp.')
    for name in ('file', 'target', 'probe-url', 'proxy-url', 'host'):
        change.add_argument('--'+name, required=True)
    status = commands.add_parser('status', help='In slot đang hoạt động của gateway và web trong active.yml.')
    status.add_argument('--file', required=True)
    activate = commands.add_parser('set-active', help='Chuyển slot một thành phần trong active.yml sau kiểm tra health.')
    activate.add_argument('--component', choices=sorted(COMPONENTS), required=True)
    for name in ('file', 'target', 'probe-url', 'proxy-url', 'host'):
        activate.add_argument('--'+name, required=True)
    args = parser.parse_args()
    try:
        if args.command == 'init':
            if Path(args.output).exists():
                raise ValueError('Route file already exists; use switch for an existing deployment.')
            atomic_write(args.output, configuration(args.base_domain,args.blue,args.green,args.web,args.active,args.tls))
            print('Đã tạo cấu hình; chưa khởi chạy Traefik/container.')
        elif args.command == 'status':
            for component in sorted(COMPONENTS):
                print(component+'='+active_slot(args.file, component))
        elif args.command == 'set-active':
            set_active(args.file,args.component,args.target,args.probe_url,args.proxy_url,args.host)
            print('Đã chuyển '+args.component+' sau kiểm tra health và xác nhận qua proxy.')
        else:
            switch(args.file,args.target,args.probe_url,args.proxy_url,args.host,gradual=args.gradual)
            print('Đã chuyển gateway sau kiểm tra health và xác nhận qua proxy.')
    except (ValueError, OSError, KeyError, TypeError):
        parser.exit(1, 'Thao tác không hoàn tất. Kiểm tra cấu hình/health; không có thao tác container hoặc DB.\n')


if __name__ == '__main__':
    main()
