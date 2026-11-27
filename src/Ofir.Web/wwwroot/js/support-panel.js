(() => {
    const embedded=document.body.dataset.supportEmbedded==='true';
    const closeMessage=()=>parent.postMessage({type:'ofir-support-panel-close',actor:document.body.dataset.stockActor},location.origin);
    if(embedded&&window.parent!==window){
        document.addEventListener('click',e=>{if(e.target.closest('[data-support-close]')){e.preventDefault();closeMessage();}});
        document.addEventListener('keydown',e=>{if(e.key==='Escape'&&!e.defaultPrevented&&!document.querySelector('dialog[open],input[aria-expanded="true"]')){e.preventDefault();closeMessage();}});
        return;
    }
    if(!document.querySelector('[data-support-panel]')||typeof HTMLDialogElement==='undefined'||!HTMLDialogElement.prototype.showModal)return;
    const drawer=document.createElement('dialog');drawer.className='context-stock-drawer support-screen-drawer';drawer.setAttribute('aria-labelledby','support-screen-title');
    const header=document.createElement('header'),title=document.createElement('h2'),close=document.createElement('button'),status=document.createElement('p'),frame=document.createElement('iframe');
    title.id='support-screen-title';title.tabIndex=-1;close.type='button';close.className='secondary-action';close.textContent='Fechar';close.setAttribute('aria-label','Fechar apoio e voltar ao planejamento');
    status.setAttribute('role','status');frame.title='Tela de apoio';header.append(title,close);drawer.append(header,status,frame);document.body.append(drawer);
    let trigger;
    document.addEventListener('click',e=>{
        const link=e.target.closest('[data-support-panel]');if(!link||e.button!==0||e.ctrlKey||e.metaKey||e.shiftKey||e.altKey)return;
        const url=new URL(link.href,location.href);if(url.origin!==location.origin||url.pathname!=='/producao/pcp/configuracao')return;
        e.preventDefault();trigger=link;url.searchParams.set('apoio','true');title.textContent=link.dataset.supportTitle||'Apoio';frame.title=title.textContent;status.textContent='Carregando tela de apoio…';
        if(!drawer.open){const modal=matchMedia('(max-width:700px)').matches;drawer.setAttribute('aria-modal',String(modal));if(modal)drawer.showModal();else drawer.show();}
        frame.src=url.href;title.focus({preventScroll:true});
    });
    frame.addEventListener('load',()=>{status.textContent='O planejamento continua preenchido. Após alterar configurações, simule novamente para conferir a carga.';});
    close.addEventListener('click',()=>drawer.close());
    drawer.addEventListener('keydown',e=>{if(e.key==='Escape'&&!e.defaultPrevented){e.preventDefault();drawer.close();}});
    drawer.addEventListener('close',()=>{trigger?.focus({preventScroll:true});document.dispatchEvent(new CustomEvent('ofir:support-panel-closed'));});
    window.addEventListener('message',e=>{if(e.origin===location.origin&&e.source===frame.contentWindow&&e.data?.type==='ofir-support-panel-close'&&e.data.actor===document.body.dataset.stockActor)drawer.close();});
})();
