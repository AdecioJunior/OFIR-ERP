(() => {
    for (const group of document.querySelectorAll('[data-production-position]')) {
        const depot=group.querySelector('[data-depot]'),address=group.querySelector('[data-address]'),lot=group.querySelector('[data-lot]');
        const actual=group.querySelector('[data-material-quantity]');
        if(!depot || !address)continue;
        const update=()=>{
            const needed=!actual || Number(actual.value)>0;
            depot.required=needed;
            if(lot){lot.required=needed && group.dataset.controlled==='true';lot.options[0].textContent=lot.required?'Selecione o lote obrigatório':'Automático (sem controle)';}
            for(const option of address.options){if(!option.value)continue;option.hidden=option.dataset.parentId!==depot.value;option.disabled=option.hidden;if(option.hidden && option.selected)address.value='';}
            address.disabled=!depot.value;address.required=needed && depot.selectedOptions[0]?.dataset.controlled==='true';
            address.options[0].textContent=!depot.value?'Selecione primeiro o depósito':address.required?'Selecione o endereço obrigatório':'Automático (sem controle)';
        };
        depot.addEventListener('change',update);actual?.addEventListener('input',update);actual?.addEventListener('change',update);group.addEventListener('quantitychange',update);update();
    }
})();
