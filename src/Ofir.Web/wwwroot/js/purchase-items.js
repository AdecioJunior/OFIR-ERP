(() => {
 const form=document.querySelector('[data-purchase-editor]'),list=form?.querySelector('[data-purchase-items]'),template=document.getElementById('purchase-item-template');if(!list)return;
 const rows=()=>[...list.querySelectorAll('[data-purchase-item]')];
 const requisition=form.dataset.purchaseEditor==='requisition';
 const maxTotal=9999999999999999n;
 // Seis casas em quantidade/preço: aritmética inteira preserva o meio centavo.
 const decimal=(text,maximum)=>{
  if(!/^\+?(?:\d+(?:\.\d{0,6})?|\.\d{1,6})$/.test(text))return null;
  const [whole,fraction='']=text.replace(/^\+/,'').split('.');
  const value=BigInt(whole||'0')*1000000n+BigInt(fraction.padEnd(6,'0'));
  return value<=maximum?value:null;
 };
 const money=cents=>'R$ '+(cents/100n).toLocaleString('pt-BR')+','+String(cents%100n).padStart(2,'0');
 function updateSummary(){
  for(const row of rows()){
   const material=row.querySelector('[name$=".ProdutoId"]'),label=row.querySelector('[data-purchase-unit]');
   const unit=material.tagName==='SELECT'?material.selectedOptions[0]?.dataset.unit:material.dataset.unit;
   if(label)label.textContent=unit?'('+unit+')':'';
  }
  let total=0n,count=0,incomplete=false;
  if(requisition){
   for(const row of rows()){
    const selected=!!row.querySelector('[name$=".ProdutoId"]').value;
    const quantity=decimal(row.querySelector('[name$=".Quantidade"]').value,99999999999999999999n);
    if(selected)count++;if(!selected||quantity===null||quantity<=0n)incomplete=true;
   }
   form.querySelector('[data-purchase-count]').textContent=`${count} ${count===1?'item':'itens'}`;
   form.querySelector('[data-purchase-summary-count]').textContent=String(count);
   form.querySelector('[data-purchase-summary-status]').textContent=incomplete?'Selecione os materiais e informe as quantidades necessárias.':'Materiais e quantidades preenchidos. Confira a identificação e a justificativa.';
   return;
  }
  for(const row of rows()){
   const selected=!!row.querySelector('[name$=".ProdutoId"]').value;
   const quantityInput=row.querySelector('[name$=".Quantidade"]'),priceInput=row.querySelector('[name$=".PrecoUnitario"]');
   const quantity=decimal(quantityInput.value,99999999999999999999n),price=decimal(priceInput.value,999999999999999n);
   if(selected)count++;
   const valid=selected&&quantity!==null&&quantity>0n&&price!==null;
   const cents=valid?(quantity*price+5000000000n)/10000000000n:null;
   const withinLimit=cents!==null&&cents<=maxTotal;
   row.querySelector('[data-purchase-line-total]').textContent=withinLimit?money(cents):'—';
   if(withinLimit)total+=cents;
   else if(selected||quantityInput.validity.badInput||priceInput.validity.badInput||quantityInput.value!=='0'||priceInput.value!=='0')incomplete=true;
  }
  form.querySelector('[data-purchase-count]').textContent=`${count} ${count===1?'item':'itens'}`;
  form.querySelector('[data-purchase-summary-count]').textContent=String(count);
  const available=!incomplete&&total<=maxTotal;
  for(const el of form.querySelectorAll('[data-purchase-total],[data-purchase-subtotal]'))el.textContent=available?money(total):'—';
  form.querySelector('[data-purchase-summary-status]').textContent=!available?'Confira material, quantidade e preço dos itens para calcular o total.':count?'Total calculado com arredondamento por item para centavos.':'Selecione os materiais e informe quantidades e preços.';
 }
 const reindex=()=>{rows().forEach((row,i)=>{row.querySelector('[data-purchase-number]').textContent=i+1;for(const el of row.querySelectorAll('[name],[id],[for]')){for(const attr of ['name','id','for'])if(el.hasAttribute(attr))el.setAttribute(attr,el.getAttribute(attr).replace(/Input\.Items\[\d+\]/g,`Input.Items[${i}]`).replace(/Input_Items_\d+__/g,`Input_Items_${i}__`));if(el.name==='__Invariant')el.value=el.value.replace(/Input\.Items\[\d+\]/g,`Input.Items[${i}]`);}const remove=row.querySelector('[data-remove-purchase-item]');if(remove){remove.value=String(i);remove.disabled=rows().length===1;}});const button=form.querySelector('[data-add-purchase-item]');if(button)button.disabled=rows().length>=100;updateSummary();};
 const add=()=>{if(!template||rows().length>=100)return;const row=template.content.firstElementChild.cloneNode(true);for(const el of row.querySelectorAll('input,select'))if(el.name!=='__Invariant')el.value=el.type==='number'?'0':'';list.append(row);reindex();return row;};
 form.addEventListener('click',e=>{if(e.target.closest('[data-add-purchase-item]')){e.preventDefault();add()?.querySelector('select')?.focus();document.dispatchEvent(new Event('ofir:draft-changed'));}const remove=e.target.closest('[data-remove-purchase-item]');if(remove){e.preventDefault();if(rows().length>1){remove.closest('[data-purchase-item]').remove();reindex();document.dispatchEvent(new Event('ofir:draft-changed'));}}});
 form.addEventListener('input',updateSummary);
 form.addEventListener('change',updateSummary);
 document.addEventListener('ofir:draft-prepare',e=>{if(!template)return;const indices=Object.keys(e.detail.values).map(n=>/^Input\.Items\[(\d+)\]\./.exec(n)?.[1]).filter(n=>n!==undefined).map(Number);const count=Math.min(100,Math.max(1,...indices.map(i=>i+1)));while(rows().length<count)add();while(rows().length>count)rows().at(-1).remove();reindex();});
 document.addEventListener('ofir:draft-restored',reindex);
 reindex();
})();
