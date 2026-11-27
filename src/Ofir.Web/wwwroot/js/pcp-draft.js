(() => {
    const target=document.getElementById('pcp-exceptions');
    document.getElementById('pcp-add-exception')?.addEventListener('click',()=>{
        const i=target.children.length;if(i>=1000)return;
        const field=document.createElement('fieldset'),legend=document.createElement('legend');legend.textContent='Exceção '+(i+1);field.append(legend);
        for(const [n,label,type] of [['Data','Data','date'],['Jornada','Jornada','text'],['Paradas','Paradas','text']]){
            const l=document.createElement('label'),e=document.createElement('input');e.name=`Input.Excecoes[${i}].${n}`;e.id=`pcp-exception-${i}-${n}`;e.type=type;l.htmlFor=e.id;l.textContent=label;field.append(l,e);
        }target.append(field);
    });
    const actor=document.body.dataset.stockActor;
    if(!actor)return;
    const params=new Map([...new URLSearchParams(location.search)].map(([k,v])=>[k.toLowerCase(),v]));
    const prefix='ofir.pcp.draft:'+actor+':'+location.pathname+':'+params.get('empresaid')+':'+params.get('estabelecimentoid')+':';
    try{
        for(const key of Object.keys(sessionStorage).filter(k=>k.startsWith('ofir.pcp.draft:'))){let d;try{d=JSON.parse(sessionStorage.getItem(key));}catch{}if(!d||!Number.isFinite(d.time)||Date.now()-d.time>1800000)sessionStorage.removeItem(key);}
        const completed=document.querySelector('[data-pcp-completed]')?.dataset.pcpCompleted;if(completed)sessionStorage.removeItem(prefix+completed);
    }catch{}
    for(const form of document.querySelectorAll('[data-pcp-draft]')){
        const key=prefix+(form.dataset.draftOccurrence?'time:'+params.get('roteiroid')+':'+form.dataset.draftOccurrence:'station:'+params.get('postoid'));
        const fields=()=>[...form.elements].filter(e=>/^Input\.(Version|Fuso|Ativo|Semana\[\d+\]|Excecoes\[\d+\]\.(Data|Jornada|Paradas))$|^Tempos\[0\]\.(Sequence|Version|Preparacao|Execucao|Modalidade|BaseLote)$/.test(e.name)&&(e.type!=='hidden'||e.dataset.decimalRaw==='true')||e.type==='hidden'&&/^(Input.Version|Tempos\[0\]\.(Sequence|Version))$/.test(e.name));
        const note=document.createElement('p');note.setAttribute('role','status');form.prepend(note);
        try{const saved=JSON.parse(sessionStorage.getItem(key)||'null');if(saved&&Date.now()-saved.time<1800000&&document.body.dataset.requestMethod==='GET'){
            if(target&&Number.isInteger(saved.exceptions)&&saved.exceptions>0&&saved.exceptions<=1000)while(target.children.length<saved.exceptions)document.getElementById('pcp-add-exception').click();
            for(const e of fields())if(Object.hasOwn(saved.values,e.name)){if(e.type==='checkbox')e.checked=saved.values[e.name]==='true';else e.value=saved.values[e.name];}
            for(const e of fields())e.dispatchEvent(new Event('change',{bubbles:true}));note.textContent='Rascunho recuperado nesta aba; confira antes de salvar.';
        }}catch{}
        const save=()=>{try{const values={};for(const e of fields())values[e.name]=e.type==='checkbox'?String(e.checked):e.value;sessionStorage.setItem(key,JSON.stringify({time:Date.now(),values,exceptions:target?.children.length}));return true;}catch{note.textContent='Não foi possível preservar o rascunho nesta aba.';return false;}};
        form.addEventListener('input',save);form.addEventListener('submit',e=>{if(!save())e.preventDefault();});

    }
})();
