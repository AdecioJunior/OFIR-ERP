(() => {
    const quantity=document.querySelector('[name="Input.Quantity"]');
    if(!quantity)return;
    const normalized=value=>{const [whole,fraction='']=value.split('.');return (whole.replace(/^0+(?=\d)/,'')||'0')+'.'+fraction.replace(/0+$/,'');};
    const update=()=>{
        const panel=document.querySelector('[data-material-review]');
        if(!panel?.dataset.reviewedQuantity)return;
        const changed=!quantity.validity.valid || normalized(quantity.value)!==normalized(panel.dataset.reviewedQuantity);
        panel.querySelector('[data-review-changed]').hidden=!changed;
        panel.querySelector('[data-material-review-results]').hidden=changed;
    };
    quantity.addEventListener('input',update);quantity.addEventListener('change',update);
    document.addEventListener('ofir:material-review-updated',update);update();
})();
