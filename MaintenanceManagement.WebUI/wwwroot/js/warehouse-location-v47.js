(() => {
  'use strict';
  const root = document.getElementById('warehouseWizardV2');
  const buildingSelect = document.getElementById('wh47Building');
  const floorSelect = document.getElementById('wh47Floor');
  const roomSelect = document.getElementById('wh47Room');
  const locationInput = document.getElementById('wh2Location');
  const selectedInfo = document.getElementById('wh47Selected');
  const message = document.getElementById('wh47MapHint');
  const clearButton = document.getElementById('wh47Clear');
  const host = document.getElementById('wh47Map');
  if (!root || !buildingSelect || !floorSelect || !roomSelect || !locationInput || !host) return;

  let buildings = [];
  let map = null;
  let markers = [];
  const initialText = (locationInput.value || '').trim();
  const blank = (select, title) => select.replaceChildren(new Option(title, ''));
  const byId = (rows, id) => rows.find(x => String(x.id) === String(id));
  const selectedBuilding = () => byId(buildings, buildingSelect.value);
  const selectedFloor = () => byId(selectedBuilding()?.floors || [], floorSelect.value);
  const selectedRoom = () => byId(selectedFloor()?.rooms || [], roomSelect.value);

  const updatePreview = () => {
    selectedInfo.textContent = locationInput.value ? 'Seçilen konum: ' + locationInput.value : 'Henüz konum seçilmedi.';
    // Mevcut ambar sihirbazındaki veri önizlemesini bozmayalım.
    root.querySelectorAll('[data-location-preview]').forEach(el => el.textContent = locationInput.value || '—');
  };
  const changeLocation = text => {
    if (text.length > 250) {
      message.textContent = 'Konum açıklaması 250 karakteri aşamaz.';
      return;
    }
    locationInput.value = text;
    locationInput.dispatchEvent(new Event('input', { bubbles: true }));
    updatePreview();
  };

  const setOptions = (select, rows, title) => {
    blank(select, title);
    for (const row of rows) select.add(new Option(row.name, String(row.id)));
    select.disabled = rows.length === 0;
  };
  const fillRooms = () => {
    const floor = selectedFloor();
    setOptions(roomSelect, floor?.rooms || [], floor ? 'Oda / yer seçiniz...' : 'Önce kat seçiniz...');
  };
  const fillFloors = () => {
    const building = selectedBuilding();
    setOptions(floorSelect, building?.floors || [], building ? 'Kat seçiniz...' : 'Önce bina seçiniz...');
    fillRooms();
    if (building && map && Number.isFinite(building.latitude) && Number.isFinite(building.longitude))
      map.setView([building.latitude, building.longitude], 16);
  };
  const formatPath = () => {
    const building = selectedBuilding(), floor = selectedFloor(), room = selectedRoom();
    if (!building || !floor || !room) return '';
    return [building.name, floor.name, room.name].join(' / ');
  };
  const chooseBuilding = id => {
    buildingSelect.value = String(id);
    fillFloors();
    // Bina seçimiyle yeni konumu kaydetmeyiz; kat ve oda da seçilmeli.
    changeLocation('');
  };
  buildingSelect.addEventListener('change', () => {
    fillFloors();
    changeLocation('');
  });
  floorSelect.addEventListener('change', () => { fillRooms(); changeLocation(''); });
  roomSelect.addEventListener('change', () => changeLocation(formatPath()));
  clearButton.addEventListener('click', () => {
    buildingSelect.value = '';
    fillFloors();
    changeLocation('');
    if (map && markers.length > 0) {
      const bounds = L.latLngBounds(markers.map(m => m.getLatLng()));
      map.fitBounds(bounds, { padding:[30,30], maxZoom:15 });
    }
  });

  const renderMap = () => {
    if (!window.L) {
      host.textContent = 'Harita yüklenemedi. İnternet bağlantınızı kontrol ediniz; kayıtlı bina/kat/oda listesinden seçim yapabilirsiniz.';
      return;
    }
    map = L.map(host, { scrollWheelZoom:false }).setView([40.7654, 29.9408], 10);
    L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', {
      maxZoom:19,
      attribution:'&copy; OpenStreetMap katkıda bulunanlar'
    }).addTo(map);
    markers = buildings.filter(b => Number.isFinite(b.latitude) && Number.isFinite(b.longitude)).map(b => {
      const marker = L.marker([b.latitude,b.longitude]).addTo(map);
      // Popup metnini veri tabanından HTML olarak yerleştirmeyelim.
      marker.bindTooltip(b.name);
      marker.on('click', () => chooseBuilding(b.id));
      return marker;
    });
    if (markers.length === 1) map.setView(markers[0].getLatLng(), 16);
    else if (markers.length > 1) map.fitBounds(L.latLngBounds(markers.map(m => m.getLatLng())), {padding:[30,30],maxZoom:15});
    setTimeout(() => map?.invalidateSize(), 100);
    window.addEventListener('resize', () => map?.invalidateSize());
  };

  const restore = () => {
    if (!initialText) { updatePreview(); return; }
    // Düzenle ekranında eski serbest metin konumu da kayıpsız korunur.
    const match = buildings.flatMap(b => (b.floors || []).flatMap(f =>
      (f.rooms || []).map(r => ({b,f,r,text:[b.name,f.name,r.name].join(' / ')}))
    )).find(x => x.text === initialText);
    if (match) {
      buildingSelect.value = String(match.b.id);fillFloors();
      floorSelect.value = String(match.f.id);fillRooms();
      roomSelect.value = String(match.r.id);
      if (map) map.setView([match.b.latitude,match.b.longitude],16);
    } else {
      message.textContent = 'Önceden kaydedilmiş konum metni korunuyor. Yeni kayıtlı bina/kat/oda seçerseniz güncellenir.';
    }
    updatePreview();
  };

  async function init() {
    try {
      // Demirbaş Yerleri Tanıtımı'nın mevcut aktif bina/kat/oda sorgusunu tekrar kullanıyoruz.
      const response = await fetch('/Admin/AssetPlaces/Hierarchy', {
        credentials:'same-origin', headers:{ Accept:'application/json' }
      });
      if (!response.ok) throw new Error('HTTP ' + response.status);
      const json = await response.json();
      if (!Array.isArray(json)) throw new Error('Beklenmeyen liste cevabı');
      buildings = json.map(b => ({
        ...b,
        latitude:Number(b.latitude), longitude:Number(b.longitude),
        floors:Array.isArray(b.floors) ? b.floors.map(f => ({...f,rooms:Array.isArray(f.rooms)?f.rooms:[]})) : []
      }));
      setOptions(buildingSelect, buildings, 'Bina seçiniz...');
      renderMap();
      restore();
      if (buildings.length === 0) message.textContent = 'Aktif kayıtlı bina bulunamadı. Önce Demirbaş Yerleri Tanıtımı ekranından bina, kat ve oda tanımlayınız.';
    } catch (err) {
      message.textContent = 'Kayıtlı yerler yüklenemedi. Demirbaş Yerleri Tanıtımı ve oturum yetkilerini kontrol edin.';
      host.textContent = 'Harita bilgisi alınamadı.';
      updatePreview();
    }
  }
  updatePreview();
  init();
})();
