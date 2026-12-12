const test = require("node:test");
const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const vm = require("node:vm");

const source = fs.readFileSync(path.join(__dirname, "..", "seat-map-availability.js"), "utf8");
const context = vm.createContext({});
vm.runInContext(source, context);
const reconcile = context.seatMapAvailability.reconcile;

test("refresh marks paid and other pending seats as unavailable", () => {
  const result = reconcile([
    { seatNumber: "1-1", status: "Paid" },
    { seatNumber: "1-2", status: "Pending" }
  ]);

  assert.equal(result.statuses.get("1-1"), "Paid");
  assert.equal(result.statuses.get("1-2"), "Pending");
});

test("refresh keeps and updates this user's active hold", () => {
  const result = reconcile(
    [{ seatNumber: "2-3", status: "Pending", heldByYou: true, expiresAt: "2027-01-01T00:10:00Z" }],
    ["2-3"],
    new Map([["2-3", "2027-01-01T00:05:00Z"]]),
    Date.parse("2027-01-01T00:01:00Z")
  );

  assert.equal(result.selected.has("2-3"), true);
  assert.equal(result.ownedHolds.get("2-3"), "2027-01-01T00:10:00Z");
});

test("refresh removes a selection if another user now owns the seat", () => {
  const result = reconcile(
    [{ seatNumber: "3-4", status: "Pending", heldByYou: false }],
    ["3-4"],
    new Map([["3-4", "2027-01-01T00:10:00Z"]]),
    Date.parse("2027-01-01T00:01:00Z")
  );

  assert.equal(result.selected.has("3-4"), false);
  assert.equal(result.ownedHolds.has("3-4"), false);
});

test("refresh removes expired holds and ignores cancelled tickets", () => {
  const result = reconcile(
    [
      { seatNumber: "4-1", status: "Cancelled" },
      { seatNumber: "4-2", status: "Pending", heldByYou: false }
    ],
    ["4-1", "4-2"],
    new Map([["4-1", "2027-01-01T00:01:00Z"], ["4-2", "2027-01-01T00:10:00Z"]]),
    Date.parse("2027-01-01T00:02:00Z")
  );

  assert.equal(result.statuses.has("4-1"), false);
  assert.equal(result.selected.has("4-1"), false);
  assert.equal(result.selected.has("4-2"), false);
});
