const test = require("node:test");
const assert = require("node:assert/strict");
const { dateAfterDays } = require("../kyiv-date.js");

test("date minimum uses Kyiv calendar date near UTC midnight", () => {
  assert.equal(dateAfterDays("2026-12-12T23:30:00Z", 1), "2026-12-14");
});

test("date calculation advances the Kyiv calendar across daylight saving time", () => {
  assert.equal(dateAfterDays("2026-03-28T22:30:00Z", 1), "2026-03-30");
});
