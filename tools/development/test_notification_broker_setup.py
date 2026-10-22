import importlib.util
import json
from pathlib import Path
import sys

import pytest

spec = importlib.util.spec_from_file_location('n8_setup', Path(__file__).with_name('configure_notification_broker.py'))
setup = importlib.util.module_from_spec(spec)
spec.loader.exec_module(setup)


def test_setup_reuses_owned_identities_and_preserves_enabled_transport_on_repeat(tmp_path, monkeypatch, capsys):
    monkeypatch.setenv('LOCALAPPDATA', str(tmp_path))
    monkeypatch.setattr(sys, 'argv', ['setup', '--authorized'])
    states = {}
    for folder in (*setup.ROLES, 'billing-payment'):
        path = tmp_path / (folder + '.json')
        path.write_text(json.dumps({'RabbitMQ:VirtualHost': 'bizconnect', 'RabbitMQ:Port': '5672',
                                   'RabbitMQ:UserName': folder + '-service', 'Unrelated:Keep': 'yes'}))
        states[folder] = path
    monkeypatch.setattr(setup, 'settings', lambda folder, _: (states[folder], json.loads(states[folder].read_text())))
    users = set()
    calls = []

    def execute(args):
        calls.append(args)
        if 'list_vhosts' in args:
            return 'bizconnect\n'
        if 'list_users' in args:
            return '\n'.join(users)
        if 'add_user' in args:
            users.add(args[-2])
        return ''

    monkeypatch.setattr(setup, 'execute', execute)
    setup.main()
    assert len([call for call in calls if 'add_user' in call]) == 3
    path = states['company-membership']
    value = json.loads(path.read_text())
    assert value['NotificationBroker:Enabled'] == 'false'
    value['NotificationBroker:Enabled'] = 'true'
    value['RabbitMQ:Enabled'] = 'true'
    path.write_text(json.dumps(value))
    setup.main()
    final = json.loads(path.read_text())
    assert final['NotificationBroker:Enabled'] == 'true'
    assert final['RabbitMQ:Enabled'] == 'true'
    assert final['Unrelated:Keep'] == 'yes'
    assert len([call for call in calls if 'add_user' in call]) == 3
    output = capsys.readouterr().out
    accounts = json.loads((tmp_path / 'BizConnect/DevelopmentInfrastructure/notification-broker-accounts.json').read_text())
    assert all(account['password'] not in output for account in accounts.values())


def test_setup_cannot_proceed_without_explicit_operator_authorization(monkeypatch):
    monkeypatch.setattr(sys, 'argv', ['setup'])
    monkeypatch.setattr(setup, 'execute', lambda _: pytest.fail('Unauthorized setup must perform no broker operation.'))
    with pytest.raises(SystemExit):
        setup.main()
