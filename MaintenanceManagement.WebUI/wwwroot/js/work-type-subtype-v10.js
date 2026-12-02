(function(){"use strict";
  document.querySelectorAll('.wts10-pool').forEach(function(form){
    const search=form.querySelector('.wts10-search');
    const select=form.querySelector('.wts10-select');
    if(!search||!select)return;
    // Filtreleme sırasında orijinal option sırası korunur.
    const options=Array.from(select.options);
    search.addEventListener('input',function(){
      const q=search.value.trim().toLocaleLowerCase('tr-TR');
      options.forEach(function(opt){
        const match=opt.textContent.toLocaleLowerCase('tr-TR').includes(q);
        opt.hidden=!match;
        if(!match)opt.selected=false;
      });
    });
    form.addEventListener('submit',function(ev){
      if(!Array.from(select.selectedOptions).some(o=>!o.disabled&&!o.hidden)){
        ev.preventDefault(); window.alert('Önce listeden en az bir alt tür seçiniz.');
      }
    });
  });
})();
