header("admin"); footer();

const $ = id => document.getElementById(id);
const pageSize = 10;
let page = 1;
let totalPages = 1;
let orders = [];
let timer;
const statusLabels = { Paid:uiResources.text("auto.1c42287fd1"), Pending:uiResources.text("auto.0852aafcc1"), OnSite:uiResources.text("auto.88ea643da0"), Cancelled:uiResources.text("auto.db28b6f53d") };
const methodLabels = { card:uiResources.text("auto.2ddfe4e433"), wallet:uiResources.text("auto.195a8361f9"), onsite:uiResources.text("auto.d68490325d") };

if (!USER) location.replace("login.html?next=admin-orders.html");
else if (USER.role !== "Admin") location.replace("403.html");
else { setDefaultDates(); loadOrders(); }

function setDefaultDates() {
  const end = new Date(), start = new Date(); start.setDate(start.getDate()-29);
  $("order-from").value = dateInput(start); $("order-to").value = dateInput(end);
}
function dateInput(d) { return `${d.getFullYear()}-${String(d.getMonth()+1).padStart(2,"0")}-${String(d.getDate()).padStart(2,"0")}`; }
function queryString(pageNumber=page, size=pageSize) {
  const params = new URLSearchParams({page:String(pageNumber),pageSize:String(size)});
  for (const [key,id] of [["search","order-search"],["status","order-status"],["paymentMethod","order-payment"],["from","order-from"],["to","order-to"]]) {
    const value = $(id).value.trim(); if (value) params.set(key,value);
  }
  return params.toString();
}
function statusClass(status) { return `status-${String(status).toLowerCase()}`; }
function formatMoney(value) { return uiResources.money(value || 0); }
function formatSession(row) { return `${esc(row.movieTitle)} · ${uiResources.formatDateTime(row.sessionStartTime)}`; }
function message(text,type="") { const el=$("admin-message"); el.textContent=text; el.className=type; }

async function loadOrders() {
  $("order-rows").innerHTML=uiResources.text("auto.855db974d2");
  try {
    const result=await api(`/orders/admin?${queryString()}`);
    orders=result.items||[]; totalPages=Math.max(1,Math.ceil(result.total/pageSize));
    renderOrders(); renderStats(result.totals||{}); renderPager(result.total||0); message("");
  } catch(error) { $("order-rows").innerHTML=`<tr><td colspan="7" class="admin-loading">${esc(error.message)}</td></tr>`; message(uiResources.text("auto.439728bd22"),"error"); }
}

function renderOrders() {
  if (!orders.length) { $("order-rows").innerHTML=uiResources.text("auto.1f049daa77"); return; }
  $("order-rows").innerHTML=orders.map(order=>`<tr>
    <td><a class="order-number" href="admin-order.html?number=${encodeURIComponent(order.number)}">${esc(order.number)}</a><small>${uiResources.date(order.createdAt)}</small></td>
    <td><strong>${esc(order.customer)}</strong><small>${esc(order.email||"—")}</small></td>
    <td>${formatSession(order)}<small>${esc(order.hall||"")}</small></td>
    <td>${order.seatCount}</td><td><strong>${formatMoney(order.total)}</strong></td>
    <td><span class="order-status ${statusClass(order.status)}">${statusLabels[order.status]||esc(order.status)}</span></td>
    <td><a class="order-view-link" href="admin-order.html?number=${encodeURIComponent(order.number)}" aria-label="${uiResources.attribute("auto.cc7ddf56ec")}${esc(order.number)}">${uiResources.text("auto.9958d35004")}</a></td>
  </tr>`).join("");
}

