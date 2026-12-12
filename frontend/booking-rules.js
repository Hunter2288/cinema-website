(function (root) {
  const maxOrderSeats = 8;
  const canAddSeat = selectedCount => Number.isInteger(selectedCount)
    && selectedCount >= 0
    && selectedCount < maxOrderSeats;
  const vipSeatPrice = sessionPrice => Number(sessionPrice) * 1.5;

  root.bookingRules = { maxOrderSeats, canAddSeat, vipSeatPrice };
})(typeof window === "undefined" ? globalThis : window);
