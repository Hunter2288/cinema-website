header("admin");

const byId = id => document.getElementById(id);
const movieDialog = byId("movie-dialog");
const movieForm = byId("movie-form");
const movieDeleteDialog = byId("delete-dialog");
const asset = name => `images/admin-catalog/${name}`;
const pageSize = 6;
let page = 1;
let totalPages = 1;
let currentItems = [];
let editingId = null;
let deletingMovieId = null;
let searchTimer;

if (!USER) location.replace("login.html?next=admin-movies.html");
else if (USER.role !== "Admin") location.replace("403.html");
else loadMovies();

function message(text, type = "") {
  const box = byId("admin-message");
  box.textContent = text;
  box.className = type;
}

function statusHtml(status) {
  const presets = {
    Published: ["Опубліковано", "73f9ac555f10dce3.svg", "106px"],
    Draft: ["Чернетка", "cb8d464ea6649b7d.svg", "78px"],
    Archived: ["Архів", "ab9555ad2af06f0b.svg", "57px"],
  };
  const [label, image, width] = presets[status] || presets.Draft;
  return `<span class="admin-status" style="width:${width}"><img src="${asset(image)}" alt=""><span>${label}</span></span>`;
}

function renderRows(items) {
  const body = byId("movie-rows");
  if (!items.length) {
    body.innerHTML = '<tr><td colspan="10" class="admin-loading">За цими фільтрами нічого не знайдено.</td></tr>';
    return;
  }
  body.innerHTML = items.map(({ movie: m, sessionCount }) => `
    <tr data-id="${m.id}">
      <td class="check-col"><input class="movie-check" type="checkbox" value="${m.id}" aria-label="Вибрати ${esc(m.title)}"></td>
      <td class="poster-col"><img class="admin-poster" src="${esc(m.posterUrl || asset("10d40c2595999525.png"))}" alt="Постер: ${esc(m.title)}" loading="lazy" onerror="this.src='${asset("4e0aba36144c0084.png")}'"></td>
      <td></td><td class="movie-title">${esc(m.title)}</td><td>${esc(m.genre)}</td>
      <td class="admin-muted">${m.year ?? "—"}</td><td class="admin-muted">${m.durationMinutes} хв</td>
      <td>${statusHtml(m.publicationStatus)}</td><td>${sessionCount}</td>
      <td><div class="admin-actions">
        <button class="admin-icon-btn" data-action="view" title="Переглянути" aria-label="Переглянути"><img src="${asset("bfca558cb1859bf7.svg")}" alt=""></button>
        <button class="admin-icon-btn" data-action="edit" title="Редагувати" aria-label="Редагувати"><img src="${asset("3850d1f4020228cf.svg")}" alt=""></button>
        <button class="admin-icon-btn" data-action="delete" title="Видалити" aria-label="Видалити"><img src="${asset("aeb214ee7b728fd8.svg")}" alt=""></button>
      </div></td>
    </tr>`).join("");

  body.querySelectorAll("[data-action]").forEach(button => button.addEventListener("click", () => {
    const row = button.closest("tr");
    const id = Number(row.dataset.id);
    const movie = currentItems.find(item => item.movie.id === id)?.movie;
    if (button.dataset.action === "edit") openEditor(id);
    if (button.dataset.action === "delete") deleteMovie(id);
    if (button.dataset.action === "view") {
      if (movie?.publicationStatus === "Published") window.open(`film.html?id=${id}`, "_blank", "noopener");
      else message("Опублікуйте фільм, щоб переглянути його на сайті.", "error");
    }
  }));
}

function renderPager(total) {
  byId("result-count").textContent = total
    ? `Показано ${(page - 1) * pageSize + 1}–${Math.min(page * pageSize, total)} із ${total}`
    : "Показано 0 із 0";
  byId("page-prev").disabled = page <= 1;
  byId("page-next").disabled = page >= totalPages;
  const start = Math.max(1, Math.min(page - 1, totalPages - 3));
  const end = Math.min(totalPages, start + 3);
  byId("page-numbers").innerHTML = Array.from({ length: Math.max(0, end - start + 1) }, (_, i) => start + i)
    .map(n => `<button class="admin-page-num ${n === page ? "current" : ""}" data-page="${n}">${n}</button>`).join("");
  byId("page-numbers").querySelectorAll("[data-page]").forEach(button => button.onclick = () => { page = Number(button.dataset.page); loadMovies(); });
}

async function loadMovies() {
  message("");
  byId("movie-rows").innerHTML = '<tr><td colspan="10" class="admin-loading">Завантаження…</td></tr>';
  const params = new URLSearchParams({ page, pageSize });
  if (byId("search").value.trim()) params.set("search", byId("search").value.trim());
  if (byId("genre").value) params.set("genre", byId("genre").value);
  if (byId("status").value) params.set("status", byId("status").value);
  try {
    const result = await api(`/movies/admin?${params}`);
    currentItems = result.items;
    totalPages = Math.max(1, result.totalPages);
    renderRows(result.items);
    renderPager(result.total);
    const genreSelect = byId("genre");
    const selectedGenre = genreSelect.value;
    genreSelect.innerHTML = '<option value="">Усі жанри</option>' + result.genres.map(g => `<option value="${esc(g)}">${esc(g)}</option>`).join("");
    genreSelect.value = selectedGenre;
    byId("select-page").checked = false;
  } catch (error) {
    byId("movie-rows").innerHTML = `<tr><td colspan="10" class="admin-loading">${esc(error.message)}</td></tr>`;
    message(error.message, "error");
  }
}

function selectedIds() {
  return [...document.querySelectorAll(".movie-check:checked")].map(input => Number(input.value));
}

