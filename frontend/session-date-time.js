(function (root, createSessionDateTime) {
  const sessionDateTime = createSessionDateTime();

  if (typeof module === "object" && module.exports) {
    module.exports = sessionDateTime;
  }

  if (root) {
    root.sessionDateTime = sessionDateTime;
  }
})(typeof window === "undefined" ? globalThis : window, function () {
  const timeZone = "Europe/Kyiv";

  function dayKey(value) {
    const parts = new Intl.DateTimeFormat("en-CA", {
      timeZone,
      year: "numeric",
      month: "2-digit",
      day: "2-digit"
    }).formatToParts(new Date(value));
    const values = Object.fromEntries(parts.map(part => [part.type, part.value]));
    return `${values.year}-${values.month}-${values.day}`;
  }

  function sessionsForDay(sessions, date) {
    return sessions.filter(session => dayKey(session.startTime) === date);
  }

  function sessionById(sessions, id) {
    return sessions.find(session => session.id === Number(id)) || null;
  }

  return {
    dayKey,
    sessionsForDay,
    sessionById,

    formatDate(value) {
      return new Date(value).toLocaleDateString("uk-UA", {
        day: "2-digit",
        month: "2-digit",
        year: "numeric",
        timeZone
      });
    },

    formatTime(value) {
      return new Date(value).toLocaleTimeString("uk-UA", {
        hour: "2-digit",
        minute: "2-digit",
        timeZone
      });
    }
  };
});
