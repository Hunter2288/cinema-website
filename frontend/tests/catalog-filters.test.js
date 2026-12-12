const test = require("node:test");
const assert = require("node:assert/strict");
const { clearFilters, dateKey, filterMovies, getGenres } = require("../catalog-filters.js");

const now = new Date("2026-12-12T10:00:00Z");
const targetStart = new Date("2026-12-20T18:00:00Z");
const targetDate = dateKey(targetStart);

const movies = [
  { id: 1, title: "The First", genre: "Drama, Thriller" },
  { id: 2, title: "The Second", genre: "Drama" },
  { id: 3, title: "The Third", genre: "Comedy" }
];

const sessions = [
  { movieId: 1, startTime: targetStart.toISOString() },
  { movieId: 2, startTime: new Date("2026-12-21T18:00:00Z").toISOString() },
  { movieId: 3, startTime: targetStart.toISOString() }
];

test("genre and date filters combine to show only matching movies", () => {
  const result = filterMovies(movies, sessions, { genre: "Drama", date: targetDate }, now);

  assert.deepEqual(result.map(movie => movie.id), [1]);
});

test("genre matching ignores case and trims the selected value", () => {
  const result = filterMovies(movies, sessions, { genre: " drama " }, now);

  assert.deepEqual(result.map(movie => movie.id), [1, 2]);
});

test("date filter excludes movies without a future session on that local date", () => {
  const result = filterMovies(movies, sessions, { date: dateKey(new Date("2026-12-25T18:00:00Z")) }, now);

  assert.deepEqual(result, []);
});

test("future releases remain hidden when browsing without a search query", () => {
  const unreleased = { id: 4, title: "Future Release", genre: "Drama", releaseDate: "2027-01-01T00:00:00Z" };

  assert.deepEqual(filterMovies([unreleased], [], {}, now), []);
  assert.deepEqual(filterMovies([unreleased], [], { query: "future" }, now), [unreleased]);
});

test("genre options are unique, trimmed, and omit empty values", () => {
  assert.deepEqual(getGenres([
    { genre: " Drama, Comedy " },
    { genre: "Drama,, Thriller" },
    { genre: "" }
  ]), ["Comedy", "Drama", "Thriller"]);
});

test("reset clears both genre and date inputs", () => {
  const genre = { value: "Drama" };
  const date = { value: targetDate };

  clearFilters(genre, date);

  assert.equal(genre.value, "");
  assert.equal(date.value, "");
});
