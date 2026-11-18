(() => {
    const form = document.getElementById('production-plan');
    if (!form) return;
    const product = form.querySelector('#Input_ProdutoId');
    function updateComponentSteps() {
        const stages=[...form.querySelectorAll('[data-production-row="Steps"]')].map(row=>{
            const phase=row.querySelector('[data-step-phase]');
            return {sequence:row.querySelector('input[type="number"]').value,phase:phase?.value?phase.selectedOptions[0].textContent.trim():'',consumes:phase?.selectedOptions[0]?.dataset.consumption==='true'};
        }).filter(stage=>Number(stage.sequence)>0 && stage.phase && stage.consumes).sort((a,b)=>Number(a.sequence)-Number(b.sequence));
        for(const select of form.querySelectorAll('[data-component-step]')){
            const value=select.value;select.replaceChildren(new Option(stages.length?'Selecione a etapa':'Defina primeiro uma fase com consumo na sequência',''));
            for(const stage of stages)select.add(new Option(`${stage.sequence} · ${stage.phase}`,stage.sequence));
            select.value=stages.some(stage=>stage.sequence===value)?value:'';
        }
    }
    function filterComponents() {
        for (const select of form.querySelectorAll('[data-component-product]')) {
            for (const option of select.options) {
                if (!option.value) continue;
                const self = option.value === product.value;
                if (self && option.selected) select.value = '';
                option.hidden = self;
                option.disabled = self;
            }
        }
        const select = form.querySelector('[data-component-product]');
        const empty = form.querySelector('[data-no-component-products]');
        if (empty && select) empty.hidden = Array.from(select.options).some(option => option.value && !option.disabled);
    }
    product.addEventListener('change', filterComponents);
    filterComponents();
    function link(row) {
        const phase = row.querySelector('[data-step-phase]'), station = row.querySelector('[data-step-station]');
        if (!phase || !station) return;
        const update = () => {
            for (const option of station.options) {
                if (!option.value) continue;
                option.disabled = !option.dataset.phases.split(',').includes(phase.value);
                option.hidden = option.disabled;
                if (option.disabled && option.selected) station.value = '';
            }
        };
        phase.addEventListener('change', update);update();
        const summarize = () => {
            const text = select => select.value ? select.selectedOptions[0].textContent.trim() : 'Não informado';
            row.querySelector('[data-step-summary]').textContent = `Etapa ${row.querySelector('input[type="number"]').value} · ${text(phase)} · ${text(station)} · ${text(row.querySelector('select[name$=".ResponsavelId"]'))}`;
        };
        row.addEventListener('input', () => {summarize();updateComponentSteps();});
        row.addEventListener('change', () => {summarize();updateComponentSteps();});
        row.addEventListener('toggle', () => {
            if (row.open) for (const other of form.querySelectorAll('[data-production-row="Steps"]')) {
                if (other !== row && Array.from(other.querySelectorAll('input,select')).every(field => field.validity.valid)) other.open = false;
            }
        });
        summarize();
    }
    function validStep(row) {
        for (const field of row.querySelectorAll('input,select')) if (!field.checkValidity()) {
            row.open = true;field.reportValidity();field.focus();return false;
        }
        return true;
    }
    for (const row of form.querySelectorAll('[data-production-row]')) link(row);
    updateComponentSteps();
    form.addEventListener('click', event => {
        const add = event.target.closest('[data-add-row]');
        if (add) {
            const kind = add.dataset.addRow, rows = form.querySelector(`[data-rows="${kind}"]`);
            if (rows.children.length >= 100) return;
            if (kind === 'Steps') {
                for (const row of rows.children) if (!validStep(row)) return;
                for (const row of rows.children) row.open = false;
            }
            rows.insertAdjacentHTML('beforeend', form.querySelector(`[data-template="${kind}"]`).innerHTML.replaceAll('__index__', rows.children.length));
            const row=rows.lastElementChild;
            if (kind==='Steps') row.querySelector('input[type="number"]').value = Math.max(0,...Array.from(rows.querySelectorAll('input[type="number"]')).slice(0,-1).map(e=>Number(e.value)))+10;
            if (kind==='Steps') row.open = true;
            link(row);filterComponents();updateComponentSteps();row.querySelector('input,select')?.focus();
        }
        const finish = event.target.closest('[data-finish-step]');
        if (finish) { const row=finish.closest('[data-production-row]');if(validStep(row)){row.open=false;row.querySelector('summary').focus();} }
        const remove=event.target.closest('[data-remove-row]');
        if (remove) {
            const row=remove.closest('[data-production-row]');const container=row.parentElement;
            if(container.children.length>1){row.remove();reindex(container);updateComponentSteps();}
        }
    });
    function reindex(container) {
        Array.from(container.children).forEach((row,index)=>{for(const field of row.querySelectorAll('[name]'))field.name=field.name.replace(/\[\d+\]/,`[${index}]`);});
    }
    form.addEventListener('submit',()=>{for(const rows of form.querySelectorAll('[data-rows]'))reindex(rows);});
    form.addEventListener('invalid', event => { const row=event.target.closest('[data-production-row="Steps"]');if(row)row.open=true; },true);
})();
