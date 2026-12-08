(() => {
  'use strict';
  const root = document.getElementById('wrp-create');
  if (!root) return;
  const $ = id => document.getElementById(id);
  const data = JSON.parse($('wrp-data').textContent);
  const input = { unit: $('wrp-unit'), type: $('wrp-type'), sub: $('wrp-subtype'), location: $('wrp-location'), asset: $('wrp-asset') };
  // V55: Başlangıçtaki setMode('registered') summary() çağırır; seçim elemanları bundan önce tanımlanmalıdır.
  const teamSelect=$('wrp-team'), memberBox=$('wrp-team-members');
  let step = 0, mode = 'none', map = null, freeMarker = null, markerLayer = null;
  // V52: Konum arama/mahalle değişimi sırasında kullanılan değişken tek kapsamda tanımlanmalı.
  let resolvedLocationName = '';
  let chosenFiles = [];
  const MAX_FILES=5, MAX_SIZE=10*1024*1024;
  const allowedExt=/\.(pdf|jpe?g|png)$/i;
  const markers = new Map();
  const panels = [...root.querySelectorAll('[data-panel]')], steps = [...root.querySelectorAll('[data-step]')];
  const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
  const label = el => el.value ? (el.selectedOptions[0]?.textContent || 'Seçilmedi') : 'Belirtilmedi';
  const setOptions = (el, arr, empty, value = '') => {
    el.replaceChildren(new Option(empty, ''));
    for (const x of arr) el.add(new Option(x.name, String(x.id)));
    el.value = value && arr.some(x => String(x.id) === String(value)) ? String(value) : '';
  };
  function renderTypes(reset = false) {
    const unit = Number(input.unit.value), prev = reset ? '' : input.type.value;
    const ids = new Set(data.eligibleTriples.filter(x => x.unitId === unit).map(x => x.typeId));
    setOptions(input.type, data.types.filter(x => ids.has(x.id)), unit ? 'İş türü seçiniz' : 'Önce organizasyon seçiniz', prev);
    input.type.disabled = !unit;
    renderSubTypes(true);
  }
  function renderSubTypes(reset = false) {
    const unit = Number(input.unit.value), type = Number(input.type.value);
    const ids = new Set(data.eligibleTriples.filter(x => x.unitId === unit && x.typeId === type).map(x => x.subTypeId));
    setOptions(input.sub, data.subTypes.filter(x => ids.has(x.id)), type ? 'İş alt türü seçiniz' : 'Önce iş türü seçiniz', reset ? '' : input.sub.value);
    input.sub.disabled = !type;
    summary();
  }
  setOptions(input.unit, data.units, 'Organizasyon seçiniz', String(data.unitId));
  input.unit.disabled = true; // Organizasyon oturumdan sabitlenir; sunucu da istemci birimini kullanmaz.
  setOptions(input.location, data.locations, 'Konum belirtmeden devam et');
  input.type.addEventListener('change', () => renderSubTypes(true));
  input.sub.addEventListener('change', summary);
  const assetFilter = $('wrp-asset-filter');
  const catalog = $('wrp-asset-catalog');
  const assetPicker = $('wrp-asset-picker-panel');
  const assetToggle = $('wrp-asset-toggle');
  const sharedAssetPanel = $('wrp-shared-asset-panel');
  const sharedAssetFrame = $('wrp-shared-asset-frame');
  const assetClear = $('wrp-asset-clear');
  const chosenAsset = $('wrp-chosen-asset');
  const PAGE_SIZE=8;
  let assetPage=0, assetAutoLocationId=null, autoLocked=false;
  const assetTitle = a => a ? `${a.name} | Barkod: ${a.barcode?.trim() || 'Tanımsız'} | Kayıt ID: ${a.id}` : 'Seçilmedi';
  function openAssetPicker(isOpen){
    if (sharedAssetPanel) {
      sharedAssetPanel.classList.toggle('d-none', !isOpen);
      if (isOpen && sharedAssetFrame && !sharedAssetFrame.src) {
        sharedAssetFrame.src = sharedAssetFrame.dataset.src;
      }
    }
    assetPicker.classList.add('d-none');
    assetToggle.setAttribute('aria-expanded', String(isOpen));
  }
  assetToggle.addEventListener('click',()=>openAssetPicker(sharedAssetPanel.classList.contains('d-none')));
  $('wrp-shared-close').addEventListener('click',()=>openAssetPicker(false));
  window.addEventListener('message',event=>{
    if(event.origin !== window.location.origin) return;
    if(event.source !== sharedAssetFrame.contentWindow) return;
    if(!event.data || event.data.source !== 'maintenance-asset-picker-v12') return;
    const id = Number(event.data.assetId);
    if(!Number.isSafeInteger(id) || id <= 0 || !data.assets.some(a=>Number(a.id)===id)) {
      alert('Seçilen demirbaş güncel seçim listesinde bulunamadı. Sayfayı yenileyiniz.');
      return;
    }
    input.asset.value = String(id);
    assetFilter.value = '';
    handleAssetChange();
    openAssetPicker(false);
  });
  function renderAssets(){
    const prior=input.asset.value;
    const q=assetFilter.value.toLocaleLowerCase('tr-TR').trim();
    const list=data.assets.filter(x=>`${x.name} ${x.barcode||''} ${x.id} ${x.usingUnitName||''}`.toLocaleLowerCase('tr-TR').includes(q));
    const pageCount=Math.max(1,Math.ceil(list.length/PAGE_SIZE));
    assetPage=Math.max(0,Math.min(assetPage,pageCount-1));
    const page=list.slice(assetPage*PAGE_SIZE,(assetPage+1)*PAGE_SIZE);
    input.asset.replaceChildren(new Option('Demirbaş belirtmeden devam et',''));
    for(const a of data.assets)input.asset.add(new Option(assetTitle(a),String(a.id)));
    input.asset.value=prior;
    catalog.replaceChildren();
    if(!page.length){
      const tr=document.createElement('tr');const td=document.createElement('td');td.colSpan=5;
      td.textContent='Arama kriterine uygun demirbaş bulunamadı.';
      tr.append(td);catalog.append(tr);
    }
    page.forEach(a=>{
      const tr=document.createElement('tr');
      if(String(a.id)===input.asset.value)tr.classList.add('selected');
      const fields=[a.name, a.barcode?.trim()||'Tanımsız', a.usingUnitName||'Belirtilmemiş',
        data.locations.find(x=>Number(x.id)===Number(a.parentId))?.name||'Konum belirtilmemiş'];
      fields.forEach((val,i)=>{const td=document.createElement('td');
        if(i===0){const strong=document.createElement('strong');strong.textContent=val;td.append(strong);
          const sm=document.createElement('small');sm.textContent='Demirbaş #'+a.id;td.append(sm);}
        else td.textContent=val;
        tr.append(td);
      });
      const action=document.createElement('td');
      const btn=document.createElement('button');btn.type='button';btn.className='btn btn-sm '+(String(a.id)===input.asset.value?'btn-success':'btn-outline-primary');
      btn.textContent=String(a.id)===input.asset.value?'Seçildi':'Seç';
      btn.addEventListener('click',()=>{input.asset.value=String(a.id);assetFilter.value='';assetPage=0;handleAssetChange();openAssetPicker(false);});
      action.append(btn);tr.append(action);catalog.append(tr);
    });
    $('wrp-asset-count').textContent=list.length+' kayıt';
    $('wrp-asset-page-info').textContent=list.length ? `${assetPage*PAGE_SIZE+1}–${Math.min((assetPage+1)*PAGE_SIZE,list.length)} / ${list.length}`:'0 kayıt';
    $('wrp-assets-prev').disabled=assetPage===0;
    $('wrp-assets-next').disabled=assetPage>=pageCount-1;
    const selected=data.assets.find(x=>String(x.id)===prior);
    chosenAsset.querySelector('span').textContent=selected?`Seçilen: ${assetTitle(selected)} · Kullanılan organizasyon: ${selected.usingUnitName||'Belirtilmemiş'}`:'Demirbaş seçilmedi; bu adım isteğe bağlıdır.';
    assetClear.classList.toggle('d-none',!selected);
    summary();
  }
  assetFilter.addEventListener('click',()=>openAssetPicker(true));
  $('wrp-assets-prev').addEventListener('click',()=>{assetPage--;renderAssets();});
  $('wrp-assets-next').addEventListener('click',()=>{assetPage++;renderAssets();});
  assetClear.addEventListener('click',()=>{input.asset.value='';assetFilter.value='';handleAssetChange();});
  function syncAutoLocationBanner() {
    const loc=data.locations.find(x=>Number(x.id)===Number(assetAutoLocationId));
    const show=autoLocked && loc && input.location.value===String(loc.id);
    $('wrp-auto-location-banner').classList.toggle('d-none',!show);
    $('wrp-location-controls').classList.toggle('wrp-location-locked',!!show);
    $('wrp-auto-location-name').textContent=show?loc.name:'';
    $('wrp-manual-location-notice').classList.toggle('d-none',!!show);
    if(show){
      $('wrp-manual-location-notice').classList.add('d-none');
      $('wrp-location-origin').querySelector('span').textContent='Konum, seçtiğiniz demirbaşın kaydından otomatik alındı.';
    }
  }
  function assetLocationInfo() {
    const asset = data.assets.find(x => String(x.id) === input.asset.value);
    const loc = asset && data.locations.find(x => Number(x.id) === Number(asset.parentId));
    const assetNotice = $('wrp-asset-notice');
    const originNotice = $('wrp-location-origin');
    if (!asset) {
      assetAutoLocationId = null;
      assetNotice.querySelector('span').textContent = 'Demirbaş seçilmedi. Konumu bir sonraki adımda belirleyebilirsiniz.';
      originNotice.querySelector('span').textContent = 'Konum isteğe bağlıdır. Kayıtlı konum veya harita üzerinden bir nokta seçebilirsiniz.';
    } else if (!loc) {
      assetAutoLocationId = null;
      assetNotice.querySelector('span').textContent = 'Seçilen '+assetTitle(asset)+' için kayıtlı konum bulunamadı. Konumu isteğe bağlı seçebilirsiniz.';
      originNotice.querySelector('span').textContent = 'Demirbaşın kayıtlı konumu bulunamadı. Haritadan seçebilir veya boş bırakabilirsiniz.';
    } else {
      assetAutoLocationId = Number(loc.id);
      assetNotice.querySelector('span').textContent = assetTitle(asset)+' · Kayıtlı konum: '+loc.name+'.';
      originNotice.querySelector('span').textContent = 'Demirbaşın kayıtlı konumu: '+loc.name+'.';
    }
  }
  function handleAssetChange() {
    assetLocationInfo();
    const loc=data.locations.find(x=>Number(x.id)===Number(assetAutoLocationId));
    clearFree();
    if(loc){
      input.location.value=String(loc.id);
      mode='registered';
      autoLocked=true;
      registered.classList.remove('d-none');free.classList.add('d-none');
      if(markerLayer && map && map.hasLayer(markerLayer))map.removeLayer(markerLayer);
      if(map && loc.latitude!=null && loc.longitude!=null)map.setView([Number(loc.latitude),Number(loc.longitude)],16);
      mapStatus('Demirbaşın kayıtlı konumu otomatik kullanılıyor: '+loc.name);
    }else{
      input.location.value='';mode='none';autoLocked=false;
      registered.classList.add('d-none');free.classList.add('d-none');
      if(markerLayer && map && map.hasLayer(markerLayer))map.removeLayer(markerLayer);
      mapStatus('Konum belirtilmedi. Haritadan seçim yapabilirsiniz.');
    }
    root.querySelectorAll('.wrp-mode').forEach(b=>{const active=b.dataset.mode===mode;b.classList.toggle('btn-primary',active);b.classList.toggle('btn-outline-primary',!active);});
    syncAutoLocationBanner();renderAssets();summary();
  }
  input.asset.addEventListener('change', handleAssetChange);
  $('wrp-unlock-location').addEventListener('click',()=>{
    autoLocked=false;syncAutoLocationBanner();
    $('wrp-manual-location-notice').classList.remove('d-none');
    $('wrp-location-origin').querySelector('span').textContent='Demirbaşın konumunu değiştirebilirsiniz. Bu değişiklik envanter kaydını etkilemez.';
    setTimeout(()=>map?.invalidateSize(),100);
  });
  $('wrp-description').addEventListener('input', e => {
    $('wrp-desc-count').textContent = `${e.target.value.length} / 2000`; summary();
  });
  function locationText() {
    if (mode === 'free' && $('wrp-lat').value && $('wrp-lng').value) {
      const address=resolvedLocationName || ['Kocaeli', $('wrp-district').value, $('wrp-neighborhood').value].filter(Boolean).join(' / ');
      const description=$('wrp-location-desc').value.trim();
      return [address || 'Haritadan seçilen konum', description].filter(Boolean).join(' — ');
    }
    return label(input.location);
  }
  function summary() {
    const rows = [['Organizasyon',label(input.unit)],['İş türü',label(input.type)],['İş alt türü',label(input.sub)],['Konum',locationText()],['Varlık',assetTitle(data.assets.find(x=>String(x.id)===input.asset.value))],['Açıklama',$('wrp-description').value]];
    const html = rows.map(([k,v]) => `<dt>${esc(k)}</dt><dd>${esc(v || 'Belirtilmedi')}</dd>`).join('');
    $('wrp-summary').innerHTML = html;
    const cards = [
      ['fas fa-sitemap','Organizasyon',label(input.unit)],
      ['fas fa-tools','İş Türü',label(input.type)],
      ['fas fa-layer-group','İş Alt Türü',label(input.sub)],
      ['fas fa-map-marker-alt','Konum',locationText()],
      ['fas fa-laptop','Demirbaş',assetTitle(data.assets.find(x=>String(x.id)===input.asset.value))],
      ['fas fa-align-left','Açıklama',$('wrp-description').value.trim() || 'Belirtilmedi'],['fas fa-users','Takım / Personel',selectedTeamText()]
    ];
    $('wrp-review').innerHTML = `<div class="wrp-preview-grid">${cards.map(([ic,k,v]) =>
      `<div class="wrp-preview-card"><span class="wrp-preview-icon"><i class="${ic}"></i></span><div><small>${esc(k)}</small><strong>${esc(v)}</strong></div><i class="fas fa-check-circle wrp-preview-check"></i></div>`
    ).join('')}</div><div class="wrp-preview-attachments"><h5><i class="fas fa-paperclip"></i> Ek Dosyalar (${chosenFiles.length})</h5>${chosenFiles.length ?
    chosenFiles.map(f=>`<div class="wrp-preview-file"><i class="${f.type==='application/pdf'?'fas fa-file-pdf':'fas fa-file-image'}"></i><span>${esc(f.name)}</span><small>${(f.size/1048576).toFixed(2)} MB</small></div>`).join('') : '<p>Ek dosya seçilmedi.</p>'}</div>`;
  }
  $('wrp-location-desc').addEventListener('input', summary);
  const registered = $('wrp-registered-fields'), free = $('wrp-free-fields');
  function clearFree() {
    $('wrp-lat').value = ''; $('wrp-lng').value = ''; $('wrp-location-desc').value = '';
    if (freeMarker && map) map.removeLayer(freeMarker);
    freeMarker = null;
  }
  function mapStatus(message) { $('wrp-map-status').textContent = message; }
  function showRegisteredMarkers() {
    if (!map || !markerLayer) return;
    if (!map.hasLayer(markerLayer)) markerLayer.addTo(map);
    if (markers.size) {
      const bounds = L.latLngBounds([...markers.values()].map(x => x.getLatLng()));
      if (bounds.isValid()) map.fitBounds(bounds.pad(0.15), { maxZoom: 14 });
      mapStatus(`${markers.size} kayıtlı konum işaretlendi. Noktaya tıklayarak seçim yapabilirsiniz.`);
    } else mapStatus('Koordinatı tanımlanmış kayıtlı konum bulunamadı.');
  }
  function setMode(next) {
    if (autoLocked) return;
    mode = next;
    registered.classList.toggle('d-none', mode !== 'registered');
    free.classList.toggle('d-none', mode !== 'free');
    if (markerLayer && map) {
      if (mode === 'registered') showRegisteredMarkers();
      else if (map.hasLayer(markerLayer)) map.removeLayer(markerLayer);
    }
    if (mode === 'free') { input.location.value = ''; mapStatus('Haritada istediğiniz yere tıklayın veya harita ortasını seçin.'); }
    else clearFree();
    root.querySelectorAll('.wrp-mode').forEach(b => {
      const active = b.dataset.mode === mode;
      b.classList.toggle('btn-primary', active);
      b.classList.toggle('btn-outline-primary', !active);
    });
    summary(); setTimeout(() => map?.invalidateSize(), 80);
  }
  // V54: Aynı aktif seçim tekrar tıklanırsa kayıtlı konum gösterimi kapatılabilir.
  // Serbest nokta seçimi ve demirbaşın konum kilidi mevcut işleyişini korur.
  root.querySelectorAll('.wrp-mode').forEach(b => b.addEventListener('click', () => {
    if (autoLocked) return; // Demirbaşın konumunu değiştirmek için mevcut kilit kaldırma kullanılır.
    setMode(mode === b.dataset.mode ? 'none' : b.dataset.mode);
  }));
  $('wrp-clear-location').addEventListener('click', () => {
    if(autoLocked)return;
    input.location.value = ''; clearFree();
    if (markerLayer && map && map.hasLayer(markerLayer)) map.removeLayer(markerLayer);
    mode = 'none'; registered.classList.add('d-none'); free.classList.add('d-none');
    root.querySelectorAll('.wrp-mode').forEach(b => { b.classList.remove('btn-primary'); b.classList.add('btn-outline-primary'); });
    mapStatus('Konum temizlendi. Yeni bir seçim yapabilirsiniz.'); if ($('wrp-location-origin')) $('wrp-location-origin').querySelector('span').textContent='Konum boş bırakıldı. Demirbaşın envanter konumu değiştirilmez.'; renderAssets(); summary();
  });
  $('wrp-registered-toggle').addEventListener('click', () => {
    const panel = $('wrp-registered-panel'); panel.classList.toggle('d-none');
    $('wrp-registered-toggle').setAttribute('aria-expanded', String(!panel.classList.contains('d-none')));
  });
  input.location.addEventListener('change', () => {
    const marker = markers.get(Number(input.location.value));
    if (marker && map) { map.setView(marker.getLatLng(), 17); marker.openPopup(); }
    mapStatus(input.location.value ? 'Kayıtlı konum seçildi: ' + label(input.location) : 'Kayıtlı konum seçimi temizlendi.'); if ($('wrp-location-origin') && input.location.value) $('wrp-location-origin').querySelector('span').textContent='Seçilen talep konumu: '+label(input.location)+' (demirbaş envanter konumu değişmez).';
    summary();
  });
  function placeFree(latlng) {
    if (autoLocked || mode !== 'free') return;
    if (!freeMarker) {
      freeMarker = L.marker(latlng, { draggable: true }).addTo(map);
      freeMarker.on('dragend', e => placeFree(e.target.getLatLng()));
    } else freeMarker.setLatLng(latlng);
    $('wrp-lat').value = Number(latlng.lat).toFixed(7);
    $('wrp-lng').value = Number(latlng.lng).toFixed(7);
    mapStatus(`Serbest konum seçildi: ${$('wrp-lat').value}, ${$('wrp-lng').value}. İşaretçiyi sürükleyerek güncelleyebilirsiniz.`);
    summary();
  }
  if (window.L) {
    const locations = data.locations.filter(x => x.latitude != null && x.longitude != null && Number.isFinite(Number(x.latitude)) && Number.isFinite(Number(x.longitude)) && Math.abs(Number(x.latitude)) <= 90 && Math.abs(Number(x.longitude)) <= 180);
    // Kocaeli merkezli, başlangıçta işaretçisiz. Fare tekerleğiyle zoom açık.
    map = L.map('wrp-map', { scrollWheelZoom: true, zoomControl:true }).setView([40.7654, 29.9408], 10);
    L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', { attribution: '© OpenStreetMap contributors', maxZoom: 19 }).addTo(map);
    markerLayer = L.layerGroup(); // Başlangıçta haritaya eklenmez.
    locations.forEach(x => {
      const pos = [Number(x.latitude), Number(x.longitude)];
      const marker = L.marker(pos).bindPopup(esc(x.name));
      marker.on('click', () => { if (mode === 'registered') { input.location.value = String(x.id); renderAssets(); summary(); mapStatus('Kayıtlı konum seçildi: ' + x.name); } });
      markers.set(x.id, marker); markerLayer.addLayer(marker);
    });
    // V8: Haritada boş bir noktaya ilk tıklama, ayrıca mod seçilmeden konum işaretler.
    // Kayıtlı yer işaretçilerinin kendi click olayı seçimi korur.
    map.on('click', e => {
      if (autoLocked) return;
      if (mode !== 'free') setMode('free');
      placeFree(e.latlng);
    });
    $('wrp-map-center').addEventListener('click', () => {
      if (autoLocked) return;
      if (mode !== 'free') setMode('free');
      placeFree(map.getCenter());
    });
    $('wrp-map-show-locations').addEventListener('click', () => setMode('registered'));
    $('wrp-map-current').addEventListener('click', () => {
      if (!navigator.geolocation) { mapStatus('Bu tarayıcı konum özelliğini desteklemiyor.'); return; }
      mapStatus('Konum izni bekleniyor...');
      navigator.geolocation.getCurrentPosition(
        p => { map.setView([p.coords.latitude, p.coords.longitude], 17); mapStatus('Konumunuza gidildi. Nokta seçmek için haritaya tıklayabilir veya Harita Ortasını Seç düğmesini kullanabilirsiniz.'); },
        () => mapStatus('Konum alınamadı. Tarayıcı iznini kontrol edin veya haritadan elle nokta seçin.'),
        {enableHighAccuracy:true, timeout:10000, maximumAge:60000}
      );
    });
  } else $('wrp-map').textContent = 'Harita yüklenemedi; kayıtlı yer seçimi kullanılabilir.';
  function validate(i) {
    const fields = i === 0 ? [input.unit] : i === 1 ? [input.type,input.sub] : i === 4 ? [$('wrp-description')] : i === 5 ? [$('wrp-team')] : [];
    for (const el of fields) {
      if (!el.value.trim() || (el.id === 'wrp-description' && el.value.trim().length < 10)) {
        el.setCustomValidity('Bu alan zorunludur; açıklama en az 10 karakter olmalıdır.');
        el.reportValidity(); el.focus();
        el.addEventListener('input', () => el.setCustomValidity(''), { once:true });
        el.addEventListener('change', () => el.setCustomValidity(''), { once:true });
        return false;
      }
    }
    return true;
  }
  // V13: Ustteki adim cubugu tek navigasyondur. Sadece aktif panel gorunur.
  // Panel icerikleri, alan ID'leri ve onceki islemler korunur.
  function show(n) {
    step = Math.max(0, Math.min(panels.length - 1, n));
    panels.forEach((panel, i) => {
      const active = i === step;
      panel.classList.toggle('d-none', !active);
      panel.classList.toggle('wrp-panel-active', active);
      panel.classList.remove('wrp-panel-done');
      panel.setAttribute('aria-hidden', String(!active));
    });
    // Ilerleme durumu, sag taraftaki ozet ve mevcut validasyon degismez.
    const progress = Math.round((step / (panels.length - 1)) * 100);
    if ($('wrp-progress-percent')) $('wrp-progress-percent').textContent = `%${progress}`;
    if ($('wrp-progress-fill')) $('wrp-progress-fill').style.width = `${progress}%`;
    steps.forEach((button, i) => {
      button.classList.toggle('current', i === step);
      button.classList.toggle('completed', i < step);
      button.setAttribute('aria-current', i === step ? 'step' : 'false');
    });
    $('wrp-back').disabled = step === 0;
    $('wrp-next').classList.toggle('d-none', step === panels.length - 1);
    $('wrp-save').classList.toggle('d-none', step !== panels.length - 1);
    summary();
    if (step === 3) setTimeout(() => map?.invalidateSize(), 100);
  }
  $('wrp-next').addEventListener('click', () => { if (validate(step)) show(step+1); });
  $('wrp-back').addEventListener('click', () => show(step-1));
  // V57: Kaydetmeden cikis, yalnizca acik kullanici onayi ile yapilir.
  const cancelButton = $('wrp-cancel');
  const cancelDialog = $('wrp-cancel-dialog');
  const continueButton = $('wrp-cancel-continue');
  const confirmButton = $('wrp-cancel-confirm');
  cancelButton.addEventListener('click', () => {
    if (typeof cancelDialog.showModal === 'function') cancelDialog.showModal();
    else if (window.confirm('Kaydedilmemiş bilgiler silinecek. Vazgeçmek istiyor musunuz?')) leaveWizard();
  });
  continueButton.addEventListener('click', () => cancelDialog.close());
  confirmButton.addEventListener('click', leaveWizard);
  function leaveWizard() {
    // Form ve dosya secimleri sayfadan ayrilmadan once temizlenir; sunucuya POST gonderilmez.
    const form = $('wrp-form');
    form.reset();
    const files = $('wrp-files');
    if (files) files.value = '';
    if (typeof chosenFiles !== 'undefined') chosenFiles.length = 0;
    if (cancelDialog.open) cancelDialog.close();
    // replace(): Geri tusuyla dolu taslaga donulmesini engeller.
    window.location.replace(cancelButton.dataset.returnUrl);
  }

  steps.forEach(b => b.addEventListener('click', () => { const t=Number(b.dataset.step); if (t <= step) show(t); else { for(let i=step;i<t;i++) if(!validate(i)){show(i);return;} show(t); } }));
  // V59: Sunucu hatalarinda sayfa yenilenmez, girilen veriler/dosyalar korunur.
  const wizardForm = $('wrp-form');
  const wizardSaveButton = $('wrp-save');
  const wizardSaveLabel = wizardSaveButton.innerHTML;
  let wizardSaving = false;
  const wizardError = document.createElement('div');
  wizardError.id = 'wrp-server-error-v59';
  wizardError.className = 'alert alert-danger d-none';
  wizardError.setAttribute('role', 'alert');
  wizardError.setAttribute('aria-live', 'assertive');
  root.querySelector('.wrp-steps')?.before(wizardError);
  function showSaveError(message, targetStep) {
    show(Number.isInteger(targetStep) ? Math.max(0, Math.min(panels.length-1,targetStep)) : panels.length-1);
    wizardError.textContent = message || 'Kayıt tamamlanamadı. Bilgilerinizi kontrol edip tekrar deneyiniz.';
    wizardError.classList.remove('d-none');
    wizardError.scrollIntoView({block:'center',behavior:'smooth'});
  }
  wizardForm.addEventListener('submit', async e => {
    e.preventDefault();
    if (wizardSaving) return;
    wizardError.classList.add('d-none');
    if (mode === 'free' && $('wrp-lat').value && $('wrp-lng').value) {
      const administrative = resolvedLocationName || ['Kocaeli',districtEl.value,neighborhoodEl.value].filter(Boolean).join(' / ');
      const note = $('wrp-location-desc').value.trim();
      const full = note.startsWith(administrative) ? note : [administrative,note].filter(Boolean).join(' — ');
      if (full.length > 500) {showSaveError('Konum açıklaması 500 karakteri aşamaz.',3);return;}
      $('wrp-location-desc').value = full;
    }
    for (let i=0; i<6; i++) {
      if (!validate(i)) {show(i);return;}
    }
    // Kayitli konum seciliyken eski koordinatlari gonderme.
    const payload = new FormData(wizardForm);
    if (mode !== 'free') {payload.delete('Latitude');payload.delete('Longitude');}
    else {
      const lat=Number($('wrp-lat').value),lng=Number($('wrp-lng').value);
      if (!Number.isFinite(lat)||!Number.isFinite(lng)||Math.abs(lat)>90||Math.abs(lng)>180||!$('wrp-lat').value||!$('wrp-lng').value) {
        showSaveError('Harita koordinatları geçersiz. Haritadan tekrar nokta seçiniz.',3);return;
      }
      payload.set('Latitude',lat.toFixed(7));payload.set('Longitude',lng.toFixed(7));
      payload.delete('SiteLocationId');
    }
    wizardSaving=true;
    wizardSaveButton.disabled=true;
    wizardSaveButton.textContent='Kaydediliyor...';
    try {
      const response=await fetch(wizardForm.action,{
        method:'POST',body:payload,credentials:'same-origin',
        headers:{'X-Requested-With':'XMLHttpRequest','Accept':'application/json'},redirect:'follow'
      });
      if(response.redirected && response.url && response.url.includes('/Account/')) {window.location.assign(response.url);return;}
      const contentType=response.headers.get('content-type')||'';
      if(!contentType.includes('application/json'))throw new Error('Sunucudan beklenmeyen yanıt alındı. Form bilgileri korunuyor.');
      const result=await response.json();
      if(response.ok && result.success && result.redirectUrl) {window.location.assign(result.redirectUrl);return;}
      showSaveError(result.message || 'Kayıt tamamlanamadı.',Number.isInteger(result.step)?result.step:panels.length-1);
    } catch (error) {
      showSaveError(error.message || 'Sunucuya ulaşılamadı. Bilgileriniz korunuyor.',panels.length-1);
    } finally {
      wizardSaving=false;wizardSaveButton.disabled=false;wizardSaveButton.innerHTML=wizardSaveLabel;
    }
  });
  // Dosyalar form submit edilene kadar tarayıcıda tutulur, yerel ek listesi gösterilir.
  const fileInput=$('wrp-files'), dropzone=$('wrp-dropzone'), fileList=$('wrp-file-list');
  function fileError(message){$('wrp-file-error').textContent=message;}
  function synchronizeFiles(){
    const transfer = new DataTransfer();
    chosenFiles.forEach(f=>transfer.items.add(f));
    fileInput.files=transfer.files;
    fileList.replaceChildren();
    chosenFiles.forEach((f,i)=>{
      const row=document.createElement('div');row.className='wrp-file-row';
      const icon=document.createElement('i');icon.className=f.type==='application/pdf'?'fas fa-file-pdf':'fas fa-file-image';
      const info=document.createElement('div'); info.className='wrp-file-info';
      const strong=document.createElement('strong');strong.textContent=f.name;
      const small=document.createElement('small');small.textContent=(f.size/1048576).toFixed(2)+' MB';
      const remove=document.createElement('button');remove.type='button';remove.className='btn btn-sm btn-outline-danger';remove.textContent='Kaldır';
      remove.addEventListener('click',()=>{chosenFiles.splice(i,1);synchronizeFiles();});
      info.append(strong,small);row.append(icon,info,remove);fileList.append(row);
    });
    summary();
  }
  function addFiles(files){
    fileError('');
    for(const file of files){
      if(!allowedExt.test(file.name) || !['application/pdf','image/jpeg','image/png',''].includes(file.type)){
        fileError('Yalnızca PDF, JPG ve PNG dosyaları eklenebilir.');continue;
      }
      if(file.size<=0 || file.size>MAX_SIZE){fileError('Her dosya 10 MB altında ve boş olmayan bir dosya olmalıdır.');continue;}
      if(chosenFiles.length>=MAX_FILES){fileError('En fazla 5 dosya ekleyebilirsiniz.');break;}
      if(chosenFiles.some(x=>x.name===file.name && x.size===file.size && x.lastModified===file.lastModified))continue;
      chosenFiles.push(file);
    }
    synchronizeFiles();
  }
  $('wrp-browse').addEventListener('click',e=>{e.stopPropagation();fileInput.click();});
  dropzone.addEventListener('click',e=>{if(!e.target.closest('button'))fileInput.click();});
  dropzone.addEventListener('keydown',e=>{if(e.key==='Enter'||e.key===' '){e.preventDefault();fileInput.click();}});
  fileInput.addEventListener('change',()=>{const copy=Array.from(fileInput.files);addFiles(copy);});
  ['dragenter','dragover'].forEach(evt=>dropzone.addEventListener(evt,e=>{e.preventDefault();dropzone.classList.add('dragover');}));
  ['dragleave','drop'].forEach(evt=>dropzone.addEventListener(evt,e=>{e.preventDefault();dropzone.classList.remove('dragover');}));
  dropzone.addEventListener('drop',e=>addFiles(Array.from(e.dataTransfer.files)));
  // V49: Demirbaş Yerleri Tanıtımı / Demirbaş Tanıtımı ile aynı ilçe-mahalle kaynağı.
  // Ortak AssetRegions modülü ilçe ID'sini option.dataset.id içinde saklar.
  const districtEl=$('wrp-district'), neighborhoodEl=$('wrp-neighborhood');
  const addressInfo=$('wrp-address-help');
  const regions=window.AssetRegions;
  let neighborhoodLoadVersion=0;
  async function loadDistricts(){
    if(!regions){
      addressInfo.textContent='Konum seçim modülü yüklenemedi. Sayfayı yenileyin.';
      return;
    }
    addressInfo.textContent='Kocaeli ilçeleri yükleniyor...';
    const preselected=districtEl.value;
    try{
      const rows=await regions.loadDistrictSelect(districtEl,preselected);
      addressInfo.textContent=rows.length
        ? 'İlçeyi seçtiğinizde mahalleler otomatik listelenecek.'
        : 'Kocaeli ilçeleri bulunamadı.';
      if(districtEl.value)await loadNeighborhoods();
      else regions.setOptions(neighborhoodEl,[],'Önce ilçe seçiniz');
    }catch(error){
      addressInfo.textContent='İlçe servisine ulaşılamadı. Haritadan nokta seçmeye devam edebilirsiniz.';
      regions.setOptions(neighborhoodEl,[],'Önce ilçe seçiniz');
    }
  }
  // V50: İlçe adının görünmesi, option.dataset.id değerinin dolu olduğu anlamına gelmez.
  // Demirbaş sayfalarında çalışan ortak modülü değiştirmeden yalnızca bu iki
  // sihirbaz için ilçe kimliği ve API yedek sorgusunu sağlamlaştırıyoruz.
  const neighborhoodCacheV50=new Map();
  async function fetchAddressListV50(url){
    const controller=new AbortController();
    const timer=setTimeout(()=>controller.abort(),12000);
    try{
      const response=await fetch(url,{headers:{Accept:'application/json'},signal:controller.signal});
      if(!response.ok)throw new Error('Adres servisi HTTP '+response.status);
      const payload=await response.json();
      if(payload.status && payload.status!=='OK')throw new Error('Adres servisi: '+(payload.message||payload.status));
      return payload.data;
    }finally{clearTimeout(timer);}
  }
  async function loadNeighborhoodsResilientV50(){
    const districtName=districtEl.value.trim();
    const selected=districtEl.selectedOptions?.[0];
    let districtId=selected?.dataset?.id||'';
    if(!districtId){
      // Eski seçenekler yalnız ilçe adını tuttuğundan ID'siz kalabilir.
      try{
        const districts=await fetchAddressListV50('https://api.turkiyeapi.dev/v1/districts?provinceId=41&limit=100');
        const matching=(Array.isArray(districts)?districts:[]).find(d=>
          Number(d.provinceId)===41 && d.name?.toLocaleLowerCase('tr-TR')===districtName.toLocaleLowerCase('tr-TR'));
        if(matching?.id){districtId=String(matching.id);if(selected)selected.dataset.id=districtId;}
      }catch(e){console.warn('İlçe kimliği sorgusu başarısız:',e);}
    }
    const cacheKey=districtId||'Kocaeli/'+districtName;
    if(neighborhoodCacheV50.has(cacheKey)){
      const cached=neighborhoodCacheV50.get(cacheKey);
      regions.setOptions(neighborhoodEl,cached,'Mahalle seçiniz');
      return cached;
    }
    const endpoints=[];
    if(districtId){
      endpoints.push('https://api.turkiyeapi.dev/v1/districts/'+encodeURIComponent(districtId));
      endpoints.push('https://api.turkiyeapi.dev/v1/neighborhoods?districtId='+encodeURIComponent(districtId)+'&limit=1000');
    }
    // data-id bulunmasa bile ilçe adıyla mahalleleri getirmeye devam et.
    endpoints.push('https://api.turkiyeapi.dev/v1/neighborhoods?provinceId=41&district='+encodeURIComponent(districtName)+'&limit=1000');
    let lastError=null;
    for(const endpoint of endpoints){
      try{
        const data=await fetchAddressListV50(endpoint);
        const list=Array.isArray(data)?data:(Array.isArray(data?.neighborhoods)?data.neighborhoods:[]);
        const rows=list.filter(x=>typeof x==='string'||(x&&x.name))
          .map(x=>typeof x==='string'?{name:x}:{id:x.id,name:x.name})
          .sort((a,b)=>a.name.localeCompare(b.name,'tr'));
        if(rows.length){
          neighborhoodCacheV50.set(cacheKey,rows);
          regions.setOptions(neighborhoodEl,rows,'Mahalle seçiniz');
          return rows;
        }
      }catch(error){lastError=error;console.warn('Mahalle sorgusu:',endpoint,error);}
    }
    regions.setOptions(neighborhoodEl,[],'Mahalle bulunamadı');
    if(lastError)throw lastError;
    return [];
  }
  async function loadNeighborhoods(){
    const current=++neighborhoodLoadVersion;
    resolvedLocationName='';summary();
    if(!regions)return;
    if(!districtEl.value){
      regions.setOptions(neighborhoodEl,[],'Önce ilçe seçiniz');
      addressInfo.textContent='Önce bir ilçe seçiniz.';
      return;
    }
    regions.setOptions(neighborhoodEl,[],'Mahalleler yükleniyor...');
    addressInfo.textContent=districtEl.value+' ilçesine ait mahalleler yükleniyor...';
    try{
      const rows=await loadNeighborhoodsResilientV50();
      if(current!==neighborhoodLoadVersion)return;
      addressInfo.textContent=rows.length
        ? rows.length+' mahalle bulundu. Mahalle seçtiğinizde harita otomatik olarak o mahalleye odaklanacak.'
        : 'Bu ilçeye ait mahalle kaydı bulunamadı. Haritadan konum seçebilirsiniz.';
    }catch(error){
      if(current!==neighborhoodLoadVersion)return;
      regions.setOptions(neighborhoodEl,[],'Mahalleler yüklenemedi');
      addressInfo.textContent='Mahalle listesi alınamadı: '+(error?.message||'Bilinmeyen hata')+'. F12 > Network bölümünde api.turkiyeapi.dev isteğini kontrol edin.';
    }
  }
  districtEl.addEventListener('change',loadNeighborhoods);
  // V53: Mahalle seçimi ile harita odağını otomatik değiştir.
  // Konum seçimi değildir: mevcut kayıtlı yer, serbest nokta veya demirbaşın
  // otomatik konumu korunur. Yeni nokta sadece harita tıklamasıyla kaydedilir.
  let focusTimerV53 = null;
  let focusGenerationV53 = 0;
  let lastGeocodeStartV53 = 0;
  const focusCacheV53 = new Map();
  const pauseV53 = ms => new Promise(resolve => setTimeout(resolve, ms));
  async function focusNeighborhoodV53() {
    const generation = ++focusGenerationV53;
    if (focusTimerV53) { clearTimeout(focusTimerV53); focusTimerV53 = null; }
    const district = districtEl.value.trim();
    const neighborhood = neighborhoodEl.value.trim();
    if (!district || !neighborhood) return;
    if (!map) { addressInfo.textContent = 'Harita henüz yüklenemedi.'; return; }
    const key = `${district.toLocaleLowerCase('tr-TR')}/${neighborhood.toLocaleLowerCase('tr-TR')}`;
    const cached = focusCacheV53.get(key);
    if (cached) {
      map.setView(cached, 15, {animate:true});
      setTimeout(() => map.invalidateSize(), 150);
      addressInfo.textContent = `${neighborhood} mahallesine odaklanıldı. Konum işaretlemek için haritaya tıklayın.`;
      return;
    }
    addressInfo.textContent = `${neighborhood} mahallesi haritada aranıyor...`;
    // Nominatim: tek kullanıcı seçimi için bir arama, en çok saniyede bir istek.
    // Kullanıcının hızlı art arda yaptığı seçimlerin yalnızca sonuncusu işlenir.
    focusTimerV53 = setTimeout(async () => {
      if (generation !== focusGenerationV53) return;
      const elapsed = Date.now() - lastGeocodeStartV53;
      if (elapsed < 1200) await pauseV53(1200 - elapsed);
      if (generation !== focusGenerationV53) return;
      const query = `${neighborhood} Mahallesi, ${district}, Kocaeli, Türkiye`;
      const url = 'https://nominatim.openstreetmap.org/search?format=json&limit=1&countrycodes=tr&q=' + encodeURIComponent(query);
      lastGeocodeStartV53 = Date.now();
      try {
        const response = await fetch(url, {headers:{'Accept-Language':'tr'}});
        if (!response.ok) throw new Error('HTTP ' + response.status);
        const places = await response.json();
        if (generation !== focusGenerationV53) return;
        const place = places[0];
        const lat = Number(place?.lat), lon = Number(place?.lon);
        if (!Number.isFinite(lat) || !Number.isFinite(lon)) {
          addressInfo.textContent = `${neighborhood} mahallesinin harita merkezi bulunamadı. Haritayı elle kullanabilirsiniz.`;
          return;
        }
        const center = [lat,lon];
        focusCacheV53.set(key,center);
        map.setView(center,15,{animate:true});
        setTimeout(() => map.invalidateSize(),150);
        addressInfo.textContent = `${neighborhood} mahallesine odaklanıldı. Nokta kaydetmek için haritaya tıklayın veya Harita Ortasını Seç düğmesini kullanın.`;
      } catch(error) {
        if (generation === focusGenerationV53)
          addressInfo.textContent = 'Harita adres servisine erişilemedi. Haritayı elle kullanabilirsiniz.';
      }
    }, 850);
  }
  districtEl.addEventListener('change', () => {
    focusGenerationV53++;
    if (focusTimerV53) clearTimeout(focusTimerV53);
  });
  neighborhoodEl.addEventListener('change', () => {
    resolvedLocationName = '';
    summary();
    focusNeighborhoodV53();
  });
  // V56: Kayıtlı kurum konumları isteğe bağlıdır; başlangıçta gösterim kapalı kalır.
  // Personel düğmeyi seçtiğinde mevcut setMode('registered') katmanı açar.
  // V55 başlatma sırası ve demirbaşın otomatik konum kilidi korunur.
  loadDistricts();
  // İlk render, takım/personel değişkenleri tanımlandıktan sonra yapılır.

  function selectedTeamText(){
    const team=teamSelect.selectedOptions?.[0]?.textContent || 'Seçilmedi';
    const names=[...memberBox.querySelectorAll('input[name="AssignedUserIds"]:checked')].map(x=>x.dataset.personName);
    return team + (names.length ? ' · ' + names.join(', ') : ' · Personel seçilmedi');
  }
  teamSelect.addEventListener('change', async()=>{
    memberBox.textContent = 'Yükleniyor...';
    if(!teamSelect.value){memberBox.textContent='Önce takım seçiniz.';summary();return;}
    try {
      const url=data.teamMembersUrl+(data.teamMembersUrl.includes('?')?'&':'?')+'teamId='+encodeURIComponent(teamSelect.value);
      const response=await fetch(url,{credentials:'same-origin'});
      if(!response.ok)throw Error('Takım personeli alınamadı.');
      const people=await response.json();memberBox.replaceChildren();
      for(const person of people){
        const lbl=document.createElement('label');lbl.className='wrp-person-option';
        const chk=document.createElement('input');chk.type='checkbox';chk.name='AssignedUserIds';chk.value=person.userId;chk.dataset.personName=person.name;
        chk.addEventListener('change',summary);
        const span=document.createElement('span');span.textContent=person.name;
        lbl.append(chk,span);memberBox.append(lbl);
      }
      if(!people.length)memberBox.textContent='Takımda aktif personel bulunmuyor.';
      summary();
    } catch(error){ memberBox.textContent=error.message;summary(); }
  });
  renderTypes(true); renderAssets(); assetLocationInfo(); show(0);
})();
