"""Build and start the copied stack in the verified disposable project.

Uses the already running local Ollama through a temporary network attachment;
all databases, Redis, RabbitMQ and API containers belong to the test project.
No source DB is connected. Logs contain configuration and stay private.
"""
import argparse
import json
import os
from pathlib import Path
import subprocess
import urllib.request
from verify import Project,HERE,ROOT,require


def main():
    parser=argparse.ArgumentParser(); parser.add_argument('--results-dir',type=Path,required=True)
    parser.add_argument('--no-build',action='store_true')
    parser.add_argument('--reuse-built-images',action='store_true',help='Resume this test run using its already completed isolated images')
    args=parser.parse_args(); folder=args.results_dir.resolve()
    require(folder.is_relative_to((HERE/'results').resolve()),'Unsafe test directory')
    report=json.loads((folder/'verification.json').read_text()); name=report['fresh_project']
    services=[n+'-service' for n in ['iam','platform-tenant','company-membership','community-event','b2b-networking','billing-payment','notification','insights-audit','ai']]+['gateway']
    override=folder/'smoke.yml'; lines=['services:']
    for service in services:
        lines += ['  '+service+':','    image: '+name+'-'+service+':verify','    ports: !override ["127.0.0.1::8080"]']
    lines += ['  ai-model-catalog-init:','    image: '+name+'-ai-service:verify',
      '  ollama:','    profiles: [fresh-model-download]',
      '  ai-models-init:','    entrypoint: !override ["/bin/true"]','    depends_on: !override {}']
    for service,port in [('rabbitmq',5672),('redis-cache',6379),('redis-control',6379),('prometheus',9090),('grafana',3000)]:
        lines += ['  '+service+':',f'    ports: !override ["127.0.0.1::{port}"]']
    override.write_text('\n'.join(lines)+'\n')
    project=Project(name,folder,HERE/'bundle',override)
    network=name+'_default'
    connections=json.loads(subprocess.check_output(['docker','inspect','ollama']))[0]['NetworkSettings']['Networks']
    attached=network not in connections
    if attached:
        subprocess.run(['docker','network','connect','--alias','ollama',network,'ollama'],check=True,capture_output=True)
    # Keep the attachment through the smoke run; cleanup removes it afterwards.
    if not args.no_build:
        os.environ['COMPOSE_PARALLEL_LIMIT']='1'
        os.environ['COMPOSE_BAKE']='false'
        print('Building current source into isolated test images...',flush=True)
        for service in services:
            if args.reuse_built_images:
                present=subprocess.run(['docker','image','inspect',name+'-'+service+':verify'],stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL)
                if present.returncode==0:
                    print('Reuse completed image from this test run: '+service,flush=True)
                    continue
            print('Build: '+service,flush=True)
            log_path=folder/(name+'-build-'+service+'.log')
            with log_path.open('wb') as log:
                result=subprocess.run(project.base+['build',service],stdout=log,stderr=subprocess.STDOUT)
            require(result.returncode==0,'Build failed: '+service+'; see private build log')
    print('Starting copied services with isolated infrastructure...',flush=True)
    project.call('up','-d','--no-build','--wait','--wait-timeout','240',*services,'ai-demo-tls','prometheus','grafana')
    results={}
    for service in services:
        port=project.call('port',service,'8080').stdout.decode().strip().rsplit(':',1)[1]
        with urllib.request.urlopen('http://127.0.0.1:'+port+'/health/ready',timeout=15) as response:
            require(response.status==200,service+' is not ready'); results[service]=response.status
    (folder/'service-smoke.json').write_text(json.dumps({'readiness':results,'source_built':not args.no_build,
          'existing_ollama_reused':True,'test_project':name,'network_attachment':network},indent=2)+'\n')
    print('Current source built; all nine services plus Gateway returned ready (200).',flush=True)


if __name__=='__main__':
    try: main()
    except Exception as error:
        print('Service smoke failed: '+(str(error) if isinstance(error,RuntimeError) else type(error).__name__)+'; see private logs',flush=True)
        raise SystemExit(1)
