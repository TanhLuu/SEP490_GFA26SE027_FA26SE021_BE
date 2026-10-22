import json
from pathlib import Path

import yaml

ROOT = Path(__file__).resolve().parents[2]


def test_metrics_receivers_are_private_and_grafana_has_no_default_or_anonymous_password():
    config = yaml.safe_load((ROOT / 'deploy/docker-compose.observability.yml').read_text())
    for service in config['services'].values():
        assert all(port.startswith('127.0.0.1:') for port in service['ports'])
    grafana = config['services']['grafana']['environment']
    assert grafana['GF_AUTH_ANONYMOUS_ENABLED'] == 'false'
    assert 'GF_SECURITY_ADMIN_PASSWORD' not in grafana
    assert grafana['GF_SECURITY_ADMIN_PASSWORD__FILE'].startswith('/run/secrets/')
    dashboard = json.loads((ROOT / 'deploy/observability/grafana/dashboards/bizconnect.json').read_text())
    assert len(dashboard['panels']) == 4
    assert all(panel['datasource']['uid'] == 'bizconnect-prometheus' for panel in dashboard['panels'])

