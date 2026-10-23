import logging
import base64
import hashlib
import hmac
import json
from time import time
from uuid import uuid4

import httpx
import jwt
import pytest
from cryptography.hazmat.primitives import serialization
from cryptography.hazmat.primitives.asymmetric import rsa

from app.auth.service_jwt import AuthError
from usage_policy_helpers import PolicySettings as Settings
from app.main import create_app
from advisory_helpers import rows_json
from conftest import migrate, test_database_url as database_url
from controlled_provider import controlled_provider
from service_tokens import INTERNAL_PATHS, ServiceTokens


async def test_service_authentication_and_internal_api_contract_workflow(tmp_path, caplog):
    caplog.set_level(logging.DEBUG)
    url = database_url("auth"); migrate(url)
    keys = ServiceTokens(tmp_path / "public.pem")
    application = create_app(keys.settings(connection=url))
    tokens=[]
    with controlled_provider("must not execute", "synthetic-safe") as provider:
        async with application.router.lifespan_context(application):
            async with httpx.AsyncClient(transport=httpx.ASGITransport(app=application),base_url="http://test") as client:
                initial = await rows_json(application.state.database)
                now=int(time())
                der=keys.key.public_key().public_bytes(serialization.Encoding.DER,serialization.PublicFormat.SubjectPublicKeyInfo)
                wrong_signer=rsa.generate_private_key(public_exponent=65537,key_size=2048)
                # PyJWT intentionally refuses asymmetric keys as HMAC secrets.
                # Construct the attack bytes directly so verification, rather
                # than the safe signing helper, rejects algorithm confusion.
                encode = lambda value: base64.urlsafe_b64encode(value).rstrip(b'=')
                original = keys.token().split('.')
                unsigned = encode(json.dumps({'alg':'HS256','kid':keys.kid,'typ':'JWT'}).encode()) + b'.' + original[1].encode()
                confusion = (unsigned+b'.'+encode(hmac.new(der,unsigned,hashlib.sha256).digest())).decode()
                failures=[None,"malformed", jwt.encode({"sub":keys.subject},key=None,algorithm="none",headers={"kid":keys.kid}),
                    confusion,keys.token(signer=wrong_signer),
                    keys.token(changes={"iss":"wrong"}),keys.token(changes={"aud":"wrong"}),keys.token(headers={"kid":"wrong"}),
                    keys.token(changes={"iat":now-180,"nbf":now-180,"exp":now-60}),
                    keys.token(changes={"iat":now+120,"nbf":now+120,"exp":now+240}),keys.token(omit=("sub",)),
                    keys.token(omit=("service",)),keys.token(changes={"service":"different"}),
                    keys.token(omit=("jti",)),keys.token(changes={"jti":"not-a-uuid"}),
                    keys.token(changes={"jti":"00000000-0000-0000-0000-000000000000"}),
                    keys.token(changes={"jti":123}),keys.token(changes={"jti":None}),
                    keys.token(changes={"sid":str(uuid4()),"sst":str(uuid4())}),keys.token(changes={"exp":now+3600}),
                    keys.token(changes={"sub":keys.subject+"-suffix","service":keys.subject+"-suffix"})]
                for token in failures:
                    if token: tokens.append(token)
                    expected=403 if token == failures[-1] else 401
                    for path, method in INTERNAL_PATHS.items():
                        headers={"X-Correlation-Id":"auth-test"}
                        if token:headers["Authorization"]="Bearer "+token
                        result=await client.request(method,path,headers=headers,json={})
                        assert result.status_code == expected
                        assert set(result.json()) == {"code","message","correlation_id"}
                        assert result.json()["correlation_id"] == "auth-test"
                        assert not token or token not in result.text
                assert await rows_json(application.state.database) == initial and len(provider.calls) == 0
                tenant=uuid4();valid=keys.tenant_token(tenant);tokens.append(valid)
                headers={"Authorization":"Bearer "+valid,"X-Correlation-Id":"valid-test"}
                body={"tenant_id":str(tenant),"source_type":"APPROVED","external_source_id":"source",
                    "external_document_id":"document","source_version":"v1","content":"approved foundation text"}
                assert (await client.put('/internal/ai/context/documents',headers=headers,json=body)).status_code==200
                # Auth is enforced even before malformed JSON is parsed.
                assert (await client.put('/internal/ai/context/documents',content='{',headers={"Content-Type":"application/json"})).status_code==401
                for change in ({"X-Correlation-Id":""},{"X-Correlation-Id":"x"*129},{"X-Correlation-Id":"bad\r\nvalue"},
                               {"Idempotency-Key":""},{"Idempotency-Key":"x"*129},{"Idempotency-Key":"bad value"}):
                    assert (await client.put('/internal/ai/context/documents',headers={**headers,**change},json=body)).status_code==400
                assert (await client.put('/internal/ai/context/documents',headers={"Authorization":"Bearer "+valid},json=body)).status_code==400
                # Context writes bind the body's tenant to the token before media-type checks: an unbound body is refused.
                assert (await client.put('/internal/ai/context/documents',headers=headers,content='{}')).status_code==403
                assert (await client.put('/internal/ai/context/documents',headers=headers,content=json.dumps(body))).status_code==415
                malformed=await client.put('/internal/ai/context/documents',headers={**headers,"Content-Type":"application/json"},content='{')
                assert malformed.status_code==403 and set(malformed.json())=={"code","message","correlation_id"}  # Unparseable body cannot be tenant-bound.
                secret_marker="synthetic-input-"+uuid4().hex
                result=await client.put('/internal/ai/context/documents',headers=headers,json={**body,"source_url":secret_marker})
                assert result.status_code==422 and secret_marker not in result.text
                document=(await client.get('/swagger/v1/swagger.json')).json()
                for path,method in INTERNAL_PATHS.items():
                    assert document['paths'][path][method]['security']==[{"ServiceBearer":[]}]
                assert '/internal/ai/execute' not in document['paths'] and len(provider.calls)==0
    private_path=tmp_path/'private.pem'
    private_path.write_bytes(keys.key.private_bytes(serialization.Encoding.PEM,serialization.PrivateFormat.PKCS8,serialization.NoEncryption()))
    configured=keys.settings("Production")
    for update in ({"allowed_service_subjects":""},{"allowed_service_subjects":"*"},
                   {"iam_public_key_path":str(tmp_path/'missing.pem')},{"iam_public_key_path":str(private_path)},
                   {"iam_expected_kid":None},{"iam_issuer":None},{"iam_audience":None}):
        with pytest.raises(AuthError) as failed:create_app(configured.model_copy(update=update))
        assert str(failed.value)=="AI_AUTH_CONFIGURATION_INVALID" and str(tmp_path) not in str(failed.value)
    with pytest.raises(AuthError):create_app(Settings(AI_ENVIRONMENT="Production"))
    # Rotation overlap uses PUBLIC files only; the existing legacy assertions above remain.
    second = ServiceTokens(tmp_path/'second-public.pem', kid='rotation-key-b')
    ring = [{'kid':keys.kid,'public_key_path':str(keys.public_path)},
            {'kid':second.kid,'public_key_path':str(second.public_path)}]
    rotated_settings = keys.settings('Production', connection=url,
        AI_IAM_TRUSTED_KEYS_JSON=json.dumps(ring)).model_copy(update={'iam_expected_kid':'ignored-legacy','iam_public_key_path':'ignored-missing.pem'})
    rotated = create_app(rotated_settings)
    async with rotated.router.lifespan_context(rotated):
        async with httpx.AsyncClient(transport=httpx.ASGITransport(app=rotated),base_url='http://test') as client:
            rotation_tenant=uuid4()
            for token in (keys.tenant_token(rotation_tenant),second.tenant_token(rotation_tenant)):
                tokens.append(token)
                result=await client.post('/internal/ai/context/sources/deactivate',json={'tenant_id':str(rotation_tenant),'source_type':'APPROVED','external_source_id':'none'},
                    headers={'Authorization':'Bearer '+token,'X-Correlation-Id':'rotation-test'})
                assert result.status_code==200 and result.headers['Cache-Control']=='no-store'
            for token in (keys.token(headers={'kid':'unknown'}),keys.token(signer=second.key)):
                tokens.append(token)
                result=await client.put('/internal/ai/context/documents',json={},headers={'Authorization':'Bearer '+token,'X-Correlation-Id':'rotation-test'})
                assert result.status_code==401
    remaining=create_app(rotated_settings.model_copy(update={'iam_trusted_keys_json':json.dumps([ring[1]])}))
    with pytest.raises(AuthError) as retired:remaining.state.service_verifier.verify(keys.token())
    assert retired.value.status==401
    assert remaining.state.service_verifier.verify(second.token())==keys.subject
    weak_path=tmp_path/'weak-public.pem'
    weak_path.write_bytes(rsa.generate_private_key(public_exponent=65537,key_size=1024).public_key().public_bytes(serialization.Encoding.PEM,serialization.PublicFormat.SubjectPublicKeyInfo))
    for invalid in ('not-json','{}','[]',json.dumps([ring[0],ring[0]]),
        json.dumps([{'kid':'*','public_key_path':str(keys.public_path)}]),
        json.dumps([{'kid':'private','public_key_path':str(private_path)}]),
        json.dumps([{'kid':'weak','public_key_path':str(weak_path)}]),
        json.dumps([{'kid':'missing','public_key_path':str(tmp_path/'absent.pem')}] )):
        with pytest.raises(AuthError) as failure:create_app(rotated_settings.model_copy(update={'iam_trusted_keys_json':invalid}))
        assert str(failure.value)=='AI_AUTH_CONFIGURATION_INVALID'
    assert all(token not in caplog.text for token in tokens)
    assert private_path.read_text() not in caplog.text and secret_marker not in caplog.text
