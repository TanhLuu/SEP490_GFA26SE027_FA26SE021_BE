import http from 'k6/http';
import exec from 'k6/execution';
import { fixture, maxVus, requireTenant, params, json, assertResponse, record, urls, thresholds, summary, newCheckIns, duplicateCheckIns } from './workload.js';

// One real registered participant per VU, one new attendance per participant.
export const options = {
  summaryTrendStats: ['avg', 'min', 'med', 'max', 'p(90)', 'p(95)', 'p(99)'],
  tags: { testid: __ENV.TESTID || 'qr-check-in', scope: 'unique-participant-check-in' },
  scenarios: { attendees: { executor: 'per-vu-iterations', vus: maxVus, iterations: 1, maxDuration: '2m' } },
  setupTimeout: '10m', insecureSkipTLSVerify: true,
  thresholds: { ...thresholds(800, 2500), new_check_ins: ['count==' + maxVus], duplicate_check_ins: ['count==0'] },
};
export function setup() {
  requireTenant();
  if (!fixture.eventId || !fixture.staffToken || !Array.isArray(fixture.participants) || fixture.participants.length < maxVus)
    throw new Error('QR requires LOADTEST_FIXTURE with eventId, staffToken and at least ' + maxVus + ' distinct registered participant accessTokens. See fixture.example.json.');
  const participants = fixture.participants.slice(0, maxVus);
  const registrations = new Set();
  for (let i = 0; i < participants.length; i++) {
    const p = participants[i];
    if (!p.accessToken) throw new Error('Participant ' + (i + 1) + ' is missing accessToken.');
    const registration = assertResponse(http.get(urls.event(fixture.eventId) + '/registrations/me', params('registration_preflight', p.accessToken, 'setup')),
      b => b && b.status === 'CONFIRMED' && typeof b.registrationId === 'string', 'participant ' + (i + 1) + ' registration');
    if (registrations.has(registration.registrationId)) throw new Error('Fixture repeats a registration; use distinct registered accounts.');
    registrations.add(registration.registrationId);
    const attendance = http.get(urls.event(fixture.eventId) + '/registrations/me/attendance', params('attendance_preflight', p.accessToken, 'setup'));
    // ASP.NET may return 204 for a null attendance. Both mean no attendance yet.
    const empty = attendance.status === 204 || (attendance.status === 200 && attendance.body.trim() === 'null');
    if (!empty) throw new Error('Participant ' + (i + 1) + ' is already checked in or attendance could not be verified. Use fresh registrations.');
  }
  assertResponse(http.get(urls.event(fixture.eventId) + '/check-in/venue-code', params('venue_code_preflight', fixture.staffToken, 'setup')),
    b => b && typeof b.code === 'string' && Date.parse(b.expiresAt) > Date.now(), 'staff venue QR');
  return { participants };
}
export default function (data) {
  const participant = data.participants[exec.vu.idInTest - 1];
  if (!participant) { exec.test.abort('No unique participant assigned to this VU.'); return; }
  // Refresh immediately before submitting; never reuse an expired setup QR.
  const response = http.get(urls.event(fixture.eventId) + '/check-in/venue-code', params('Venue_QR_Code', fixture.staffToken, 'control'));
  const code = json(response);
  if (response.status !== 200 || !code || typeof code.code !== 'string' || !(Date.parse(code.expiresAt) > Date.now())) {
    exec.test.abort('Cannot obtain a current venue code; stopped before submitting check-in.'); return;
  }
  const receipt = http.post(urls.event(fixture.eventId) + '/check-in/venue', JSON.stringify({ code: code.code }), params('QR_New_CheckIn', participant.accessToken));
  const body = json(receipt);
  duplicateCheckIns.add(receipt.status === 200 && body && body.duplicate === true ? 1 : 0);
  const ok = record(receipt, b => b && b.accepted === true && b.duplicate === false && Number.isFinite(Date.parse(b.checkedInAt)), 'QR creates a new accepted attendance');
  newCheckIns.add(ok ? 1 : 0);
}
export { summary as handleSummary };