async function changeStatuses(status) {
  const ids = selectedIds();
  if (!ids.length) return message("Спочатку виберіть фільми.", "error");
  try {
    await api("/movies/admin/status", { method: "POST", body: JSON.stringify({ movieIds: ids, status }) });
    message("Статус фільмів оновлено.", "success");
    await loadMovies();
  } catch (error) { message(error.message, "error"); }
}

function deleteMovie(id) {
  const record = currentItems.find(item => item.movie.id === id);
  if (!record) return;
  deletingMovieId = id;
  byId("delete-title").textContent = `Видалити фільм «${record.movie.title}»?`;
  byId("delete-session-impact").textContent = record.sessionCount
    ? `Фільм має ${record.sessionCount} сеансів. Його не можна видалити, поки вони прив'язані.`
    : "Буде видалено картку фільму.";
  byId("delete-booking-impact").textContent = record.activeBookingCount
    ? `Є активні бронювання (${record.activeBookingCount} квитків).` : "";
  byId("delete-acknowledge").checked = false;
  byId("delete-acknowledge").disabled = record.sessionCount > 0;
  byId("delete-confirm").hidden = record.sessionCount > 0;
  byId("delete-archive").hidden = record.sessionCount === 0;
  byId("delete-confirm").disabled = true;
  movieDeleteDialog.showModal();
}

async function confirmDeleteMovie() {
  const id = deletingMovieId;
  if (!id || !byId("delete-acknowledge").checked) return;
  try {
    await api(`/movies/${id}`, { method: "DELETE" });
    movieDeleteDialog.close();
    message("Фільм видалено.", "success");
    await loadMovies();
  } catch (error) { message(error.message, "error"); }
}

function setForm(movie = {}) {
  const values = { ...movie, releaseDate: movie.releaseDate ? movie.releaseDate.slice(0, 10) : "" };
  for (const [key, value] of Object.entries(values)) {
    const field = movieForm.elements.namedItem(key);
    if (field) field.value = value ?? "";
  }
}

function openNewMovie() {
  editingId = null;
  movieForm.reset();
  movieForm.elements.publicationStatus.value = "Draft";
  byId("dialog-title").textContent = "Додати фільм";
  movieDialog.showModal();
}

async function openEditor(id) {
  try {
    const movie = await api(`/movies/admin/${id}`);
    editingId = id;
    movieForm.reset();
    setForm(movie);
    byId("dialog-title").textContent = "Редагувати фільм";
    movieDialog.showModal();
  } catch (error) { message(error.message, "error"); }
}

function formPayload() {
  const form = Object.fromEntries(new FormData(movieForm).entries());
  for (const key of ["year", "durationMinutes", "rating"]) form[key] = form[key] === "" ? null : Number(form[key]);
  form.releaseDate = form.releaseDate ? new Date(`${form.releaseDate}T00:00:00`).toISOString() : null;
  for (const key of ["posterUrl", "backdropUrl", "trailerUrl", "director", "cast", "language", "format", "country", "stills", "ageRating"]) {
    form[key] = form[key]?.trim() || null;
  }
  return form;
}

byId("add-movie").onclick = openNewMovie;
byId("dialog-close").onclick = () => movieDialog.close();
byId("dialog-cancel").onclick = () => movieDialog.close();
byId("select-page").onchange = event => document.querySelectorAll(".movie-check").forEach(input => { input.checked = event.target.checked; });
byId("page-prev").onclick = () => { if (page > 1) { page--; loadMovies(); } };
byId("page-next").onclick = () => { if (page < totalPages) { page++; loadMovies(); } };
byId("bulk-publish").onclick = () => changeStatuses("Published");
byId("bulk-archive").onclick = () => changeStatuses("Archived");
byId("delete-close").onclick = byId("delete-cancel").onclick = () => movieDeleteDialog.close();
byId("delete-acknowledge").onchange = event => { byId("delete-confirm").disabled = !event.target.checked; };
byId("delete-confirm").onclick = confirmDeleteMovie;
byId("delete-archive").onclick = async () => {
  if (!deletingMovieId) return;
  try {
    await api("/movies/admin/status", { method: "POST", body: JSON.stringify({ movieIds: [deletingMovieId], status: "Archived" }) });
    movieDeleteDialog.close();
    message("Фільм переміщено в архів; сеанси й бронювання збережено.", "success");
    await loadMovies();
  } catch (error) { message(error.message, "error"); }
};
byId("bulk-delete").onclick = async () => {
  const ids = selectedIds();
  if (!ids.length) return message("Спочатку виберіть фільми.", "error");
  if (!confirm(`Видалити ${ids.length} вибраних фільмів? Фільми із сеансами залишаться.`)) return;
  try {
    await api("/movies/admin/delete", { method: "POST", body: JSON.stringify({ movieIds: ids }) });
    message("Фільми видалено.", "success");
    await loadMovies();
  } catch (error) { message(error.message, "error"); }
};
byId("search").oninput = () => { clearTimeout(searchTimer); searchTimer = setTimeout(() => { page = 1; loadMovies(); }, 250); };
byId("genre").onchange = byId("status").onchange = () => { page = 1; loadMovies(); };
movieForm.onsubmit = async event => {
  event.preventDefault();
  const submit = movieForm.querySelector('[type="submit"]');
  submit.disabled = true;
  try {
    const payload = formPayload();
    if (editingId) await api(`/movies/${editingId}`, { method: "PUT", body: JSON.stringify(payload) });
    else await api("/movies", { method: "POST", body: JSON.stringify(payload) });
    movieDialog.close();
    message(editingId ? "Зміни збережено." : "Фільм додано.", "success");
    await loadMovies();
  } catch (error) { message(error.message, "error"); }
  finally { submit.disabled = false; }
};
