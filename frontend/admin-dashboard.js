header("admin");
footer();

const byId = id => document.getElementById(id);
const dateInput = date => `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, "0")}-${String(date.getDate()).padStart(2, "0")}`;

if (!USER) location.replace("login.html?next=admin.html");
else if (USER.role !== "Admin") location.replace("403.html");
else {
  byId("admin-name").textContent = USER.firstName || USER.name?.split(/\s+/)[0] || "адміністраторе";
  byId("dashboard-date").textContent = new Intl.DateTimeFormat("uk-UA", { dateStyle: "full" }).format(new Date());
  loadDashboard();
}

function setMetric(id, value) {
  byId(id).textContent = Number(value || 0).toLocaleString("uk-UA");
}

function statusLabel(status) {
  return ({ Paid: "Оплачено", Pending: "Очікує оплати", OnSite: "Оплата в кінотеатрі", Cancelled: "Скасовано" })[status] || status;
}

function renderRecentOrders(orders) {
  const body = byId("recent-orders");
  if (!orders.length) {
    body.innerHTML = '<tr><td colspan="4" class="admin-loading">За цей період замовлень немає.</td></tr>';
    return;
  }
  body.innerHTML = orders.slice(0, 5).map(order => `
    <tr>
      <td><a class="order-number" href="admin-order.html?number=${encodeURIComponent(order.number)}">${esc(order.number)}</a></td>
      <td>${esc(order.customer || "Гість")}</td>
      <td>${uiResources.money(order.total || 0)}</td>
      <td><span class="order-status status-${String(order.status).toLowerCase()}">${esc(statusLabel(order.status))}</span></td>
    </tr>`).join("");
}

async function loadDashboard() {
  const refresh = byId("refresh-dashboard");
  const message = byId("admin-message");
  refresh.disabled = true;
  message.textContent = "";
  const today = new Date();
  const monthAgo = new Date(today); monthAgo.setDate(today.getDate() - 29);
  const monthAhead = new Date(today); monthAhead.setDate(today.getDate() + 30);
  const ordersQuery = new URLSearchParams({ from: dateInput(monthAgo), to: dateInput(today), page: "1", pageSize: "5" });
  const sessionsQuery = new URLSearchParams({ from: dateInput(today), to: dateInput(monthAhead) });
  const [movies, sessions, orders, users] = await Promise.allSettled([
    api("/movies/admin?page=1&pageSize=1"),
    api(`/sessions/admin?${sessionsQuery}`),
    api(`/orders/admin?${ordersQuery}`),
    api("/admin/users?page=1&pageSize=1")
  ]);
  const results = [movies, sessions, orders, users];
  if (movies.status === "fulfilled") setMetric("stat-movies", movies.value.total);
  if (sessions.status === "fulfilled") setMetric("stat-sessions", sessions.value.length);
  if (orders.status === "fulfilled") setMetric("stat-orders", orders.value.total);
  if (users.status === "fulfilled") setMetric("stat-users", users.value.total);
  renderRecentOrders(orders.status === "fulfilled" ? orders.value.items || [] : []);
  const errors = results.filter(result => result.status === "rejected");
  if (errors.length) {
    errors.forEach(result => {
      const id = result === movies ? "stat-movies" : result === sessions ? "stat-sessions" : result === orders ? "stat-orders" : "stat-users";
      byId(id).textContent = "—";
    });
    message.textContent = "Не вдалося завантажити частину показників. Перевірте з’єднання з API або оновіть сторінку.";
    message.className = "error";
  }
  refresh.disabled = false;
}

byId("refresh-dashboard").addEventListener("click", loadDashboard);
