header("admin"); footer();

const $ = id => document.getElementById(id);
const dialog = $("session-dialog");
const form = $("session-form");
const calendar = $("calendar");
const today = new Date();
let cursor = new Date(today.getFullYear(), today.getMonth(), today.getDate());
let view = "month";
let sessions = [];
let movies = [];
let editing = null;

if (!USER) location.replace("login.html?next=admin-sessions.html");
else if (USER.role !== "Admin") location.replace("403.html");
else initialize();

function dayStart(date) { return new Date(date.getFullYear(), date.getMonth(), date.getDate()); }
function dateKey(date) { return `${date.getFullYear()}-${String(date.getMonth()+1).padStart(2,"0")}-${String(date.getDate()).padStart(2,"0")}`; }
function localDateTime(date) { const d = new Date(date); return `${dateKey(d)}T${String(d.getHours()).padStart(2,"0")}:${String(d.getMinutes()).padStart(2,"0")}`; }
function message(text, type = "") { const el = $("admin-message"); el.textContent = text; el.className = type; }
function monday(date) { const d = dayStart(date); d.setDate(d.getDate() - (d.getDay() + 6) % 7); return d; }
function monthTitle(date) { return date.toLocaleDateString("uk-UA", { month:"long", year:"numeric" }); }

async function initialize() {
  try {
    const [movieResult] = await Promise.all([api("/movies/admin?page=1&pageSize=50")]);
    movies = movieResult.items || [];
    $("session-movie").innerHTML = movies.map(({movie}) => `<option value="${movie.id}">${esc(movie.title)}${movie.publicationStatus !== "Published" ? ` (${esc(movie.publicationStatus)})` : ""}</option>`).join("");
    if (!movies.length) message(uiResources.text("auto.6530b97660"));
    await loadCalendar();
  } catch (error) { message(error.message, "error"); }
}

async function loadCalendar() {
  let from, to;
  if (view === "month") { from = new Date(cursor.getFullYear(), cursor.getMonth(), 1); from = monday(from); to = new Date(from); to.setDate(to.getDate() + 42); }
  else if (view === "week") { from = monday(cursor); to = new Date(from); to.setDate(to.getDate() + 7); }
  else { from = dayStart(cursor); to = new Date(from); to.setDate(to.getDate() + 1); }
  try {
    sessions = await api(`/sessions/admin?from=${encodeURIComponent(from.toISOString())}&to=${encodeURIComponent(to.toISOString())}`);
    renderCalendar(from);
    message("");
  } catch (error) { calendar.innerHTML = `<p class="admin-loading">${esc(error.message)}</p>`; message(uiResources.text("auto.78536020fc"), "error"); }
}

function renderCalendar(from) {
  const days = view === "month" ? 42 : view === "week" ? 7 : 1;
  const start = view === "month" ? monday(new Date(cursor.getFullYear(), cursor.getMonth(), 1)) : from;
  $("calendar-title").textContent = view === "month" ? monthTitle(cursor) : view === "week" ? `${uiResources.date(start)} — ${uiResources.date(new Date(start.getFullYear(),start.getMonth(),start.getDate()+6))}` : uiResources.date(cursor);
  calendar.className = `calendar-grid ${view}-view`;
  const weekdays = [uiResources.text("auto.31a8ee2fb6"),uiResources.text("auto.839b2d5c5a"),uiResources.text("auto.7ec16b9e41"),uiResources.text("auto.956618723d"),uiResources.text("auto.4ca114c23b"),uiResources.text("auto.95dab017a4"),uiResources.text("auto.91e99edfcd")];
  calendar.innerHTML = (view === "day" ? "" : weekdays.map(day => `<div class="calendar-weekday">${day}</div>`).join("") ) + Array.from({length:days},(_,index) => {
    const date = new Date(start); date.setDate(date.getDate()+index);
    const key = dateKey(date);
    const events = sessions.filter(s => dateKey(new Date(s.startTime)) === key);
    const outside = view === "month" && date.getMonth() !== cursor.getMonth() ? " outside" : "";
    const todayClass = key === dateKey(today) ? " today" : "";
    return `<div class="calendar-cell${outside}" data-date="${key}" tabindex="0" aria-label="${uiResources.date(date)}"><span class="calendar-day-number${todayClass}">${date.getDate()}</span>${events.map(s => `<button class="calendar-event" draggable="true" data-id="${s.id}" title="${esc(s.movieTitle)} · ${esc(s.hall)}"><strong>${uiResources.time(s.startTime)} · ${esc(s.movieTitle)}</strong><span>${esc(s.hall)} · ${esc(s.location)}</span>${s.paidTicketCount ? `<span class="calendar-ticket-warning">${uiResources.text("auto.dfd88eee14")}${s.paidTicketCount}</span>` : ""}</button>`).join("")}</div>`;
  }).join("");
}

