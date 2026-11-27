(() => {
    const controls = new WeakMap(), active = new Set();
    let nextId = 0;
    // O campo com nome mantém o contrato decimal invariável do servidor e dos rascunhos.
    // Somente a entrada visível usa a apresentação brasileira; nenhum cálculo usa Number.
    function parse(text, localized = false, currency = false) {
        let value = text.trim();
        if (currency && localized) value = value.replace(/^R\$\s*/, '');
        if (localized && value.includes(',')) {
            if (value.includes('.')) {
                if (!/^[+-]?\d{1,3}(?:\.\d{3})+,\d*$/.test(value)) return null;
                value = value.replaceAll('.', '');
            }
            value = value.replace(',', '.');
        }
        if (!/^[+-]?(?:\d+(?:\.\d{0,6})?|\.\d{1,6})$/.test(value)) return null;
        const negative = value.startsWith('-');
        const [whole, fraction = ''] = value.replace(/^[+-]/, '').split('.');
        const integer = (whole || '0').replace(/^0+(?=\d)/, '');
        const decimals = fraction.replace(/0+$/, '');
        const scaled = (BigInt(integer) * 1000000n + BigInt(fraction.padEnd(6, '0'))) * (negative ? -1n : 1n);
        return { raw: (negative && scaled !== 0n ? '-' : '') + integer + (decimals ? '.' + decimals : ''), scaled };
    }
    function format(value, currency, grouped) {
        const [whole, fraction = ''] = value.raw.split('.');
        const integer = grouped ? whole.replace(/\B(?=(\d{3})+(?!\d))/g, '.') : whole;
        const decimals = currency ? fraction.padEnd(2, '0') : fraction;
        return integer + (decimals ? ',' + decimals : '');
    }
    function validate(control) {
        const { raw, display } = control;
        if (display.required !== raw.required) display.required = raw.required;
        if (display.disabled !== raw.disabled) display.disabled = raw.disabled;
        if (display.readOnly !== raw.readOnly) display.readOnly = raw.readOnly;
        display.setCustomValidity('');
        if (!raw.value) return;
        const value = parse(raw.value);
        if (!value) { display.setCustomValidity('Informe um valor decimal válido com até seis casas, sem letras ou notação científica.'); return; }
        for (const [attribute, direction] of [['min', -1], ['max', 1]]) {
            const bound = parse(raw.getAttribute(attribute) || '');
            if (bound && (direction < 0 ? value.scaled < bound.scaled : value.scaled > bound.scaled)) {
                display.setCustomValidity(`Informe um valor ${direction < 0 ? 'maior ou igual' : 'menor ou igual'} a ${format(bound, control.currency, true)}.`);
                return;
            }
        }
    }
    function sync(control) {
        const value = parse(control.raw.value);
        control.display.value = value ? format(value, control.currency, document.activeElement !== control.display) : control.raw.value;
        validate(control);
    }
    function bind(raw) {
        if (controls.has(raw)) return;
        const currency = raw.dataset.decimalKind === 'currency';
        const display = document.createElement('input');
        display.type = 'text'; display.inputMode = 'decimal'; display.autocomplete = 'off'; display.spellcheck = false;
        display.className = 'decimal-input-display'; display.dataset.decimalDisplay = 'true';
        display.id = raw.id || 'ofir-decimal-' + (++nextId);
        for (const attribute of ['aria-label', 'aria-labelledby', 'aria-describedby', 'placeholder', 'title']) if (raw.hasAttribute(attribute)) display.setAttribute(attribute, raw.getAttribute(attribute));
        if (raw.id) raw.id += '-raw';
        raw.type = 'hidden'; raw.dataset.decimalRaw = 'true';
        const wrapper = document.createElement('div'); wrapper.className = 'decimal-input' + (currency ? ' decimal-input-currency' : '');
        raw.before(wrapper); wrapper.append(raw);
        if (currency) { const prefix = document.createElement('span'); prefix.className = 'decimal-input-prefix'; prefix.textContent = 'R$'; prefix.setAttribute('aria-hidden', 'true'); wrapper.append(prefix); }
        wrapper.append(display);
        const control = { raw, display, currency }; controls.set(raw, control); active.add(control);
        display.addEventListener('input', () => {
            const value = parse(display.value, true, currency);
            raw.value = value ? value.raw : display.value;
            validate(control);
            raw.dispatchEvent(new Event('input', { bubbles: true }));
        });
        display.addEventListener('focus', () => {
            const value = parse(raw.value); if (value) display.value = format(value, currency, false);
            if (value?.scaled === 0n) display.select();
        });
        display.addEventListener('blur', () => { sync(control); raw.dispatchEvent(new Event('change', { bubbles: true })); });
        sync(control);
    }
    function bindAll() {
        for (const control of active) if (!control.raw.isConnected) active.delete(control);
        for (const raw of document.querySelectorAll('input[type="number"][step="0.000001"]')) bind(raw);
        for (const control of active) validate(control);
    }
    document.addEventListener('change', event => { const control = controls.get(event.target); if (control) sync(control); });
    document.addEventListener('input', event => { const control = controls.get(event.target); if (control && document.activeElement !== control.display) sync(control); });
    document.addEventListener('quantitychange', event => { for (const control of active) if (event.target.contains(control.raw)) sync(control); }, true);
    document.addEventListener('ofir:draft-restored', () => { bindAll(); for (const control of active) sync(control); });
    bindAll();
    new MutationObserver(bindAll).observe(document.body, { childList: true, subtree: true, attributes: true, attributeFilter: ['disabled', 'readonly', 'required'] });
})();
