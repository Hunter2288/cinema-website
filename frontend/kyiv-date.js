(function (root, factory) {
  const dateUtils = factory();
  if (typeof module === "object" && module.exports) module.exports = dateUtils;
  if (root) root.kyivDateUtils = dateUtils;
})(typeof window === "undefined" ? globalThis : window, function () {
  function dateAfterDays(value, days) {
    const instant = value instanceof Date ? value : new Date(value);
    if (Number.isNaN(instant.getTime()) || !Number.isInteger(days)) throw new RangeError("Invalid date or day offset.");

    const parts = new Intl.DateTimeFormat("en-GB", {
      timeZone: "Europe/Kyiv",
      year: "numeric",
      month: "2-digit",
      day: "2-digit"
    }).formatToParts(instant);
    const part = name => Number(parts.find(item => item.type === name).value);
    const target = new Date(Date.UTC(part("year"), part("month") - 1, part("day") + days));
    return `${target.getUTCFullYear()}-${String(target.getUTCMonth() + 1).padStart(2, "0")}-${String(target.getUTCDate()).padStart(2, "0")}`;
  }

  return { dateAfterDays };
});
