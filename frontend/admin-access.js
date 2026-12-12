header("admin");
const $=id=>document.getElementById(id),pageSize=10;
let page=1,totalPages=1,users=[],timer;
const roleNames={Admin:"Адміністратор",Manager:"Менеджер",Viewer:"Глядач"};
if(!USER) location.replace("login.html?next=admin-access.html");
else if(USER.role!=="Admin") location.replace("403.html");
else loadUsers();

function message(text,type=""){const el=$("admin-message");el.textContent=text;el.className=type;}
function params(){const p=new URLSearchParams({page:String(page),pageSize:String(pageSize)});for(const [k,id] of [["search","user-search"],["role","user-role"],["status","user-status"]])if($(id).value)p.set(k,$(id).value);return p.toString();}
async function loadUsers(){
  $("user-rows").innerHTML='<tr><td colspan="5" class="admin-loading">Завантаження…</td></tr>';
  try{const result=await api(`/admin/users?${params()}`);users=result.items||[];totalPages=Math.max(1,Math.ceil(result.total/pageSize));render();renderPager(result.total||0);message("");}
  catch(error){$("user-rows").innerHTML=`<tr><td colspan="5" class="admin-loading">${esc(error.message)}</td></tr>`;message("Не вдалося завантажити користувачів.","error");}
}
function render(){
  if(!users.length){$("user-rows").innerHTML='<tr><td colspan="5" class="admin-loading">Користувачів не знайдено.</td></tr>';return;}
  $("user-rows").innerHTML=users.map(u=>`<tr data-id="${u.id}"><td><strong>${esc(`${u.firstName} ${u.lastName}`.trim())}</strong><small>${esc(u.email)}</small></td><td><select class="user-role-select" aria-label="Роль ${esc(u.email)}" data-id="${u.id}" ${Number(u.id)===Number(USER.id)?"disabled":""}>${Object.entries(roleNames).map(([role,label])=>`<option value="${role}" ${role===u.role?"selected":""}>${label}</option>`).join("")}</select></td><td><span class="order-status ${u.active?"status-paid":"status-cancelled"}">${u.active?"Активний":"Заблокований"}</span></td><td>${new Date(u.createdAt).toLocaleDateString("uk-UA")}</td><td><button class="admin-secondary user-toggle" data-id="${u.id}" data-active="${u.active}" ${Number(u.id)===Number(USER.id)?"disabled":""}>${u.active?"Заблокувати":"Розблокувати"}</button></td></tr>`).join("");
}
function renderPager(total){const start=total?(page-1)*pageSize+1:0,end=Math.min(page*pageSize,total);$("user-page-label").textContent=`Показано ${start}–${end} із ${total}`;$("user-prev").disabled=page<=1;$("user-next").disabled=page>=totalPages;const first=Math.max(1,Math.min(page-2,totalPages-4));$("user-page-numbers").innerHTML=Array.from({length:Math.min(5,totalPages)},(_,i)=>first+i).map(n=>`<button class="admin-page-num${n===page?" current":""}" data-page="${n}">${n}</button>`).join("");}
async function updateUser(id,role,active){
  try{await api(`/admin/users/${id}`,{method:"PUT",body:JSON.stringify({role,active})});message("Зміни збережено. Вони набудуть чинності після наступного входу користувача.","success");await loadUsers();}
  catch(error){message(error.message,"error");await loadUsers();}
}

$("apply-user-filters").addEventListener("click",()=>{page=1;loadUsers();});
$("user-search").addEventListener("input",()=>{clearTimeout(timer);timer=setTimeout(()=>{page=1;loadUsers();},350);});
$("user-role").addEventListener("change",()=>{page=1;loadUsers();});$("user-status").addEventListener("change",()=>{page=1;loadUsers();});
$("user-rows").addEventListener("change",event=>{const select=event.target.closest(".user-role-select");if(select){const user=users.find(u=>u.id===Number(select.dataset.id));if(user&&select.value!==user.role)updateUser(user.id,select.value,user.active);}});
$("user-rows").addEventListener("click",event=>{const button=event.target.closest(".user-toggle");if(!button)return;const user=users.find(u=>u.id===Number(button.dataset.id));if(user)updateUser(user.id,user.role,!user.active);});
$("user-page-numbers").addEventListener("click",event=>{const button=event.target.closest("[data-page]");if(button){page=Number(button.dataset.page);loadUsers();}});
$("user-prev").addEventListener("click",()=>{if(page>1){page--;loadUsers();}});$("user-next").addEventListener("click",()=>{if(page<totalPages){page++;loadUsers();}});

const inviteDialog=$("invite-dialog");$("invite-user").addEventListener("click",()=>inviteDialog.showModal());$("invite-close").addEventListener("click",()=>inviteDialog.close());$("invite-cancel").addEventListener("click",()=>inviteDialog.close());
$("invite-form").addEventListener("submit",async event=>{event.preventDefault();const form=event.currentTarget,button=form.querySelector('[type="submit"]');button.disabled=true;const body=Object.fromEntries(new FormData(form));try{await api("/admin/users",{method:"POST",body:JSON.stringify(body)});inviteDialog.close();form.reset();message("Запрошення додано до черги email-доставки.","success");page=1;await loadUsers();}catch(error){message(error.message,"error");}finally{button.disabled=false;}});
