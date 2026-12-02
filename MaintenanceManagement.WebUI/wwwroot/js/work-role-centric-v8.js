(function () {
  "use strict";
  // Arama hem iş türü hem alt türü üzerinde çalışır, Türkçe harflere duyarlıdır.
  document.querySelectorAll(".wr8-search").forEach(function (input) {
    const select = document.getElementById(input.dataset.for);
    if (!select) return;
    input.addEventListener("input", function () {
      const q = input.value.trim().toLocaleLowerCase("tr-TR");
      Array.from(select.options).forEach(function (option) {
        const match = option.textContent.toLocaleLowerCase("tr-TR").includes(q);
        option.hidden = !match;
        if (!match) option.selected = false;
      });
    });
  });
  document.querySelectorAll(".wr8-pool").forEach(function (form) {
    form.addEventListener("submit", function (ev) {
      const select = form.querySelector("select[multiple]");
      if (!select || select.selectedOptions.length === 0) {
        ev.preventDefault();
        window.alert("Önce taşımak istediğiniz iş alt türünü seçiniz.");
      }
    });
  });
})();
