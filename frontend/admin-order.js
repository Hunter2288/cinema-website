header("admin"); footer();
const byId=id=>document.getElementById(id);
const labels={Paid:uiResources.text("auto.1c42287fd1"),Pending:uiResources.text("auto.0852aafcc1"),OnSite:uiResources.text("auto.88ea643da0"),Cancelled:uiResources.text("auto.db28b6f53d")};
if(!USER) location.replace("login.html?next=admin-orders.html");
else if(USER.role!=="Admin") location.replace("403.html");
else loadOrder();

async function loadOrder(){
  const number=new URLSearchParams(location.search).get("number");
  if(!number){byId("detail-content").textContent=uiResources.text("auto.15087103d7");return;}
  try{
    const data=await api(`/orders/admin/${encodeURIComponent(number)}`),order=data.order,customer=data.customer;
    document.title=`${uiResources.text("auto.2dade658bf")}${order.number}${uiResources.text("auto.d22a63b25a")}`;
    byId("detail-heading").textContent=`${uiResources.text("auto.2dade658bf")}${order.number}`;
    byId("detail-created").textContent=`${uiResources.text("auto.6c9602149d")}${uiResources.formatDateTime(order.createdAt)}`;
    byId("detail-status").textContent=labels[order.status]||order.status;
    byId("detail-status").classList.add(`status-${String(order.status).toLowerCase()}`);
    const seats=(order.seats||[]).map(seat=>`<tr><td>${esc(seat.code)}</td><td>${labels[seat.status]||esc(seat.status)}</td><td>${uiResources.money(seat.price)}</td></tr>`).join("");
    byId("detail-content").innerHTML=`
      <section class="order-detail-card"><h2>${uiResources.text("auto.956dd08aa3")}</h2><dl><dt>${uiResources.text("auto.f348f34e0d")}</dt><dd>${esc(customer.name)}</dd><dt>${uiResources.text("auto.822f9fd9ba")}</dt><dd>${esc(uiResources.phone(customer.phone)||"—")}</dd><dt>Email</dt><dd>${esc(customer.email||"—")}</dd></dl></section>
      <section class="order-detail-card"><h2>${uiResources.text("auto.6c0d8a055f")}</h2><dl><dt>${uiResources.text("auto.da2d577b41")}</dt><dd>${esc(order.movie.title)}</dd><dt>${uiResources.text("auto.4f191b4a0f")}</dt><dd>${uiResources.formatDateTime(order.session.startTime)}</dd><dt>${uiResources.text("auto.02b26ec96c")}</dt><dd>${esc(order.session.location)}</dd><dt>${uiResources.text("auto.182f7c572e")}</dt><dd>${esc(order.session.hall)}</dd><dt>${uiResources.text("auto.1d0f59fc32")}</dt><dd>${esc(order.paymentMethod||"—")}</dd></dl></section>
      <section class="order-detail-card order-seat-card"><h2>${uiResources.text("auto.b1b692ce42")}</h2><div class="admin-table-wrap"><table class="admin-table"><thead><tr><th>${uiResources.text("auto.8a4f379d64")}</th><th>${uiResources.text("auto.e5cfeef2a7")}</th><th>${uiResources.text("auto.01f0beb8a1")}</th></tr></thead><tbody>${seats||uiResources.text("auto.a200255e6e")}</tbody></table></div></section>
      <section class="order-detail-card order-total-card"><h2>${uiResources.text("auto.23429f096a")}</h2><dl><dt>${uiResources.text("auto.19ad67b999")}</dt><dd>${uiResources.money(order.subtotal)}</dd><dt>${uiResources.text("auto.cf15021615")}</dt><dd>−${uiResources.money(order.discount)}</dd><dt>${uiResources.text("auto.c6ec982b18")}</dt><dd>${uiResources.money(order.fee)}</dd><dt class="order-total"><b>${uiResources.text("auto.2508f9ea88")}</b><b>${uiResources.money(order.total)}</b></dt></dl></section>`;
  }catch(error){byId("detail-content").innerHTML=`<p class="admin-loading">${esc(error.message)}</p>`;}
}
