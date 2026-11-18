(() => {
    const type = document.getElementById('Input_Type');
    const origin = document.querySelector('[data-entry-origin]');
    if (!type || !origin) return;
    const update = () => {
        const entry = type.value === 'Entrada' || type.value === '1';
        origin.hidden = !entry;
        origin.disabled = !entry;
    };
    type.addEventListener('change', update);
    update();
})();
