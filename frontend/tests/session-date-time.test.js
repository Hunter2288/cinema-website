const test = require("node:test");
const assert = require("node:assert/strict");
const { dayKey, formatDate, formatTime } = require("../session-date-time.js");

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
