// Contract regression tests against a local stub. These are not performance results.
const http = require('node:http');
const fs = require('node:fs');
const path = require('node:path');
const { spawn } = require('node:child_process');
const assert = require('node:assert/strict');

const directory = path.join(__dirname, '.local', 'regression');
fs.mkdirSync(directory, { recursive: true });
const tenant = '11111111-1111-4111-8111-111111111111';
let mode = 'ok';
let landingCalls = 0;
let posts = 0;
const server = http.createServer((req, res) => {
  const send = (status, value) => { res.writeHead(status, { 'Content-Type': 'application/json' }); res.end(JSON.stringify(value)); };
  if (req.url.endsWith('/registrations/me/attendance')) { res.writeHead(204); return res.end(); }
  if (req.url.endsWith('/registrations/me')) return send(200, { status: 'CONFIRMED', registrationId: mode === 'reused-registration' ? 'same-registration' : req.headers.authorization });
  if (req.url.endsWith('/check-in/venue-code')) return send(200, { code: 'stub-code', expiresAt: new Date(Date.now() + (mode === 'expired-code' ? -1000 : 60000)).toISOString() });
  if (req.method === 'POST' && req.url.endsWith('/check-in/venue')) { posts++; return send(200, { accepted: true, duplicate: mode === 'duplicate', checkedInAt: new Date().toISOString() }); }
  if (req.url.includes('/b2b/companies')) return send(401, { status: 401 });
  if (req.url.endsWith('/landing')) {
    landingCalls++;
    if (mode === '401') return send(401, { status: 401 });
    if (mode === '404') return send(404, { status: 404 });
    if (mode === 'connection-error') return req.socket.destroy();
    if (mode === 'invalid-body') return send(200, { message: 'not a landing response' });
    if (mode === 'workload-401' && landingCalls > 1) return send(401, { status: 401 });
    return send(200, { tenantId: tenant, events: [], articles: [] });
  }
  if (req.url.includes('/articles')) return send(200, { items: [], totalCount: 0, page: 1, pageSize: 9 });
  return send(404, {});
});

async function runCase(name, script, expectedExitZero, extra = {}, vus = 1) {
  mode = name; landingCalls = 0; posts = 0;
  const summary = path.join(directory, name + '.summary.json');
  fs.rmSync(summary, { force: true });
  const env = { ...process.env, BASE_URL: 'http://127.0.0.1:' + server.address().port,
    TENANT_ID: tenant, TEST_PROFILE: 'verify', LOADTEST_VUS: String(vus), TESTID: 'regression-' + name,
    LOADTEST_SCOPE: 'LOCAL_STUB_REGRESSION_NOT_PERFORMANCE', SUMMARY_PATH: summary,
    LOADTEST_FIXTURE: '', INCLUDE_B2B: '0', ACCESS_TOKEN: '', LOADTEST_EMAIL: '', LOADTEST_PASSWORD: '', ...extra };
  const child = spawn('k6', ['run', '--quiet', '--no-color', path.join(__dirname, script)], { env });
  let output = '';
  child.stdout.on('data', b => { output += b; }); child.stderr.on('data', b => { output += b; });
  const code = await new Promise((resolve, reject) => { child.on('error', reject); child.on('exit', resolve); });
  assert.equal(code === 0, expectedExitZero, name + ': unexpected exit ' + code + '\n' + output);
  if (fs.existsSync(summary)) {
    const report = JSON.parse(fs.readFileSync(summary));
    assert.equal(report.assessment.status === 'PASSED_CONFIGURED_CHECKS', expectedExitZero, name + ': incorrect summary assessment');
  }
  if (name === 'reused-registration' || name === 'expired-code') assert.equal(posts, 0, name + ': preflight must prevent writes');
  console.log('PASS ' + name);
}

(async () => {
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve));
  try {
    const reads = '07-extreme-stress-1000-vus.js';
    await runCase('ok', reads, true);
    for (const name of ['401', '404', 'invalid-body', 'connection-error', 'workload-401']) await runCase(name, reads, false);
    await runCase('missing-b2b-credentials', reads, false, { INCLUDE_B2B: '1' });
    const fixture = path.join(directory, 'fixture.json');
    fs.writeFileSync(fixture, JSON.stringify({ tenantId: tenant, eventId: '22222222-2222-4222-8222-222222222222', staffToken: 'stub-staff', participants: [{ accessToken: 'stub-person-1' }, { accessToken: 'stub-person-2' }] }));
    const qr = '02-event-qr-spike.js';
    await runCase('missing-qr-fixture', qr, false);
    await runCase('fresh-qr', qr, true, { LOADTEST_FIXTURE: fixture });
    await runCase('duplicate', qr, false, { LOADTEST_FIXTURE: fixture });
    await runCase('reused-registration', qr, false, { LOADTEST_FIXTURE: fixture }, 2);
    await runCase('expired-code', qr, false, { LOADTEST_FIXTURE: fixture });
  } finally { server.close(); }
})().catch(error => { console.error(error); process.exitCode = 1; server.close(); });
