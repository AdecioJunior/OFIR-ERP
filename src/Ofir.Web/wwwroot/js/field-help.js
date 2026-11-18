(() => {
    // Sem suporte a modal/JavaScript, details continua oferecendo a explicação na própria página.
    if (typeof HTMLDialogElement === 'undefined' || !HTMLDialogElement.prototype.showModal) return;
    for (const help of document.querySelectorAll('[data-field-help]')) {
        const trigger = help.querySelector('summary');
        const content = help.querySelector('.field-help-content');
        if (!trigger || !content) continue;
        const dialog = document.createElement('dialog');
        dialog.className = 'field-help-dialog';
        dialog.id = `${content.id}-dialog`;
        dialog.setAttribute('aria-labelledby', content.querySelector('h2').id);
        dialog.setAttribute('aria-describedby', content.querySelector('[id$="-concept"]').id);
        dialog.append(content);
        document.body.append(dialog);
        trigger.setAttribute('aria-haspopup', 'dialog');
        trigger.setAttribute('aria-controls', dialog.id);
        for (const close of content.querySelectorAll('[data-help-close]')) {
            close.hidden = false;
            close.addEventListener('click', () => dialog.close());
        }
        trigger.addEventListener('click', event => {
            event.preventDefault();
            dialog.showModal();
            // Começar no título preserva a leitura do conceito, inclusive em telas pequenas.
            const title = content.querySelector('h2');
            title.tabIndex = -1;
            title.focus({ preventScroll: true });
            dialog.scrollTop = 0;
        });
        dialog.addEventListener('close', () => trigger.focus({ preventScroll: true }));
    }
})();
