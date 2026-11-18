(() => {
    const type = document.getElementById('Input_TipoPessoa');
    if (!type) return;
    const update = () => {
        document.getElementById('partner-name-label').textContent = type.value === 'F' ? 'Nome completo' : 'Nome / razão social';
        document.getElementById('partner-document-label').textContent = type.value === 'F' ? 'CPF (opcional)' : type.value === 'J' ? 'CNPJ (opcional)' : 'CPF / CNPJ (opcional)';
        document.getElementById('partner-trade-name').hidden = type.value === 'F';
        document.getElementById('Input_NomeFantasia').disabled = type.value === 'F';
    };
    type.addEventListener('change', update);
    update();
})();
