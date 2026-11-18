(() => {
    const link=document.querySelector('[data-return-to-op]');if(!link)return;
    link.addEventListener('click',e=>{
        try{
            const parent=window.opener;
            if(!parent||parent.closed||parent.location.origin!==location.origin||parent.location.pathname.toLowerCase()!=='/producao')return;
            if(parent.document.body.dataset.stockActor!==document.body.dataset.stockActor)return;
            e.preventDefault();parent.postMessage({type:'ofir-support-return'},location.origin);parent.focus();window.close();
        }catch{ /* O link local continua disponível se a aba de origem não puder ser acessada. */ }
    });
})();
