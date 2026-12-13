const API = String(window.APP_CONFIG?.apiBaseUrl || "").replace(/\/$/, "");
if (!API) throw new Error("API base URL is missing from frontend/config.js");

// ---------- користувач ----------
function currentUser() {
  try {
    const user = JSON.parse(localStorage.getItem("user") || sessionStorage.getItem("user") || "null");
    return user && user.accessToken ? user : null;
  }
  catch { return null; }
}
function logout() {
  localStorage.removeItem("user"); sessionStorage.removeItem("user");
  location.href = "index.html";
}
const USER = currentUser();
const USER_ID = USER ? USER.id : null;

// ---------- запити ----------
async function api(path, options = {}) {
  const token = USER && USER.accessToken;
  const method = String(options.method || "GET").toUpperCase();
  const attempts = method === "GET" ? 2 : 1;
  const headers = {
    ...(options && options.body ? { "Content-Type": "application/json" } : {}),
    ...(token ? { Authorization: `Bearer ${token}` } : {}),
    ...(options && options.headers ? options.headers : {}),
  };
  let res;
  for (let attempt = 0; attempt < attempts; attempt++) {
    const controller = new AbortController();
    const timeoutMs = method === "GET" ? 35000 : 70000;
    const timeout = setTimeout(() => controller.abort(), timeoutMs);
    try {
      res = await fetch(API + path, { ...options, method, headers, signal: options.signal || controller.signal });
      if (attempt + 1 < attempts && [502, 503, 504].includes(res.status)) {
        await res.body?.cancel();
        await new Promise(resolve => setTimeout(resolve, 1000));
        continue;
      }
      break;
    } catch (error) {
      if (attempt + 1 >= attempts || (error.name !== "TypeError" && error.name !== "AbortError")) {
        if (controller.signal.aborted) {
          const timeoutError = new Error(`The server did not respond within ${timeoutMs / 1000} seconds.`);
          timeoutError.name = "TimeoutError";
          timeoutError.timeoutMs = timeoutMs;
          throw timeoutError;
        }
        throw error;
      }
    } finally { clearTimeout(timeout); }
  }
  if (!res.ok) {
    const raw = await res.text().catch(() => "");
    let payload;
    try { payload = raw ? JSON.parse(raw) : null; } catch { payload = null; }
    const fieldLabels = { MovieId: "Фільм", Name: "Ім’я", Phone: "Телефон", Email: "Email", Guests: "Кількість гостей", LocationType: "Локація", Address: "Адреса", EventType: "Тип заходу", DesiredDate: "Дата й час" };
    const fieldErrors = payload?.errors && typeof payload.errors === "object"
      ? Object.entries(payload.errors).flatMap(([field, messages]) => (Array.isArray(messages) ? messages : [messages]).map(message => `${fieldLabels[field] || field}: ${message}`)).join("\n")
      : "";
    const detail = fieldErrors || payload?.detail || payload?.title || (typeof payload === "string" ? payload : raw).slice(0, 1000);
    const err = new Error(detail || t("common.apiError", { status: res.status, detail: "" }));
    err.status = res.status; err.detail = detail;
    throw err;
  }
  return res.status === 204 ? null : res.json().catch(() => null);
}

