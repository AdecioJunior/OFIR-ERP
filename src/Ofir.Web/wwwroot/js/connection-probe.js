export async function measure(reference) {
    const samples = [];
    for (let i = 0; i < 5; i++) {
        const start = performance.now();
        if (!await reference.invokeMethodAsync("ConnectionProbe")) {
            throw new Error("Medição disponível apenas no ambiente de desenvolvimento.");
        }
        samples.push(performance.now() - start);
    }
    return samples;
}
