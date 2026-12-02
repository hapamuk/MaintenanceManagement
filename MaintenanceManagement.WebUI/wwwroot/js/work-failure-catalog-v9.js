(() => {
  "use strict";
  const normalize = value => String(value || "").toLocaleLowerCase("tr-TR").trim();

  document.querySelectorAll("[data-pool-form]").forEach(form => {
    const list = form.querySelector("select[multiple]");
    const search = form.querySelector(".wf9-search");
    if (!list || !search) return;

    const original = Array.from(list.options).map(option => option.cloneNode(true));
    const selectedValues = new Set();
    const fieldName = list.name;

    const saveVisibleSelection = () => {
      const visibleIds = new Set(Array.from(list.options).map(option => option.value));
      visibleIds.forEach(id => selectedValues.delete(id));
      Array.from(list.selectedOptions).forEach(option => selectedValues.add(option.value));
    };

    const render = () => {
      const term = normalize(search.value);
      const matches = original.filter(option =>
        normalize(option.dataset.search || option.textContent).includes(term));
      const nodes = matches.map(option => {
        const clone = option.cloneNode(true);
        clone.selected = selectedValues.has(clone.value);
        return clone;
      });
      list.replaceChildren(...nodes);
    };

    list.addEventListener("change", saveVisibleSelection);
    search.addEventListener("input", () => { saveVisibleSelection(); render(); });
    form.addEventListener("submit", event => {
      saveVisibleSelection();
      if (selectedValues.size === 0) {
        event.preventDefault();
        window.alert("Havuzdan en az bir kayıt seçin. Çoklu seçim için Ctrl tuşunu kullanabilirsiniz.");
        return;
      }
      // Farklı aramalarda seçilen kayıtları kaybetmeden gönderir.
      list.removeAttribute("name");
      for (const value of selectedValues) {
        const hidden = document.createElement("input");
        hidden.type = "hidden";
        hidden.name = fieldName;
        hidden.value = value;
        form.appendChild(hidden);
      }
    });
  });
})();
