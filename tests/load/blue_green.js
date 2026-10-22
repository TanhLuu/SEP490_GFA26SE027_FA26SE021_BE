import http from 'k6/http';
import { check, sleep } from 'k6';
import { Counter } from 'k6/metrics';

const base = __ENV.BLUE_GREEN_BASE_URL;
if (__ENV.BIZCONNECT_ENVIRONMENT !== 'Development' || !/^http:\/\/(127\.0\.0\.1|localhost|host\.docker\.internal):\d+$/.test(base || ''))
  throw new Error('Blue-green verification is local Development only.');
const blue = new Counter('blue_responses');
const green = new Counter('green_responses');
export const options = { vus: 5, duration: '45s', thresholds: { http_req_failed: ['rate==0'], checks: ['rate==1'],
  blue_responses: ['count>0'], green_responses: ['count>0'] }, systemTags: ['name','status','method'], summaryTrendStats: ['count','avg','p(95)','max'] };
export default function () {
  const result = http.get(`${base}/platform-tenant/api/public/tenant-sites/123`, { headers: { Host: '123.localhost' },
    redirects: 0, timeout: '5s', tags: { name: 'association_portal_during_gateway_switch' } });
  let payload; try { payload=result.json(); } catch { payload=null; }
  check(result, { 'Tenant-site remains valid through gateway switch': response => response.status===200 && typeof payload?.tenantId==='string' });
  const slot = result.headers['X-Bizconnect-Gateway-Slot'];
  if (slot === 'blue') blue.add(1); else if (slot === 'green') green.add(1);
  sleep(.1);
}
export function handleSummary(data) {
  return { '/results/blue-green.json': JSON.stringify({ verification: 'REAL_TRAEFIK_GATEWAYS_PUBLIC_TENANT_API', metrics: data.metrics }, null, 2) };
}
