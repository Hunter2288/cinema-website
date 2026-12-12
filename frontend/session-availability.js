(function (root, createSessionAvailability) {
  const sessionAvailability = createSessionAvailability();

  if (typeof module === "object" && module.exports) {
    module.exports = sessionAvailability;
  }

  if (root) {
    root.sessionAvailability = sessionAvailability;
  }
})(typeof window === "undefined" ? globalThis : window, function () {
  function getUpcomingSessions(sessions, now = new Date()) {
    const currentTime = new Date(now);
    return sessions.filter(session => new Date(session.startTime) > currentTime);
  }

  function getFreeSeats(sessionId, occupancy, seatCapacity = 40) {
    const occupiedSeats = new Set(occupancy
      .filter(entry => entry.sessionId === sessionId && entry.status !== "Cancelled")
      .map(entry => entry.seatNumber));
    return Math.max(0, seatCapacity - occupiedSeats.size);
  }

  function applyAvailabilityFilter(sessions, occupancy, onlyAvailable = true, seatCapacity = 40) {
    const withAvailability = sessions.map(session => ({
      ...session,
      free: getFreeSeats(session.id, occupancy, seatCapacity)
    }));

    return onlyAvailable ? withAvailability.filter(session => session.free > 0) : withAvailability;
  }

  return { applyAvailabilityFilter, getFreeSeats, getUpcomingSessions };
});
