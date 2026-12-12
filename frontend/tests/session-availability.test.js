const test = require("node:test");
const assert = require("node:assert/strict");
const { applyAvailabilityFilter, getFreeSeats, getUpcomingSessions } = require("../session-availability.js");

test("upcoming sessions exclude past and already-started sessions", () => {
  const now = new Date("2026-12-12T12:00:00Z");
  const sessions = [
    { id: 1, startTime: "2026-12-12T11:59:00Z" },
    { id: 2, startTime: "2026-12-12T12:00:00Z" },
    { id: 3, startTime: "2026-12-12T12:01:00Z" }
  ];

  assert.deepEqual(getUpcomingSessions(sessions, now).map(session => session.id), [3]);
});

test("available-only filter hides a fully occupied session", () => {
  const sessions = [{ id: 8, startTime: "2026-12-20T18:00:00Z" }];
  const occupancy = Array.from({ length: 40 }, (_, index) => ({ sessionId: 8, seatNumber: `${index + 1}-1`, status: "Paid" }));

  assert.deepEqual(applyAvailabilityFilter(sessions, occupancy, true), []);
});

test("turning off the available-only filter keeps sold-out sessions marked full", () => {
  const sessions = [{ id: 8, startTime: "2026-12-20T18:00:00Z" }];
  const occupancy = Array.from({ length: 40 }, (_, index) => ({ sessionId: 8, seatNumber: `${index + 1}-1`, status: "Paid" }));

  assert.equal(applyAvailabilityFilter(sessions, occupancy, false)[0].free, 0);
});

test("free seat count ignores cancelled and duplicate occupancy records", () => {
  const occupancy = [
    { sessionId: 8, seatNumber: "1-1", status: "Paid" },
    { sessionId: 8, seatNumber: "1-1", status: "Pending" },
    { sessionId: 8, seatNumber: "1-2", status: "Cancelled" }
  ];

  assert.equal(getFreeSeats(8, occupancy), 39);
});

test("free seats never drop below zero when occupancy exceeds capacity", () => {
  const occupancy = Array.from({ length: 45 }, (_, index) => ({ sessionId: 8, seatNumber: `${index + 1}-1`, status: "Paid" }));

  assert.equal(getFreeSeats(8, occupancy), 0);
});

test("other sessions do not consume the selected session capacity", () => {
  const occupancy = [
    { sessionId: 7, seatNumber: "1-1", status: "Paid" },
    { sessionId: 8, seatNumber: "1-1", status: "Paid" }
  ];

  assert.equal(getFreeSeats(8, occupancy), 39);
});
