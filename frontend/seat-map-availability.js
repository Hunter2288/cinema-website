(function (root) {
  function reconcile(tickets, selectedSeats = [], ownedHolds = new Map(), now = Date.now()) {
    const statuses = new Map();
    const selected = new Set(selectedSeats);
    const holds = new Map(ownedHolds);

    for (const ticket of tickets || []) {
      if (ticket.status !== "Cancelled") statuses.set(ticket.seatNumber, ticket.status);
    }

    for (const seat of selected) {
      const hold = (tickets || []).find(ticket => ticket.seatNumber === seat && ticket.heldByYou);
      if (hold) {
        if (hold.expiresAt) holds.set(seat, hold.expiresAt);
        continue;
      }

      const expiresAt = holds.get(seat);
      if (statuses.has(seat) || !expiresAt || new Date(expiresAt).getTime() <= now) {
        selected.delete(seat);
        holds.delete(seat);
      }
    }

    return { statuses, selected, ownedHolds: holds };
  }

  root.seatMapAvailability = { reconcile };
})(typeof window === "undefined" ? globalThis : window);
