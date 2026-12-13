import http from 'k6/http';
import { check } from 'k6';
import { Counter } from 'k6/metrics';

const apiBase = (__ENV.API_BASE_URL || 'http://127.0.0.1:5289/api').replace(/\/$/, '');
const sessionId = Number(__ENV.SESSION_ID);
const seatNumber = __ENV.SEAT_NUMBER || '1-1';
const allowRemoteTestApi = __ENV.ALLOW_REMOTE_TEST_API === 'true';
const successfulBookings = new Counter('successful_bookings');
const bookingConflicts = new Counter('booking_conflicts');
const unexpectedResponses = new Counter('unexpected_responses');

if (!Number.isInteger(sessionId) || sessionId < 1) {
  throw new Error('Set SESSION_ID to an upcoming session in the isolated test database.');
}

if (!allowRemoteTestApi && !/^https?:\/\/(localhost|127\.0\.0\.1)(:\d+)?(\/|$)/i.test(apiBase)) {
  throw new Error('Remote APIs are disabled by default; set ALLOW_REMOTE_TEST_API=true only for an isolated test environment.');
}

export const options = {
  scenarios: {
    same_seat_race: {
      executor: 'per-vu-iterations',
      vus: 100,
      iterations: 1,
      maxDuration: '60s',
    },
  },
  thresholds: {
    checks: ['rate==1'],
    successful_bookings: ['count==1'],
    booking_conflicts: ['count==99'],
    unexpected_responses: ['count==0'],
  },
};

// This test creates pending tickets and guest users. Run it only against an isolated test database.
export default function () {
  const response = http.post(`${apiBase}/orders`, JSON.stringify({
    sessionId,
    seats: [seatNumber],
    email: `double-booking-${__VU}@example.test`,
    phone: '+380000000000',
  }), {
    headers: { 'Content-Type': 'application/json' },
    timeout: '30s',
  });

  if (response.status === 200) successfulBookings.add(1);
  else if (response.status === 409) bookingConflicts.add(1);
  else unexpectedResponses.add(1);

  check(response, {
    'booking succeeds once or returns conflict': result => result.status === 200 || result.status === 409,
    'conflict includes an explanation': result => result.status !== 409 || result.body.trim().length > 0,
  });
}
