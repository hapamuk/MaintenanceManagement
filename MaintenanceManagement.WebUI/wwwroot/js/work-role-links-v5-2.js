(() => {
  'use strict';
  const get = id => document.getElementById(id);
  const form = get('wp51-role-form');
  if (!form || form.dataset.initialized === 'true') return;
  form.dataset.initialized = 'true';
  const sub = get('wp51-sub');
  const unit = get('wp51-unit'); // Form POST için gizli UnitId
  const trigger = get('wp52-unit-display');
  const selectedName = get('wp52-selected-unit');
  const popup = get('wp52-unit-popup');
  const tree = get('wp52-unit-tree');
  const unitSearch = get('wp52-unit-search');
  const close = get('wp52-unit-close');
  const unitHelp = get('wp52-unit-help');
  const search = get('wp51-search');
  const roleContainer = get('wp51-role-options');
  const draft = get('wp51-pending-basket');
  const save = get('wp51-save');
  const rows = [...document.querySelectorAll('#wp51-saved-table tbody tr')];
  const roles = [...roleContainer.querySelectorAll('.wp51-role-option')];
  const parse = id => JSON.parse(get(id)?.textContent || '[]');
  const routes = parse('wp51-routes-json');
  const saved = parse('wp51-saved-json');
  const units = parse('wp52-units-json').map(x => ({
    id: String(x.id), parent: x.parent == null ? null : String(x.parent), name: String(x.name)
  }));
  const byId = new Map(units.map(x => [x.id, x]));
  const normalize = s => String(s || '').toLocaleLowerCase('tr-TR');
  const expanded = new Set(units.map(x => x.id));
  let lastScope = '';
  const allowedUnits = () => new Set(routes.filter(x => String(x.sub) === sub.value).map(x => String(x.unit)));

  function setOpen(isOpen) {
    popup.hidden = !isOpen;
    trigger.setAttribute('aria-expanded', String(isOpen));
    if (isOpen) {
      renderTree();
      unitSearch.focus();
    } else { trigger.focus(); }
  }

  function setUnit(id) {
    if (id && !allowedUnits().has(String(id))) return;
    unit.value = String(id || '');
    const selected = byId.get(unit.value);
    selectedName.textContent = selected ? selected.name : (sub.value ? 'Organizasyon seçmek için tıklayın' : 'Önce iş alt türü seçiniz');
    trigger.classList.toggle('wp52-has-selection', !!selected);
    setOpen(false);
    paint();
  }

  // Tüm aktif birimler görüntülenir; yalnızca mevcut iş alt türüne bağlananlar seçilebilir.
  function renderTree() {
    const permitted = allowedUnits();
    const query = normalize(unitSearch.value.trim());
    const visible = new Set();
    const traversed = new Set();
    for (const item of units) {
      if (!query || normalize(item.name).includes(query)) {
        let current = item;
        while (current && !traversed.has(current.id)) {
          visible.add(current.id);
          traversed.add(current.id);
          current = current.parent === current.id ? null : byId.get(current.parent);
        }
        traversed.clear();
      }
    }
    tree.replaceChildren();
    const descendants = new Map();
    units.forEach(item => {
      const parent = item.parent && byId.has(item.parent) && item.parent !== item.id ? item.parent : null;
      if (!descendants.has(parent)) descendants.set(parent, []);
      descendants.get(parent).push(item);
    });
    for (const list of descendants.values()) list.sort((a, b) => a.name.localeCompare(b.name, 'tr'));
    const rendered = new Set();
    let selectableCount = 0;
    function draw(parent, depth, branchOpen) {
      for (const item of descendants.get(parent) || []) {
        if (!visible.has(item.id) || rendered.has(item.id)) continue;
        rendered.add(item.id);
        const children = (descendants.get(item.id) || []).filter(x => visible.has(x.id));
        const isExpanded = query ? true : expanded.has(item.id);
        if (!branchOpen) continue;
        const row = document.createElement('div');
        row.className = 'wp52-tree-row';
        row.style.paddingLeft = `${Math.min(depth, 12) * 16 + 5}px`;
        if (item.id === unit.value) row.classList.add('wp52-tree-selected');
        if (children.length) {
          const toggle = document.createElement('button');
          toggle.type = 'button'; toggle.className = 'wp52-tree-toggle';
          toggle.setAttribute('aria-label', `${item.name} alt birimlerini ${isExpanded ? 'daralt' : 'genişlet'}`);
          toggle.setAttribute('aria-expanded', String(isExpanded));
          const ico = document.createElement('i'); ico.className = `fas fa-chevron-${isExpanded ? 'down' : 'right'}`;
          toggle.append(ico);
          toggle.addEventListener('click', () => {
            expanded.has(item.id) ? expanded.delete(item.id) : expanded.add(item.id);
            renderTree();
          });
          row.append(toggle);
        } else {
          const spacer = document.createElement('span'); spacer.className = 'wp52-toggle-space'; row.append(spacer);
        }
        const choose = document.createElement('button');
        choose.type = 'button'; choose.className = 'wp52-tree-choose';
        choose.setAttribute('role', 'treeitem');
        choose.setAttribute('aria-selected', String(item.id === unit.value));
        const available = permitted.has(item.id);
        choose.disabled = !available;
        choose.title = available ? 'Bu organizasyonu seç' : 'Önce Organizasyon Eşleştirme sayfasından bu iş alt türünü birime bağlayın';
        const icon = document.createElement('i'); icon.className = 'fas fa-sitemap';
        const name = document.createElement('span'); name.textContent = item.name;
        choose.append(icon, name);
        if (item.id === unit.value) {
          const checked = document.createElement('i'); checked.className = 'fas fa-check wp52-selected-icon';
          choose.append(checked);
        }
        if (!available) choose.classList.add('wp52-tree-unavailable');
        else selectableCount++;
        choose.addEventListener('click', () => setUnit(item.id));
        row.append(choose);
        tree.append(row);
        draw(item.id, depth + 1, isExpanded);
      }
    }
    draw(null, 0, true);
    unitHelp.textContent = !sub.value
      ? 'Önce iş alt türünü seçiniz. Birimler bilgi amaçlı gösterilir.'
      : `${selectableCount} seçilebilir birim. Gri birimler bu iş alt türüne henüz bağlanmamış.`;
    if (!visible.size) {
      const empty = document.createElement('p'); empty.className = 'wp51-muted';
      empty.textContent = 'Aramaya uygun birim bulunamadı.'; tree.append(empty);
    }
  }

  function paint() {
    const scope = `${sub.value}:${unit.value}`;
    if (scope !== lastScope) {
      roles.forEach(el => { el.querySelector('input').checked = false; });
      lastScope = scope;
    }
    const query = normalize(search.value.trim());
    const already = saved.filter(x => String(x.sub) === sub.value && String(x.unit) === unit.value);
    const alreadyActive = new Set(already.filter(x => x.active).map(x => String(x.role)));
    let visibleCount = 0;
    const chosen = [];
    roles.forEach(el => {
      const input = el.querySelector('input');
      const belongs = el.dataset.unit === unit.value && unit.value !== '';
      const matches = normalize(el.dataset.search).includes(query);
      const isSaved = alreadyActive.has(el.dataset.id);
      el.hidden = !(belongs && matches);
      input.disabled = !belongs || isSaved;
      if (isSaved || !belongs) input.checked = false;
      const badge = el.querySelector('.wp51-already');
      badge.hidden = !isSaved;
      if (belongs && matches) visibleCount++;
      if (belongs && input.checked) chosen.push(input);
    });
    get('wp51-visible-count').textContent = `${visibleCount} rol`;
    get('wp51-empty-options').hidden = visibleCount > 0;
    draft.replaceChildren();
    for (const input of chosen) {
      const chip = document.createElement('div'); chip.className = 'wp5-chip';
      const name = document.createElement('span'); name.textContent = input.dataset.name;
      const remove = document.createElement('button');
      remove.type = 'button'; remove.textContent = '×';
      remove.setAttribute('aria-label', `${input.dataset.name} seçimini kaldır`);
      remove.addEventListener('click', () => { input.checked = false; paint(); });
      chip.append(name, remove); draft.append(chip);
    }
    if (!chosen.length) {
      const help = document.createElement('p'); help.className = 'wp51-muted';
      help.textContent = 'Henüz kaydedilmeyi bekleyen rol yok.'; draft.append(help);
    }
    get('wp51-pending-count').textContent = `${chosen.length} seçili`;
    save.disabled = !(sub.value && unit.value && chosen.length);
    let count = 0;
    rows.forEach(row => {
      const show = (!sub.value || row.dataset.sub === sub.value) && (!unit.value || row.dataset.unit === unit.value);
      row.hidden = !show;
      if (show) count++;
    });
    get('wp51-saved-count').textContent = `${count} kayıt`;
    get('wp51-empty-saved').hidden = count > 0;
  }

  sub.addEventListener('change', () => {
    const permitted = allowedUnits();
    if (!permitted.has(unit.value)) unit.value = '';
    const item = byId.get(unit.value);
    selectedName.textContent = item ? item.name : 'Organizasyon seçmek için tıklayın';
    trigger.classList.toggle('wp52-has-selection', !!item);
    paint();
    if (!popup.hidden) renderTree();
  });
  trigger.addEventListener('click', () => setOpen(popup.hidden));
  close.addEventListener('click', () => setOpen(false));
  unitSearch.addEventListener('input', renderTree);
  document.addEventListener('pointerdown', e => {
    if (!popup.hidden && !e.target.closest('.wp52-unit-field')) setOpen(false);
  });
  document.addEventListener('keydown', e => {
    if (e.key === 'Escape' && !popup.hidden) { e.preventDefault(); setOpen(false); }
  });
  search.addEventListener('input', paint);
  roleContainer.addEventListener('change', paint);
  form.addEventListener('submit', e => {
    const selected = [...roleContainer.querySelectorAll('input:checked:not(:disabled)')];
    if (!selected.length || !sub.value || !unit.value) { e.preventDefault(); return; }
    save.disabled = true;
    save.textContent = 'Kaydediliyor...';
  });
  // Sunucunun yönlendirme query parametrelerini koru, uygunsuz/eski birimi seçme.
  const params = new URLSearchParams(window.location.search);
  const initialUnit = params.get('unitId') || unit.value;
  unit.value = allowedUnits().has(String(initialUnit)) ? String(initialUnit) : '';
  const initial = byId.get(unit.value);
  selectedName.textContent = initial ? initial.name : 'Organizasyon seçmek için tıklayın';
  trigger.classList.toggle('wp52-has-selection', !!initial);
  paint();
})();
