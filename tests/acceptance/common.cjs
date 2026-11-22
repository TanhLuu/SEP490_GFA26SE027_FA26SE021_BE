const fs = require('node:fs');
const path = require('node:path');
const https = require('node:https');
const http = require('node:http');
const crypto = require('node:crypto');
const root = path.resolve(__dirname, '../..');
const configPath = process.env.ACCEPTANCE_CONFIG || path.join(__dirname, '.local/config.json');
const config = fs.existsSync(configPath) ? JSON.parse(fs.readFileSync(configPath, 'utf8').replace(/^\uFEFF/, '')) : {};
const runId = process.env.ACCEPTANCE_RUN_ID || 'acceptance-' + new Date().toISOString().replace(/[:.]/g, '-');
if (!/^[a-zA-Z0-9_.-]+$/.test(runId)) throw new Error('Invalid run id');
const output = path.join(__dirname, 'results', runId);
fs.mkdirSync(output, { recursive: true });
const results = [];
const savedCategories = new Set();
const sessions = new Map();
process.on('beforeExit', () => {
  if (results.some(r => r.status === 'FAIL')) process.exitCode = 1;
  else if (results.some(r => r.status === 'BLOCKED') && process.env.ACCEPTANCE_ALLOW_BLOCKED !== '1') process.exitCode = 2;
});
function blocked(reason) { const e = new Error(reason); e.blocked = true; throw e; }
function redact(value) {
  let text=String(value).replace(/Bearer\s+\S+/gi,'Bearer [REDACTED]').replace(/access_token=[^&\s]+/g,'access_token=[REDACTED]');
  for(const actor of Object.values(config))if(actor&&typeof actor==='object')for(const key of ['password','accessToken','refreshToken','mfaCode'])if(typeof actor[key]==='string'&&actor[key].length>=4)text=text.replaceAll(actor[key],'[REDACTED]');
  for(const actor of sessions.values())if(actor.token)text=text.replaceAll(actor.token,'[REDACTED]');
  return text;
}
function requireThat(condition, message) { if (!condition) throw new Error(message); }
function save(category) {
  const file = path.join(output, category + '.json');
  if (!savedCategories.has(category) && fs.existsSync(file)) fs.copyFileSync(file, file.replace('.json', '.attempt-' + Date.now() + '.json'));
  savedCategories.add(category);
  fs.writeFileSync(file, JSON.stringify({ runId, category, generatedAt: new Date().toISOString(), tests: results }, null, 2));
}
async function test(id, category, description, action) {
  const start = performance.now(); let result;
  try { result = { id, category, description, status: 'PASS', evidence: await action() }; }
  catch (e) { result = { id, category, description, status: e.blocked ? 'BLOCKED' : 'FAIL', reason: redact(e.message), ...(e.evidence?{evidence:e.evidence}:{}) }; }
  result.durationMs = Math.round(performance.now() - start); result.finishedAt = new Date().toISOString(); results.push(result); save(category);
  console.log(result.status + ' ' + id + ' ' + description);
  return result;
}
function request(method, route, body, token, extraHeaders = {}, base = config.gateway || 'https://localhost:5000', timeoutMs = 30000) {
  const url = new URL(route, base); const payload = body === undefined ? undefined : JSON.stringify(body);
  const correlationId = crypto.randomUUID();
  return new Promise((resolve, reject) => {
    const start = performance.now();
    const req = (url.protocol === 'https:' ? https : http).request(url, {
      method, rejectUnauthorized: config.verifyTls === true,
      headers: { Accept: 'application/json', 'Content-Type': 'application/json', 'X-Correlation-Id': correlationId,
        ...(payload ? { 'Content-Length': Buffer.byteLength(payload) } : {}), ...(token ? { Authorization: 'Bearer ' + token } : {}), ...extraHeaders }
    }, response => {
      let text = ''; response.on('data', b => { text += b; });
      response.on('end', () => { let json; try { json = JSON.parse(text); } catch {} resolve({ status: response.statusCode, json, text, headers: response.headers, durationMs: performance.now() - start, correlationId }); });
    });
    req.setTimeout(timeoutMs, () => req.destroy(new Error('Request timed out after ' + timeoutMs + 'ms')));
    req.on('error', reject); req.end(payload);
  });
}
async function login(name = 'business') {
  if (sessions.has(name)) return sessions.get(name);
  const actor = config[name]; if (!actor) blocked('Missing ' + name + ' account in private acceptance config');
  let response;
  if (actor.accessToken) response = { status: 200, json: { accessToken: actor.accessToken } };
  else {
    if (!actor.email || !actor.password) blocked('Missing credentials for ' + name);
    response = await request('POST', '/iam/api/auth/login', { email: actor.email, password: actor.password });
  }
  if (response.status !== 200) blocked(name + ' login returned HTTP ' + response.status);
  if (!response.json?.accessToken) blocked(name + ' requires interactive MFA or enrollment; no access token was issued');
  const session = { token: response.json.accessToken, owned: !actor.accessToken };
  sessions.set(name, session); return session;
}
async function business() {
  const actor = await login('business'); if (actor.companyId) return actor;
  const access = await request('GET', '/iam/api/accounts/me/company-access', undefined, actor.token);
  requireThat(access.status === 200 && access.json?.scopeType === 'COMPANY' && access.json.roles?.some(r => r.code === 'BUSINESS_OWNER'), 'Business company access must be valid before acceptance probes');
  actor.companyId = access.json.scopeId;
  const members = await request('GET', '/company-membership/api/companies/' + actor.companyId + '/memberships?page=1&pageSize=100', undefined, actor.token);
  requireThat(members.status === 200 && Array.isArray(members.json?.items), 'Cannot establish positive membership control');
  actor.memberships = members.json.items.filter(m => m.status === 'ACTIVE');
  actor.tenantA = config.tenantA || actor.memberships[0]?.tenantId;
  if (!actor.tenantA) blocked('No active membership for positive control');
  requireThat(actor.memberships.some(m => m.tenantId === actor.tenantA), 'Configured tenantA is not an active membership');
  actor.tenantB = config.tenantB;
  if (actor.tenantB && actor.memberships.some(m => m.tenantId === actor.tenantB)) blocked('TenantB is also an active membership; choose an actually foreign association');
  return actor;
}
async function closeSessions() {
  for (const s of sessions.values()) if (s.owned) await request('POST', '/iam/api/auth/logout', {}, s.token).catch(() => {});
}
const evidence = r => ({ status: r.status, durationMs: Number(r.durationMs?.toFixed(2)), code: r.json?.code, correlationId: r.correlationId });
module.exports = { fs, path, root, config, output, runId, test, save, request, login, business, closeSessions, blocked, requireThat, evidence, results };
