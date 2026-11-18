(() => {
    const drawer=document.getElementById('context-stock-drawer');
    if(!drawer || typeof drawer.show!=='function')return;
    const title=drawer.querySelector('h2'),status=drawer.querySelector('[data-context-status]'),positions=drawer.querySelector('[data-context-positions]');
    const full=drawer.querySelector('[data-context-full]'),entry=drawer.querySelector('[data-context-work]');
    const prev=drawer.querySelector('[data-context-prev]'),next=drawer.querySelector('[data-context-next]'),pageLabel=drawer.querySelector('[data-context-page]');
    let trigger,currentUrl,request,currentPage=1,dirty=false,refreshing=false;
    const workWindows=new Set();
    const text=(tag,value,className)=>{const e=document.createElement(tag);e.textContent=value;if(className)e.className=className;return e;};
    async function load(url,page=1){
        request?.abort();const active=new AbortController();request=active;
        currentUrl=url;currentPage=page;const target=new URL(url,location.href);target.searchParams.set('stockPage',page);
        status.textContent='Consultando estoque…';positions.replaceChildren();positions.setAttribute('aria-busy','true');
        prev.hidden=true;next.hidden=true;full.hidden=true;entry.hidden=true;
        try{
            const response=await fetch(target,{credentials:'same-origin',signal:active.signal,headers:{'Accept':'application/json'}});
            if(!response.ok||!response.headers.get('content-type')?.includes('application/json'))throw Error('Não foi possível consultar o estoque. Confira sua sessão e as permissões da unidade.');
            const data=await response.json();if(active.signal.aborted)return;
            title.textContent=data.product;full.href=data.stockUrl;full.hidden=false;
            if(data.entryUrl){entry.href=data.entryUrl;entry.hidden=false;}
            for(const row of data.positions){
                const card=text('article','', 'context-stock-position');
                card.append(text('h3',row.depot),text('p',`Lote: ${row.lot} · ${row.quality}${row.usable?'':' · Uso impedido'}`),text('p',`Endereço: ${row.address}`));
                const dl=document.createElement('dl');
                for(const [label,value] of [['Físico',row.physical],['Reservado',row.reserved],['Bloqueado',row.blocked],['Disponível para uso',row.available]]){
                    const group=document.createElement('div');group.append(text('dt',label),text('dd',`${value} ${row.unit}`));dl.append(group);
                }
                card.append(dl);positions.append(card);
            }
            status.textContent=data.positions.length?'Saldos atuais desta unidade. Esta consulta não altera a ordem nem reserva estoque.':'Este material ainda não tem posição de estoque nesta unidade. Se houve recebimento físico, registre a entrada pela operação de estoque.';
            pageLabel.textContent=`Página ${data.page}`;prev.hidden=data.page<=1;next.hidden=!data.hasMore;
        }catch(error){if(error.name!=='AbortError')status.textContent=error.message;}
        finally{if(request===active)positions.removeAttribute('aria-busy');}
    }
    document.addEventListener('click',e=>{
        const link=e.target.closest('[data-context-stock]');if(!link||e.ctrlKey||e.metaKey||e.shiftKey||e.altKey||e.button!==0)return;
        e.preventDefault();trigger=link;
        if(!drawer.open){const modal=matchMedia('(max-width:700px)').matches;drawer.setAttribute('aria-modal',String(modal));if(modal)drawer.showModal();else drawer.show();}
        title.focus({preventScroll:true});load(link.dataset.stockUrl);
    });
    drawer.querySelectorAll('[data-context-close]').forEach(b=>b.addEventListener('click',()=>drawer.close()));
    drawer.addEventListener('keydown',e=>{if(e.key==='Escape'){e.preventDefault();drawer.close();}});
    drawer.addEventListener('close',()=>{request?.abort();trigger?.focus({preventScroll:true});});
    prev.addEventListener('click',()=>load(currentUrl,currentPage-1));next.addEventListener('click',()=>load(currentUrl,currentPage+1));
    for(const link of [full,entry])link.addEventListener('click',e=>{
        if(e.ctrlKey||e.metaKey||e.shiftKey||e.altKey)return;
        const url=new URL(link.href,location.href);if(url.origin!==location.origin)return;
        const op=document.querySelector('[name="Input.OperationId"]')?.value||'';
        const child=window.open(url.href,`ofir-support-${op}-${url.searchParams.get('Produto')||url.searchParams.get('produto')}`);
        if(child){e.preventDefault();workWindows.add(child);dirty=true;status.textContent='Operação aberta em outra aba. Ao voltar, a disponibilidade da OP será atualizada.';}
    });
    async function refreshMaterials(){
        if(refreshing)return;
        const button=document.querySelector('[data-review-submit]'),form=button?.form;
        const quantity=form?.querySelector('[name="Input.Quantity"]');
        if(!form||!quantity)return;
        if(!quantity.validity.valid||!quantity.value){quantity.reportValidity();return;}
        refreshing=true;const panel=document.querySelector('[data-material-review]');
        const notice=panel.querySelector('[data-review-changed]');notice.hidden=false;notice.textContent='Atualizando a disponibilidade dos materiais…';
        try{
            const response=await fetch(button.formAction,{method:'POST',body:new FormData(form),credentials:'same-origin',headers:{'X-Requested-With':'XMLHttpRequest'}});
            if(!response.ok){let message='Não foi possível atualizar os materiais. Confira sua sessão e use Conferir materiais novamente.';try{message=(await response.json()).error||message;}catch{}throw Error(message);}
            const html=await response.text();const updated=new DOMParser().parseFromString(html,'text/html').querySelector('[data-material-review]');
            if(!updated)throw Error('A sessão pode ter expirado. O preenchimento continua preservado nesta aba.');
            panel.replaceWith(document.importNode(updated,true));dirty=false;
            document.dispatchEvent(new Event('ofir:material-review-updated'));
            if(drawer.open&&currentUrl)load(currentUrl,currentPage);
        }catch(error){notice.hidden=false;notice.textContent=error.message;}
        finally{refreshing=false;}
    }
    document.addEventListener('submit',e=>{if(e.submitter?.matches('[data-review-submit]')){e.preventDefault();refreshMaterials();}});
    window.addEventListener('focus',()=>{if(dirty)refreshMaterials();});
    document.addEventListener('visibilitychange',()=>{if(document.visibilityState==='visible'&&dirty)refreshMaterials();});
    window.addEventListener('message',e=>{
        if(e.origin!==location.origin||!workWindows.has(e.source)||e.data?.type!=='ofir-support-return')return;
        dirty=true;refreshMaterials();
    });
    document.addEventListener('ofir:draft-restored',()=>refreshMaterials());
})();
