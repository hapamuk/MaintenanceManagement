/* İş Parametre Yönetimi V3: bağımsız sekmeler, adım ilerleme, ağaç organizasyon arama.
   Harici kütüphane gerektirmez; mevcut SB Admin 2 ile çakışmaz. */
(function () {
  'use strict';
  const root = document.getElementById('wp3');
  if (!root || root.dataset.ready === '1') return;
  root.dataset.ready = '1';
  const json = document.getElementById('wp3-data');
  const data = JSON.parse(json ? json.textContent : '{}');
  const tabs = ['types', 'subtypes', 'routes', 'reasons', 'results', 'roles'];
  const key = 'mm.work-parameters.v4.selection';
  let saved = {};
  try { saved = JSON.parse(sessionStorage.getItem(key) || '{}') || {}; } catch (_) { saved = {}; }
  const params = new URLSearchParams(location.search);
  let state = {
    tab: root.dataset.initialTab || 'types',
    typeId: params.get('typeId') || saved.typeId || '',
    subTypeId: params.get('subTypeId') || saved.subTypeId || '',
    reasonId: params.get('reasonId') || saved.reasonId || ''
  };
  if (params.has('subTypeId') && state.subTypeId) {
    const s = (data.subtypes || []).find(x => String(x.id) === state.subTypeId);
    if (s) state.typeId = String(s.typeId);
  }
  if (params.has('reasonId') && state.reasonId) {
    const r = (data.reasons || []).find(x => String(x.id) === state.reasonId);
    if (r) { state.subTypeId = String(r.subTypeId); const sub=(data.subtypes||[]).find(x=>String(x.id)===state.subTypeId); if(sub) state.typeId=String(sub.typeId); }
  }
  function persist() {
    try { sessionStorage.setItem(key, JSON.stringify({ typeId: state.typeId, subTypeId: state.subTypeId, reasonId: state.reasonId })); } catch (_) {}
  }
  function selectedSubTypeBelongsToType() {
    const subtype = (data.subtypes || []).find(x => String(x.id) === state.subTypeId);
    return subtype && String(subtype.typeId) === state.typeId;
  }
  function sync() {
    const types = data.types || [];
    const subtypes = data.subtypes || [];
    if (state.typeId && !types.some(x => String(x.id) === state.typeId)) state.typeId = '';
    if (state.subTypeId && !subtypes.some(x => String(x.id) === state.subTypeId)) state.subTypeId = '';
    if (state.subTypeId && !selectedSubTypeBelongsToType()) state.subTypeId = '';
    if (params.has('subTypeId') && state.subTypeId) {
      const s = subtypes.find(x => String(x.id) === state.subTypeId);
      if (s) state.typeId = String(s.typeId);
    }
    root.querySelectorAll('.wp3-type-select').forEach(select => { select.value = state.typeId; });
    root.querySelectorAll('.wp3-subtype-select').forEach(select => {
      Array.from(select.options).forEach(opt => {
        if (!opt.value) return;
        opt.hidden = !!state.typeId && opt.dataset.type !== state.typeId;
        opt.disabled = opt.hidden;
      });
      select.value = selectedSubTypeBelongsToType() ? state.subTypeId : '';
    });
    const reasons = data.reasons || [];
    root.querySelectorAll('.wp3-reason-select').forEach(select => {
      Array.from(select.options).forEach(opt => {
        if (!opt.value) return;
        opt.hidden = !!state.subTypeId && opt.dataset.subtype !== state.subTypeId;
        opt.disabled = opt.hidden;
      });
      const ok = reasons.some(x => String(x.id) === state.reasonId && (!state.subTypeId || String(x.subTypeId) === state.subTypeId));
      select.value = ok ? state.reasonId : '';
    });
    const nameOf = (arr, id) => (arr || []).find(x => String(x.id) === String(id))?.name;
    document.getElementById('wp3-context').textContent =
      'Seçili İş Türü: ' + (nameOf(types, state.typeId) || 'Henüz seçilmedi') +
      '   •   İş Alt Türü: ' + (nameOf(subtypes, state.subTypeId) || 'Henüz seçilmedi');
    root.querySelectorAll('form input[name="typeId"]').forEach(el => { el.value = state.typeId; });
    root.querySelectorAll('form input[name="subTypeId"]').forEach(el => { if (!el.value) el.value = state.subTypeId; });
    persist();
    syncRoles();
    updateBasket();
    filterTables();
  }
  function show(tab) {
    if (!tabs.includes(tab)) return;
    state.tab = tab;
    root.querySelectorAll('.wp3-pane').forEach(p => { p.classList.toggle('is-active', p.dataset.pane === tab); });
    root.querySelectorAll('[data-step]').forEach(btn => {
      const on = btn.dataset.step === tab;
      btn.classList.toggle('is-active', on);
      if (on) btn.setAttribute('aria-current', 'step'); else btn.removeAttribute('aria-current');
    });
    const i = tabs.indexOf(tab);
    document.getElementById('wp3-prev').disabled = i === 0;
    document.getElementById('wp3-next').disabled = i === tabs.length - 1;
    document.getElementById('wp3-next').innerHTML = i === tabs.length - 1 ? 'Tamamlandı' : 'İleri <i class="fas fa-arrow-right ml-1"></i>';
    document.getElementById('wp3-progress').textContent = `Adım ${i + 1} / ${tabs.length}`;
    const url = new URL(location.href);
    url.searchParams.set('tab', tab);
    if (state.typeId) url.searchParams.set('typeId', state.typeId);
    if (state.subTypeId) url.searchParams.set('subTypeId', state.subTypeId);
    if (state.reasonId) url.searchParams.set('reasonId', state.reasonId);
    history.replaceState(null, '', url.pathname + url.search);
    sync();
  }
  root.addEventListener('click', e => {
    const btn = e.target.closest('[data-step], [data-goto], [data-select-type], [data-select-subtype]');
    if (!btn) return;
    if (btn.dataset.selectType) {
      state.typeId = btn.dataset.selectType;
      state.subTypeId = ''; state.reasonId = '';
      show('subtypes'); return;
    }
    if (btn.dataset.selectSubtype) {
      state.typeId = btn.dataset.parentType;
      state.subTypeId = btn.dataset.selectSubtype; state.reasonId = '';
      show('routes'); return;
    }
    show(btn.dataset.step || btn.dataset.goto);
  });
  document.getElementById('wp3-prev').addEventListener('click', () => show(tabs[Math.max(0, tabs.indexOf(state.tab)-1)]));
  document.getElementById('wp3-next').addEventListener('click', () => show(tabs[Math.min(tabs.length-1, tabs.indexOf(state.tab)+1)]));
  root.querySelectorAll('.wp3-type-select').forEach(el => el.addEventListener('change', () => {
    state.typeId = el.value; state.subTypeId = ''; state.reasonId = ''; sync();
  }));
  root.querySelectorAll('.wp3-subtype-select').forEach(el => el.addEventListener('change', () => {
    state.subTypeId = el.value; state.reasonId = '';
    const s = (data.subtypes || []).find(x => String(x.id) === state.subTypeId);
    if (s) state.typeId = String(s.typeId);
    sync();
  }));
  root.querySelectorAll('.wp3-reason-select').forEach(el => el.addEventListener('change', () => { state.reasonId = el.value; sync(); }));

  const roleSub = document.getElementById('wp-role-subtype');
  const roleUnit = document.getElementById('wp-role-unit');
  const roleRole = document.getElementById('wp-role-role');
  function syncRoles() {
    if (!roleSub || !roleUnit || !roleRole) return;
    Array.from(roleUnit.options).forEach(o => {
      if (!o.value) return;
      o.hidden = o.dataset.subtype !== roleSub.value;
      o.disabled = o.hidden;
    });
    if (roleUnit.selectedOptions[0]?.disabled) roleUnit.value = '';
    Array.from(roleRole.options).forEach(o => {
      if (!o.value) return;
      o.hidden = o.dataset.unit !== roleUnit.value;
      o.disabled = o.hidden;
    });
    if (roleRole.selectedOptions[0]?.disabled) roleRole.value = '';
  }
  roleUnit?.addEventListener('change', syncRoles);

  // V4 - Birim Yönetimi hiyerarşisine uyumlu, çoklu seçimli ağaç.
  const tree = document.getElementById('wp4-organization-tree');
  const search = document.getElementById('wp4-tree-search');
  const chips = document.getElementById('wp4-selected-chips');
  const hiddenFields = document.getElementById('wp4-selected-fields');
  const allUnits = data.units || [];
  const unitMap = new Map(allUnits.map(x => [String(x.id), x]));
  let chosenUnits = new Set();
  let chosenForSubtype = '';
  const expanded = new Set();
  // İlk seviyedeki birimleri başta açık göster.
  allUnits.forEach(u => { if (!unitMap.has(String(u.parentId))) expanded.add(String(u.id)); });
  function pathOf(unit) {
    const path = []; const seen = new Set();
    let u = unit;
    while (u && !seen.has(String(u.id))) {
      path.unshift(u.name); seen.add(String(u.id));
      u = unitMap.get(String(u.parentId));
    }
    return path.join(' / ');
  }
  function loadRouteSelection() {
    if (chosenForSubtype === state.subTypeId) return;
    chosenForSubtype = state.subTypeId;
    chosenUnits = new Set((data.routes || [])
      .filter(x => String(x.subTypeId) === state.subTypeId)
      .map(x => String(x.unitId)));
    drawTree();
    drawChips();
  }
  function drawTree() {
    if (!tree) return;
    tree.replaceChildren();
    const q = (search?.value || '').trim().toLocaleLowerCase('tr-TR');
    const children = new Map();
    allUnits.forEach(u => {
      const parent = unitMap.has(String(u.parentId)) && String(u.parentId)!==String(u.id) ? String(u.parentId) : 'root';
      if (!children.has(parent)) children.set(parent, []);
      children.get(parent).push(u);
    });
    children.forEach(items => items.sort((a,b) => a.name.localeCompare(b.name,'tr-TR')));
    const appendItem = (unit, depth, target, ancestors) => {
      if (ancestors.has(String(unit.id))) return;
      const next = new Set(ancestors); next.add(String(unit.id));
      const id = String(unit.id);
      const sub = children.get(id) || [];
      const row = document.createElement('div'); row.className = 'wp4-tree-row'; row.style.paddingLeft = `${Math.min(depth,8)*19+8}px`;
      if (sub.length) {
        const toggle = document.createElement('button');
        toggle.type='button'; toggle.className='wp4-tree-expand';
        toggle.textContent = expanded.has(id) ? '▾' : '▸';
        toggle.setAttribute('aria-label', `${unit.name} alt birimlerini ${expanded.has(id)?'kapat':'aç'}`);
        toggle.addEventListener('click', () => { expanded.has(id)?expanded.delete(id):expanded.add(id);drawTree(); });
        row.append(toggle);
      } else {
        const spacer = document.createElement('span');spacer.className='wp4-tree-spacer';row.append(spacer);
      }
      const check = document.createElement('input');check.type='checkbox';check.className='wp4-unit-check';check.value=id;
      check.checked=chosenUnits.has(id);check.id='wp4-u-'+id;
      check.addEventListener('change',()=>{check.checked?chosenUnits.add(id):chosenUnits.delete(id);drawChips();});
      const label = document.createElement('label');label.htmlFor=check.id;label.textContent=unit.name;
      row.append(check,label);target.append(row);
      if (expanded.has(id)) sub.forEach(u => appendItem(u,depth+1,target,next));
    };
    if (q) {
      const filtered=allUnits.map(u=>({u,path:pathOf(u)}))
        .filter(x=>x.path.toLocaleLowerCase('tr-TR').includes(q))
        .sort((a,b)=>a.path.localeCompare(b.path,'tr-TR'));
      filtered.slice(0,250).forEach(x=>{
        const row=document.createElement('div');row.className='wp4-tree-row wp4-tree-search-item';
        const check=document.createElement('input');check.type='checkbox';check.value=String(x.u.id);
        check.checked=chosenUnits.has(String(x.u.id));
        check.id='wp4-search-u-'+x.u.id;
        check.addEventListener('change',()=>{check.checked?chosenUnits.add(check.value):chosenUnits.delete(check.value);drawChips();});
        const label=document.createElement('label');label.htmlFor=check.id;label.textContent=x.path;
        row.append(check,label);tree.append(row);
      });
      if(filtered.length>250){const n=document.createElement('p');n.textContent='İlk 250 eşleşme gösteriliyor; aramayı daraltabilirsiniz.';n.className='text-muted small px-2';tree.append(n);}
    } else {
      (children.get('root') || []).forEach(u => appendItem(u,0,tree,new Set()));
    }
    if (!tree.childElementCount) {
      const empty=document.createElement('p');empty.className='text-muted small p-3 mb-0';empty.textContent='Eşleşen aktif birim bulunamadı.';tree.append(empty);
    }
  }
  function drawChips() {
    if (!chips || !hiddenFields) return;
    chips.replaceChildren();hiddenFields.replaceChildren();
    document.getElementById('wp4-selected-count').textContent=String(chosenUnits.size);
    if(!chosenUnits.size){const empty=document.createElement('span');empty.className='text-muted';empty.textContent='Henüz seçim yapılmadı.';chips.append(empty);}
    [...chosenUnits].forEach(id=>{
      const u=unitMap.get(id);if(!u) return;
      const input=document.createElement('input');input.type='hidden';input.name='UnitIds';input.value=id;hiddenFields.append(input);
      const chip=document.createElement('span');chip.className='wp4-chip';
      const name=document.createElement('span');name.textContent=u.name;
      const remove=document.createElement('button');remove.type='button';remove.textContent='×';remove.setAttribute('aria-label',u.name+' seçimini kaldır');
      remove.addEventListener('click',()=>{chosenUnits.delete(id);drawChips();drawTree();});
      chip.append(name,remove);chips.append(chip);
    });
  }
  document.getElementById('wp4-tree-expand')?.addEventListener('click',()=>{allUnits.forEach(u=>expanded.add(String(u.id)));drawTree();});
  document.getElementById('wp4-tree-collapse')?.addEventListener('click',()=>{expanded.clear();drawTree();});
  document.getElementById('wp4-clear-units')?.addEventListener('click',()=>{chosenUnits.clear();drawTree();drawChips();});
  search?.addEventListener('input',drawTree);
  document.getElementById('wp4-route-form')?.addEventListener('submit',e=>{
    if(!state.subTypeId || !chosenUnits.size){e.preventDefault();alert('Önce iş alt türünü ve en az bir organizasyonu seçiniz.');}
  });

  function updateBasket() {
    const byId=(items,id)=> (items||[]).find(x=>String(x.id)===String(id));
    const write=(id,value)=>{const el=document.getElementById(id);if(el)el.textContent=value;};
    write('wp4-basket-type',byId(data.types,state.typeId)?.name || 'Henüz seçilmedi');
    write('wp4-basket-subtype',byId(data.subtypes,state.subTypeId)?.name || 'Henüz seçilmedi');
    const routes=(data.routes||[]).filter(x=>String(x.subTypeId)===state.subTypeId);
    const reasons=(data.reasons||[]).filter(x=>String(x.subTypeId)===state.subTypeId);
    const reasonIds=new Set(reasons.map(x=>String(x.id)));
    const results=(data.results||[]).filter(x=>reasonIds.has(String(x.reasonId)));
    const roles=(data.roles||[]).filter(x=>String(x.subTypeId)===state.subTypeId);
    write('wp4-basket-routes',`${routes.length} bağlı birim (${routes.filter(x=>x.isActive).length} aktif)`);
    write('wp4-basket-reasons',`${reasons.length} arıza sebebi`);
    write('wp4-basket-results',`${results.length} arıza sonucu`);
    write('wp4-basket-roles',`${roles.length} rol/izin eşleştirmesi`);
    loadRouteSelection();
  }
  function filterTables() {
    // Veriler sunucudan tam gelir; kullanıcıya yalnız çalıştığı alt türün
    // kayıtlarını göster. Detaylı sayfalama sonraki üretim iyileştirmesidir.
    root.querySelectorAll('[data-subtype-row]').forEach(tr=>{
      tr.hidden=!!state.typeId && tr.dataset.subtypeRow!==state.typeId;
    });
    for(const attribute of ['data-route-subtype','data-role-subtype','data-reason-subtype']) {
      root.querySelectorAll('['+attribute+']').forEach(tr=>{
        tr.hidden=!!state.subTypeId && tr.getAttribute(attribute)!==state.subTypeId;
      });
    }
    const ids=new Set((data.reasons||[]).filter(r=>String(r.subTypeId)===state.subTypeId).map(r=>String(r.id)));
    root.querySelectorAll('[data-result-reason]').forEach(tr=>{
      tr.hidden=!!state.subTypeId && !ids.has(tr.dataset.resultReason);
    });
  }
  // Ad düzenleme; herhangi bir tanımın kimliği korunur, ilişkiler bozulmaz.
  root.addEventListener('click',e=>{
    const btn=e.target.closest('[data-rename-kind]');if(!btn)return;
    const form=document.getElementById('wp4-rename-form');
    const modal=document.getElementById('wp4-rename-modal');
    form.elements.Kind.value=btn.dataset.renameKind;
    form.elements.Id.value=btn.dataset.renameId;
    form.elements.Name.value=btn.dataset.renameName;
    form.elements.TypeId.value=state.typeId || '0';
    form.elements.SubTypeId.value=state.subTypeId || '0';
    form.elements.ReasonId.value=state.reasonId || '0';
    document.getElementById('wp4-rename-name').value=btn.dataset.renameName;
    if(window.jQuery?.fn?.modal) window.jQuery(modal).modal('show');
    else modal.style.display='block';
  });
  document.getElementById('wp4-save-rename')?.addEventListener('click',()=>{
    const form=document.getElementById('wp4-rename-form');
    const name=document.getElementById('wp4-rename-name').value.trim();
    if(!name){alert('Ad boş olamaz.');return;}
    form.elements.Name.value=name;
    form.submit();
  });
  // Başka bir iş türüne/alt türüne geçince mevcut organzasyon seçimleri yenilenir.
  root.querySelectorAll('.wp3-subtype-select').forEach(el=>el.addEventListener('change',()=>{chosenForSubtype='';loadRouteSelection();}));
  show(state.tab);
})();
