window.QaCharts = {
  _charts: {},
  destroy(id) {
    if (this._charts[id]) {
      this._charts[id].destroy();
      delete this._charts[id];
    }
  },
  passFail(canvasId, passed, failed) {
    this.destroy(canvasId);
    const el = document.getElementById(canvasId);
    if (!el || !window.Chart) return;
    this._charts[canvasId] = new Chart(el, {
      type: 'doughnut',
      data: {
        labels: ['Passed', 'Failed'],
        datasets: [{
          data: [passed, failed],
          backgroundColor: ['#059669', '#dc2626'],
          borderWidth: 0
        }]
      },
      options: {
        plugins: { legend: { position: 'bottom' } },
        cutout: '62%'
      }
    });
  },
  modules(canvasId, labels, passed, failed) {
    this.destroy(canvasId);
    const el = document.getElementById(canvasId);
    if (!el || !window.Chart) return;
    this._charts[canvasId] = new Chart(el, {
      type: 'bar',
      data: {
        labels,
        datasets: [
          { label: 'Passed', data: passed, backgroundColor: '#059669' },
          { label: 'Failed', data: failed, backgroundColor: '#dc2626' }
        ]
      },
      options: {
        responsive: true,
        scales: { x: { stacked: true }, y: { stacked: true, beginAtZero: true, ticks: { precision: 0 } } },
        plugins: { legend: { position: 'bottom' } }
      }
    });
  },
  timeline(canvasId, labels, passed, failed) {
    this.destroy(canvasId);
    const el = document.getElementById(canvasId);
    if (!el || !window.Chart) return;
    this._charts[canvasId] = new Chart(el, {
      type: 'line',
      data: {
        labels,
        datasets: [
          { label: 'Passed', data: passed, borderColor: '#059669', tension: 0.3, fill: false },
          { label: 'Failed', data: failed, borderColor: '#dc2626', tension: 0.3, fill: false }
        ]
      },
      options: {
        responsive: true,
        scales: { y: { beginAtZero: true, ticks: { precision: 0 } } },
        plugins: { legend: { position: 'bottom' } }
      }
    });
  }
};
