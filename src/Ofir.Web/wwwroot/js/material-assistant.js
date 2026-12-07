(() => {
    const dialog=document.getElementById('material-assistant');
    if(!dialog || typeof dialog.showModal!=='function')return;
    const form=dialog.querySelector('[data-assistant-form]'),input=form.querySelector('textarea');
    const transcript=dialog.querySelector('[data-assistant-messages]'),status=dialog.querySelector('[data-assistant-status]');
    const choices=dialog.querySelector('[data-assistant-choices]'),report=dialog.querySelector('[data-assistant-report]');
    const reset=dialog.querySelector('[data-assistant-reset]'),cancel=dialog.querySelector('[data-assistant-cancel]');
    const body=dialog.querySelector('[data-assistant-body]'),welcome=dialog.querySelector('[data-assistant-welcome]');
    const trace=dialog.querySelector('[data-assistant-trace]'),requisition=dialog.querySelector('[data-assistant-requisition]');
    const launch=document.querySelector('[data-assistant-open]');
    let conversation=crypto.randomUUID(),pending;
    const element=(tag,value,className)=>{const node=document.createElement(tag);node.textContent=value;if(className)node.className=className;return node;};
    const quantity=value=>{const parts=String(value).split(',');parts[0]=parts[0].replace(/\B(?=(\d{3})+(?!\d))/g,'.');return parts.join(',');};
    function scroll(){body.scrollTop=body.scrollHeight;}
    function message(role,value,data){
        const node=element('div','',`assistant-message ${role==='Você'?'assistant-user':'assistant-agent'}`);
        node.setAttribute('aria-label',`Mensagem de ${role}`);
        if(data){
            node.append(document.createTextNode('Para produzir '),element('strong',`${quantity(data.quantidade)} ${data.ficha.unidade}`),
                document.createTextNode(' de '),element('strong',data.ficha.produto),
                document.createTextNode(`, conferi a ficha técnica v${data.ficha.numero} e os saldos disponíveis nesta unidade.`));
        }else node.textContent=value;
        transcript.append(node);
    }
    function busy(value){
        form.querySelector('button[type="submit"]').disabled=value;reset.disabled=value;cancel.hidden=!value;input.disabled=value;
        choices.querySelectorAll('button').forEach(b=>b.disabled=value);
        if(requisition)requisition.querySelector('button').disabled=value;
        dialog.setAttribute('aria-busy',String(value));
    }
    function showReport(data,steps=[]){
        report.replaceChildren();report.hidden=!data;trace.replaceChildren();trace.hidden=true;
        if(requisition){
            requisition.hidden=!data || !data.materiais.some(m=>m.insuficiente);
            requisition.querySelector('[name="roteiroId"]').value=data?.ficha.id||'';
            requisition.querySelector('[name="quantidade"]').value=data?.quantidadeValor||'';
        }
        if(!data)return;
        report.append(element('h3','Conferência calculada pelo OFIR','assistant-report-title'));
        report.append(element('p',`${data.ficha.produto} · ficha v${data.ficha.numero} · ${quantity(data.quantidade)} ${data.ficha.unidade}`,'assistant-product'));
        const badge=element('div',`${data.suficiente?'✓':'⚠'} ${data.suficiente?'Materiais disponíveis para a quantidade consultada':'Há materiais em falta para a quantidade consultada'}`,`assistant-result-badge ${data.suficiente?'is-ready':'is-short'}`);
        report.append(badge);
        const wrap=element('div','','assistant-table-wrap'),table=document.createElement('table'),head=document.createElement('thead'),header=document.createElement('tr');
        table.setAttribute('aria-label','Materiais necessários, disponíveis e faltantes');
        for(const label of ['Material','Nec.','Disp.','Falta']){const th=element('th',label);th.scope='col';header.append(th);}
        head.append(header);table.append(head);const tableBody=document.createElement('tbody');
        for(const m of data.materiais){
            const row=document.createElement('tr'),material=element('td',m.produto);
            material.append(element('small',m.unidade,'assistant-unit'));
            row.append(material,element('td',quantity(m.necessario)),element('td',quantity(m.disponivel)));
            const last=document.createElement('td'),pill=element('span','',`assistant-quantity-badge ${m.insuficiente?'is-short':'is-ready'}`);
            pill.append(element('span',quantity(m.falta)),element('span',m.unidade));
            last.append(pill);row.append(last);tableBody.append(row);
        }
        table.append(tableBody);wrap.append(table);report.append(wrap);
        const details=document.createElement('details');details.append(element('summary','Conferir origem e disponibilidade'));
        details.append(element('p',`Consulta em ${new Date(data.consultadaUtc).toLocaleString('pt-BR')} · todos os depósitos da unidade.`));
        details.append(element('p','Composição direta da ficha. O disponível desconta reservas e bloqueios e respeita cadastro, qualidade e validade dos lotes. Materiais repetidos em etapas diferentes são somados.'));
        for(const m of data.materiais)details.append(element('p',`${m.produto}: por unidade ${quantity(m.porUnidade)} · físico ${quantity(m.fisico)} · reservado ${quantity(m.reservado)} · bloqueado ${quantity(m.bloqueado)} · livre sem condição de uso ${quantity(m.naoUtilizavel)} ${m.unidade}.`));
        for(const step of steps)details.append(element('p',step));
        trace.append(details);trace.hidden=false;
    }
    async function send(text,plan){
        if(pending)return;
        const request=new AbortController();pending=request;busy(true);welcome.hidden=true;reset.hidden=false;
        status.classList.remove('is-error');status.textContent='Conferindo ficha e disponibilidade…';
        showReport(null);choices.replaceChildren();message('Você',text);scroll();
        try{
            const response=await fetch(dialog.dataset.endpoint,{method:'POST',credentials:'same-origin',signal:request.signal,headers:{'Content-Type':'application/json','Accept':'application/json','RequestVerificationToken':form.querySelector('[name="__RequestVerificationToken"]').value},body:JSON.stringify({conversaId:conversation,mensagem:text,fichaId:plan||null})});
            const type=response.headers.get('content-type')||'';
            if(!type.includes('json'))throw Error('Entre novamente no OFIR para continuar. Sua mensagem foi preservada.');
            const data=await response.json();
            if(!response.ok)throw Error(data.detail||data.error||'Não foi possível concluir a consulta. Tente novamente.');
            message('Assistente',data.resposta,data.relatorio);input.value='';showReport(data.relatorio,data.consultas);
            for(const p of data.fichas){const button=element('button',`${p.produto} · v${p.numero} · ${p.descricao}`);button.type='button';button.addEventListener('click',()=>send(`Usar a ficha ${p.produto}, versão ${p.numero}, para a quantidade que informei.`,p.id));choices.append(button);}
            if(!data.relatorio && data.consultas.length){const details=document.createElement('details');details.append(element('summary','Consultas realizadas'));for(const step of data.consultas)details.append(element('p',step));trace.append(details);trace.hidden=false;}
            status.textContent=data.relatorio?'':data.consultas.length?'Consulta concluída. Continue a conversa.':'Informe o produto e a quantidade para conferir os materiais.';
        }catch(error){
            status.classList.add('is-error');
            status.textContent=error.name==='AbortError'?'Espera interrompida. Confira a mensagem antes de reenviar.':error.message;input.value=text;
        }finally{if(pending===request){pending=null;busy(false);}scroll();if(dialog.open)input.focus({preventScroll:true});}
    }
    launch.addEventListener('click',()=>{if(!dialog.open){const modal=matchMedia('(max-width:700px)').matches;dialog.setAttribute('aria-modal',String(modal));if(modal)dialog.showModal();else dialog.show();}launch.setAttribute('aria-expanded','true');input.focus({preventScroll:true});});
    dialog.querySelector('[data-assistant-close]').addEventListener('click',()=>dialog.close());
    dialog.addEventListener('keydown',e=>{if(e.key==='Escape'){e.preventDefault();dialog.close();}});
    dialog.addEventListener('close',()=>{launch.setAttribute('aria-expanded','false');launch.focus({preventScroll:true});});
    cancel.addEventListener('click',()=>pending?.abort());
    reset.addEventListener('click',()=>{conversation=crypto.randomUUID();transcript.replaceChildren();choices.replaceChildren();showReport(null);welcome.hidden=false;reset.hidden=true;status.textContent='';status.classList.remove('is-error');input.value='';input.focus();body.scrollTop=0;});
    requisition?.addEventListener('submit',event=>{if(pending){event.preventDefault();return;}requisition.querySelector('button').disabled=true;});
    form.addEventListener('submit',event=>{event.preventDefault();const text=input.value.trim();if(text)send(text);});
    input.addEventListener('keydown',event=>{if(event.key==='Enter'&&!event.shiftKey&&!event.isComposing){event.preventDefault();if(!pending&&input.value.trim())form.requestSubmit();}});
})();
