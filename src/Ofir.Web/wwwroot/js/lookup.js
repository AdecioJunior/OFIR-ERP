(() => {
    const query=new URLSearchParams(location.search),param=name=>[...query].find(([k])=>k.toLowerCase()===name.toLowerCase())?.[1];
    const company=param('empresaId'),branch=param('estabelecimentoId');if(!company||!branch)return;
    const scope=document.querySelector('[data-lookup-scope]')?.dataset.lookupScope||(location.pathname.toLowerCase()==='/compras'?'purchases':location.pathname.toLowerCase().startsWith('/producao')?'production':location.pathname.toLowerCase()==='/cadastros'?'catalog':'stock');
    const titles={'purchase-requisition':'requisição de compra','purchase-line':'item do pedido',plan:'roteiro','pcp-plan':'roteiro do produto',product:'produto',depot:'depósito',lot:'lote',address:'endereço',unit:'unidade de medida',supplier:'fornecedor',manufacturer:'fabricante',phase:'fase',station:'posto',person:'responsável','target-branch':'unidade de destino','target-depot':'depósito de destino','target-address':'endereço de destino'};
    const guid=/^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
    const bound=new WeakSet(),inflight=new Map();let active;
    function kindOf(el){
        if(el.dataset.lookupSkip==='true')return;
        if(el.dataset.lookupLocal==='true')return 'purchase-line';
        if(el.dataset.lookupKind)return el.dataset.lookupKind;
        if(el.dataset.lookupChecks)return el.dataset.lookupChecks;
        const n=el.name||'';
        if(/RoteiroId$/.test(n))return 'plan';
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
        if(kind==='plan'||kind==='pcp-plan')return el.dataset.lookupParent||'';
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
        if(el.dataset.lookupLocal==='true'){
            const matches=[...el.options].filter(o=>o.value&&!o.disabled&&(!id||o.value===id)&&(!text||o.textContent.toLowerCase().includes(text.toLowerCase())));
            return {rows:matches.slice((page-1)*50,page*50).map(o=>({id:o.value,label:o.textContent.trim(),cached:true})),hasMore:matches.length>page*50,page};
        }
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
    const controls=new Map();let nextId=0;
    function labelOf(select){
        const labels=[...select.labels];
        const text=labels.map(label=>[...label.childNodes].filter(n=>n.nodeType===Node.TEXT_NODE).map(n=>n.textContent).join(' ').trim()).filter(Boolean).join(' ');
        return {labels,text:text||titles[kindOf(select)]};
    }
    function position(c){
        if(!c||c.panel.hidden)return;
        const rect=c.root.getBoundingClientRect(),viewport=window.visualViewport;
        const top=viewport?.offsetTop||0,bottom=top+(viewport?.height||innerHeight),width=Math.min(Math.max(rect.width,270),innerWidth-16);
        const below=bottom-rect.bottom-8,above=rect.top-top-8,up=below<180&&above>below;
        const available=Math.max(80,Math.min(360,up?above:below));
        c.panel.style.width=width+'px';c.panel.style.left=Math.max(8,Math.min(rect.left,innerWidth-width-8))+'px';
        c.panel.style.maxHeight=available+'px';c.list.style.maxHeight=Math.max(44,available-76)+'px';
        c.panel.style.top=(up?Math.max(top+8,rect.top-c.panel.offsetHeight-4):rect.bottom+4)+'px';
    }
    function setStatus(c,text){c.status.textContent=text;c.status.hidden=!text;position(c);}
    function parentMessage(select){
        const kind=kindOf(select);if(parentOf(select))return '';
        if(kind==='station'&&!select.closest('[data-production-row]')?.querySelector('[data-step-phase]'))return '';
        return kind==='lot'?'Selecione primeiro o produto':kind==='station'?'Selecione primeiro a fase':kind==='target-depot'?'Selecione primeiro a unidade de destino':['address','target-address'].includes(kind)?'Selecione primeiro o depósito':'';
    }
    function sync(c){
        const value=c.select.value,parent=parentOf(c.select),changed=value!==c.lastValue||parent!==c.lastParent;
        if(changed){c.dirty=false;c.lastValue=value;c.lastParent=parent;if(active===c&&parent!==c.loadedParent){clearTimeout(c.timer);c.ticket++;close(c,true);}}
        const selected=c.select.selectedOptions[0];
        if(!c.dirty)c.input.value=value?selected?.textContent.trim()||'':'';
        const placeholder=c.select.options[0]?.value===''?c.select.options[0].textContent.trim():'Digite código ou nome';
        c.input.placeholder=parentMessage(c.select)||(/^Selecione/i.test(placeholder)?'Digite código ou nome':placeholder);
        c.input.disabled=c.select.disabled;c.toggle.disabled=c.select.disabled;c.clear.disabled=c.select.disabled;
        c.clear.hidden=!value&&!c.dirty;c.input.required=c.select.required;
        c.root.classList.toggle('is-disabled',c.select.disabled);
        c.input.setCustomValidity(c.dirty?'Selecione um item da lista ou pressione Esc para manter a seleção anterior.':selected?.dataset.unavailable?'Escolha um cadastro disponível na lista.':'');
        if(c.select.disabled&&active===c)close(c,true);
        c.input.setAttribute('aria-invalid',String(!c.input.validity.valid));
    }
    function syncAll(){for(const [select,c] of controls){if(select.isConnected)sync(c);else{if(active===c)close(c,true);c.observer.disconnect();controls.delete(select);}}}
    function close(c,restore=false){
        if(!c)return;clearTimeout(c.timer);c.ticket++;c.panel.hidden=true;c.input.setAttribute('aria-expanded','false');c.input.removeAttribute('aria-activedescendant');
        if(active===c)active=null;
        if(restore)c.dirty=false;
        sync(c);
    }
    function highlight(c,index){
        c.index=Math.max(0,Math.min(index,c.rows.length-1));
        [...c.list.children].forEach((node,i)=>node.classList.toggle('is-active',i===c.index));
        const node=c.list.children[c.index];if(node){c.input.setAttribute('aria-activedescendant',node.id);node.scrollIntoView({block:'nearest'});}
    }
    function choose(c,row,focus=true){
        if(row.id&&!row.cached)append(c.select,row);
        c.dirty=false;c.select.value=row.id;c.select.setCustomValidity('');c.select.dispatchEvent(new Event('change',{bubbles:true}));
        if(c.checks&&row.id){
            let check=[...c.checks.querySelectorAll('input[type=checkbox]')].find(item=>item.value===row.id);
            if(!check){const label=document.createElement('label');label.className='check';check=document.createElement('input');check.type='checkbox';check.name='Input.Fases';check.value=row.id;label.append(check,document.createTextNode(row.label));c.checks.append(label);}
            check.checked=true;check.dispatchEvent(new Event('change',{bubbles:true}));c.select.value='';
        }
        if(focus)c.input.focus({preventScroll:true});close(c,true);queueMicrotask(syncAll);
    }
    function dismiss(c){if(c.dirty&&!c.input.value.trim()&&emptyRow(c))choose(c,emptyRow(c),false);else close(c);}
    function render(c,rows,more,page,appendPage=false){
        c.rows=appendPage?c.rows.concat(rows):rows;c.more=more;c.page=page;c.loading=false;
        c.list.replaceChildren();c.index=-1;
        for(const [i,row] of c.rows.entries()){
            const item=document.createElement('li');item.id=c.id+'-option-'+i;item.setAttribute('role','option');item.setAttribute('aria-selected',String(row.id===c.select.value));
            item.textContent=row.label+(row.unit?' · '+row.unit:'');item.className='lookup-option';
            item.addEventListener('pointerdown',e=>e.preventDefault());item.addEventListener('click',e=>{e.preventDefault();choose(c,row);});c.list.append(item);
        }
        c.moreButton.hidden=!more;c.moreButton.disabled=false;c.moreButton.textContent='Carregar mais resultados';
        setStatus(c,c.rows.length?(more?'Digite para refinar a busca.':''):'Nenhum item encontrado.');
        position(c);
    }
    function emptyRow(c){const option=[...c.select.options].find(o=>!o.value);return option?{id:'',label:option.textContent.trim(),cached:true}:null;}
    async function load(c,page=1){
        const ticket=++c.ticket,text=c.dirty?c.input.value.trim():'',parent=parentOf(c.select),kind=kindOf(c.select),oldCount=c.rows.length;
        c.loading=true;c.loadedParent=parent;c.moreButton.disabled=true;c.input.setAttribute('aria-busy','true');
        if(page===1){if(text||!c.rows.length)render(c,[],false,1);setStatus(c,'Buscando…');c.loading=true;}
        else c.moreButton.textContent='Carregando…';
        if(['lot','address','station','target-depot','target-address'].includes(kind)&&!parent&&(kind!=='station'||c.select.closest('[data-production-row]')?.querySelector('[data-step-phase]'))){
            setStatus(c,kind==='lot'?'Selecione primeiro o produto.':kind==='station'?'Selecione primeiro a fase.':kind==='target-depot'?'Selecione primeiro a unidade de destino.':'Selecione primeiro o depósito.');c.loading=false;c.input.removeAttribute('aria-busy');return;
        }
        try{
            const data=await fetchRows(c.select,{text,page});if(ticket!==c.ticket||active!==c)return;
            const rows=page===1&&!text&&emptyRow(c)?[emptyRow(c),...data.rows]:data.rows;
            render(c,rows,data.hasMore,page,page>1);
            if(page>1)highlight(c,oldCount);
        }catch(error){if(ticket===c.ticket&&active===c){c.loading=false;c.moreButton.hidden=true;setStatus(c,error.message||'Não foi possível consultar agora. Digite novamente para tentar.');}}
        finally{if(ticket===c.ticket)c.input.removeAttribute('aria-busy');}
    }
    function open(c){
        if(c.select.disabled||active===c&&!c.panel.hidden)return;
        if(active)dismiss(active);
        sync(c);active=c;c.panel.hidden=false;c.input.setAttribute('aria-expanded','true');c.loadedParent=parentOf(c.select);
        const options=[...c.select.options].filter(o=>!o.hidden&&!o.disabled&&(!c.dirty||o.textContent.toLowerCase().includes(c.input.value.toLowerCase())));
        options.sort((a,b)=>Number(b.value===c.select.value)-Number(a.value===c.select.value));
        render(c,options.slice(0,50).map(o=>({id:o.value,label:o.textContent.trim(),cached:true})),false,1);position(c);load(c);
    }
    function bindSelect(select,checks){
        if(bound.has(select)||!kindOf(select))return;bound.add(select);
        const {labels,text}=labelOf(select),id='ofir-combo-'+(++nextId),root=document.createElement('div');root.className='lookup-combo';
        const control=document.createElement('div');control.className='lookup-control';
        const input=document.createElement('input');input.type='text';input.id=id;input.autocomplete='off';input.spellcheck=false;input.maxLength=150;
        input.setAttribute('role','combobox');input.setAttribute('aria-autocomplete','list');input.setAttribute('aria-haspopup','listbox');input.setAttribute('aria-expanded','false');input.setAttribute('aria-controls',id+'-list');input.setAttribute('autocapitalize','none');
        if(labels.length){input.setAttribute('aria-labelledby',labels.map((label,i)=>{if(!label.id)label.id=id+'-label-'+i;label.htmlFor=id;return label.id;}).join(' '));}
        else input.setAttribute('aria-label',text);
        const toggle=document.createElement('button');toggle.type='button';toggle.className='lookup-toggle';toggle.textContent='⌄';toggle.setAttribute('aria-label','Abrir opções de '+titles[kindOf(select)]);toggle.tabIndex=-1;
        const clear=document.createElement('button');clear.type='button';clear.className='lookup-clear';clear.textContent='×';clear.setAttribute('aria-label','Limpar '+titles[kindOf(select)]);clear.tabIndex=-1;
        const panel=document.createElement('div');panel.className='lookup-panel';panel.hidden=true;
        const status=document.createElement('p');status.className='lookup-status';status.id=id+'-status';status.setAttribute('role','status');
        const list=document.createElement('ul');list.className='lookup-options';list.id=id+'-list';list.setAttribute('role','listbox');list.setAttribute('aria-label','Opções de '+titles[kindOf(select)]);
        const moreButton=document.createElement('button');moreButton.type='button';moreButton.className='lookup-more';moreButton.hidden=true;
        panel.append(status,list,moreButton);select.before(root);root.append(control,panel);control.append(select,input,clear,toggle);
        select.classList.add('lookup-native');select.tabIndex=-1;select.setAttribute('aria-hidden','true');
        const c={id,select,root,input,toggle,clear,panel,status,list,moreButton,checks,rows:[],page:1,more:false,index:-1,ticket:0,dirty:false,loading:false,lastValue:select.value,lastParent:parentOf(select)};
        controls.set(select,c);
        c.observer=new MutationObserver(()=>{sync(c);if(active===c)position(c);});c.observer.observe(select,{childList:true,subtree:true,attributes:true,attributeFilter:['disabled','required']});
        input.addEventListener('focus',()=>{open(c);input.select();});
        input.addEventListener('click',()=>open(c));
        input.addEventListener('input',event=>{
            if(event.isComposing)return;c.dirty=true;c.ticket++;clearTimeout(c.timer);sync(c);
            if(active!==c)open(c);render(c,[],false,1);setStatus(c,'Buscando…');c.timer=setTimeout(()=>load(c),250);
        });
        input.addEventListener('compositionend',()=>input.dispatchEvent(new Event('input',{bubbles:true})));
        input.addEventListener('keydown',event=>{
            if(event.key==='Escape'){if(active===c||c.dirty){event.preventDefault();event.stopPropagation();close(c,true);}return;}
            if(event.key==='Tab'){dismiss(c);return;}
            if(!['ArrowDown','ArrowUp','Enter'].includes(event.key))return;
            event.preventDefault();
            if(active!==c){open(c);if(event.key!=='Enter'&&c.rows.length)highlight(c,event.key==='ArrowDown'?0:c.rows.length-1);return;}
            if(event.key==='Enter'){const row=c.rows[c.index<0?0:c.index];if(row)choose(c,row);return;}
            if(event.key==='ArrowDown'&&c.index===c.rows.length-1&&c.more&&!c.loading){load(c,c.page+1);return;}
            if(c.rows.length)highlight(c,c.index+(event.key==='ArrowDown'?1:-1));
        });
        root.addEventListener('focusout',()=>setTimeout(()=>{if(active===c&&!root.contains(document.activeElement))dismiss(c);},0));
        toggle.addEventListener('pointerdown',event=>event.preventDefault());toggle.onclick=()=>{if(active===c)close(c,true);else{input.focus({preventScroll:true});open(c);}};
        clear.addEventListener('pointerdown',event=>event.preventDefault());clear.onclick=()=>choose(c,emptyRow(c)||{id:'',cached:true});
        moreButton.addEventListener('pointerdown',event=>event.preventDefault());moreButton.onclick=()=>load(c,c.page+1);
        select.addEventListener('focus',()=>{if(!select.disabled)input.focus({preventScroll:true});});
        select.addEventListener('change',()=>{c.dirty=false;sync(c);});
        select.addEventListener('invalid',event=>{event.preventDefault();sync(c);input.setCustomValidity(select.validationMessage);input.focus();input.reportValidity();});
        sync(c);if(document.activeElement===select)input.focus({preventScroll:true});
    }
    function bind(root=document){
        syncAll();
        for(const checks of root.querySelectorAll('[data-lookup-checks]')){
            if(bound.has(checks))continue;bound.add(checks);
            const select=document.createElement('select');select.dataset.lookupKind=checks.dataset.lookupChecks;select.add(new Option('Adicionar fase: digite código ou nome',''));
            checks.insertBefore(select,checks.querySelector('legend')?.nextSibling||checks.firstChild);bindSelect(select,checks);
        }
        for(const select of root.querySelectorAll('select'))bindSelect(select);
    }
    bind();new MutationObserver(()=>bind()).observe(document.body,{childList:true,subtree:true});
    document.addEventListener('pointerdown',event=>{if(active&&!active.root.contains(event.target))dismiss(active);});
    const reposition=()=>position(active);window.addEventListener('scroll',reposition,true);window.addEventListener('resize',reposition);window.visualViewport?.addEventListener('resize',reposition);window.visualViewport?.addEventListener('scroll',reposition);
    document.addEventListener('change',()=>queueMicrotask(syncAll));
    async function children(){
        for(const el of document.querySelectorAll('select')){
            if(!['lot','address','station','target-depot','target-address'].includes(kindOf(el)))continue;const parent=parentOf(el);if(!parent)continue;
            const has=[...el.options].some(o=>o.value&&(kindOf(el)==='station'?o.dataset.phases?.split(',').includes(parent):o.dataset.parentId===parent));if(has)continue;
            try{const data=await fetchRows(el);if(parent!==parentOf(el))continue;for(const row of data.rows)append(el,row);}catch(error){const control=controls.get(el);if(control)control.input.title=error.message;}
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
                    else{const option=append(el,{id,label:'Seleção anterior indisponível — pesquise para substituir',parentId:parentOf(el,values)});option.dataset.unavailable='true';el.setCustomValidity('Escolha um cadastro disponível na lista.');}
                }
            }));
        })());
    });
})();