function renderStats(totals) {
  $("stat-orders").textContent=Number(totals.orderCount||0).toLocaleString("uk-UA");
  $("stat-tickets").textContent=Number(totals.paidTicketCount||0).toLocaleString("uk-UA");
  $("stat-revenue").textContent=Number(totals.revenue||0).toLocaleString("uk-UA");
  $("stat-cancelled").textContent=Number(totals.cancelledCount||0).toLocaleString("uk-UA");
  const daily=totals.daily||[], max=Math.max(1,...daily.map(item=>item.count));
  $("daily-chart").innerHTML=daily.length?daily.slice(-14).map(item=>`<div class="bar-item" title="${uiResources.date(item.date)}: ${item.count}"><span style="height:${Math.max(4,item.count/max*100)}%"></span><small>${new Date(item.date).toLocaleDateString("uk-UA",{day:"numeric"})}</small></div>`).join(""):uiResources.text("auto.036897b4b9");
  const top=totals.topMovies||[], maxTickets=Math.max(1,...top.map(item=>item.tickets));
  $("top-movies").innerHTML=top.length?top.map(item=>`<div class="top-movie"><span>${esc(item.title)}</span><span class="top-movie-bar"><i style="width:${item.tickets/maxTickets*100}%"></i></span><b>${item.tickets}</b></div>`).join(""):uiResources.text("auto.2dfa16f2f9");
}

function renderPager(total) {
  const start=total?((page-1)*pageSize+1):0, end=Math.min(page*pageSize,total);
  $("order-count").textContent=`${total.toLocaleString("uk-UA")}${uiResources.text("auto.46c29769fb")}`;
  $("order-page-label").textContent=`${uiResources.text("auto.978b2791fb")}${start}–${end}${uiResources.text("auto.e2b3417bc1")}${total.toLocaleString("uk-UA")}`;
  $("order-prev").disabled=page<=1; $("order-next").disabled=page>=totalPages;
  const first=Math.max(1,Math.min(page-2,totalPages-4));
  $("order-page-numbers").innerHTML=Array.from({length:Math.min(5,totalPages)},(_,i)=>first+i).map(number=>`<button class="admin-page-num${number===page?" current":""}" data-page="${number}">${number}</button>`).join("");
}

$("order-filters").addEventListener("submit",event=>{event.preventDefault();page=1;loadOrders();});
$("order-search").addEventListener("input",()=>{clearTimeout(timer);timer=setTimeout(()=>{page=1;loadOrders();},350);});
$("order-prev").addEventListener("click",()=>{if(page>1){page--;loadOrders();}});
$("order-next").addEventListener("click",()=>{if(page<totalPages){page++;loadOrders();}});
$("order-page-numbers").addEventListener("click",event=>{const button=event.target.closest("[data-page]");if(button){page=Number(button.dataset.page);loadOrders();}});

$("export-orders").addEventListener("click",async()=>{
  const button=$("export-orders");button.disabled=true;
  try {
    const first=await api(`/orders/admin?${queryString(1,50)}`), all=[...(first.items||[])];
    for(let current=2;current<=Math.ceil(first.total/50);current++) { const next=await api(`/orders/admin?${queryString(current,50)}`); all.push(...(next.items||[])); }
    const rows=[[uiResources.text("auto.012953817b"),uiResources.text("auto.956dd08aa3"),"Email",uiResources.text("auto.822f9fd9ba"),uiResources.text("auto.da2d577b41"),uiResources.text("auto.6c0d8a055f"),uiResources.text("auto.182f7c572e"),uiResources.text("auto.38cbbc90dc"),uiResources.text("auto.b3ab529e10"),uiResources.text("auto.225077c6d4"),uiResources.text("auto.1d0f59fc32")],...all.map(o=>[o.number,o.customer,o.email,uiResources.phone(o.phone),o.movieTitle,uiResources.formatDateTime(o.sessionStartTime),o.hall,o.seatCount,uiResources.money(o.total),statusLabels[o.status]||o.status,methodLabels[o.paymentMethod]||o.paymentMethod])];
    const csv="\uFEFF"+rows.map(row=>row.map(value=>`"${String(value??"").replaceAll('"','""')}"`).join(";")).join("\r\n");
    const url=URL.createObjectURL(new Blob([csv],{type:"text/csv;charset=utf-8"})),link=document.createElement("a");link.href=url;link.download="orders.csv";link.click();URL.revokeObjectURL(url);
  } catch(error){message(error.message,"error");}
  finally{button.disabled=false;}
});
