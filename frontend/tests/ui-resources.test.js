const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const source = fs.readFileSync(path.join(__dirname, "..", "ui-resources.js"), "utf8");
const window = {};
vm.runInNewContext(source, { window, Intl, Date, Number, String, Error, Object, RegExp });
const resources = window.uiResources;

test("date resources use the required day-month-year format", () => {
  assert.equal(resources.date("2026-12-01T12:00:00Z"), "01.12.2026");
});

test("currency formatting uses UAH and supports fractional amounts", () => {
  const formatted = resources.money(1234.5);
  assert.match(formatted, /1[\u00a0 ]234,50/);
  assert.match(formatted, /₴/);
});

test("phone formatting normalizes Ukrainian numbers", () => {
  assert.equal(resources.phone("0501234567"), "+380 50 123 45 67");
  assert.equal(resources.phone("380501234567"), "+380 50 123 45 67");
});

test("resource strings support named value interpolation", () => {
  assert.equal(resources.text("common.duration.minutes", { value: 45 }), "45 хв");
});