function openEditor(session = null, date = cursor) {
  if (!movies.length) { message(uiResources.text("auto.6530b97660"), "error"); return; }
  editing = session;
  $("session-dialog-title").textContent = session ? uiResources.text("auto.cd62f91baf") : uiResources.text("auto.c0a57f24e3");
  $("session-delete").hidden = !session;
  form.elements.movieId.value = session?.movieId ?? movies[0].movie.id;
  form.elements.startTime.value = localDateTime(session?.startTime ?? new Date(date.getFullYear(),date.getMonth(),date.getDate(),18,0));
  form.elements.hall.value = session?.hall ?? "";
  form.elements.location.value = session?.location ?? "";
  form.elements.price.value = session?.price ?? "";
  dialog.showModal();
}

$("add-session").addEventListener("click", () => openEditor());
$("session-close").addEventListener("click", () => dialog.close());
$("session-cancel").addEventListener("click", () => dialog.close());
$("calendar-prev").addEventListener("click", () => shiftCalendar(-1));
$("calendar-next").addEventListener("click", () => shiftCalendar(1));
$("calendar-today").addEventListener("click", () => { cursor = dayStart(today); loadCalendar(); });
document.querySelectorAll(".calendar-views button").forEach(button => button.addEventListener("click", () => {
  view = button.dataset.view;
  document.querySelectorAll(".calendar-views button").forEach(item => item.classList.toggle("selected", item === button));
  loadCalendar();
}));
function shiftCalendar(direction) {
  if (view === "month") cursor.setMonth(cursor.getMonth()+direction);
  else cursor.setDate(cursor.getDate()+direction*(view === "week" ? 7 : 1));
  loadCalendar();
}

calendar.addEventListener("click", event => {
  const eventButton = event.target.closest(".calendar-event");
  if (eventButton) { openEditor(sessions.find(item => item.id === Number(eventButton.dataset.id))); return; }
  const cell = event.target.closest(".calendar-cell");
  if (cell) { const [year,month,day] = cell.dataset.date.split("-").map(Number); cursor = new Date(year,month-1,day); openEditor(null,cursor); }
});
calendar.addEventListener("keydown", event => {
  if ((event.key === "Enter" || event.key === " ") && event.target.matches(".calendar-cell")) { event.preventDefault(); event.target.click(); }
});
calendar.addEventListener("dragstart", event => {
  const button = event.target.closest(".calendar-event");
  if (button) { event.dataTransfer.setData("text/plain",button.dataset.id); event.dataTransfer.effectAllowed = "move"; }
});
calendar.addEventListener("dragover", event => { const cell=event.target.closest(".calendar-cell"); if(cell){event.preventDefault();cell.classList.add("drop-target");} });
calendar.addEventListener("dragleave", event => event.target.closest(".calendar-cell")?.classList.remove("drop-target"));
calendar.addEventListener("drop", async event => {
  const cell=event.target.closest(".calendar-cell"), id=Number(event.dataTransfer.getData("text/plain")), session=sessions.find(item=>item.id===id);
  if (!cell || !session) return;
  event.preventDefault(); cell.classList.remove("drop-target");
  const [year,month,day]=cell.dataset.date.split("-").map(Number), moved=new Date(session.startTime), next=new Date(year,month-1,day,moved.getHours(),moved.getMinutes(),moved.getSeconds());
  await saveSession(session,{...session,startTime:next.toISOString()});
});

form.addEventListener("submit", async event => {
  event.preventDefault();
  const body={movieId:Number(form.elements.movieId.value),startTime:new Date(form.elements.startTime.value).toISOString(),hall:form.elements.hall.value.trim(),location:form.elements.location.value.trim(),price:Number(form.elements.price.value)};
  const submit=form.querySelector('[type="submit"]'); submit.disabled=true;
  try { await api(editing ? `/sessions/${editing.id}` : "/sessions",{method:editing?"PUT":"POST",body:JSON.stringify(body)}); dialog.close(); message(editing?uiResources.text("auto.044afa7baa"):uiResources.text("auto.86424a286c"),"success"); await loadCalendar(); }
  catch(error){message(error.message,"error");}
  finally{submit.disabled=false;}
});

$("session-delete").addEventListener("click", async () => {
  if (!editing) return;
  const salesWarning = editing.paidTicketCount ? `${uiResources.text("auto.1d3fb2a384")}${editing.paidTicketCount}${uiResources.text("auto.ab33444060")}` : "";
  if (!confirm(`${uiResources.text("auto.fc3fd23db5")}${editing.movieTitle}»?${salesWarning}${uiResources.text("auto.44f78943fb")}`)) return;
  try { await api(`/sessions/${editing.id}`,{method:"DELETE"}); dialog.close(); message(uiResources.text("auto.ce19cfe4a6"),"success"); await loadCalendar(); }
  catch(error){message(error.message,"error");}
});

async function saveSession(original, updated) {
  try {
    await api(`/sessions/${original.id}`,{method:"PUT",body:JSON.stringify({movieId:original.movieId,startTime:updated.startTime,hall:original.hall,location:original.location,price:original.price})});
    message(uiResources.text("auto.48cc955f43"),"success"); await loadCalendar();
  } catch(error){message(error.message,"error");await loadCalendar();}
}
