(() => {
    function link(parentId, childId) {
        const parent = document.getElementById(parentId), child = document.getElementById(childId);
        if (!parent || !child) return;
        const update = () => {
            for (const option of child.options) {
                if (!option.value) continue;
                option.hidden = option.dataset.parentId !== parent.value;
                option.disabled = option.hidden;
                if (option.hidden && option.selected) child.value = '';
            }
            child.dispatchEvent(new Event('change'));
        };
        parent.addEventListener('change', update);
        update();
    }
    link('Input_DestinationDepot', 'Input_DestinationAddress');
    link('Input_DestinationBranch', 'Input_DestinationDepot');
    link('Input_ReceivingDepot', 'Input_ReceivingAddress');
    function requireControlledPosition(parentId, childId, name, helpId) {
        const parent = document.getElementById(parentId), child = document.getElementById(childId);
        if (!parent || !child) return;
        const placeholder = child.querySelector('option[value=""]');
        const help = helpId ? document.getElementById(helpId) : null;
        const update = () => {
            const controlled = parent.selectedOptions[0]?.dataset.controlled === 'true';
            const planned = child.dataset.planned === 'true';
            child.required = controlled && !planned;
            child.disabled = !parent.value;
            if (placeholder) placeholder.textContent = !parent.value ? `Selecione primeiro ${name === 'lote' ? 'o produto' : 'o depósito'}` :
                planned ? 'Definir no recebimento (sugestão opcional)' : controlled ? `Selecione o ${name} obrigatório` : 'Automático (sem controle)';
            if (help) {
                const hasOptions = Array.from(child.options).some(option => option.value && !option.disabled);
                help.textContent = planned ? 'Endereço sugerido opcional. A filial confirmará o depósito e o endereço efetivos no recebimento.' : !parent.value ? 'Selecione o depósito para conferir a necessidade de endereço.' :
                    controlled ? (hasOptions ? 'Selecione o endereço físico do material. Este depósito exige endereçamento.' :
                        'Este depósito exige endereçamento, mas não possui endereço ativo disponível. Cadastre ou ative o endereço na unidade correspondente.') :
                    'Este depósito não controla endereçamento. O endereço padrão será utilizado automaticamente.';
            }
        };
        parent.addEventListener('change', update);
        update();
    }
    requireControlledPosition('Input_ProdutoId', 'Input_LoteId', 'lote');
    requireControlledPosition('Input_DepositoId', 'Input_EnderecoId', 'endereço', 'origin-address-help');
    requireControlledPosition('Input_DestinationDepot', 'Input_DestinationAddress', 'endereço', 'destination-address-help');
    requireControlledPosition('Input_ReceivingDepot', 'Input_ReceivingAddress', 'endereço', 'receiving-address-help');
    const branch = document.getElementById('Input_DestinationBranch');
    const missingDepot = document.getElementById('destination-missing-depot');
    if (branch && missingDepot) {
        const update = () => {
            missingDepot.hidden = !branch.value || branch.selectedOptions[0]?.dataset.hasDepot !== 'false';
        };
        branch.addEventListener('change', update);
        update();
    }
})();
