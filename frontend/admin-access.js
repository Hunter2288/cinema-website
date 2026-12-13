header("admin"); footer();
const $=id=>document.getElementById(id),pageSize=10;
let page=1,totalPages=1,users=[],timer;
const roleNames={Admin:uiResources.text("auto.ac5c20de81"),Manager:uiResources.text("auto.21d9f8fb2f"),Viewer:uiResources.text("auto.13d3247819")};
if(!USER) location.replace("login.html?next=admin-access.html");
else if(USER.role!=="Admin") location.replace("403.html");
else loadUsers();

function message(text,type=""){const el=$("admin-message");el.textContent=text;el.className=type;}
function params(){const p=new URLSearchParams({page:String(page),pageSize:String(pageSize)});for(const [k,id] of [["search","user-search"],["role","user-role"],["status","user-status"]])if($(id).value)p.set(k,$(id).value);return p.toString();}
async function loadUsers(){
  $("user-rows").innerHTML=uiResources.text("auto.0ddf84d716");
  try{const result=await api(`/admin/users?${params()}`);users=result.items||[];totalPages=Math.max(1,Math.ceil(result.total/pageSize));render();renderPager(result.total||0);message("");}
  catch(error){$("user-rows").innerHTML=`<tr><td colspan="5" class="admin-loading">${esc(error.message)}</td></tr>`;message(uiResources.text("auto.a62ceb999e"),"error");}
}
function render(){
  if(!users.length){$("user-rows").innerHTML=uiResources.text("auto.4186af2878");return;}
  $("user-rows").innerHTML=users.map(u=>`<tr data-id="${u.id}"><td><strong>${esc(`${u.firstName} ${u.lastName}`.trim())}</strong><small>${esc(u.email)}</small></td><td><select class="user-role-select" aria-label="${uiResources.attribute("auto.3a440a1c93")}${esc(u.email)}" data-id="${u.id}" ${Number(u.id)===Number(USER.id)?"disabled":""}>${Object.entries(roleNames).map(([role,label])=>`<option value="${role}" ${role===u.role?"selected":""}>${label}</option>`).join("")}</select></td><td><span class="order-status ${u.active?"status-paid":"status-cancelled"}">${u.active?uiResources.text("auto.032493862d"):uiResources.text("auto.7fcb77a219")}</span></td><td>${uiResources.date(u.createdAt)}</td><td><button class="admin-secondary user-toggle" data-id="${u.id}" data-active="${u.active}" ${Number(u.id)===Number(USER.id)?"disabled":""}>${u.active?uiResources.text("auto.3feb1e6504"):uiResources.text("auto.8935656d11")}</button></td></tr>`).join("");
}
function renderPager(total){const start=total?(page-1)*pageSize+1:0,end=Math.min(page*pageSize,total);$("user-page-label").textContent=`${uiResources.text("auto.978b2791fb")}${start}–${end}${uiResources.text("auto.e2b3417bc1")}${total}`;$("user-prev").disabled=page<=1;$("user-next").disabled=page>=totalPages;const first=Math.max(1,Math.min(page-2,totalPages-4));$("user-page-numbers").innerHTML=Array.from({length:Math.min(5,totalPages)},(_,i)=>first+i).map(n=>`<button class="admin-page-num${n===page?" current":""}" data-page="${n}">${n}</button>`).join("");}
async function updateUser(id,role,active){
  try{await api(`/admin/users/${id}`,{method:"PUT",body:JSON.stringify({role,active})});message(uiResources.text("auto.333cb5d973"),"success");await loadUsers();}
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
$("invite-form").addEventListener("submit",async event=>{event.preventDefault();const form=event.currentTarget,button=form.querySelector('[type="submit"]');button.disabled=true;const body=Object.fromEntries(new FormData(form));try{await api("/admin/users",{method:"POST",body:JSON.stringify(body)});inviteDialog.close();form.reset();message(uiResources.text("auto.f211782de8"),"success");page=1;await loadUsers();}catch(error){message(error.message,"error");}finally{button.disabled=false;}});
