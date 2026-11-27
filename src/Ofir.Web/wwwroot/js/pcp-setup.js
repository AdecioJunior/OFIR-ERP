(() => {
    let request;
    document.addEventListener('ofir:support-panel-closed',async()=>{
        const panel=document.querySelector('[data-planning-setup]');if(!panel)return;
        request?.abort();const active=new AbortController();request=active;
        const focused=panel.contains(document.activeElement)?document.activeElement.dataset.setupAction:null;
        panel.setAttribute('aria-busy','true');
        try{
            const response=await fetch(panel.dataset.refreshUrl,{credentials:'same-origin',cache:'no-store',signal:active.signal,headers:{'X-Requested-With':'XMLHttpRequest'}});
            if(!response.ok)throw Error();const html=await response.text();if(active.signal.aborted)return;
            const updated=new DOMParser().parseFromString(html,'text/html').querySelector('[data-planning-setup]');if(!updated)throw Error();
            const replacement=document.importNode(updated,true);panel.replaceWith(replacement);
            if(focused&&document.activeElement===document.body){const target=[...replacement.querySelectorAll('[data-setup-action]')].find(e=>e.dataset.setupAction===focused);(target||replacement.querySelector('h2')).focus({preventScroll:true});}
        }catch(error){if(error.name!=='AbortError')panel.querySelector('[data-setup-status]').textContent='Não foi possível atualizar as configurações. Confira sua sessão e simule novamente. Os dias preenchidos continuam preservados.';}
        finally{if(request===active)panel.removeAttribute('aria-busy');}
    });
})();
