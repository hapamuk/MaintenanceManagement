(() => {
  "use strict";
  const form = document.getElementById("wgr-form");
  if (!form) return;
  const sub = document.getElementById("wgr-sub"), list = document.getElementById("wgr-role-list");
  const basket = document.getElementById("wgr-basket"), save = document.getElementById("wgr-save");
  const counter = document.getElementById("wgr-count"), search = document.getElementById("wgr-search");
  const saved = Array.from(document.querySelectorAll("#wgr-saved-table tbody tr"));
  function update() {
    const subId = sub.value;
    saved.forEach(row => {row.hidden = !!subId && row.dataset.sub !== subId;});
    list.querySelectorAll(".wgr-role").forEach(row => {
      const already = saved.some(s => s.dataset.sub === subId && s.dataset.role === row.dataset.id && s.dataset.active === "true");
      const checkbox = row.querySelector("input");
      checkbox.disabled = !subId || already;
      if (checkbox.disabled) checkbox.checked = false;
      row.querySelector(".wgr-chip").hidden = !already;
      row.hidden = !row.dataset.filter.includes(search.value.toLocaleLowerCase("tr").trim());
    });
    const chosen = Array.from(list.querySelectorAll('input[name="RoleIds"]:checked'));
    counter.textContent = chosen.length.toString();
    save.disabled = chosen.length === 0 || !subId;
    basket.replaceChildren();
    if (!chosen.length) {const p = document.createElement('p');p.textContent = 'Henüz kaydedilmemiş seçim yok.';p.className = 'text-muted';basket.appendChild(p);}
    chosen.forEach(ch => {
      const row = document.createElement('div');row.className = 'wgr-basket-item';
      const name = document.createElement('span'); name.textContent = ch.dataset.name;
      const btn = document.createElement('button');btn.type='button';btn.className='btn btn-sm btn-outline-danger';btn.textContent='Kaldır';btn.addEventListener('click',()=>{ch.checked=false;update();});
      row.append(name,btn);basket.appendChild(row);
    });
  }
  list.addEventListener('change', update); sub.addEventListener('change', update);search.addEventListener('input',update);
  form.addEventListener('submit', e => {if (save.disabled) e.preventDefault();});
  update();
})();
