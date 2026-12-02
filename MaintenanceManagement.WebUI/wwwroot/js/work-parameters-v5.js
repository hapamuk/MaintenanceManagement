(() => {
  'use strict';
  const byId = (id) => document.getElementById(id);
  const text = (value) => String(value || '').toLocaleLowerCase('tr');
  const rowsFilter = document.querySelector('[data-filter-rows="subtype"]');
  if (rowsFilter) {
    const update = () => document.querySelectorAll('tr[data-subtype]').forEach(row => {
      row.hidden = !!rowsFilter.value && row.dataset.subtype !== rowsFilter.value;
    });
    rowsFilter.addEventListener('change', update); update();
  }
  const orgForm = byId('wp5-org-form');
  const tree = byId('wp5-org-tree');
  if (orgForm && tree) {
    const data = JSON.parse(byId('wp5-unit-data')?.textContent || '[]');
    const selected = new Map();
    const root = new Map(data.map(x => [x.id, {...x, children:[]} ]));
    const top = [];
    root.forEach(x => {if (x.parent && x.parent !== x.id && root.has(x.parent)) root.get(x.parent).children.push(x); else top.push(x);});
    const sort = arr => {arr.sort((a,b)=>a.name.localeCompare(b.name,'tr')); arr.forEach(x=>sort(x.children));};sort(top);
    const renderBasket = () => {
      const basket = byId('wp5-org-basket'); basket.replaceChildren();
      if (!selected.size) basket.textContent='Henüz organizasyon seçilmedi.';
      for (const [id,name] of selected) {
        const chip=document.createElement('div');chip.className='wp5-chip';
        const label=document.createElement('span');label.textContent=name;
        const remove=document.createElement('button');remove.type='button';remove.textContent='×';remove.setAttribute('aria-label',name+' kaldır');
        remove.addEventListener('click',()=>{selected.delete(id);refresh();});
        chip.append(label,remove);basket.append(chip);
      }
      document.querySelectorAll('input[data-generated-unit]').forEach(el=>el.remove());
      selected.forEach((_,id)=>{const h=document.createElement('input');h.type='hidden';h.name='UnitIds';h.value=id;h.dataset.generatedUnit='true';orgForm.append(h);});
    };
    const search=byId('wp5-org-search');
    const refresh=()=>{
      tree.replaceChildren(); const q=text(search.value.trim());
      const add=(item,depth)=>{
        const matched=!q||text(item.name).includes(q)||item.children.some(function contains(c){return text(c.name).includes(q)||c.children.some(contains);});
        if (!matched)return;
        const label=document.createElement('label');label.className='wp5-tree-entry';label.style.paddingLeft=`${8+Math.min(depth,8)*20}px`;
        const check=document.createElement('input');check.type='checkbox';check.checked=selected.has(item.id);check.addEventListener('change',()=>{if(check.checked)selected.set(item.id,item.name);else selected.delete(item.id);refresh();});
        const i=document.createElement('i');i.className='fas fa-building';i.setAttribute('aria-hidden','true');
        const name=document.createElement('span');name.textContent=item.name;label.append(check,i,name);tree.append(label);
        item.children.forEach(c=>add(c,depth+1));
      };top.forEach(x=>add(x,0));renderBasket();
    };
    search.addEventListener('input',refresh);refresh();
    orgForm.addEventListener('submit',e=>{if(selected.size===0){e.preventDefault();alert('En az bir organizasyon seçiniz.');}});
  }
  const roleUnit=byId('wp5-role-unit');
  if(roleUnit){
    const sub=byId('wp5-role-sub');const input=byId('wp5-role-search');const container=byId('wp5-role-options');const basket=byId('wp5-role-basket');
    const links=JSON.parse(byId('wp5-route-data')?.textContent||'[]');
    const update=()=>{
      const unit=roleUnit.value, q=text(input.value); basket.replaceChildren(); let count=0;
      container.querySelectorAll('.wp5-role-option').forEach(label=>{
        const allowed=label.dataset.unit===unit && text(label.dataset.name).includes(q);
        label.hidden=!allowed;const chk=label.querySelector('input');
        if(label.dataset.unit!==unit)chk.checked=false;
        if(chk.checked){count++;const chip=document.createElement('div');chip.className='wp5-chip';
          const span=document.createElement('span');span.textContent=chk.dataset.label;
          const btn=document.createElement('button');btn.type='button';btn.textContent='×';btn.addEventListener('click',()=>{chk.checked=false;update();});chip.append(span,btn);basket.append(chip);}
      });
      if(!count)basket.textContent='Henüz rol seçilmedi.';
    };
    roleUnit.addEventListener('change',update);input.addEventListener('input',update);container.addEventListener('change',update);update();
    roleUnit.form?.addEventListener('submit',e=>{
      if(!links.some(l=>String(l.sub)===sub.value && String(l.unit)===roleUnit.value)){
        e.preventDefault();alert('Önce Organizasyon Eşleştirme sayfasında bu alt türü seçili organizasyona aktif bağlayın.');
      }
    });
  }
})();