// ---------- форматування ----------
const t = (key, values) => uiResources.text(key, values);
const esc = s => String(s ?? "").replace(/[&<>"']/g, c =>
  ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
const fmtTime = d => uiResources.time(d);
const fmtDate = d => uiResources.date(d);
const fmtDateFull = d => uiResources.date(d);
const dayKey = d => { const x = new Date(d); return `${x.getFullYear()}-${String(x.getMonth() + 1).padStart(2, "0")}-${String(x.getDate()).padStart(2, "0")}`; };
const price = p => uiResources.money(p);
function durText(min) {
  const h = Math.floor(min / 60), m = min % 60;
  return (h ? uiResources.text("common.duration.hours", { value: h }) : "") + (h && m ? uiResources.text("common.duration.separator") : "") + (m ? uiResources.text("common.duration.minutes", { value: m }) : "");
}
const stars = n => "★".repeat(n) + "☆".repeat(5 - n);
const genresOf = m => (m.genre || "").split(",").map(g => g.trim()).filter(Boolean);

const CLOCK = '<svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="var(--rating)" stroke-width="2"><circle cx="12" cy="12" r="9"/><path d="M12 7v5l3 2"/></svg>';

function toast(text) {
  let t = document.getElementById("toast");
  if (!t) { t = document.createElement("div"); t.id = "toast"; document.body.appendChild(t); }
  t.textContent = text;
  t.classList.add("show");
  clearTimeout(toast._t);
  toast._t = setTimeout(() => t.classList.remove("show"), 2800);
}

function posterHtml(m) {
  return m.posterUrl
    ? `<img src="${esc(m.posterUrl)}" alt="${esc(m.title)}" loading="lazy">`
    : esc((m.title || "?").charAt(0));
}

function showError(el, e) {
  el.innerHTML = `<p class="msg err">${esc(t("common.apiUnavailable", { api: API, error: e.message }))}</p>`;
}

function ticketStatus(s) {
  const v = typeof s === "string" ? s.toLowerCase() : ["pending", "paid", "cancelled"][s];
  return {
    pending:   { cls: "",          text: t("common.status.pending") },
    paid:      { cls: "paid",      text: t("common.status.paid") },
    cancelled: { cls: "cancelled", text: t("common.status.cancelled") },
  }[v] || { cls: "", text: String(s) };
}
const isCancelled = s => ticketStatus(s).cls === "cancelled";

// ---------- картки ----------
function metaHtml(m) {
  return `${m.rating != null ? `<span class="rate"><b class="imdb">IMDb</b> ${esc(m.rating)}<small>/10</small></span>` : ""}
          <span>${CLOCK} ${durText(m.durationMinutes)}</span>`;
}

// велика картка «Кінотеатр» (головна)
function cinemaCard(m) {
  return `<article class="ccard">
    <a class="cpic" href="film.html?id=${m.id}">${posterHtml(m)}</a>
    <div class="cbody">
      <h3>${esc(m.title)}</h3>
      <div class="csub">${m.rating != null ? `<span class="ystar">★</span> ${esc(m.rating)} · ` : ""}${durText(m.durationMinutes)}</div>
      <div class="gtags">${genresOf(m).slice(0, 3).map(g => `<span class="gtag">${esc(g)}</span>`).join("")}</div>
      <div class="cbtns">
        <a class="btn dark" href="film.html?id=${m.id}">${t("common.details")}</a>
        <a class="btn" href="booking.html?movie=${m.id}">${t("common.tickets")}</a>
      </div>
    </div>
  </article>`;
}

// картка з плашкою рейтингу/тривалості (каталог, «скоро у прокаті»)
function filmCard(m, soon) {
  return `<a class="film-card" href="film.html?id=${m.id}">
    <div class="pic">${posterHtml(m)}
      <div class="info">
        <span>${m.rating != null ? `<b class="imdb">IMDb</b>${esc(m.rating)}` : ""}</span>
        <span>${CLOCK} ${durText(m.durationMinutes)}</span>
        ${soon && m.releaseDate ? `<span class="date">${fmtDate(m.releaseDate)}</span>` : ""}
      </div>
    </div>
    <div class="name">${esc(m.title)}</div>
    <div class="gtags film-tags">
      ${genresOf(m).slice(0, 3).map(g => `<span class="gtag">${esc(g)}</span>`).join("")}
      ${m.ageRating ? `<span class="gtag">${esc(m.ageRating)}</span>` : ""}
    </div>
  </a>`;
}

function wireRail(root) {
  root.querySelectorAll(".railwrap").forEach(w => {
    const r = w.querySelector(".rail");
    w.querySelector(".l").onclick = () => r.scrollBy({ left: -r.clientWidth, behavior: "smooth" });
    w.querySelector(".r").onclick = () => r.scrollBy({ left: r.clientWidth, behavior: "smooth" });
    const upd = () => w.classList.toggle("noscroll", r.scrollWidth <= r.clientWidth + 2);
    upd();
    addEventListener("resize", upd);
  });
}

// ---------- шапка і підвал ----------
function header(active) {
    const right = USER
    ? USER.role === "Admin" ? `<a class="btn dark" href="profile.html" title="${t("nav.myProfile")}">${t("nav.myProfile")}</a>` : `<a class="avatar" href="profile.html" title="${t("nav.myProfile")}">${USER.avatarUrl ? `<img src="${esc(USER.avatarUrl)}" alt="">` : esc((USER.name || "?").charAt(0).toUpperCase())}</a>`
    : `<a class="btn dark" href="login.html">${t("nav.signIn")}</a>
       <a class="btn" href="login.html?tab=register" translate="no"><span translate="no">Реєстрація</span></a>`;
  document.getElementById("header").innerHTML = `
    <header class="top"><div class="wrap">
      <a class="brand" href="index.html"><img src="images/logo.png" alt=""><span>${t("common.brand")}</span></a>
      <nav class="hnav">
        <div class="dd">
          <button class="ddbtn" type="button">${t("nav.movies")} <i>▾</i></button>
          <div class="ddmenu"><a href="catalog.html">${t("nav.nowShowing")}</a><a href="index.html#soon">${t("nav.comingSoon")}</a></div>
        </div>
        <a href="schedule.html">${t("nav.schedule")}</a>
        <a href="index.html#soon">${t("nav.upcoming")}</a>
        ${USER && ["Manager", "Admin"].includes(USER.role) ? `<a href="manager.html">${t("nav.requests")}</a>` : ""}
        ${USER && USER.role === "Admin" && active !== "admin" ? `<a href="admin.html">${t("nav.admin")}</a>` : ""}
      </nav>
      <div class="hsearch-box">
        <form class="hsearch" role="search" onsubmit="event.preventDefault();location.href='catalog.html?q='+encodeURIComponent(this.q.value.trim())">
          <span class="hsearch-icon" aria-hidden="true">${ICON('<circle cx="11" cy="11" r="7"/><path d="m20 20-4-4"/>')}</span>
          <input name="q" placeholder="${t("nav.search")}" aria-label="${t("nav.search")}" autocomplete="off" aria-controls="movie-search-popover" aria-expanded="false">
        </form>
        <div class="search-popover" id="movie-search-popover" role="dialog" aria-label="${t("nav.search")}" hidden></div>
      </div>
      <a class="hlink" href="private.html">${t("nav.privateShow")}</a>
      <div class="hauth">${right}</div>
    </div></header>`;
  wireHeaderSearch();
}

function wireHeaderSearch() {
  const input = document.querySelector(".hsearch input");
  const popover = document.getElementById("movie-search-popover");
  if (!input || !popover) return;
  let movies = null;
  let timer = 0;
  let requestId = 0;
  const close = () => {
    popover.hidden = true;
    input.setAttribute("aria-expanded", "false");
  };
  const show = async () => {
    const query = input.value.trim();
    if (!query) { close(); return; }
    const current = ++requestId;
    popover.hidden = false;
    input.setAttribute("aria-expanded", "true");
    popover.innerHTML = `<p class="search-loading">${t("common.loading")}</p>`;
    try {
      movies ||= await api("/movies");
      if (current !== requestId) return;
      const q = query.toLocaleLowerCase("uk-UA");
      const matches = movies.filter(movie => [movie.title, movie.genre, movie.director, movie.cast]
        .some(value => String(value || "").toLocaleLowerCase("uk-UA").includes(q)));
      const newest = movie => { const time = Date.parse(movie.releaseDate || ""); return Number.isFinite(time) ? time : 0; };
      const recommendations = movies.filter(movie => movie.publicationStatus !== "Draft")
        .slice().sort((a, b) => (Number(b.rating) || 0) - (Number(a.rating) || 0) || newest(b) - newest(a) || a.id - b.id);
      const items = (matches.length ? matches : recommendations).slice(0, 3);
      const genres = [...new Set(items.flatMap(genresOf))].slice(0, 5);
      const directors = [...new Set(items.map(movie => String(movie.director || "").trim()).filter(Boolean))].slice(0, 3);
      const yearOf = movie => movie.releaseDate ? new Date(movie.releaseDate).getFullYear() : movie.year || "";
      popover.innerHTML = `
        ${items.length ? `<section class="search-group"><h2>${matches.length ? "ФІЛЬМИ" : "РЕКОМЕНДОВАНІ ФІЛЬМИ"}</h2><div class="search-matches">${items.map(movie => `
          <a class="search-match" href="film.html?id=${movie.id}">
            <span class="search-poster">${movie.posterUrl ? `<img src="${esc(movie.posterUrl)}" alt="">` : ""}</span>
            <span class="search-match-copy"><b>${esc(movie.title)}</b><small>${esc(genresOf(movie)[0] || "")}${yearOf(movie) ? ` · ${yearOf(movie)}` : ""}</small></span>
          </a>`).join("")}</div></section>` : `<p class="search-empty">За запитом «${esc(query)}» фільмів не знайдено.</p>`}
        ${genres.length ? `<section class="search-group"><h2>ЖАНРИ</h2><div class="search-chips">${genres.map(genre => `<a class="search-chip" href="catalog.html?q=${encodeURIComponent(genre)}">${esc(genre)}</a>`).join("")}</div></section>` : ""}
        ${directors.length ? `<section class="search-group"><h2>РЕЖИСЕРИ</h2><div class="search-directors">${directors.map(director => `<a href="catalog.html?q=${encodeURIComponent(director)}">${esc(director)}</a>`).join("")}</div></section>` : ""}
        <a class="search-all" href="catalog.html?q=${encodeURIComponent(query)}"><b>Показати всі результати за «${esc(query)}»</b><small>Enter — перейти до результатів · Esc — закрити</small></a>`;
    } catch (error) {
      if (current !== requestId) return;
      close();
      toast(error.detail || error.message || t("common.error"));
    }
  };
  input.addEventListener("input", () => {
    clearTimeout(timer);
    timer = setTimeout(show, 180);
  });
  input.addEventListener("focus", () => { if (input.value.trim()) show(); });
  input.addEventListener("keydown", event => {
    if (event.key === "Escape") { close(); input.blur(); }
  });
  document.addEventListener("pointerdown", event => {
    if (!event.target.closest(".hsearch-box")) close();
  });
}

const ICON = (body) => `<svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">${body}</svg>`;
const ICONS = {
  phone: ICON('<path d="M22 16.92v3a2 2 0 0 1-2.18 2 19.79 19.79 0 0 1-8.63-3.07 19.5 19.5 0 0 1-6-6 19.79 19.79 0 0 1-3.07-8.67A2 2 0 0 1 4.11 2h3a2 2 0 0 1 2 1.72 12.84 12.84 0 0 0 .7 2.81 2 2 0 0 1-.45 2.11L8.09 9.91a16 16 0 0 0 6 6l1.27-1.27a2 2 0 0 1 2.11-.45 12.84 12.84 0 0 0 2.81.7A2 2 0 0 1 22 16.92z"/>'),
  mail: ICON('<path d="M4 4h16c1.1 0 2 .9 2 2v12c0 1.1-.9 2-2 2H4c-1.1 0-2-.9-2-2V6c0-1.1.9-2 2-2z"/><polyline points="22,6 12,13 2,6"/>'),
  pin: ICON('<path d="M21 10c0 7-9 13-9 13s-9-6-9-13a9 9 0 0 1 18 0z"/><circle cx="12" cy="10" r="3"/>'),
  fb: ICON('<path d="M18 2h-3a5 5 0 0 0-5 5v3H7v4h3v8h4v-8h3l1-4h-4V7a1 1 0 0 1 1-1h3z"/>'),
  ig: ICON('<rect x="2" y="2" width="20" height="20" rx="5"/><path d="M16 11.37A4 4 0 1 1 12.63 8 4 4 0 0 1 16 11.37z"/><line x1="17.5" y1="6.5" x2="17.51" y2="6.5"/>'),
  tg: ICON('<line x1="22" y1="2" x2="11" y2="13"/><polygon points="22 2 15 22 11 13 2 9 22 2"/>'),
  yt: ICON('<path d="M22.54 6.42a2.78 2.78 0 0 0-1.94-2C18.88 4 12 4 12 4s-6.88 0-8.6.46a2.78 2.78 0 0 0-1.94 2A29 29 0 0 0 1 11.75a29 29 0 0 0 .46 5.33A2.78 2.78 0 0 0 3.4 19c1.72.46 8.6.46 8.6.46s6.88 0 8.6-.46a2.78 2.78 0 0 0 1.94-2 29 29 0 0 0 .46-5.25 29 29 0 0 0-.46-5.33z"/><polygon points="9.75 15.02 15.5 11.75 9.75 8.48 9.75 15.02"/>'),
};

function footer() {
  const el = document.getElementById("footer");
  if (!el) return;
  el.innerHTML = `<footer class="big"><div class="wrap">
    <div class="foot4">
      <div>
        <a class="fbrand" href="index.html"><img src="images/logo.png" alt="" onerror="this.remove()"><span>${t("common.brand")}</span></a>
        <p>${t("footer.description")}</p>
      </div>
      <div><h4>${t("footer.contacts")}</h4><ul>
        <li>${ICONS.phone} +38 (0XX) XXX XX XX</li>
        <li>${ICONS.mail} info@pokaz-tinei.ua</li>
        <li>${ICONS.pin} ${t("footer.location")}</li></ul></div>
      <div><h4>${t("footer.navigation")}</h4><ul>
        <li><a href="catalog.html">${t("nav.nowShowing")}</a></li>
        <li><a href="catalog.html">${t("footer.bookTicket")}</a></li>
        <li><a href="private.html">${t("nav.privateShow")}</a></li>
        <li><a href="index.html">${t("footer.about")}</a></li></ul></div>
      <div><h4>${t("footer.social")}</h4>
        <div class="soc">
          <a href="https://www.facebook.com/" target="_blank" rel="noopener noreferrer" aria-label="Facebook">${ICONS.fb}</a>
          <a href="https://www.instagram.com/" target="_blank" rel="noopener noreferrer" aria-label="Instagram">${ICONS.ig}</a>
          <a href="https://telegram.org/" target="_blank" rel="noopener noreferrer" aria-label="Telegram">${ICONS.tg}</a>
          <a href="https://www.youtube.com/" target="_blank" rel="noopener noreferrer" aria-label="YouTube">${ICONS.yt}</a>
        </div></div>
    </div>
    <section class="tmdb-credit" aria-label="Кредити джерела даних">
      <a href="https://www.themoviedb.org/" target="_blank" rel="noopener noreferrer" aria-label="The Movie Database">
        <img src="images/tmdb-logo.svg" alt="The Movie Database (TMDB)">
      </a>
      <p>This product uses the TMDB API but is not endorsed or certified by TMDB.</p>
    </section>
    <div class="copy">${t("footer.copyright")}</div>
  </div></footer>`;
}

function confirmDialog(message, confirmLabel = "Підтвердити") {
  return new Promise(resolve => {
    const dialog = document.createElement("dialog");
    dialog.className = "confirm-dialog";
    dialog.innerHTML = `<form method="dialog" class="confirm-dialog-card">
      <div class="confirm-dialog-heading"><h2>Підтвердіть дію</h2><button class="confirm-dialog-close" value="cancel" aria-label="Закрити">×</button></div>
      <p></p><div class="confirm-dialog-actions"><button class="btn dark" value="cancel">Назад</button><button class="btn" value="confirm"></button></div>
    </form>`;
    dialog.querySelector("p").textContent = message;
    dialog.querySelector('[value="confirm"]').textContent = confirmLabel;
    dialog.addEventListener("close", () => { const accepted = dialog.returnValue === "confirm"; dialog.remove(); resolve(accepted); }, { once: true });
    dialog.addEventListener("click", event => { if (event.target === dialog) dialog.close("cancel"); });
    document.body.append(dialog);
    dialog.showModal();
    dialog.querySelector('[value="cancel"]').focus();
  });
}

function confirmTicketCancellation(order) {
  return new Promise(resolve => {
    const dialog = document.createElement("dialog");
    const movie = order.movie || {};
    const session = order.session || {};
    const seatCodes = (order.seats || []).map(seat => seat.code);
    const date = new Date(session.startTime);
    const dateLabel = `${cap(date.toLocaleDateString("uk-UA", { weekday: "short" }))}, ${fmtDate(session.startTime)} · ${fmtTime(session.startTime)}`;
    dialog.className = "confirm-dialog cancel-ticket-dialog";
    dialog.innerHTML = `<form method="dialog" class="cancel-ticket-card">
      <div class="confirm-dialog-heading"><h2>Скасувати бронювання?</h2><button class="confirm-dialog-close" value="cancel" aria-label="Закрити">×</button></div>
      <div class="cancel-ticket-summary"><strong></strong><strong></strong><span></span></div>
      <div class="cancel-ticket-refund">Скасування доступне не пізніше ніж за 2 години до сеансу.<br>Після скасування ми надішлемо запит на повернення оплати карткою. Термін зарахування залежить від банку.</div>
      <label class="cancel-ticket-reason">Причина (необов’язково)<select name="reason"><option>Змінилися плани</option><option>Обрав інший сеанс</option><option>Помилково придбав</option><option>Інше</option></select></label>
      <div class="cancel-ticket-actions"><button class="btn dark" value="cancel">Залишити квиток</button><button class="btn" value="confirm">Так, скасувати</button></div>
    </form>`;
    const details = dialog.querySelectorAll(".cancel-ticket-summary > *");
    details[0].textContent = `${movie.title || "Фільм"} · ${dateLabel}`;
    details[1].textContent = seatsText(seatCodes);
    details[2].textContent = `${price(order.total)} грн`;
    dialog.addEventListener("close", () => { const accepted = dialog.returnValue === "confirm"; dialog.remove(); resolve(accepted); }, { once: true });
    dialog.addEventListener("click", event => { if (event.target === dialog) dialog.close("cancel"); });
    document.body.append(dialog);
    dialog.showModal();
    dialog.querySelector('[value="cancel"]').focus();
  });
}

function enhanceSelects(root = document) {
  const selects = root.matches?.("select:not([data-select-enhanced])")
    ? [root, ...root.querySelectorAll("select:not([data-select-enhanced])")]
    : root.querySelectorAll("select:not([data-select-enhanced])");
  selects.forEach(select => {
    if (select.dataset.selectEnhanced) return;
    select.dataset.selectEnhanced = "true";
    const originalWidth = getComputedStyle(select).width;
    const wrapper = document.createElement("div");
    wrapper.className = "select-control";
    wrapper.style.width = originalWidth === "auto" ? "100%" : originalWidth;
    const originalMinWidth = getComputedStyle(select).minWidth;
    if (originalMinWidth && originalMinWidth !== "0px") wrapper.style.minWidth = originalMinWidth;
    select.parentNode.insertBefore(wrapper, select);
    wrapper.append(select);
    select.classList.add("select-native");
    select.tabIndex = -1;
    select.setAttribute("aria-hidden", "true");

    const trigger = document.createElement("button");
    trigger.type = "button";
    trigger.className = "select-trigger";
    trigger.setAttribute("aria-haspopup", "listbox");
    trigger.setAttribute("aria-expanded", "false");
    const listId = `select-list-${Math.random().toString(36).slice(2, 10)}`;
    trigger.setAttribute("aria-controls", listId);
    const label = select.labels?.[0];
    const labelText = label ? label.textContent.replace(select.textContent, "").trim() : "";
    trigger.setAttribute("aria-label", select.getAttribute("aria-label") || labelText || select.id.replace(/[-_]/g, " ") || "Виберіть значення");
    trigger.innerHTML = '<span class="select-current"></span><span class="select-chevron" aria-hidden="true">⌄</span>';
    const current = trigger.querySelector(".select-current");
    const menu = document.createElement("div");
    menu.id = listId;
    menu.className = "select-menu";
    menu.setAttribute("role", "listbox");
    menu.hidden = true;
    menu.setAttribute("aria-label", trigger.getAttribute("aria-label"));
    wrapper.append(trigger, menu);

    const sync = () => {
      const selected = select.options[select.selectedIndex];
      current.textContent = selected?.textContent.trim() || "Виберіть значення";
      trigger.disabled = select.disabled;
      trigger.setAttribute("aria-required", String(select.required));
      wrapper.classList.toggle("is-disabled", select.disabled);
      menu.querySelectorAll(".select-option").forEach((item, index) => {
        item.setAttribute("aria-selected", String(index === select.selectedIndex));
        item.disabled = select.options[index]?.disabled || false;
      });
    };
    const rebuild = () => {
      menu.replaceChildren();
      Array.from(select.options).forEach((option, index) => {
        const item = document.createElement("button");
        item.type = "button";
        item.className = "select-option";
        item.setAttribute("role", "option");
        item.setAttribute("aria-selected", String(index === select.selectedIndex));
        item.disabled = option.disabled;
        item.textContent = option.textContent.trim();
        item.addEventListener("click", () => {
          if (option.disabled) return;
          select.value = option.value;
          select.dispatchEvent(new Event("input", { bubbles: true }));
          select.dispatchEvent(new Event("change", { bubbles: true }));
          sync();
          close();
          trigger.focus();
        });
        menu.append(item);
      });
      sync();
    };
    const close = () => {
      wrapper.classList.remove("open", "opens-up");
      menu.hidden = true;
      trigger.setAttribute("aria-expanded", "false");
    };
    const open = focusSelected => {
      if (select.disabled) return;
      document.querySelectorAll(".select-control.open").forEach(other => {
        if (other !== wrapper) other.querySelector(".select-trigger")?.click();
      });
      menu.hidden = false;
      wrapper.classList.add("open");
      trigger.setAttribute("aria-expanded", "true");
      const rect = trigger.getBoundingClientRect();
      const menuHeight = Math.min(menu.scrollHeight || 280, 280);
      wrapper.classList.toggle("opens-up", window.innerHeight - rect.bottom < Math.min(menuHeight, 180) && rect.top > menuHeight);
      if (focusSelected) (menu.querySelector('[aria-selected="true"]:not(:disabled)') || menu.querySelector(".select-option:not(:disabled)"))?.focus();
    };
    const moveFocus = direction => {
      const options = [...menu.querySelectorAll(".select-option:not(:disabled)")];
      const index = options.indexOf(document.activeElement);
      options[Math.max(0, Math.min(options.length - 1, index + direction))]?.focus();
    };
    trigger.addEventListener("click", () => menu.hidden ? open(false) : close());
    trigger.addEventListener("keydown", event => {
      if (["ArrowDown", "ArrowUp"].includes(event.key)) { event.preventDefault(); open(true); }
      else if (["Enter", " "].includes(event.key)) { event.preventDefault(); menu.hidden ? open(true) : close(); }
      else if (event.key === "Escape") close();
    });
    menu.addEventListener("keydown", event => {
      if (event.key === "ArrowDown") { event.preventDefault(); moveFocus(1); }
      else if (event.key === "ArrowUp") { event.preventDefault(); moveFocus(-1); }
      else if (event.key === "Home") { event.preventDefault(); menu.querySelector(".select-option:not(:disabled)")?.focus(); }
      else if (event.key === "End") { event.preventDefault(); [...menu.querySelectorAll(".select-option:not(:disabled)")].at(-1)?.focus(); }
      else if (event.key === "Escape") { event.preventDefault(); close(); trigger.focus(); }
    });
    select.addEventListener("change", sync);
    select.form?.addEventListener("reset", () => setTimeout(sync));
    select.addEventListener("invalid", event => { event.preventDefault(); trigger.focus(); open(true); });
    const nativeValue = Object.getOwnPropertyDescriptor(HTMLSelectElement.prototype, "value");
    Object.defineProperty(select, "value", {
      configurable: true,
      get() { return nativeValue.get.call(this); },
      set(value) { nativeValue.set.call(this, value); sync(); }
    });
    new MutationObserver(rebuild).observe(select, { childList: true, subtree: true, attributes: true, attributeFilter: ["disabled", "selected"] });
    if (label) label.addEventListener("click", event => {
      if (event.target === label || (event.target.nodeType === Node.TEXT_NODE && event.target.parentElement === label)) {
        event.preventDefault(); trigger.focus(); trigger.click();
      }
    });
    rebuild();
  });
}

function installSelectEnhancements() {
  enhanceSelects();
  new MutationObserver(records => records.forEach(record => record.addedNodes.forEach(node => {
    if (node.nodeType === Node.ELEMENT_NODE) enhanceSelects(node);
  }))).observe(document.body, { childList: true, subtree: true });
  document.addEventListener("pointerdown", event => {
    if (!event.target.closest(".select-control")) document.querySelectorAll(".select-control.open").forEach(wrapper => wrapper.querySelector(".select-trigger")?.click());
  });
  document.addEventListener("keydown", event => {
    if (event.key === "Escape") document.querySelectorAll(".select-control.open").forEach(wrapper => wrapper.querySelector(".select-trigger")?.click());
  });
}
if (document.readyState === "loading") document.addEventListener("DOMContentLoaded", installSelectEnhancements, { once: true });
else installSelectEnhancements();
// ---------- місця, кроки, QR, телефон ----------
const ROWS_N = 5, SEATS_N = 8, VIP_ROW = 5, FEE_RATE = 0.05;
const seatCode = (r, s) => `${r}-${s}`;
const parseSeat = c => { const [r, s] = String(c).split("-").map(Number); return { r, s }; };
const isVipSeat = c => parseSeat(c).r === VIP_ROW;
const orderLabel = n => String(n || "").replace(/^PT-/, t("common.orderPrefix"));

function seatsText(codes) {
  const by = new Map();
  [...codes].map(parseSeat).sort((a, b) => a.r - b.r || a.s - b.s).forEach(x => {
    if (!by.has(x.r)) by.set(x.r, []);
    by.get(x.r).push(x.s);
  });
  return [...by].map(([r, ss]) => `${t("common.row", { row: r })}, ${t(ss.length > 1 ? "common.seats" : "common.seat")} ${ss.join(", ")}`).join("; ");
}

function stepper(n) {
  const L = [t("common.steps.seats"), t("common.steps.contact"), t("common.steps.payment"), t("common.steps.ticket")];
  return `<div class="steps">${L.map((t, i) =>
    `${i ? '<span class="step-line"></span>' : ""}<span class="step ${i < n ? "on" : ""}"><i>${i + 1}</i>${t}</span>`).join("")}</div>`;
}

function drawQR(el, text, size) {
  if (window.QRCode) {
    el.innerHTML = "";
    const theme = getComputedStyle(document.documentElement);
    new QRCode(el, { text, width: size, height: size, colorDark: theme.getPropertyValue("--black").trim(), colorLight: theme.getPropertyValue("--text").trim(), correctLevel: QRCode.CorrectLevel.M });
  } else {
    el.textContent = text;
  }
}

function maskPhone(el) {
  const fmt = v => {
    let d = v.replace(/\D/g, "");
    if (d.startsWith("380")) d = d.slice(3); else if (d.startsWith("0")) d = d.slice(1);
    d = d.slice(0, 9);
    const p = [d.slice(0, 2), d.slice(2, 5), d.slice(5, 7), d.slice(7, 9)].filter(Boolean);
    return "+380" + (p.length ? " " + p.join(" ") : "");
  };
  el.addEventListener("input", () => { el.value = fmt(el.value); });
  el.addEventListener("focus", () => { if (!el.value) el.value = "+380 "; });
}
const phoneOk = v => /^\+380 \d{2} \d{3} \d{2} \d{2}$/.test(v);
const emailOk = v => /^\S+@\S+\.\S+$/.test(v);
const cap = s => s.charAt(0).toUpperCase() + s.slice(1);
