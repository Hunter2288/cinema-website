const test = require("node:test");
const assert = require("node:assert/strict");
const { filterSessionsByVenue, getVenueOptions } = require("../session-venues.js");

const sessions = [
  { id: 1, hall: "Зал 1", location: "Центр" },
  { id: 2, hall: "Зал 2", location: "Центр" },
  { id: 3, hall: "Зал 1", location: "Поділ" },
  { id: 4, hall: "Зал 1", location: "Центр" },
  { id: 5, hall: "", location: "" }
];

test("venue options list unique hall and location combinations", () => {
  assert.deepEqual(getVenueOptions(sessions).map(option => option.label), [
    "Зал 1 · Поділ",
    "Зал 1 · Центр",
    "Зал 2 · Центр"
  ]);
});

test("same hall at different locations remains a separate option", () => {
  const options = getVenueOptions(sessions);

  assert.notEqual(
    options.find(option => option.label === "Зал 1 · Центр").value,
    options.find(option => option.label === "Зал 1 · Поділ").value
  );
});

test("choosing a hall and location only returns sessions at that venue", () => {
  const venue = getVenueOptions(sessions).find(option => option.label === "Зал 1 · Центр");

  assert.deepEqual(filterSessionsByVenue(sessions, venue.value).map(session => session.id), [1, 4]);
});

test("empty venue selection leaves the full session list available", () => {
  assert.deepEqual(filterSessionsByVenue(sessions, ""), sessions);
});

test("sessions with no hall or location do not create a blank option", () => {
  assert.equal(getVenueOptions(sessions).some(option => !option.label), false);
});
