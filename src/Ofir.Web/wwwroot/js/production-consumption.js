(() => {
    const scale=1000000n;
    const decimal=value=>{
        if(value.startsWith('.'))value='0'+value;
        if(value.includes('.'))value=value.replace(/0+$/,'').replace(/\.$/,'');
        if(!/^\d{1,14}(\.\d{1,6})?$/.test(value))return null;
        const [whole,fraction='']=value.split('.');return BigInt(whole)*scale+BigInt(fraction.padEnd(6,'0'));
    };
    const text=value=>`${value/scale}.${(value%scale).toString().padStart(6,'0')}`.replace(/\.?0+$/,'');
    const quantity=document.querySelector('[name="Input.Quantity"]');
    const observations=document.querySelector('[data-production-observations="true"]');
    function requireExplanation() {
        if(!observations)return;
        const q=decimal(quantity?.value||'');
        const different=[...document.querySelectorAll('[data-material-quantity]')].some(actual=>{
            const factor=decimal(actual.closest('[data-production-position]').querySelector('[data-material-planned]').dataset.factor||'');
            const real=decimal(actual.value);
            return q!==null && factor!==null && real!==null && q*factor!==real*scale;
        });
        observations.required=different;
        const hint=document.querySelector('[data-observations-required]');if(hint)hint.hidden=!different;
    }
    document.addEventListener('input',requireExplanation);
    document.addEventListener('change',requireExplanation);
    requireExplanation();
    for(const group of document.querySelectorAll('[data-production-position]')){
        const actual=group.querySelector('[data-material-quantity]'),planned=group.querySelector('[data-material-planned]');
        if(!actual || !planned)continue;
        const initial=decimal(quantity?.value||'');const factor=decimal(planned.dataset.factor||'');
        let edited=initial!==null && factor!==null && decimal(actual.value)!==initial*factor/scale;
        actual.addEventListener('input',()=>{edited=true;});
        actual.addEventListener('change',()=>{edited=true;});
        const update=(recalculate=true)=>{
            const q=decimal(quantity?.value||'');
            if(q===null || factor===null){planned.textContent='Confira a quantidade';return;}
            const product=q*factor;
            if(product%scale!==0n){planned.textContent='O previsto exige mais de seis casas decimais. Ajuste a parcela.';return;}
            const value=product/scale;
            planned.textContent=text(value).replace('.',',');
            if(recalculate && quantity && !edited)actual.value=text(value);
            group.dispatchEvent(new Event('quantitychange'));
        };
        quantity?.addEventListener('input',()=>update());
        // Ao recuperar um envio, manter a quantidade real digitada mesmo se o previsto mudar.
        quantity?.addEventListener('change',()=>update(false));
        actual.addEventListener('input',()=>group.dispatchEvent(new Event('quantitychange')));
    }
})();
