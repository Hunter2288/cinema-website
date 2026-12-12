header("admin");
const byId=id=>document.getElementById(id);
const labels={Paid:"Оплачено",Pending:"Очікує оплати",OnSite:"Оплата в касі",Cancelled:"Скасовано"};
if(!USER) location.replace("login.html?next=admin-orders.html");
else if(USER.role!=="Admin") location.replace("403.html");
else loadOrder();

async function loadOrder(){
  const number=new URLSearchParams(location.search).get("number");
  if(!number){byId("detail-content").textContent="Не вказано номер замовлення.";return;}
  try{
    const data=await api(`/orders/admin/${encodeURIComponent(number)}`),order=data.order,customer=data.customer;
    document.title=`Замовлення ${order.number} — адмін-панель`;
    byId("detail-heading").textContent=`Замовлення ${order.number}`;
    byId("detail-created").textContent=`Створено ${new Date(order.createdAt).toLocaleString("uk-UA")}`;
    byId("detail-status").textContent=labels[order.status]||order.status;
    byId("detail-status").classList.add(`status-${String(order.status).toLowerCase()}`);
    const seats=(order.seats||[]).map(seat=>`<tr><td>${esc(seat.code)}</td><td>${labels[seat.status]||esc(seat.status)}</td><td>${Number(seat.price).toLocaleString("uk-UA")} грн</td></tr>`).join("");
    byId("detail-content").innerHTML=`
      <section class="order-detail-card"><h2>Клієнт</h2><dl><dt>Ім’я</dt><dd>${esc(customer.name)}</dd><dt>Телефон</dt><dd>${esc(customer.phone||"—")}</dd><dt>Email</dt><dd>${esc(customer.email||"—")}</dd></dl></section>
      <section class="order-detail-card"><h2>Сеанс</h2><dl><dt>Фільм</dt><dd>${esc(order.movie.title)}</dd><dt>Дата і час</dt><dd>${new Date(order.session.startTime).toLocaleString("uk-UA")}</dd><dt>Кінотеатр</dt><dd>${esc(order.session.location)}</dd><dt>Зал</dt><dd>${esc(order.session.hall)}</dd><dt>Оплата</dt><dd>${esc(order.paymentMethod||"—")}</dd></dl></section>
      <section class="order-detail-card order-seat-card"><h2>Квитки</h2><div class="admin-table-wrap"><table class="admin-table"><thead><tr><th>МІСЦЕ</th><th>СТАТУС</th><th>ЦІНА</th></tr></thead><tbody>${seats||'<tr><td colspan="3">Квитків немає</td></tr>'}</tbody></table></div></section>
      <section class="order-detail-card order-total-card"><h2>Підсумок</h2><dl><dt>Сума квитків</dt><dd>${Number(order.subtotal).toLocaleString("uk-UA")} грн</dd><dt>Знижка</dt><dd>−${Number(order.discount).toLocaleString("uk-UA")} грн</dd><dt>Сервісний збір</dt><dd>${Number(order.fee).toLocaleString("uk-UA")} грн</dd><dt class="order-total"><b>До сплати</b><b>${Number(order.total).toLocaleString("uk-UA")} грн</b></dt></dl></section>`;
  }catch(error){byId("detail-content").innerHTML=`<p class="admin-loading">${esc(error.message)}</p>`;}
}
