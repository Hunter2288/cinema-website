const test = require("node:test");
const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const vm = require("node:vm");

const source = fs.readFileSync(path.join(__dirname, "..", "booking-rules.js"), "utf8");
const context = vm.createContext({});
vm.runInContext(source, context);
const rules = context.bookingRules;

test("seat selection permits up to eight seats and rejects the ninth", () => {
  assert.equal(rules.maxOrderSeats, 8);
  assert.equal(rules.canAddSeat(7), true);
  assert.equal(rules.canAddSeat(8), false);
});

test("seat selection count rejects invalid values", () => {
  for (const count of [-1, 1.5, NaN, "8"]) assert.equal(rules.canAddSeat(count), false);
});

test("VIP price is 150 percent of the session price", () => {
  assert.equal(rules.vipSeatPrice(100), 150);
  assert.equal(rules.vipSeatPrice(90.5), 135.75);
});

test("VIP price handles a zero base price", () => {
  assert.equal(rules.vipSeatPrice(0), 0);
});
