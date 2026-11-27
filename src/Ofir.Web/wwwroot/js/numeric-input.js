(() => {
    function selectZero(event) {
        const input = event.target;
        if (!(input instanceof HTMLInputElement) || input.disabled || input.readOnly) return;
        const numeric = input.type === 'number';
        const decimal = input.hasAttribute('data-decimal-display');
        const mudNumeric = input.matches('.mud-input-slot[inputmode="numeric"], .mud-input-slot[inputmode="decimal"]');
        if (!numeric && !decimal && !mudNumeric) return;
        const zero = numeric ? input.value !== '' && input.valueAsNumber === 0 : /^[+-]?0+(?:[.,]0+)?$/.test(input.value.trim());
        if (zero) input.select();
    }

    document.addEventListener('focusin', selectZero);
    // O clique pode reposicionar o cursor depois do foco; restaura a seleção somente no zero.
    document.addEventListener('click', selectZero);
})();
