const test = require("node:test");
const assert = require("node:assert/strict");
const { dayKey, formatDate, formatTime, sessionsForDay, sessionById } = require("../session-date-time.js");

test("session time uses Kyiv winter offset", () => {
  assert.equal(formatTime("2026-12-20T15:00:00Z"), "17:00");
});

test("session time uses Kyiv summer offset", () => {
  assert.equal(formatTime("2026-07-01T08:30:00Z"), "11:30");
});

test("session day follows Kyiv when UTC time crosses local midnight", () => {
  assert.equal(dayKey("2026-12-20T22:30:00Z"), "2026-12-21");
});

test("session date uses the required day-month-year format in Kyiv", () => {
  assert.equal(formatDate("2026-12-20T22:30:00Z"), "21.12.2026");
});

test("session day handles leap day", () => {
  assert.equal(dayKey("2028-02-28T22:30:00Z"), "2028-02-29");
});

test("choosing a Kyiv date shows only sessions on that date", () => {
  const sessions = [
    { id: 1, startTime: "2026-12-20T21:00:00Z" },
    { id: 2, startTime: "2026-12-20T22:30:00Z" },
    { id: 3, startTime: "2026-12-21T09:00:00Z" }
  ];

  assert.deepEqual(sessionsForDay(sessions, "2026-12-21").map(session => session.id), [2, 3]);
});

test("choosing a time resolves to the matching session for the seat map", () => {
  const sessions = [
    { id: 1, startTime: "2026-12-20T21:00:00Z" },
    { id: 2, startTime: "2026-12-20T22:30:00Z" }
  ];

  assert.equal(sessionById(sessions, "2"), sessions[1]);
  assert.equal(sessionById(sessions, "404"), null);
});
