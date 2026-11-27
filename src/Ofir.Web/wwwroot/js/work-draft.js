(async () => {
    const prefix='ofir.work.draft.v2:',legacy='ofir.stock.pending.v1',lifetime=30*60*1000;
    const actor=document.body.dataset.stockActor;
    const fields=new Set(['RequestVersion','Validade','Condicoes','Necessaria','Prevista','Desejada','Priority','Version','ScheduleVersion','ScheduleId','OperationId','RoteiroId','Type','DepositoId','ProdutoId','LoteId','EnderecoId','Quantity','Reason','FornecedorId','Documento','Reference','DestinationBranch','DestinationDepot','DestinationAddress','ReceivingDepot','ReceivingAddress','Location','Custody','LiberarRestante','Perdas','MotivoPerda'].map(n=>'Input.'+n));
    const allowed=n=>fields.has(n)||/^Input\.Stages\[\d{1,3}\]\.(Sequence|Day)$/.test(n)||/^Input\.Materials\[\d{1,3}\]\.(ProdutoId|DepositoId|LoteId|EnderecoId|Quantidade)$/.test(n)||/^Input\.Items\[\d{1,3}\]\.(Id|PedidoItemId|ProdutoId|DepositoId|LoteId|EnderecoId|Quantity|Quantidade|PrecoUnitario)$/.test(n);
    const canonical=value=>{
        const u=new URL(value,location.href);u.hash='';
        if(u.pathname.toLowerCase()==='/estoque'&&u.searchParams.get('handler')?.toLowerCase()==='move')u.searchParams.set('nova','true');
        const entries=[...u.searchParams].filter(([n])=>n.toLowerCase()!=='handler').map(([n,v])=>[n.toLowerCase(),/^(novo|nova|editar|copiar|estornar)$/i.test(n)?v.toLowerCase():v]);
        u.search=new URLSearchParams(entries.sort(([a],[b])=>a.localeCompare(b))).toString();return u.pathname.toLowerCase()+u.search;
    };
    const form=[...document.forms].find(f=>f.method.toLowerCase()==='post'&&f.querySelector('[name="Input.OperationId"]'));
    const page=/^\/(estoque(?:\/recebimentos)?|compras(?:\/(?:requisicoes|cotacoes))?|reservas|transferencias|movimento|producao(?:\/demandas)?)$/i.test(location.pathname);
    const url=canonical(location.href),key=prefix+actor+':'+url;
    let timer,discarded=false,restoring=false,status;
    const show=text=>{
        if(!form)return;
        if(!status){status=document.createElement('p');status.className='draft-status';status.setAttribute('role','status');form.prepend(status);}
        status.textContent=text;
    };
    const keys=()=>Object.keys(sessionStorage).filter(k=>k.startsWith(prefix));
    const clearAll=()=>{try{for(const k of Object.keys(sessionStorage).filter(k=>k.startsWith(prefix)||k.startsWith('ofir.pcp.draft:')))sessionStorage.removeItem(k);sessionStorage.removeItem(legacy);}catch{}};
    const discard=()=>{discarded=true;clearTimeout(timer);try{sessionStorage.removeItem(key);sessionStorage.removeItem(legacy);}catch{}};
    document.addEventListener('ofir:operation-confirmed',e=>{if(e.detail?.operationId===form?.querySelector('[name="Input.OperationId"]')?.value){discard();show('Operação já confirmada. Abra o resultado para continuar.');}});
    const valid=p=>p&&Number.isFinite(p.saved)&&p.values&&typeof p.values==='object'&&p.actor===actor&&p.saved<=Date.now()&&Date.now()-p.saved<=lifetime;
    let pending;
    try{
        for(const k of keys()){
            let p;try{p=JSON.parse(sessionStorage.getItem(k));}catch{}
            if(!valid(p)||(document.body.dataset.stockCompleted&&p.operation===document.body.dataset.stockCompleted))sessionStorage.removeItem(k);
        }
        pending=JSON.parse(sessionStorage.getItem(key)||'null');
        const old=JSON.parse(sessionStorage.getItem(legacy)||'null');
        if(!pending&&valid(old)&&canonical(old.url)===url)pending=old;
        if(old&&(!valid(old)||old.operation===document.body.dataset.stockCompleted)){sessionStorage.removeItem(legacy);if(pending===old)pending=null;}
    }catch{}
    if(valid(pending)&&page&&form&&document.body.dataset.requestMethod==='GET'){
        restoring=true;
        const preparation={values:pending.values,tasks:[]};form.inert=true;show('Recuperando os cadastros selecionados…');
        document.dispatchEvent(new CustomEvent('ofir:draft-prepare',{detail:preparation}));
        try{
        await Promise.all(preparation.tasks);
        for(const el of form.elements){
            if(!allowed(el.name)||!Object.hasOwn(pending.values,el.name))continue;
            if(el.name==='Input.LiberarRestante'&&el.type==='hidden')continue;
            if(el.type==='checkbox')el.checked=pending.values[el.name]==='true';else el.value=pending.values[el.name];
        }
        for(const el of form.elements)if(allowed(el.name))el.dispatchEvent(new Event('change',{bubbles:true}));
        restoring=false;form.inert=false;show('Preenchimento recuperado nesta aba. Confira os dados antes de confirmar.');
        requestAnimationFrame(()=>requestAnimationFrame(()=>{if(Number.isFinite(pending.scroll))window.scrollTo(0,pending.scroll);document.dispatchEvent(new Event('ofir:draft-restored'));}));
        }catch{show('Não foi possível recuperar os cadastros do rascunho. O preenchimento salvo foi preservado. Confira sua conexão e sessão e recarregue esta página para tentar novamente.');}
    }
    const save=()=>{
        clearTimeout(timer);if(!actor||!page||!form||discarded||restoring)return true;
        const values={};for(const [n,v] of new FormData(form))if(allowed(n)&&typeof v==='string')values[n]=v;
        const release=form.querySelector('input[type="checkbox"][name="Input.LiberarRestante"]');if(release)values[release.name]=String(release.checked);
        const payload=JSON.stringify({actor,saved:Date.now(),url,operation:values['Input.OperationId'],scroll:window.scrollY,values});
        try{
            if(payload.length>64000)throw Error('Limite do rascunho');
            sessionStorage.setItem(key,payload);
            show('Preenchimento salvo nesta aba. A operação ainda não foi confirmada.');return true;
        }catch{show('Não foi possível salvar o rascunho neste navegador. Mantenha esta página aberta para preservar o preenchimento.');return false;}
    };
    form?.addEventListener('input',e=>{if(allowed(e.target.name)&&!restoring){clearTimeout(timer);timer=setTimeout(save,350);}});
    form?.addEventListener('change',e=>{if(allowed(e.target.name)&&!restoring)save();});
    document.addEventListener('ofir:draft-changed',()=>{if(!restoring)save();});
    form?.addEventListener('click',e=>{const a=e.target.closest('a');if(a&&/^Cancelar e voltar/i.test(a.textContent.trim()))discard();});
    document.addEventListener('click',e=>{if(e.target.closest('a')&&!discarded)save();});
    document.addEventListener('submit',e=>{
        const u=new URL(e.target.action,location.href);
        if(u.pathname.toLowerCase()==='/acesso'&&u.searchParams.get('handler')?.toLowerCase()==='sair'){discarded=true;clearTimeout(timer);clearAll();return;}
        if(e.target===form&&!save()&&!e.submitter?.hasAttribute('data-review-submit'))e.preventDefault();
    });
    document.addEventListener('visibilitychange',()=>{if(document.visibilityState==='hidden')save();});
    window.addEventListener('pagehide',save);
})();
