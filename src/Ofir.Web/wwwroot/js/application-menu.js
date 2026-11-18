(() => {
    const account = document.getElementById('account-menu');
    if (account) {
        account.addEventListener('keydown', event => {
            if (event.key === 'Escape' && account.open) {
                account.open = false;
                account.querySelector('summary').focus();
                event.stopPropagation();
            }
        });
        document.addEventListener('pointerdown', event => { if (!account.contains(event.target)) account.open = false; });
        document.addEventListener('focusin', event => { if (!account.contains(event.target)) account.open = false; });
    }
    const menu = document.getElementById("application-menu");
    if (!menu) return;
    const compact = window.matchMedia("(max-width: 900px)");
    const adapt = () => { menu.open = !compact.matches; };
    adapt();
    compact.addEventListener("change", adapt);
    for (const group of menu.querySelectorAll('[data-menu-group]')) {
        const key = 'ofir.menu.group.' + group.dataset.menuGroup;
        try { group.open = Boolean(group.querySelector('[aria-current="page"]')) || sessionStorage.getItem(key) === 'open'; }
        catch { /* O grupo atual já vem aberto no HTML. */ }
        group.addEventListener('toggle', () => {
            try { sessionStorage.setItem(key, group.open ? 'open' : 'closed'); }
            catch { /* A árvore continua utilizável sem armazenamento. */ }
        });
    }
})();
