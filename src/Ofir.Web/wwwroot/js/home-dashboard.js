(() => {
    const settings = document.querySelector('[data-dashboard-settings]');
    if (!settings) return;
    const key = `ofir.dashboard.v1:${settings.dataset.dashboardOwner}:${settings.dataset.dashboardCompany}:${settings.dataset.dashboardBranch}`;
    const toggles = [...settings.querySelectorAll('[data-dashboard-toggle]')];
    const status = settings.querySelector('[data-dashboard-status]');
    function render() {
        for (const toggle of toggles) {
            const panel = document.querySelector(`[data-dashboard-panel="${toggle.dataset.dashboardToggle}"]`);
            if (panel) panel.hidden = !toggle.checked;
        }
        if (toggles.every(toggle => !toggle.checked)) status.textContent = 'Nenhum bloco selecionado. Use o menu lateral ou marque um bloco.';
    }
    try {
        const saved = JSON.parse(localStorage.getItem(key));
        if (saved && typeof saved === 'object') for (const toggle of toggles) {
            if (typeof saved[toggle.dataset.dashboardToggle] === 'boolean') toggle.checked = saved[toggle.dataset.dashboardToggle];
        }
    } catch { status.textContent = 'Não foi possível ler sua preferência. Os blocos permanecem disponíveis.'; }
    render();
    for (const toggle of toggles) toggle.addEventListener('change', () => {
        status.textContent = '';
        render();
        try {
            localStorage.setItem(key, JSON.stringify(Object.fromEntries(toggles.map(t => [t.dataset.dashboardToggle, t.checked]))));
            if (!status.textContent) status.textContent = 'Preferência salva neste navegador.';
        } catch { status.textContent = 'A seleção vale nesta página; o navegador não permitiu salvar a preferência.'; }
    });
    document.querySelector('a[href="#dashboard-settings"]')?.addEventListener('click', () => { settings.open = true; });
})();
