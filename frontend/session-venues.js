(function (root, createSessionVenues) {
  const sessionVenues = createSessionVenues();

  if (typeof module === "object" && module.exports) {
    module.exports = sessionVenues;
  }

  if (root) {
    root.sessionVenues = sessionVenues;
  }
})(typeof window === "undefined" ? globalThis : window, function () {
  const venueKey = session => JSON.stringify([
    String(session.hall || "").trim(),
    String(session.location || "").trim()
  ]);

  return {
    getVenueOptions(sessions) {
      const options = new Map();

      sessions.forEach(session => {
        const hall = String(session.hall || "").trim();
        const location = String(session.location || "").trim();
        const label = [hall, location].filter(Boolean).join(" · ");
        if (label) options.set(venueKey(session), { value: venueKey(session), label });
      });

      return [...options.values()].sort((a, b) => a.label.localeCompare(b.label, "uk"));
    },

    filterSessionsByVenue(sessions, selectedVenue) {
      return selectedVenue
        ? sessions.filter(session => venueKey(session) === selectedVenue)
        : sessions;
    }
  };
});
