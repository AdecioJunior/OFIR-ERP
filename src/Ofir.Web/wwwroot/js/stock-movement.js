(() => {
    const form = document.getElementById("stock-movement");
    if (!form) return;
    for (const [parentName, childName] of [["Input.ProdutoId", "Input.LoteId"], ["Input.DepositoId", "Input.EnderecoId"]]) {
        const parent = form.elements.namedItem(parentName);
        const child = form.elements.namedItem(childName);
        const update = () => {
            for (const option of child.options) {
                if (!option.value) continue;
                option.hidden = option.dataset.parentId !== parent.value;
                option.disabled = option.hidden;
            }
            if (child.selectedOptions[0]?.disabled) child.value = "";
        };
        parent.addEventListener("change", update);
        update();
    }
})();
