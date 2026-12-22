(() => {
  'use strict';
  const root = document.getElementById('pm-create-page');
  if (!root) return;

  const $ = id => document.getElementById(id);
  const config = window.pmCreateOptions || {};
  // Seçim sayfalar arasında korunur; her demirbaşın alanları özet tablosunda gösterilir.
  const selected = new Map((config.selected || []).map(id => [Number(id), {
    id: Number(id), code: '—', name: `Demirbaş #${id}`, category: '—',
    usingUnit: '—', custodian: '—', barcode: '—'
  }]));
  const filters = [...document.querySelectorAll('[data-pm-filter]')];
  const type = $('pm-type'), subType = $('pm-subtype');
  const allSubtypes = [...subType.querySelectorAll('option[data-parent]')];
  const body = $('pm-asset-rows'), status = $('pm-filter-feedback');
  let currentPage = 1, pageCount = 1, lastTotal = 0;
  let currentRequest = null, debounceTimer = null;

  const title = () => subType.value ? subType.selectedOptions[0]?.textContent?.trim() || '—' : '—';
  function filterSubtypes() {
    const chosen = Number(type.value);
    allSubtypes.forEach(o => { o.hidden = Number(o.dataset.parent) !== chosen; o.disabled = o.hidden; });
    if (subType.selectedOptions[0]?.disabled) subType.value = '';
    $('pm-summary-subtype').textContent = title();
  }
  function renderSelected() {
    const container = $('pm-selected-list');
    container.replaceChildren();
    if (selected.size === 0) {
      const tr = document.createElement('tr');
      const td = makeCell('Henüz demirbaş seçilmedi. Yukarıdaki listeden Seç butonunu kullanabilirsiniz.',
        'text-muted text-center py-3');
      td.colSpan = 7; tr.append(td); container.append(tr);
    }
    for (const [id, asset] of selected) {
      const tr = document.createElement('tr');
      tr.className = 'pm-selected-record';
      tr.append(makeCell(asset.code), makeCell(asset.name, 'pm-selected-name'),
        makeCell(asset.category), makeCell(asset.usingUnit),
        makeCell(asset.custodian || 'Zimmet yok'), makeCell(asset.barcode));
      const action = document.createElement('td');
      const remove = document.createElement('button');
      remove.type = 'button'; remove.className = 'btn btn-sm btn-outline-danger pm-selected-remove';
      const icon = document.createElement('i'); icon.className = 'fas fa-times mr-1';
      icon.setAttribute('aria-hidden', 'true');
      remove.append(icon, document.createTextNode('Seçimi Kaldır'));
      remove.setAttribute('aria-label', `${asset.name} demirbaşını seçimden çıkar`);
      remove.onclick = () => { selected.delete(id); renderSelected(); renderSelectedButtons(); };
      action.append(remove); tr.append(action); container.append(tr);
    }
    $('pm-selected-count').textContent = `${selected.size} demirbaş seçildi`;
    $('pm-selected-badge').textContent = `${selected.size} seçili`;
    $('pm-summary-assets').textContent = String(selected.size);
  }
  function renderSelectedButtons() {
    body.querySelectorAll('.pm-picker-select').forEach(btn => {
      const chosen = selected.has(Number(btn.dataset.id));
      btn.classList.toggle('btn-primary', !chosen);
      btn.classList.toggle('btn-outline-success', chosen);
      btn.setAttribute('aria-pressed', String(chosen));
      btn.replaceChildren();
      const icon = document.createElement('i');
      icon.className = chosen ? 'fas fa-check-double mr-1' : 'fas fa-check mr-1';
      btn.append(icon, document.createTextNode(chosen ? 'Seçildi' : 'Seç'));
      btn.title = chosen ? 'Seçimi kaldırmak için yeniden tıklayın' : 'Bu demirbaşı bakım planına ekle';
      btn.setAttribute('aria-label', `${btn.dataset.name} demirbaşını ${chosen ? 'seçimden çıkar' : 'seç'}`);
      const row = btn.closest('tr');
      row?.classList.toggle('pm-picker-row-selected', chosen);
      if (row) row.dataset.selected = String(chosen);
    });
  }
  function makeCell(text, className = '') {
    const td = document.createElement('td');
    if (className) td.className = className;
    td.textContent = text || '—';
    return td;
  }
  function showMessage(message, error = false) {
    status.textContent = message;
    status.classList.toggle('pm-picker-error', error);
  }
  function addEmptyRow(message) {
    body.replaceChildren();
    const tr = document.createElement('tr');
    const td = makeCell(message, 'text-center text-muted py-4');
    td.colSpan = 8; tr.append(td); body.append(tr);
  }
  function addRow(asset) {
    const tr = document.createElement('tr');
    tr.className = 'pm-picker-data';
    const code = makeCell(asset.code, 'pm-picker-code');
    const name = document.createElement('td');
    const strong = document.createElement('strong');
    strong.textContent = asset.name;
    name.append(strong);
    tr.append(code, name, makeCell(asset.category),
      makeCell(asset.usingUnit || 'Belirtilmedi'),
      makeCell(asset.custodian || 'Zimmet yok', asset.custodian ? 'pm-picker-custodian' : 'pm-picker-muted'),
      makeCell(asset.barcode, 'pm-picker-barcode'));
    const tdStatus = document.createElement('td');
    const pill = document.createElement('span');
    pill.className = 'pm-picker-status';
    pill.textContent = asset.status || 'Aktif';
    tdStatus.append(pill); tr.append(tdStatus);
    const tdAction = document.createElement('td');
    const button = document.createElement('button');
    button.type = 'button'; button.className = 'btn btn-sm pm-picker-select';
    button.dataset.id = String(asset.id); button.dataset.name = asset.name;
    button.onclick = () => {
      if (selected.has(asset.id)) selected.delete(asset.id);
      else {
        if (selected.size >= 100) { window.alert('En fazla 100 demirbaş seçebilirsiniz.'); return; }
        selected.set(asset.id, asset);
      }
      renderSelected(); renderSelectedButtons();
    };
    tdAction.append(button); tr.append(tdAction);
    body.append(tr);
    // ModelState hatasından dönüşte seçili ID'nin güncel alanlarını tamamla.
    if (selected.has(asset.id)) selected.set(asset.id, asset);
  }
  async function loadAssets() {
    currentRequest?.abort();
    const controller = new AbortController(); currentRequest = controller;
    $('pm-picker-table-wrap').setAttribute('aria-busy', 'true');
    addEmptyRow('Demirbaşlar yükleniyor...');
    showMessage('Filtre uygulanıyor...');
    const query = new URLSearchParams({ page: String(currentPage) });
    filters.forEach(el => { if (el.value.trim()) query.set(el.dataset.pmFilter, el.value.trim()); });
    try {
      const response = await fetch(`${config.assetUrl}?${query.toString()}`, {
        method: 'GET', credentials: 'same-origin', signal: controller.signal,
        headers: { Accept: 'application/json' }
      });
      if (!response.ok) throw new Error('Demirbaş listesi alınamadı.');
      const data = await response.json();
      if (controller !== currentRequest) return;
      const items = Array.isArray(data.items) ? data.items : [];
      lastTotal = Number(data.total) || 0;
      currentPage = Number(data.page) || 1;
      const pageSize = Number(data.pageSize) || 20;
      pageCount = Math.max(1, Math.ceil(lastTotal / pageSize));
      body.replaceChildren();
      items.forEach(addRow);
      if (!items.length) addEmptyRow('Bu sütun filtreleri için demirbaş bulunamadı.');
      $('pm-page-label').textContent = lastTotal ? `${(currentPage - 1) * pageSize + 1}–${Math.min(currentPage * pageSize, lastTotal)} / ${lastTotal} kayıt` : '0 kayıt';
      $('pm-previous').disabled = currentPage <= 1;
      $('pm-next').disabled = currentPage >= pageCount;
      renderSelected(); renderSelectedButtons();
      showMessage(`${lastTotal} aktif demirbaş listelendi (daire başkanlığı kapsamı).`);
    } catch (err) {
      if (err.name === 'AbortError') return;
      addEmptyRow(err.message || 'Demirbaş listesi yüklenemedi.');
      showMessage(err.message || 'Liste yükleme hatası.', true);
    } finally {
      if (controller === currentRequest) $('pm-picker-table-wrap').setAttribute('aria-busy', 'false');
    }
  }
  function calculateDate() {
    const input = $('pm-count').value.trim();
    const count = Number(input), unit = $('pm-period').value;
    const raw = $('pm-reference').value;
    let answer = '—';
    const max = unit === 'Day' ? 3650 : unit === 'Month' ? 240 : unit === 'Year' ? 20 : 0;
    $('pm-count').max = String(max || 3650);
    if (raw && input && max && Number.isInteger(count) && count > 0 && count <= max) {
      const [y, m, day] = raw.split('-').map(Number);
      if (y && m && day) {
        let next;
        if (unit === 'Day') next = new Date(y, m - 1, day + count);
        else {
          const offset = unit === 'Month' ? count : count * 12;
          const start = new Date(y, m - 1 + offset, 1);
          const last = new Date(start.getFullYear(), start.getMonth() + 1, 0).getDate();
          next = new Date(start.getFullYear(), start.getMonth(), Math.min(day, last));
        }
        if (!Number.isNaN(next.getTime())) answer = next.toLocaleDateString('tr-TR');
      }
    }
    $('pm-next-date').textContent = answer;
    $('pm-summary-date').textContent = answer;
    const label = unit === 'Day' ? 'Gün' : unit === 'Month' ? 'Ay' : unit === 'Year' ? 'Yıl' : '';
    $('pm-summary-period').textContent = input && label ? `${count} ${label}` : '—';
  }
  function updateDateMode() {
    const previous = document.querySelector('input[name="IsPreviousMaintenanceDate"]:checked')?.value === 'true';
    $('pm-reference-label').innerHTML = previous
      ? 'Son Yapılan Bakım Tarihi <span class="text-danger">*</span>'
      : 'Plan Başlangıç Tarihi <span class="text-danger">*</span>';
    $('pm-date-mode-note').textContent = previous
      ? 'Bu tarih planın son bakım tarihi olarak saklanır. Eski bir iş emri veya tamamlanmış bakım hareketi oluşturulmaz.'
      : 'Bu tarih başlangıç kabul edilir; bakım daha önce yapılmış sayılmaz. İlk iş emri periyot süresi dolduğunda oluşur.';
    document.querySelectorAll('.pm-date-mode-option').forEach(el => {
      el.classList.toggle('pm-date-mode-selected', !!el.querySelector('input:checked'));
    });
    calculateDate();
  }
  $('pm-plan-form').addEventListener('submit', event => {
    if (!selected.size) {
      event.preventDefault(); window.alert('En az bir demirbaş seçmelisiniz.'); return;
    }
    const container = $('pm-hidden-assets'); container.replaceChildren();
    for (const id of selected.keys()) {
      const input = document.createElement('input'); input.type = 'hidden';
      input.name = 'AssetIds'; input.value = String(id); container.append(input);
    }
    $('pm-save').disabled = true;
  });
  type.addEventListener('change', () => { subType.value = ''; filterSubtypes(); });
  subType.addEventListener('change', () => $('pm-summary-subtype').textContent = title());
  ['pm-count','pm-period','pm-reference'].forEach(id => $(id).addEventListener('input', calculateDate));
  document.querySelectorAll('input[name="IsPreviousMaintenanceDate"]').forEach(el =>
    el.addEventListener('change', updateDateMode));
  filters.forEach(el => el.addEventListener(el.tagName === 'SELECT' ? 'change' : 'input', () => {
    clearTimeout(debounceTimer);
    debounceTimer = setTimeout(() => { currentPage = 1; loadAssets(); }, el.tagName === 'SELECT' ? 0 : 350);
  }));
  $('pm-filter-reset').onclick = () => { filters.forEach(el => { el.value = ''; }); currentPage = 1; loadAssets(); };
  $('pm-previous').onclick = () => { currentPage = Math.max(1, currentPage - 1); loadAssets(); };
  $('pm-next').onclick = () => { currentPage = Math.min(pageCount, currentPage + 1); loadAssets(); };
  filterSubtypes(); renderSelected(); updateDateMode(); loadAssets();
})();
