(() => {
    const form=document.getElementById('stock-receipt'),list=form?.querySelector('[data-receipt-items]');
    const template=document.getElementById('receipt-item-template');
    if(!list||!template)return;
    const defaultDepot=form.querySelector('[data-receipt-default-depot]');
    const rows=()=>[...list.querySelectorAll('[data-receipt-item]')];
    const quantity=value=>{
        if(!/^\d+(?:\.\d{1,6})?$/.test(value))return null;
        const [whole,fraction='']=value.split('.');
        const scaled=BigInt(whole)*1000000n+BigInt(fraction.padEnd(6,'0'));
        return scaled>0n&&scaled<=99999999999999999999n?scaled:null;
    };
    const amount=value=>{
        const fraction=String(value%1000000n).padStart(6,'0').replace(/0+$/,'');
        return (value/1000000n).toLocaleString('pt-BR')+(fraction?','+fraction:'');
    };
    function summarize(){
        const totals=new Map(),materials=new Set(),requested=new Map();let incomplete=false,excess=false;
        for(const row of rows()){
            const product=row.querySelector('[data-receipt-product]');
            const unit=product.selectedOptions[0]?.dataset.unit;
            const q=quantity(row.querySelector('[name$=".Quantity"]').value);
            if(product.value)materials.add(product.value);
            if(product.value&&unit&&q!==null)totals.set(unit,(totals.get(unit)||0n)+q);else incomplete=true;
            const line=row.querySelector('[data-purchase-line]');
            if(line?.value&&q!==null)requested.set(line.value,(requested.get(line.value)||0n)+q);
        }
        for(const row of rows()){
            const line=row.querySelector('[data-purchase-line]'),pending=row.querySelector('[data-receipt-pending]');
            if(!line||!pending)continue;
            const option=line.selectedOptions[0],balance=quantity(option?.dataset.purchasePending||'');
            const over=balance!==null&&(requested.get(line.value)||0n)>balance;
            pending.textContent=balance===null?'Selecione o item do pedido.':`Saldo pendente no pedido: ${amount(balance)} ${option.dataset.purchaseUnit}${over?' · Quantidade informada acima do saldo.':''}`;
            pending.classList.toggle('is-excess',over);excess=excess||over;
        }
        form.querySelector('[data-receipt-summary-lines]').textContent=String(rows().length);
        form.querySelector('[data-receipt-summary-materials]').textContent=String(materials.size);
        const target=form.querySelector('[data-receipt-unit-totals]');target.replaceChildren();
        for(const [unit,total] of [...totals].sort(([a],[b])=>a.localeCompare(b))){
            const group=document.createElement('div'),label=document.createElement('dt'),value=document.createElement('dd');
            label.textContent=unit;value.textContent=amount(total);group.append(label,value);target.append(group);
        }
        form.querySelector('[data-receipt-unit-empty]').hidden=totals.size>0;
        form.querySelector('[data-receipt-summary-document]').textContent=form.querySelector('[name="Input.Documento"]').value.trim()||'Não informado (opcional)';
        const warning=form.querySelector('[data-receipt-purchase-warning]');warning.hidden=!excess;
        warning.textContent=excess?'A soma das parcelas de um item ultrapassa o saldo do pedido. Ajuste as quantidades antes de conferir.':'';
        form.querySelector('[data-receipt-summary-status]').textContent=excess?'Quantidade acima do saldo pendente.':incomplete?'Complete os materiais e quantidades para conferir a entrada.':'Quantidades separadas por unidade. Confira também depósitos, lotes e endereços.';
    }
    const update=row=>{
        const product=row.querySelector('[data-receipt-product]'),depot=row.querySelector('[data-receipt-depot]');
        const lot=row.querySelector('[data-receipt-lot]'),address=row.querySelector('[data-receipt-address]');
        const depotId=depot.value||defaultDepot.value;
        for(const [select,parent] of [[lot,product.value],[address,depotId]]){
            for(const option of select.options){if(!option.value)continue;option.hidden=option.dataset.parentId!==parent;option.disabled=option.hidden;}
            if(select.selectedOptions[0]?.disabled)select.value='';
        }
        lot.disabled=!product.value;lot.required=!!product.value&&product.selectedOptions[0]?.dataset.controlled==='true';
        lot.options[0].textContent=!product.value?'Selecione primeiro o material':lot.required?'Selecione o lote obrigatório':'Automático (sem controle)';
        const selectedDepot=depot.value?depot.selectedOptions[0]:defaultDepot.selectedOptions[0];
        address.disabled=!depotId;address.required=!!depotId&&selectedDepot?.dataset.controlled==='true';
        address.options[0].textContent=!depotId?'Selecione primeiro o depósito':address.required?'Selecione o endereço obrigatório':'Automático (sem controle)';
        row.querySelector('[data-receipt-unit]').textContent=product.selectedOptions[0]?.dataset.unit||'';
    };
    const reindex=()=>{
        const all=rows();
        all.forEach((row,i)=>{
            row.querySelector('[data-item-number]').textContent=String(i+1);
            for(const el of row.querySelectorAll('[name],[id],[for]')){
                for(const attr of ['name','id','for'])if(el.hasAttribute(attr))el.setAttribute(attr,el.getAttribute(attr).replace(/Input\.Items\[\d+\]/g,`Input.Items[${i}]`).replace(/Input_Items_\d+__/g,`Input_Items_${i}__`));
                if(el.name==='__Invariant')el.value=el.value.replace(/Input\.Items\[\d+\]/g,`Input.Items[${i}]`);
            }
            const remove=row.querySelector('[data-remove-receipt-item]');remove.value=String(i);remove.disabled=all.length===1;update(row);
        });
        form.querySelector('[data-add-receipt-item]').disabled=all.length>=100;
        form.querySelector('[data-receipt-count]').textContent=`${all.length} ${all.length===1?'item':'itens'}`;
        summarize();
    };
    const add=()=>{
        if(rows().length>=100)return null;
        const row=template.content.firstElementChild.cloneNode(true);
        for(const el of row.querySelectorAll('input,select'))if(el.name!=='__Invariant')el.value=el.type==='number'?'0':'';
        const source=rows()[0]?.querySelector('[data-purchase-line]');
        if(source?.value){const line=row.querySelector('[data-purchase-line]');line.value=source.value;row.querySelector('[data-receipt-product]').value=line.selectedOptions[0]?.dataset.purchaseProduct||'';}
        list.append(row);reindex();return row;
    };
    form.addEventListener('click',e=>{
        if(e.target.closest('[data-add-receipt-item]')){e.preventDefault();const row=add();row?.querySelector('select')?.focus();document.dispatchEvent(new Event('ofir:draft-changed'));}
        const remove=e.target.closest('[data-remove-receipt-item]');
        if(remove){e.preventDefault();if(rows().length>1){const index=rows().indexOf(remove.closest('[data-receipt-item]'));remove.closest('[data-receipt-item]').remove();reindex();rows()[Math.min(index,rows().length-1)].querySelector('select').focus();document.dispatchEvent(new Event('ofir:draft-changed'));}}
    });
    form.addEventListener('change',e=>{if(e.target.matches('[data-purchase-line]')){const row=e.target.closest('[data-receipt-item]'),product=row.querySelector('[data-receipt-product]');product.value=e.target.selectedOptions[0]?.dataset.purchaseProduct||'';product.dispatchEvent(new Event('change',{bubbles:true}));}if(e.target===defaultDepot)rows().forEach(update);else {const row=e.target.closest('[data-receipt-item]');if(row)update(row);}summarize();});
    form.addEventListener('input',summarize);
    document.addEventListener('ofir:draft-prepare',e=>{
        const indices=Object.keys(e.detail.values).map(n=>/^Input\.Items\[(\d+)\]\./.exec(n)?.[1]).filter(n=>n!==undefined).map(Number);
        const count=Math.min(100,Math.max(1,...indices.map(i=>i+1)));
        while(rows().length<count)add();while(rows().length>count)rows().at(-1).remove();reindex();
    });
    document.addEventListener('ofir:draft-restored',reindex);
    reindex();
})();
