"""Fetch the official grafana/k6 image through host HTTPS when Docker daemon registry auth fails.

Verifies manifest/blob digests internally; never prints registry tokens or digests.
Does not start a container or modify application data.
"""
import argparse
import gzip
import hashlib
import io
import json
from pathlib import Path
import re
import subprocess
import tarfile
import time
from urllib.error import URLError
from urllib.request import HTTPRedirectHandler, Request, build_opener


class PublicBlobRedirect(HTTPRedirectHandler):
    def redirect_request(self, request, fp, code, msg, headers, newurl):
        if not newurl.startswith('https://'): raise RuntimeError('Non-HTTPS registry redirect refused.')
        redirected = super().redirect_request(request, fp, code, msg, headers, newurl)
        if redirected is not None: redirected.remove_header('Authorization')
        return redirected


def verified(data, digest):
    if not re.fullmatch(r'sha256:[0-9a-f]{64}', digest) or hashlib.sha256(data).hexdigest() != digest[7:]:
        raise RuntimeError('Official image integrity verification failed.')
    return data


def main(version, output):
    if not re.fullmatch(r'[0-9]+\.[0-9]+\.[0-9]+', version): raise ValueError('Explicit release version required.')
    output.mkdir(parents=True, exist_ok=True)
    opener = build_opener(PublicBlobRedirect())
    opener.addheaders = [('User-Agent', 'Docker-Client/28.0')]
    def read(request):
        for attempt in range(4):
            try:
                with opener.open(request, timeout=120) as response: return response.read()
            except URLError:
                if attempt == 3: raise
                time.sleep(2)
    token = json.loads(read('https://auth.docker.io/token?service=registry.docker.io&scope=repository:grafana/k6:pull'))['token']
    def get(path, digest=None):
        request = Request('https://registry-1.docker.io/v2/grafana/k6/' + path,
            headers={'Authorization': 'Bearer ' + token, 'Accept': 'application/vnd.oci.image.index.v1+json, application/vnd.oci.image.manifest.v1+json, application/vnd.docker.distribution.manifest.list.v2+json, application/vnd.docker.distribution.manifest.v2+json'})
        value = read(request)
        return verified(value, digest) if digest else value
    index = json.loads(get('manifests/' + version))
    if 'manifests' in index:
        selected = next(row for row in index['manifests'] if row.get('platform', {}).get('os') == 'linux' and row['platform'].get('architecture') == 'amd64')
        manifest = json.loads(get('manifests/' + selected['digest'], selected['digest']))
    else: manifest = index
    config = get('blobs/' + manifest['config']['digest'], manifest['config']['digest'])
    metadata = json.loads(config)
    if metadata.get('os') != 'linux' or metadata.get('architecture') != 'amd64': raise RuntimeError('Unexpected image platform.')
    archive_path = output / 'grafana-k6-official.tar'
    if archive_path.exists(): raise RuntimeError('Existing image archive preserved; choose a fresh output directory.')
    def add(archive, name, data):
        entry = tarfile.TarInfo(name); entry.size = len(data); entry.mode = 0o600
        archive.addfile(entry, io.BytesIO(data))
    layers = []
    with tarfile.open(archive_path, 'w') as archive:
        add(archive, 'config.json', config)
        for position, layer in enumerate(manifest['layers']):
            compressed = get('blobs/' + layer['digest'], layer['digest'])
            content = gzip.decompress(compressed) if compressed[:2] == b'\x1f\x8b' else compressed
            verified(content, metadata['rootfs']['diff_ids'][position])
            name = f'layer-{position}/layer.tar'; add(archive, name, content); layers.append(name)
        add(archive, 'manifest.json', json.dumps([{'Config': 'config.json', 'RepoTags': ['grafana/k6:' + version], 'Layers': layers}]).encode())
    result = subprocess.run(['docker', 'load', '--input', str(archive_path)], capture_output=True)
    if result.returncode: raise RuntimeError('Official image import failed; raw daemon output withheld.')
    report = dict(image='grafana/k6:' + version, platform='linux/amd64', official_registry=True, manifest_and_layers_verified=True,
        layers=len(layers), container_started=False)
    (output / 'verification.json').write_text(json.dumps(report, indent=2)); print(json.dumps(report))


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__); parser.add_argument('--version', required=True)
    parser.add_argument('--output', required=True, type=Path); args = parser.parse_args()
    try: main(args.version, args.output)
    except Exception: raise SystemExit('Official k6 image preparation stopped; registry token, digest and raw diagnostics withheld.') from None
