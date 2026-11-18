(() => {
    const query=new URLSearchParams(location.search),param=name=>[...query].find(([k])=>k.toLowerCase()===name.toLowerCase())?.[1];
    const company=param('empresaId'),branch=param('estabelecimentoId');if(!company||!branch)return;
    const scope=location.pathname.toLowerCase().startsWith('/producao')?'production':location.pathname.toLowerCase()==='/cadastros'?'catalog':'stock';
    const titles={product:'produto',depot:'depósito',lot:'lote',address:'endereço',unit:'unidade de medida',supplier:'fornecedor',manufacturer:'fabricante',phase:'fase',station:'posto',person:'responsável','target-branch':'unidade de destino','target-depot':'depósito de destino','target-address':'endereço de destino'};
    const guid=/^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
    const bound=new WeakSet(),inflight=new Map();let active,returnFocus,generation=0;
    function kindOf(el){
        if(el.dataset.lookupKind)return el.dataset.lookupKind;
        if(el.dataset.lookupChecks)return el.dataset.lookupChecks;
        const n=el.name||'';
        if(n==='Input.DestinationBranch')return 'target-branch';if(n==='Input.DestinationDepot')return 'target-depot';if(n==='Input.DestinationAddress')return 'target-address';
        if(n==='Input.ParentId')return {produto:'unit',endereco:'depot',lote:'product'}[param('kind')?.toLowerCase()];
        if(/(?:ProdutoId|Produto|ProdutoFiltro)$/.test(n))return 'product';
        if(/(?:DepositoId|Deposito|ReceivingDepot)$/.test(n))return 'depot';
        if(/LoteId$/.test(n))return 'lot';
        if(/(?:EnderecoId|ReceivingAddress)$/.test(n))return 'address';
        if(/(?:FornecedorId|Fornecedor)$/.test(n))return 'supplier';
        if(/(?:FabricanteId|FabricanteFiltro)$/.test(n))return 'manufacturer';
        if(/FaseId$/.test(n))return 'phase';if(/PostoId$/.test(n))return 'station';
        if(/(?:ResponsavelId|PersonId)$/.test(n))return 'person';
    }
    function parentOf(el,values){
        const value=input=>input?(values?.[input.name]??input.value):'';
        const group=el.closest('[data-production-position],[data-receipt-item],[data-production-row]'),form=el.form;
        const kind=kindOf(el);
        if(kind==='target-depot')return value(form?.elements.namedItem('Input.DestinationBranch'));
        if(kind==='target-address')return value(form?.elements.namedItem('Input.DestinationDepot'));
        if(kind==='station')return value(group?.querySelector('[data-step-phase]'));
        if(kind==='lot')return group?.dataset.product||value(group?.querySelector('[data-receipt-product]'))||value(form?.elements.namedItem('Input.ProdutoId'));
        if(kind==='address'){
            if(el.name==='Input.ReceivingAddress')return value(form?.elements.namedItem('Input.ReceivingDepot'));
            return value(group?.querySelector('[data-depot],[data-receipt-depot]'))||value(form?.querySelector('[data-receipt-default-depot]'))||value(form?.elements.namedItem('Input.DepositoId'));
        }
        return '';
    }
    async function fetchRows(el,{text='',page=1,id='',values}={}){
        const kind=kindOf(el),url=new URL('/api/v1/selections/'+kind,location.origin);
        const parent=parentOf(el,values);
        for(const [k,v] of Object.entries({empresaId:company,estabelecimentoId:branch,scope,text,page,active:el.form?.method.toLowerCase()==='post',...(parent?{parent}:{}),...(id?{id}:{})}))url.searchParams.set(k,String(v));
        const key=url.href;if(inflight.has(key))return inflight.get(key);
        const work=(async()=>{
            const response=await fetch(url,{credentials:'same-origin',headers:{Accept:'application/json'},signal:AbortSignal.timeout(10000)});
            if(!response.ok){let problem;try{problem=await response.json();}catch{}throw Error((problem?.detail||'Não foi possível consultar os cadastros. Confira sua sessão e tente novamente.')+(problem?.requestId?' Referência: '+problem.requestId:''));}
            if(!response.headers.get('content-type')?.includes('application/json'))throw Error('Entre novamente para consultar os cadastros.');
            return response.json();
        })();inflight.set(key,work);try{return await work;}finally{inflight.delete(key);}
    }
    function append(el,row){
        let option=[...el.options].find(o=>o.value.toLowerCase()===row.id.toLowerCase());
        if(!option){option=new Option('',row.id);el.add(option);}
        option.textContent=row.label+(row.unit?' · '+row.unit:'');option.disabled=false;option.hidden=false;
        Object.assign(option.dataset,{parentId:row.parentId||'',unit:row.unit||'',controlled:String(row.controlled),phases:(row.phases||[]).join(','),consumption:String(row.consumption),hasDepot:String(row.hasActiveDepot!==false)});
        delete option.dataset.unavailable;return option;
    }
    const dialog=document.createElement('dialog');dialog.className='lookup-dialog';dialog.setAttribute('aria-labelledby','lookup-title');
    dialog.innerHTML='<div class="lookup-heading"><h2 id="lookup-title">Pesquisar cadastro</h2><button type="button" data-close aria-label="Fechar pesquisa">Fechar</button></div><form class="lookup-search"><label for="lookup-text">Código ou nome</label><div><input id="lookup-text" maxlength="150" type="search" autocomplete="off"><button type="submit">Pesquisar</button></div></form><p data-status role="status"></p><ul class="lookup-results"></ul><nav aria-label="Páginas da pesquisa"><button type="button" data-previous>Anterior</button><span data-page></span><button type="button" data-next>Próxima</button></nav>';
    document.body.append(dialog);
    const search=dialog.querySelector('input'),status=dialog.querySelector('[data-status]'),results=dialog.querySelector('ul'),previous=dialog.querySelector('[data-previous]'),next=dialog.querySelector('[data-next]');let page=1;
    dialog.querySelector('[data-close]').onclick=()=>dialog.close();
    dialog.addEventListener('close',()=>{generation++;active=null;returnFocus?.focus();});
    async function load(){
        const current=active,ticket=++generation;if(!current)return;
        status.textContent='Consultando…';previous.disabled=true;next.disabled=true;results.replaceChildren();
        const kind=kindOf(current);
        if(['lot','address','station','target-depot','target-address'].includes(kind)&&!parentOf(current)){status.textContent=kind==='lot'?'Selecione primeiro o produto.':kind==='station'?'Selecione primeiro a fase.':kind==='target-depot'?'Selecione primeiro a unidade de destino.':'Selecione primeiro o depósito.';return;}
        try{
            const data=await fetchRows(current,{text:search.value,page});if(ticket!==generation||active!==current)return;
            status.textContent=data.rows.length?'Selecione o item para voltar ao formulário.':'Nenhum item encontrado com estes filtros.';
            for(const row of data.rows){const li=document.createElement('li'),button=document.createElement('button');button.type='button';button.textContent=row.label+(row.unit?' · '+row.unit:'');
                button.onclick=()=>{
                    if(current.matches('select')){append(current,row);current.value=row.id;current.setCustomValidity('');current.dispatchEvent(new Event('change',{bubbles:true}));}
                    else{let check=[...current.querySelectorAll('input[type=checkbox]')].find(c=>c.value===row.id);if(!check){const label=document.createElement('label');label.className='check';check=document.createElement('input');check.type='checkbox';check.name='Input.Fases';check.value=row.id;label.append(check,document.createTextNode(row.label));current.append(label);}check.checked=true;check.dispatchEvent(new Event('change',{bubbles:true}));}
                    returnFocus=current.matches('select')?current:current.querySelector('button');dialog.close();
                };li.append(button);results.append(li);
            }
            previous.disabled=page===1;next.disabled=!data.hasMore;dialog.querySelector('[data-page]').textContent='Página '+page;
        }catch(error){if(ticket===generation)status.textContent=error.message||'Não foi possível consultar agora. Tente novamente.';}
    }
    dialog.querySelector('form').onsubmit=e=>{e.preventDefault();page=1;load();};previous.onclick=()=>{page--;load();};next.onclick=()=>{page++;load();};
    function bind(root=document){
        for(const el of root.querySelectorAll('select,[data-lookup-checks]')){
            const kind=kindOf(el);if(!kind||bound.has(el))continue;bound.add(el);
            const button=document.createElement('button');button.type='button';button.className='lookup-trigger secondary-action';button.textContent='Pesquisar '+titles[kind];button.setAttribute('aria-haspopup','dialog');
            button.onclick=()=>{active=el;returnFocus=button;dialog.querySelector('h2').textContent='Pesquisar '+titles[kind];search.value='';page=1;dialog.showModal();search.focus();load();};
            if(el.matches('select'))el.after(button);else el.append(button);
            if(el.form&&!el.form.querySelector('.lookup-hint')){const hint=document.createElement('p');hint.className='hint lookup-hint';hint.textContent='As listas mostram os primeiros itens e as seleções atuais. Use Pesquisar para localizar outros cadastros sem sair deste formulário.';el.form.prepend(hint);}
            el.addEventListener('change',()=>{if(el.matches('select'))el.setCustomValidity(el.selectedOptions[0]?.dataset.unavailable?'Escolha um cadastro disponível usando Pesquisar.':'');});
        }
    }
    bind();new MutationObserver(()=>bind()).observe(document.body,{childList:true,subtree:true});
    async function children(){
        for(const el of document.querySelectorAll('select')){
            if(!['lot','address','station','target-depot','target-address'].includes(kindOf(el)))continue;const parent=parentOf(el);if(!parent)continue;
            const has=[...el.options].some(o=>o.value&&(kindOf(el)==='station'?o.dataset.phases?.split(',').includes(parent):o.dataset.parentId===parent));if(has)continue;
            try{const data=await fetchRows(el);if(parent!==parentOf(el))continue;for(const row of data.rows)append(el,row);}catch(error){const button=el.nextElementSibling;if(button?.classList.contains('lookup-trigger')){button.title=error.message;button.textContent='Tentar pesquisa de '+titles[kindOf(el)];}}
        }
    }
    document.addEventListener('change',e=>{if(e.target.matches('select'))children();});children();
    document.addEventListener('ofir:draft-prepare',event=>{
        const values=event.detail.values;
        const missing=[...document.querySelectorAll('select')].filter(el=>kindOf(el)&&guid.test(values[el.name]||'')&&![...el.options].some(o=>o.value===values[el.name]));
        event.detail.tasks.push((async()=>{
            let index=0;
            await Promise.all(Array.from({length:Math.min(4,missing.length)},async()=>{
                while(index<missing.length){const el=missing[index++],id=values[el.name],data=await fetchRows(el,{id,values});
                    if(data.rows[0])append(el,data.rows[0]);
                    else{const option=append(el,{id,label:'Seleção anterior indisponível — pesquise para substituir',parentId:parentOf(el,values)});option.dataset.unavailable='true';el.setCustomValidity('Escolha um cadastro disponível usando Pesquisar.');}
                }
            }));
        })());
    });
})();
