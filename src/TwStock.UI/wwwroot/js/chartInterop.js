// ES module used by ChartInterop.cs. Chart.js and its annotation plugin are bundled in ../lib; nothing loads from a CDN (REQ-PLT-6).
import '../lib/chart.umd.js';
import '../lib/chartjs-plugin-annotation.min.js';

const charts = new Map();
let initialized = false;

function init() {
    if (initialized) {
        return;
    }
    const Chart = globalThis.Chart;
    Chart.register(globalThis['chartjs-plugin-annotation']);
    Chart.defaults.color = '#94a3b8';
    Chart.defaults.borderColor = '#2d3a4f';
    Chart.defaults.font.family = '"Noto Sans TC", "Microsoft JhengHei", sans-serif';
    initialized = true;
}

export function render(canvasId, config) {
    init();
    destroy(canvasId);
    const canvas = document.getElementById(canvasId);
    if (!canvas) {
        return;
    }
    charts.set(canvasId, new globalThis.Chart(canvas, config));
}

export function update(canvasId, data) {
    const chart = charts.get(canvasId);
    if (!chart) {
        return;
    }
    chart.data.labels = data.labels;
    chart.data.datasets = data.datasets;
    chart.options.plugins.annotation.annotations = data.annotations ?? {};
    chart.update('none');
}

export function destroy(canvasId) {
    const chart = charts.get(canvasId);
    if (chart) {
        chart.destroy();
        charts.delete(canvasId);
    }
}