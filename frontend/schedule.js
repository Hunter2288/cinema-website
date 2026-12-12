header("films");footer();
const $=id=>document.getElementById(id);
let allSessions=[],availability=[],selectedDate=new Date(),weekStart=monday(new Date());
function dayStart(d){return new Date(d.getFullYear(),d.getMonth(),d.getDate());}
function monday(d){const x=dayStart(d);x.setDate(x.getDate()-(x.getDay()+6)%7);return x;}
function key(d){return `${d.getFullYear()}-${String(d.getMonth()+1).padStart(2,"0")}-${String(d.getDate()).padStart(2,"0")}`;}

async function initialize(){
  try{
    const [sessions,occupied]=await Promise.all([api("/sessions"),api("/tickets/availability")]);
    allSessions=sessions.filter(s=>new Date(s.startTime)>new Date());availability=occupied;
    fillFilters();renderWeek();renderSessions();
  }catch(error){$("session-list").innerHTML=`<p class="msg err">Не вдалося завантажити розклад. ${esc(error.message)}</p>`;}
}
function fillFilters(){
  const unique=values=>[...new Set(values.filter(Boolean))].sort((a,b)=>a.localeCompare(b,"uk"));
  $("filter-movie").insertAdjacentHTML("beforeend",unique(allSessions.map(s=>s.movieTitle)).map(v=>`<option>${esc(v)}</option>`).join(""));
  $("filter-location").insertAdjacentHTML("beforeend",unique(allSessions.map(s=>[s.hall,s.location].filter(Boolean).join(" · "))).map(v=>`<option>${esc(v)}</option>`).join(""));
  $("filter-format").insertAdjacentHTML("beforeend",unique(allSessions.map(s=>s.movieFormat)).map(v=>`<option>${esc(v)}</option>`).join(""));
}
function renderWeek(){
  const days=Array.from({length:7},(_,i)=>{const d=new Date(weekStart);d.setDate(d.getDate()+i);const count=allSessions.filter(s=>key(new Date(s.startTime))===key(d)).length;return {d,count};});
  $("schedule-days").innerHTML=days.map(({d,count})=>`<button type="button" class="schedule-day${key(d)===key(selectedDate)?" selected":""}" data-date="${key(d)}"><b>${d.toLocaleDateString("uk-UA",{weekday:"short"})}</b><strong>${d.getDate()}</strong><small>${count} ${count===1?"сеанс":count>1&&count<5?"сеанси":"сеансів"}</small></button>`).join("");
}
function renderSessions(){
  const selected=key(selectedDate);$("selected-day-title").textContent=selectedDate.toLocaleDateString("uk-UA",{weekday:"long",day:"numeric",month:"long"});
  const movie=$("filter-movie").value,location=$("filter-location").value,format=$("filter-format").value,onlyAvailable=$("only-available").checked;
  let list=allSessions.filter(s=>key(new Date(s.startTime))===selected);
  if(movie)list=list.filter(s=>s.movieTitle===movie);if(location)list=list.filter(s=>[s.hall,s.location].filter(Boolean).join(" · ")===location);if(format)list=list.filter(s=>s.movieFormat===format);
  list=list.map(s=>({...s,free:Math.max(0,40-new Set(availability.filter(a=>a.sessionId===s.id).map(a=>a.seatNumber)).size)}));
  if(onlyAvailable)list=list.filter(s=>s.free>0);
  list.sort((a,b)=>new Date(a.startTime)-new Date(b.startTime));$("session-count").textContent=`${list.length} ${list.length===1?"сеанс":list.length>1&&list.length<5?"сеанси":"сеансів"}`;
  if(!list.length){$("session-list").innerHTML='<div class="schedule-empty"><h3>Сеансів не знайдено</h3><p>Оберіть інший день або змініть фільтри.</p></div>';return;}
  $("session-list").innerHTML=list.map(s=>`<article class="session-card"><div class="session-time">${new Date(s.startTime).toLocaleTimeString("uk-UA",{hour:"2-digit",minute:"2-digit"})}</div><img class="session-poster" src="${esc(s.moviePosterUrl||"")}" alt="Постер: ${esc(s.movieTitle)}" loading="lazy" onerror="this.style.display='none'"><div class="session-info"><h3>${esc(s.movieTitle)}</h3><p>${esc(s.movieGenre||"Фільм")}${s.movieDurationMinutes?` · ${s.movieDurationMinutes} хв`:""}${s.movieAgeRating?` · ${esc(s.movieAgeRating)}`:""}</p><small>${esc(s.hall)} · ${esc(s.location)}</small><div class="session-availability${s.free<5?" low":""}">${s.free?`Вільних місць: ${s.free} із 40`:`Всі місця заброньовано`}</div></div><div class="session-purchase"><strong>від ${price(s.price)}</strong>${s.free?`<a class="btn" href="booking.html?session=${s.id}">Обрати місця</a>`:'<button class="btn" disabled>Недоступно</button>'}</div></article>`).join("");
}

$("schedule-days").addEventListener("click",event=>{const button=event.target.closest("[data-date]");if(!button)return;const [y,m,d]=button.dataset.date.split("-").map(Number);selectedDate=new Date(y,m-1,d);renderWeek();renderSessions();});
$("week-prev").addEventListener("click",()=>{weekStart.setDate(weekStart.getDate()-7);selectedDate.setDate(selectedDate.getDate()-7);renderWeek();renderSessions();});
$("week-next").addEventListener("click",()=>{weekStart.setDate(weekStart.getDate()+7);selectedDate.setDate(selectedDate.getDate()+7);renderWeek();renderSessions();});
$("schedule-filters").addEventListener("change",renderSessions);
initialize();
