(function () {
  "use strict";
  const tree = document.getElementById("wa7-org-tree");
  if (tree) {
    const json = document.getElementById("wa7-org-json");
    let units = [];
    try { units = JSON.parse(json ? json.textContent : "[]"); } catch (_) { units = []; }
    const selected = Number(tree.dataset.selected || 0);
    const base = tree.dataset.url || "";
    const filter = document.getElementById("wa7-org-filter");
    const unitCount = document.getElementById("wa7-unit-count");
    // Gerçekten gelen kayıt sayısını görüntüle; eksik veri CSS kaynaklı sanılmasın.
    if (unitCount) unitCount.textContent = "(" + units.length + " birim geldi)";
    // V7.2: Her Unit kaydını tek bir kez çiz; eksik ebeveyn, bozuk döngü ve
    // yanlış kök eşleştirmeleri nedeniyle hiç bir aktif birim kaybolmasın.
    function draw(q) {
      tree.replaceChildren();
      const search = (q || "").toLocaleLowerCase("tr-TR").trim();
      const byId = new Map(units.map(u => [Number(u.id), u]));
      const children = new Map();
      const roots = [];
      units.forEach(u => {
        const id = Number(u.id);
        const parentId = Number(u.parentId || 0);
        if (!parentId || parentId === id || !byId.has(parentId)) {
          roots.push(u);
        } else {
          if (!children.has(parentId)) children.set(parentId, []);
          children.get(parentId).push(u);
        }
      });
      const sorter = (a,b) => String(a.name || "").localeCompare(String(b.name || ""), "tr");
      const ordered = [];
      const seen = new Set();
      function visit(node, depth) {
        const id = Number(node.id);
        if (seen.has(id)) return;
        seen.add(id);
        ordered.push({ node, depth });
        (children.get(id) || []).sort(sorter).forEach(child => visit(child, depth + 1));
      }
      roots.sort(sorter).forEach(root => visit(root, 0));
      // Kötü veriye bağlı kapalı çevrim veya kopuk düğüm varsa yine de listele.
      units.filter(u => !seen.has(Number(u.id))).sort(sorter).forEach(u => visit(u, 0));

      const visibleIds = new Set();
      if (search) {
        ordered.forEach(({node}) => {
          if (!String(node.name || "").toLocaleLowerCase("tr-TR").includes(search)) return;
          let current = node, guard = 0;
          while (current && guard++ <= units.length) {
            const currentId = Number(current.id);
            if (visibleIds.has(currentId)) break;
            visibleIds.add(currentId);
            current = byId.get(Number(current.parentId || 0));
          }
        });
      }
      let shown = 0;
      ordered.forEach(({node, depth}) => {
        const id = Number(node.id);
        if (search && !visibleIds.has(id)) return;
        const row = document.createElement("a");
        row.href = base + (base.includes("?") ? "&" : "?") + "unitId=" + encodeURIComponent(id);
        row.className = "wa7-tree-node" + (id === selected ? " is-selected" : "");
        row.style.paddingInlineStart = (12 + depth * 18) + "px";
        const icon = document.createElement("i");
        icon.className = "fas " + ((children.get(id) || []).length ? "fa-sitemap" : "fa-building");
        icon.setAttribute("aria-hidden", "true");
        const label = document.createElement("span");
        label.textContent = node.name || "(Adsız birim)";
        row.append(icon, label);
        tree.append(row);
        shown++;
      });
      if (!shown) tree.textContent = "Arama sonucunda birim bulunamadı.";
      if (unitCount) unitCount.textContent = "(" + units.length + " birim geldi / " + shown + " gösteriliyor)";
    }
    draw("");
    filter?.addEventListener("input", e => draw(e.target.value));
  }

  document.querySelectorAll(".wa7-search").forEach(input => {
    const select = document.getElementById(input.dataset.for);
    if (!select) return;
    input.addEventListener("input", () => {
      const value = input.value.trim().toLocaleLowerCase("tr-TR");
      Array.from(select.options).forEach(option => {
        option.hidden = !option.text.toLocaleLowerCase("tr-TR").includes(value);
        if (option.hidden) option.selected = false;
      });
    });
  });

  document.querySelectorAll(".wa7-pool").forEach(form => {
    form.addEventListener("submit", event => {
      const selected = form.querySelector("select[multiple]");
      if (!selected || selected.selectedOptions.length === 0) {
        event.preventDefault();
        window.alert("Önce ilgili havuzdan en az bir kayıt seçiniz.");
      }
    });
  });
})();
