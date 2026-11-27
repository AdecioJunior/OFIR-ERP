(() => {
    const form=[...document.forms].find(f=>f.method.toLowerCase()==='post'&&f.querySelector('[name="Input.OperationId"]'));
    if(!form)return;
    const query=new Map([...new URL(form.action).searchParams].map(([k,v])=>[k.toLowerCase(),v]));
    const get=k=>query.get(k)||new URLSearchParams(location.search).get(k), action=get('acao'), path=location.pathname.toLowerCase();
    let kind,resource=get('id'),related;
    if(path==='/producao'){
        kind=get('novo')==='True'||get('novo')==='true'?'producao.ordem.liberar':({Iniciar:'producao.etapa.iniciar',Apontar:'producao.apontar',Empenhar:'producao.empenhar',Liberar:'producao.empenho.liberar',Estornar:'producao.estornar',Qualidade:'producao.qualidade.aprovar',Encerrar:'producao.ordem.encerrar',Cancelar:'producao.ordem.encerrar'})[action];
        related=get('etapaid')||get('apontamentoid');
    }else if(path==='/producao/demandas'&&action==='Liberar')kind='producao.demanda.liberar';
    else if(path==='/estoque')kind='estoque.movimento';
    else if(path==='/estoque/recebimentos'){kind=get('pedidocompraid')?'compras.receber':'estoque.recebimento';if(get('pedidocompraid'))resource=get('pedidocompraid');}
    else if(path==='/compras/cotacoes'){kind='compras.cotacao.'+({Nova:'criar',Proposta:'proposta.salvar',Escolher:'escolher',Cancelar:'cancelar'})[action];related=get('requisicaoid');}
    else if(path==='/compras/requisicoes')kind='compras.requisicao.'+(action==='Cancelar'?'cancelar':action==='Converter'?'converter':'salvar');
    else if(path==='/compras')kind='compras.pedido.'+(({Cancelar:'cancelar',Enviar:'enviar',Aprovar:'aprovar',Reprovar:'reprovar',Copiar:'copiar'})[action]||'salvar');
    else if(path==='/movimento')kind='estoque.estornar';
    else if(path==='/reservas')kind=action==='reservar'?'estoque.reservar':action==='consumir'?'estoque.reserva.consumir':action==='liberar'?'estoque.reserva.liberar':null;
    else if(path==='/transferencias'&&action)kind='estoque.transferir.'+(action==='Expedir'?'expedir':action);
    if(!kind)return;
    const company=get('empresaid'),branch=get('estabelecimentoid');if(!company||!branch)return;
    const uncertain=!!document.querySelector('.operation-pending');
    const panel=document.createElement('section');panel.className='stock-card operation-recovery';
    const title=document.createElement('h2');title.textContent='Conferir o resultado da operação';
    const status=document.createElement('p');status.setAttribute('role','status');status.textContent='Se a conexão caiu durante a confirmação, confira o resultado antes de reenviar. A consulta não grava dados.';
    const button=document.createElement('button');button.type='button';button.textContent='Conferir resultado';
    const link=document.createElement('a');link.textContent='Abrir resultado confirmado';link.hidden=true;
    panel.append(title,status,button,link);form.before(panel);panel.hidden=!uncertain;
    let checking=false,confirmed=false;
    const check=async(manual=false)=>{
        if(checking||confirmed)return;checking=true;button.disabled=true;
        const key=form.querySelector('[name="Input.OperationId"]').value;
        const args=new URLSearchParams({empresaId:company,estabelecimentoId:branch,kind,key});if(resource)args.set('resource',resource);if(related)args.set('related',related);
        try{
            const response=await fetch('/api/v1/operacoes/status?'+args,{cache:'no-store',credentials:'same-origin',headers:{Accept:'application/json'}});
            if(!response.ok)throw Error();const result=await response.json();if(result.operationId.toLowerCase()!==key.toLowerCase())throw Error();
            if(result.confirmed){
                const target=new URL(result.resultUrl,location.origin);if(target.origin!==location.origin)throw Error();
                confirmed=true;panel.hidden=false;status.textContent='Operação confirmada. Abra o resultado para continuar; este formulário não será reenviado.';
                document.querySelector('[data-operation-uncertain]')?.remove();
                link.href=target.href;link.hidden=false;button.hidden=true;
                for(const el of form.querySelectorAll('button[type="submit"],button:not([type]),input[type="submit"]'))el.disabled=true;
                form.addEventListener('submit',e=>e.preventDefault());
                document.dispatchEvent(new CustomEvent('ofir:operation-confirmed',{detail:{operationId:key}}));
            }else if(manual||uncertain){panel.hidden=false;status.textContent='Não há confirmação registrada até esta consulta. Se precisar reenviar, mantenha a mesma chave e os mesmos dados. A tentativa anterior ainda pode estar terminando.';}
        }catch{if(manual||uncertain){panel.hidden=false;status.textContent='Não foi possível conferir agora. Verifique a conexão e a sessão. Preserve esta tela e a mesma chave para consultar novamente.';}}
        finally{checking=false;button.disabled=false;}
    };
    button.addEventListener('click',()=>check(true));
    document.addEventListener('ofir:draft-restored',()=>check());
    window.addEventListener('online',()=>check());
    if(uncertain)check();
})();
